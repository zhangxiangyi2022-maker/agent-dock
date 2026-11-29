using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AgentDock
{
    public class LocalWebServer : IDisposable
    {
        private readonly HttpListener _listener;
        private readonly int _port;
        private readonly string _token;
        private readonly AppSettings _settings;
        private readonly Action<Action> _uiInvoke;
        private readonly Action _onDockToggleRequested;
        private readonly Action _onSettingsUpdated;
        private DesktopSnapshot _latestSnapshot;
        private readonly object _snapLock = new object();
        private volatile bool _stopped;
        private Thread _loopThread;
        private TcpListener _lanListener;
        private Thread _lanThread;
        private int _lanPort;
        private string _lanIp = "127.0.0.1";
        private readonly object _lanLock = new object();

        public int Port { get { return _port; } }
        public string Token { get { return _token; } }
        public int LanPort { get { return _lanPort; } }
        public string LanIp { get { return _lanIp; } }

        public LocalWebServer(
            AppSettings settings,
            Action<Action> uiInvoke,
            Action onDockToggleRequested,
            Action onSettingsUpdated)
        {
            _settings = settings ?? new AppSettings();
            _uiInvoke = uiInvoke;
            _onDockToggleRequested = onDockToggleRequested;
            _onSettingsUpdated = onSettingsUpdated;
            _token = GenerateToken();
            _port = FindFreePort();

            _listener = new HttpListener();
            _listener.Prefixes.Add(string.Format("http://127.0.0.1:{0}/", _port));
            _listener.Start();

            _loopThread = new Thread(ListenLoop);
            _loopThread.IsBackground = true;
            _loopThread.Start();

            if (_settings.lanRemoteEnabled)
            {
                SyncLanGateway(true);
            }
        }

        private static string GenerateToken()
        {
            byte[] buf = new byte[18];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(buf);
            }
            return Convert.ToBase64String(buf).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        private static int FindFreePort()
        {
            TcpListener tcp = new TcpListener(IPAddress.Loopback, 0);
            tcp.Start();
            int port = ((IPEndPoint)tcp.LocalEndpoint).Port;
            tcp.Stop();
            return port;
        }

        public void SetLatestSnapshot(DesktopSnapshot snap)
        {
            lock (_snapLock)
            {
                _latestSnapshot = snap;
            }
        }

        public DesktopSnapshot GetOrCollectSnapshot()
        {
            lock (_snapLock)
            {
                if (_latestSnapshot != null) return _latestSnapshot;
            }
            DesktopSnapshot fresh = TelemetryScanner.CollectSnapshot(_settings);
            SetLatestSnapshot(fresh);
            return fresh;
        }

        private void ListenLoop()
        {
            while (!_stopped && _listener.IsListening)
            {
                try
                {
                    HttpListenerContext ctx = _listener.GetContext();
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        HandleContext(ctx);
                    });
                }
                catch
                {
                    if (_stopped) break;
                }
            }
        }

        private static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private bool IsAuthorized(HttpListenerRequest req)
        {
            string hdr = req.Headers["X-AgentDock-Token"];
            if (ConstantTimeEquals(hdr, _token)) return true;
            string q = req.QueryString["token"];
            return ConstantTimeEquals(q, _token);
        }

        private static string ReadEmbeddedText(string fileName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string[] names = asm.GetManifestResourceNames();
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream s = asm.GetManifestResourceStream(names[i]))
                    {
                        if (s != null)
                        {
                            using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                            {
                                return sr.ReadToEnd();
                            }
                        }
                    }
                }
            }

            // Fallback when running unbundled via PowerShell Add-Type or script launcher
            string envPub = Environment.GetEnvironmentVariable("AGENTDOCK_PUBLIC_DIR");
            if (!string.IsNullOrEmpty(envPub))
            {
                string p = Path.Combine(envPub, fileName);
                if (File.Exists(p)) return File.ReadAllText(p, Encoding.UTF8);
            }
            string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "public", fileName);
            if (File.Exists(localPath)) return File.ReadAllText(localPath, Encoding.UTF8);
            return null;
        }

        private static byte[] ReadBinaryAsset(string fileName)
        {
            string envPub = Environment.GetEnvironmentVariable("AGENTDOCK_PUBLIC_DIR");
            if (!string.IsNullOrEmpty(envPub))
            {
                string p = Path.Combine(envPub, fileName);
                if (File.Exists(p)) return File.ReadAllBytes(p);
            }
            string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "public", fileName);
            if (File.Exists(localPath)) return File.ReadAllBytes(localPath);
            return null;
        }

        private static void WriteBytes(HttpListenerResponse res, int status, string contentType, byte[] bytes)
        {
            res.StatusCode = status;
            res.ContentType = contentType;
            res.ContentLength64 = bytes.Length;
            using (Stream outStream = res.OutputStream)
            {
                outStream.Write(bytes, 0, bytes.Length);
            }
        }

        private static void WriteText(HttpListenerResponse res, int status, string contentType, string body)
        {
            res.StatusCode = status;
            res.ContentType = contentType;
            byte[] bytes = Encoding.UTF8.GetBytes(body ?? "");
            res.ContentLength64 = bytes.Length;
            using (Stream outStream = res.OutputStream)
            {
                outStream.Write(bytes, 0, bytes.Length);
            }
        }

        private static void WriteJson(HttpListenerResponse res, int status, object payload)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            WriteText(res, status, "application/json; charset=utf-8", js.Serialize(payload));
        }

        private static Dictionary<string, object> ReadJsonBody(HttpListenerRequest req)
        {
            using (StreamReader sr = new StreamReader(req.InputStream, Encoding.UTF8))
            {
                string raw = sr.ReadToEnd();
                if (string.IsNullOrWhiteSpace(raw)) return new Dictionary<string, object>();
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                return js.Deserialize<Dictionary<string, object>>(raw) ?? new Dictionary<string, object>();
            }
        }

        private static string DictStr(Dictionary<string, object> d, string key, string fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            return d[key].ToString();
        }

        private static bool DictBool(Dictionary<string, object> d, string key, bool fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToBoolean(d[key]); }
            catch { return fallback; }
        }

        private void CopyToClipboardSafe(string text)
        {
            string clean = text ?? "";
            if (_uiInvoke != null)
            {
                _uiInvoke(delegate
                {
                    if (!string.IsNullOrEmpty(clean)) Clipboard.SetText(clean);
                });
                return;
            }
            ManualResetEvent done = new ManualResetEvent(false);
            Thread sta = new Thread(new ThreadStart(delegate
            {
                try
                {
                    if (!string.IsNullOrEmpty(clean)) Clipboard.SetText(clean);
                }
                catch
                {
                }
                finally
                {
                    done.Set();
                }
            }));
            sta.SetApartmentState(ApartmentState.STA);
            sta.Start();
            done.WaitOne(2000);
        }

        private void HandleContext(HttpListenerContext ctx)
        {
            HttpListenerRequest req = ctx.Request;
            HttpListenerResponse res = ctx.Response;
            try
            {
                res.Headers.Add("Cache-Control", "no-store");
                string path = req.Url != null ? req.Url.AbsolutePath : "/";

                if (req.HttpMethod == "GET" && path == "/")
                {
                    string html = ReadEmbeddedText("index.html") ?? "<h1>AgentDock UI missing</h1>";
                    WriteText(res, 200, "text/html; charset=utf-8", html);
                    return;
                }
                if (req.HttpMethod == "GET" && path == "/app.css")
                {
                    string css = ReadEmbeddedText("app.css") ?? "";
                    WriteText(res, 200, "text/css; charset=utf-8", css);
                    return;
                }
                if (req.HttpMethod == "GET" && path == "/app.js")
                {
                    string jsCode = ReadEmbeddedText("app.js") ?? "";
                    WriteText(res, 200, "application/javascript; charset=utf-8", jsCode);
                    return;
                }
                if (req.HttpMethod == "GET" && path == "/physics.js")
                {
                    string physCode = ReadEmbeddedText("physics.js") ?? "";
                    WriteText(res, 200, "application/javascript; charset=utf-8", physCode);
                    return;
                }
                if (req.HttpMethod == "GET" && path == "/icon.png")
                {
                    byte[] iconBytes = ReadBinaryAsset("icon.png");
                    if (iconBytes != null)
                    {
                        WriteBytes(res, 200, "image/png", iconBytes);
                        return;
                    }
                }
                if (req.HttpMethod == "GET" && path == "/favicon.ico")
                {
                    byte[] icoBytes = ReadBinaryAsset("agentdock.ico");
                    if (icoBytes != null)
                    {
                        WriteBytes(res, 200, "image/x-icon", icoBytes);
                        return;
                    }
                }

                if (path.StartsWith("/api/"))
                {
                    if (!IsAuthorized(req))
                    {
                        WriteJson(res, 401, new { error = "unauthorized" });
                        return;
                    }

                    if (req.HttpMethod == "GET" && path == "/api/snapshot")
                    {
                        bool force = req.QueryString["force"] == "1";
                        DesktopSnapshot snap = null;
                        if (!force)
                        {
                            lock (_snapLock)
                            {
                                if (_latestSnapshot != null)
                                {
                                    long nowMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                                    if (nowMs - _latestSnapshot.generatedAtMs < 3500L)
                                    {
                                        snap = _latestSnapshot;
                                    }
                                }
                            }
                        }
                        if (snap == null)
                        {
                            snap = TelemetryScanner.CollectSnapshot(_settings);
                            SetLatestSnapshot(snap);
                        }
                        WriteJson(res, 200, snap);
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/handoff/preview")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        string sessionId = DictStr(body, "sessionId", "");
                        bool includeGit = DictBool(body, "includeGit", true);
                        string userGoal = DictStr(body, "userGoal", "");
                        string depth = DictStr(body, "depth", "standard");
                        DesktopSnapshot snap = GetOrCollectSnapshot();
                        RedactionResult rr = TelemetryScanner.BuildHandoffBriefWithDepth(snap, sessionId, includeGit, userGoal, depth);
                        WriteJson(res, 200, rr);
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/handoff/send")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        string action = DictStr(body, "action", "copy");
                        string targetEngine = DictStr(body, "targetEngine", "agy");
                        string launchMode = DictStr(body, "launchMode", "");
                        string text = DictStr(body, "text", "");
                        RedactionResult redacted = Redactor.Redact(text);

                        if (action == "copy")
                        {
                            CopyToClipboardSafe(redacted.text);
                            WriteJson(res, 200, new
                            {
                                ok = true,
                                message = redacted.count > 0
                                    ? string.Format("已自动脱敏 {0} 处并复制到剪贴板", redacted.count)
                                    : "已复制交接简报到剪贴板"
                            });
                            return;
                        }
                        if (action == "launch")
                        {
                            string msg;
                            bool ok;
                            if (launchMode == "desktop")
                            {
                                ok = CliResolver.LaunchDesktopAppHandoff(targetEngine, _settings.workspaceDir, redacted.text, _settings, out msg);
                            }
                            else if (launchMode == "cli")
                            {
                                ok = CliResolver.LaunchCliHandoffWithSettings(targetEngine, _settings.workspaceDir, redacted.text, _settings, out msg);
                            }
                            else
                            {
                                ok = CliResolver.LaunchInteractiveHandoffWithSettings(targetEngine, _settings.workspaceDir, redacted.text, _settings, out msg);
                            }
                            WriteJson(res, ok ? 200 : 400, new { ok = ok, message = msg });
                            return;
                        }
                    }

                    if (req.HttpMethod == "POST" && path == "/api/handoff/summarize")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        string text = DictStr(body, "text", "");
                        string distilled;
                        string statusMsg;
                        bool ok = LocalSummarizer.TrySummarize(text, _settings, out distilled, out statusMsg);
                        WriteJson(res, 200, new { ok = ok, text = distilled, message = statusMsg });
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/settings")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        if (body.ContainsKey("workspaceDir"))
                        {
                            string ws = DictStr(body, "workspaceDir", "");
                            if (!string.IsNullOrEmpty(ws) && Directory.Exists(ws))
                            {
                                _settings.workspaceDir = Path.GetFullPath(ws);
                            }
                        }
                        if (body.ContainsKey("dockVisible"))
                        {
                            _settings.dockVisible = DictBool(body, "dockVisible", _settings.dockVisible);
                        }
                        if (body.ContainsKey("dockTopMost"))
                        {
                            _settings.dockTopMost = DictBool(body, "dockTopMost", _settings.dockTopMost);
                        }
                        if (body.ContainsKey("preferDesktopLaunch"))
                        {
                            _settings.preferDesktopLaunch = DictBool(body, "preferDesktopLaunch", _settings.preferDesktopLaunch);
                        }
                        if (body.ContainsKey("ollamaEndpoint"))
                        {
                            string oe = DictStr(body, "ollamaEndpoint", "").Trim();
                            _settings.ollamaEndpoint = string.IsNullOrEmpty(oe) ? "http://127.0.0.1:11434" : oe;
                        }
                        if (body.ContainsKey("uiSkin"))
                        {
                            string sk = DictStr(body, "uiSkin", "liquid");
                            if (sk == "minimal" || sk == "liquid")
                            {
                                _settings.uiSkin = sk;
                            }
                        }
                        if (body.ContainsKey("glassOpacity"))
                        {
                            try
                            {
                                int op = Convert.ToInt32(body["glassOpacity"]);
                                if (op >= 8 && op <= 98) _settings.glassOpacity = op;
                            }
                            catch { }
                        }
                        if (body.ContainsKey("deepseekModel"))
                        {
                            string dm = DictStr(body, "deepseekModel", "deepseek-chat");
                            if (dm == "deepseek-chat" || dm == "deepseek-reasoner")
                            {
                                _settings.deepseekModel = dm;
                            }
                        }
                        if (body.ContainsKey("deepseekApiKey"))
                        {
                            string rawDsKey = DictStr(body, "deepseekApiKey", "");
                            SettingsStore.SetDeepSeekApiKey(_settings, rawDsKey);
                        }
                        if (body.ContainsKey("budgets5h") && body["budgets5h"] is Dictionary<string, object>)
                        {
                            Dictionary<string, object> b = (Dictionary<string, object>)body["budgets5h"];
                            foreach (string k in b.Keys)
                            {
                                try
                                {
                                    long val = Convert.ToInt64(b[k]);
                                    if (val >= 50000L) _settings.budgets5h[k] = val;
                                }
                                catch
                                {
                                }
                            }
                        }
                        if (body.ContainsKey("lanRemoteEnabled"))
                        {
                            _settings.lanRemoteEnabled = DictBool(body, "lanRemoteEnabled", false);
                            SyncLanGateway(_settings.lanRemoteEnabled);
                        }
                        if (body.ContainsKey("startupEnabled"))
                        {
                            ShortcutHelper.SetStartupEnabled(DictBool(body, "startupEnabled", false));
                        }
                        SettingsStore.Save(_settings);
                        DesktopSnapshot snap = TelemetryScanner.CollectSnapshot(_settings);
                        SetLatestSnapshot(snap);
                        if (_onSettingsUpdated != null) _onSettingsUpdated();
                        WriteJson(res, 200, new { ok = true, snapshot = snap });
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/dock/toggle")
                    {
                        _settings.dockVisible = !_settings.dockVisible;
                        SettingsStore.Save(_settings);
                        if (_onDockToggleRequested != null) _onDockToggleRequested();
                        WriteJson(res, 200, new { ok = true, dockVisible = _settings.dockVisible });
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/shortcut/desktop")
                    {
                        bool ok = ShortcutHelper.CreateDesktopShortcut();
                        WriteJson(res, ok ? 200 : 500, new
                        {
                            ok = ok,
                            message = ok ? "已在桌面创建 AgentDock 快捷方式" : "创建桌面快捷方式失败"
                        });
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/plugin/install")
                    {
                        string msg;
                        bool ok = PluginInstaller.InstallEverywhere(out msg);
                        DesktopSnapshot snap = TelemetryScanner.CollectSnapshot(_settings);
                        SetLatestSnapshot(snap);
                        if (_onSettingsUpdated != null) _onSettingsUpdated();
                        WriteJson(res, ok ? 200 : 500, new { ok = ok, message = msg, snapshot = snap });
                        return;
                    }

                    if (req.HttpMethod == "GET" && path == "/api/sync/status")
                    {
                        WriteJson(res, 200, AgentSync.Inspect(_settings.workspaceDir));
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/sync/rules")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        string srcRule = DictStr(body, "sourceRule", "");
                        string msg;
                        bool ok = AgentSync.SyncWorkspaceRules(_settings.workspaceDir, srcRule, out msg);
                        WriteJson(res, ok ? 200 : 400, new { ok = ok, message = msg, status = AgentSync.Inspect(_settings.workspaceDir) });
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/sync/mcp")
                    {
                        string msg;
                        bool ok = AgentSync.SyncJsonMcpConfigs(out msg);
                        WriteJson(res, ok ? 200 : 400, new { ok = ok, message = msg, status = AgentSync.Inspect(_settings.workspaceDir) });
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/peer/ask")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        string eng = DictStr(body, "engine", "codex");
                        string prompt = DictStr(body, "prompt", "");
                        PeerRunResult r = PeerRunner.RunSinglePeer(eng, _settings.workspaceDir, prompt, _settings, 45000);
                        WriteJson(res, 200, r);
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/peer/compare")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        string left = DictStr(body, "leftEngine", "claude");
                        string right = DictStr(body, "rightEngine", "codex");
                        string prompt = DictStr(body, "prompt", "");
                        DualCompareResult dc = PeerRunner.RunParallelCompare(left, right, _settings.workspaceDir, prompt, _settings, 45000);
                        WriteJson(res, 200, dc);
                        return;
                    }

                    if (req.HttpMethod == "GET" && path == "/api/lan/status")
                    {
                        WriteJson(res, 200, BuildLanStatusPayload());
                        return;
                    }

                    if (req.HttpMethod == "POST" && path == "/api/lan/toggle")
                    {
                        Dictionary<string, object> body = ReadJsonBody(req);
                        bool target = body.ContainsKey("enabled") ? DictBool(body, "enabled", false) : !_settings.lanRemoteEnabled;
                        _settings.lanRemoteEnabled = target;
                        SettingsStore.Save(_settings);
                        SyncLanGateway(target);
                        if (_onSettingsUpdated != null) _onSettingsUpdated();
                        WriteJson(res, 200, BuildLanStatusPayload());
                        return;
                    }
                }

                WriteJson(res, 404, new { error = "not_found" });
            }
            catch (Exception ex)
            {
                try { WriteJson(res, 500, new { error = ex.Message }); }
                catch { }
            }
        }

        public static string DetectPrimaryLanIpv4()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                string fallback = "";
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string desc = (nic.Description ?? "") + " " + (nic.Name ?? "");
                    bool isVirt = desc.IndexOf("vEthernet", StringComparison.OrdinalIgnoreCase) >= 0
                        || desc.IndexOf("WSL", StringComparison.OrdinalIgnoreCase) >= 0
                        || desc.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0
                        || desc.IndexOf("Hyper-V", StringComparison.OrdinalIgnoreCase) >= 0;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        UnicastIPAddressInformation ua = props.UnicastAddresses[j];
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.") || ip == "127.0.0.1") continue;
                        if (!isVirt && (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172.")))
                        {
                            return ip;
                        }
                        if (string.IsNullOrEmpty(fallback)) fallback = ip;
                    }
                }
                if (!string.IsNullOrEmpty(fallback)) return fallback;
            }
            catch { }
            return "127.0.0.1";
        }

        public Dictionary<string, object> BuildLanStatusPayload()
        {
            bool running = _lanListener != null && _lanPort > 0;
            string url = running
                ? string.Format("http://{0}:{1}/#token={2}", _lanIp, _lanPort, Uri.EscapeDataString(_token))
                : string.Format("http://127.0.0.1:{0}/#token={1}", _port, Uri.EscapeDataString(_token));
            QrMatrixResult qr = null;
            try { qr = QrEncoder.Encode(url); } catch { }
            return new Dictionary<string, object>
            {
                { "enabled", running },
                { "ip", _lanIp },
                { "port", running ? _lanPort : _port },
                { "url", url },
                { "qr", qr }
            };
        }

        // Non-admin Windows LAN gateway: binds TcpListener(IPAddress.Any, 0) without HttpListener netsh ACL errors
        public void SyncLanGateway(bool enable)
        {
            lock (_lanLock)
            {
                if (!enable)
                {
                    if (_lanListener != null)
                    {
                        try { _lanListener.Stop(); } catch { }
                        _lanListener = null;
                    }
                    _lanPort = 0;
                    return;
                }
                if (_lanListener != null && _lanPort > 0) return;

                try
                {
                    _lanIp = DetectPrimaryLanIpv4();
                    TcpListener tl = new TcpListener(IPAddress.Any, 0);
                    tl.Start();
                    _lanPort = ((IPEndPoint)tl.LocalEndpoint).Port;
                    _lanListener = tl;
                    _lanThread = new Thread(LanProxyLoop);
                    _lanThread.IsBackground = true;
                    _lanThread.Start();
                }
                catch
                {
                    _lanListener = null;
                    _lanPort = 0;
                }
            }
        }

        private void LanProxyLoop()
        {
            while (!_stopped)
            {
                TcpListener cur;
                lock (_lanLock) { cur = _lanListener; }
                if (cur == null) break;
                try
                {
                    TcpClient remote = cur.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(delegate { ForwardLanClient(remote); });
                }
                catch
                {
                    break;
                }
            }
        }

        private void ForwardLanClient(TcpClient remote)
        {
            using (remote)
            {
                try
                {
                    remote.ReceiveTimeout = 10000;
                    remote.SendTimeout = 10000;
                    NetworkStream rStream = remote.GetStream();

                    // Read initial HTTP request headers to rewrite Host -> 127.0.0.1:<_port> (required by HttpListener)
                    MemoryStream hdrBuf = new MemoryStream();
                    byte[] one = new byte[1];
                    int headerEnd = -1;
                    int bRead;
                    while (hdrBuf.Length < 32768 && (bRead = rStream.Read(one, 0, 1)) > 0)
                    {
                        hdrBuf.WriteByte(one[0]);
                        byte[] arr = hdrBuf.GetBuffer();
                        int len = (int)hdrBuf.Length;
                        if (len >= 4 && arr[len - 4] == 13 && arr[len - 3] == 10 && arr[len - 2] == 13 && arr[len - 1] == 10)
                        {
                            headerEnd = len;
                            break;
                        }
                    }
                    if (headerEnd <= 0) return;

                    string rawHdr = Encoding.ASCII.GetString(hdrBuf.ToArray());
                    string[] lines = rawHdr.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                    if (lines.Length == 0) return;

                    StringBuilder outHdr = new StringBuilder();
                    outHdr.Append(lines[0]).Append("\r\n");
                    int contentLen = 0;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        string ln = lines[i];
                        if (string.IsNullOrEmpty(ln)) continue;
                        if (ln.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)
                            || ln.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        if (ln.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        {
                            int.TryParse(ln.Substring(15).Trim(), out contentLen);
                        }
                        outHdr.Append(ln).Append("\r\n");
                    }
                    outHdr.Append("Host: 127.0.0.1:").Append(_port).Append("\r\n");
                    outHdr.Append("Connection: close\r\n\r\n");

                    byte[] reqBody = new byte[Math.Max(0, Math.Min(contentLen, 4 * 1024 * 1024))];
                    int bodyRead = 0;
                    while (bodyRead < reqBody.Length)
                    {
                        int n = rStream.Read(reqBody, bodyRead, reqBody.Length - bodyRead);
                        if (n <= 0) break;
                        bodyRead += n;
                    }

                    using (TcpClient local = new TcpClient("127.0.0.1", _port))
                    {
                        local.ReceiveTimeout = 50000;
                        local.SendTimeout = 15000;
                        NetworkStream lStream = local.GetStream();
                        byte[] hBytes = Encoding.ASCII.GetBytes(outHdr.ToString());
                        lStream.Write(hBytes, 0, hBytes.Length);
                        if (bodyRead > 0) lStream.Write(reqBody, 0, bodyRead);
                        lStream.Flush();

                        byte[] bufDown = new byte[16384];
                        int m;
                        while ((m = lStream.Read(bufDown, 0, bufDown.Length)) > 0)
                        {
                            rStream.Write(bufDown, 0, m);
                        }
                        rStream.Flush();
                    }
                }
                catch { }
            }
        }

        public void Dispose()
        {
            _stopped = true;
            SyncLanGateway(false);
            try { _listener.Stop(); } catch { }
            try { _listener.Close(); } catch { }
        }
    }
}
