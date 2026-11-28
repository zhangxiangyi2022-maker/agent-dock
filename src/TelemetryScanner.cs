using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public static class TelemetryScanner
    {
        private class TokenEvent
        {
            public long unixMs;
            public long inputTokens;
            public long outputTokens;
            public long cachedTokens;
            public string model;
        }

        private class ParsedSessionFile
        {
            public long fileLength;
            public long lastWriteTicks;
            public SessionSummary summary;
            public List<TokenEvent> tokenEvents;
        }

        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, ParsedSessionFile> FileCache = new Dictionary<string, ParsedSessionFile>();
        private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static long ToUnixMs(DateTime dtUtc)
        {
            return (long)(dtUtc.ToUniversalTime() - UnixEpoch).TotalMilliseconds;
        }

        private static bool TryParseIsoUtc(string iso, out DateTime dtUtc)
        {
            if (!string.IsNullOrEmpty(iso))
            {
                DateTime parsed;
                if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out parsed))
                {
                    dtUtc = parsed.ToUniversalTime();
                    return true;
                }
            }
            dtUtc = DateTime.UtcNow;
            return false;
        }

        private static long ToLong(object obj)
        {
            if (obj == null) return 0;
            try
            {
                return Convert.ToInt64(obj);
            }
            catch
            {
                return 0;
            }
        }

        private static Dictionary<string, object> AsDict(object obj)
        {
            return obj as Dictionary<string, object>;
        }

        private static string AsStr(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return null;
            return v.ToString();
        }

        private static string ExtractUserRequestBlock(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int start = raw.IndexOf("<USER_REQUEST>");
            int end = raw.IndexOf("</USER_REQUEST>");
            if (start >= 0 && end > start)
            {
                string inner = raw.Substring(start + 14, end - (start + 14)).Trim();
                return inner;
            }
            return raw.Trim();
        }

        private static string ShortenTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "未命名会话";
            string singleLine = raw.Replace("\r", " ").Replace("\n", " ").Trim();
            if (singleLine.Length > 48) singleLine = singleLine.Substring(0, 48) + "...";
            return Redactor.Redact(singleLine).text;
        }

        private static string TruncateMessage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string clean = raw.Trim();
            if (clean.Length > 700) clean = clean.Substring(0, 700) + "...";
            return Redactor.Redact(clean).text;
        }

        private static List<FileInfo> FindRecentFiles(string rootDir, string pattern, int maxFiles)
        {
            List<FileInfo> list = new List<FileInfo>();
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir)) return list;

            try
            {
                string[] paths = Directory.GetFiles(rootDir, pattern, SearchOption.AllDirectories);
                for (int i = 0; i < paths.Length; i++)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(paths[i]);
                        if (fi.Length > 0) list.Add(fi);
                    }
                    catch
                    {
                    }
                }
                list.Sort(delegate(FileInfo a, FileInfo b)
                {
                    return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc);
                });
                if (list.Count > maxFiles)
                {
                    list.RemoveRange(maxFiles, list.Count - maxFiles);
                }
            }
            catch
            {
            }
            return list;
        }

        private static ParsedSessionFile GetOrParseFile(FileInfo fi, Func<FileInfo, ParsedSessionFile> parser)
        {
            string key = fi.FullName;
            long len = fi.Length;
            long ticks = fi.LastWriteTimeUtc.Ticks;

            lock (CacheLock)
            {
                ParsedSessionFile cached;
                if (FileCache.TryGetValue(key, out cached) && cached.fileLength == len && cached.lastWriteTicks == ticks)
                {
                    return cached;
                }
            }

            ParsedSessionFile fresh = parser(fi);
            fresh.fileLength = len;
            fresh.lastWriteTicks = ticks;

            lock (CacheLock)
            {
                FileCache[key] = fresh;
            }
            return fresh;
        }

        private static ParsedSessionFile ParseAgyTranscript(FileInfo fi)
        {
            ParsedSessionFile pf = new ParsedSessionFile();
            pf.tokenEvents = new List<TokenEvent>();
            SessionSummary s = new SessionSummary();
            s.engine = "agy";
            DirectoryInfo parentLog = fi.Directory;
            DirectoryInfo parentSys = parentLog != null ? parentLog.Parent : null;
            DirectoryInfo brainDir = parentSys != null ? parentSys.Parent : null;
            s.id = "agy:" + (brainDir != null ? brainDir.Name : fi.Name);
            s.updatedUnixMs = ToUnixMs(fi.LastWriteTimeUtc);
            s.updatedIso = fi.LastWriteTimeUtc.ToString("o");

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            List<SessionMessage> allMsgs = new List<SessionMessage>();

            using (StreamReader sr = new StreamReader(fi.FullName, Encoding.UTF8))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    if (!line.Contains("\"USER_INPUT\"") && !line.Contains("\"PLANNER_RESPONSE\"")) continue;
                    try
                    {
                        Dictionary<string, object> row = js.Deserialize<Dictionary<string, object>>(line);
                        if (row == null) continue;
                        string t = AsStr(row, "type");
                        string created = AsStr(row, "created_at");
                        DateTime dtUtc;
                        bool hasTime = TryParseIsoUtc(created, out dtUtc);
                        if (hasTime)
                        {
                            long ms = ToUnixMs(dtUtc);
                            if (ms > s.updatedUnixMs)
                            {
                                s.updatedUnixMs = ms;
                                s.updatedIso = dtUtc.ToString("o");
                            }
                        }

                        if (t == "USER_INPUT")
                        {
                            string text = ExtractUserRequestBlock(AsStr(row, "content"));
                            if (!string.IsNullOrEmpty(text))
                            {
                                if (string.IsNullOrEmpty(s.title)) s.title = ShortenTitle(text);
                                allMsgs.Add(new SessionMessage { role = "user", text = TruncateMessage(text), timestamp = created ?? "" });
                            }
                        }
                        else if (t == "PLANNER_RESPONSE")
                        {
                            string model = AsStr(row, "model");
                            if (!string.IsNullOrEmpty(model)) s.model = model;
                            long inp = ToLong(row.ContainsKey("input_tokens") ? row["input_tokens"] : null);
                            long cached = ToLong(row.ContainsKey("cache_read_tokens") ? row["cache_read_tokens"] : null);
                            long outp = ToLong(row.ContainsKey("output_tokens") ? row["output_tokens"] : null);
                            if (inp > 0 || outp > 0 || cached > 0)
                            {
                                TokenEvent ev = new TokenEvent();
                                ev.unixMs = hasTime ? ToUnixMs(dtUtc) : ToUnixMs(fi.LastWriteTimeUtc);
                                ev.inputTokens = inp;
                                ev.outputTokens = outp;
                                ev.cachedTokens = cached;
                                ev.model = model;
                                pf.tokenEvents.Add(ev);
                                s.totalTokens += inp + outp;
                            }
                            string content = AsStr(row, "content");
                            if (!string.IsNullOrEmpty(content))
                            {
                                allMsgs.Add(new SessionMessage { role = "assistant", text = TruncateMessage(content), timestamp = created ?? "" });
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }

            s.messageCount = allMsgs.Count;
            if (allMsgs.Count > 6)
            {
                s.recentMessages = allMsgs.GetRange(allMsgs.Count - 6, 6);
            }
            else
            {
                s.recentMessages = allMsgs;
            }
            if (allMsgs.Count > 0)
            {
                s.preview = allMsgs[allMsgs.Count - 1].text;
            }
            if (string.IsNullOrEmpty(s.title)) s.title = "Antigravity 会话";
            pf.summary = s;
            return pf;
        }

        private static string ExtractClaudeContent(object contentObj)
        {
            if (contentObj == null) return "";
            string str = contentObj as string;
            if (str != null) return str;
            object[] arr = contentObj as object[];
            if (arr == null)
            {
                System.Collections.ArrayList al = contentObj as System.Collections.ArrayList;
                if (al == null) return "";
                arr = al.ToArray();
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < arr.Length; i++)
            {
                Dictionary<string, object> block = AsDict(arr[i]);
                if (block == null) continue;
                string bt = AsStr(block, "type");
                if (bt == "text")
                {
                    string txt = AsStr(block, "text");
                    if (!string.IsNullOrEmpty(txt))
                    {
                        if (sb.Length > 0) sb.AppendLine();
                        sb.Append(txt);
                    }
                }
            }
            return sb.ToString();
        }

        private static ParsedSessionFile ParseClaudeSession(FileInfo fi)
        {
            ParsedSessionFile pf = new ParsedSessionFile();
            pf.tokenEvents = new List<TokenEvent>();
            SessionSummary s = new SessionSummary();
            s.engine = "claude";
            s.id = "claude:" + Path.GetFileNameWithoutExtension(fi.Name);
            s.updatedUnixMs = ToUnixMs(fi.LastWriteTimeUtc);
            s.updatedIso = fi.LastWriteTimeUtc.ToString("o");

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            List<SessionMessage> allMsgs = new List<SessionMessage>();

            using (StreamReader sr = new StreamReader(fi.FullName, Encoding.UTF8))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    if (!line.Contains("\"assistant\"") && !line.Contains("\"user\"") && !line.Contains("\"custom-title\"")) continue;
                    try
                    {
                        Dictionary<string, object> row = js.Deserialize<Dictionary<string, object>>(line);
                        if (row == null) continue;
                        string t = AsStr(row, "type");
                        string ts = AsStr(row, "timestamp");
                        DateTime dtUtc;
                        bool hasTime = TryParseIsoUtc(ts, out dtUtc);
                        if (hasTime)
                        {
                            long ms = ToUnixMs(dtUtc);
                            if (ms > s.updatedUnixMs)
                            {
                                s.updatedUnixMs = ms;
                                s.updatedIso = dtUtc.ToString("o");
                            }
                        }

                        if (string.IsNullOrEmpty(s.cwd))
                        {
                            string cwd = AsStr(row, "cwd");
                            if (!string.IsNullOrEmpty(cwd)) s.cwd = cwd;
                        }

                        if (t == "custom-title")
                        {
                            string ct = AsStr(row, "customTitle");
                            if (!string.IsNullOrEmpty(ct)) s.title = ShortenTitle(ct);
                        }
                        else if (t == "user")
                        {
                            Dictionary<string, object> msg = AsDict(row.ContainsKey("message") ? row["message"] : null);
                            string text = msg != null ? ExtractClaudeContent(msg.ContainsKey("content") ? msg["content"] : null) : "";
                            if (!string.IsNullOrEmpty(text))
                            {
                                if (string.IsNullOrEmpty(s.title)) s.title = ShortenTitle(text);
                                allMsgs.Add(new SessionMessage { role = "user", text = TruncateMessage(text), timestamp = ts ?? "" });
                            }
                        }
                        else if (t == "assistant")
                        {
                            Dictionary<string, object> msg = AsDict(row.ContainsKey("message") ? row["message"] : null);
                            if (msg == null) continue;
                            string model = AsStr(msg, "model");
                            if (!string.IsNullOrEmpty(model)) s.model = model;
                            Dictionary<string, object> usage = AsDict(msg.ContainsKey("usage") ? msg["usage"] : null);
                            if (usage != null)
                            {
                                long inp = ToLong(usage.ContainsKey("input_tokens") ? usage["input_tokens"] : null)
                                         + ToLong(usage.ContainsKey("cache_creation_input_tokens") ? usage["cache_creation_input_tokens"] : null);
                                long cached = ToLong(usage.ContainsKey("cache_read_input_tokens") ? usage["cache_read_input_tokens"] : null);
                                long outp = ToLong(usage.ContainsKey("output_tokens") ? usage["output_tokens"] : null);
                                if (inp > 0 || outp > 0 || cached > 0)
                                {
                                    TokenEvent ev = new TokenEvent();
                                    ev.unixMs = hasTime ? ToUnixMs(dtUtc) : ToUnixMs(fi.LastWriteTimeUtc);
                                    ev.inputTokens = inp;
                                    ev.outputTokens = outp;
                                    ev.cachedTokens = cached;
                                    ev.model = model;
                                    pf.tokenEvents.Add(ev);
                                    s.totalTokens += inp + outp;
                                }
                            }
                            string text = ExtractClaudeContent(msg.ContainsKey("content") ? msg["content"] : null);
                            if (!string.IsNullOrEmpty(text))
                            {
                                allMsgs.Add(new SessionMessage { role = "assistant", text = TruncateMessage(text), timestamp = ts ?? "" });
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }

            s.messageCount = allMsgs.Count;
            s.recentMessages = allMsgs.Count > 6 ? allMsgs.GetRange(allMsgs.Count - 6, 6) : allMsgs;
            if (allMsgs.Count > 0) s.preview = allMsgs[allMsgs.Count - 1].text;
            if (string.IsNullOrEmpty(s.title)) s.title = "Claude Code 会话";
            pf.summary = s;
            return pf;
        }

        private static string ExtractCodexContent(object contentObj)
        {
            if (contentObj == null) return "";
            string s = contentObj as string;
            if (s != null) return s;
            System.Collections.ArrayList al = contentObj as System.Collections.ArrayList;
            if (al == null) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < al.Count; i++)
            {
                Dictionary<string, object> item = AsDict(al[i]);
                if (item == null) continue;
                string txt = AsStr(item, "text");
                if (!string.IsNullOrEmpty(txt))
                {
                    if (sb.Length > 0) sb.AppendLine();
                    sb.Append(txt);
                }
            }
            return sb.ToString();
        }

        private static ParsedSessionFile ParseCodexSession(FileInfo fi)
        {
            ParsedSessionFile pf = new ParsedSessionFile();
            pf.tokenEvents = new List<TokenEvent>();
            SessionSummary s = new SessionSummary();
            s.engine = "codex";
            s.id = "codex:" + Path.GetFileNameWithoutExtension(fi.Name);
            s.updatedUnixMs = ToUnixMs(fi.LastWriteTimeUtc);
            s.updatedIso = fi.LastWriteTimeUtc.ToString("o");

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            List<SessionMessage> allMsgs = new List<SessionMessage>();

            using (StreamReader sr = new StreamReader(fi.FullName, Encoding.UTF8))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    if (!line.Contains("\"token_usage_record\"") && !line.Contains("\"response_item\"") && !line.Contains("\"session_meta\"") && !line.Contains("\"turn_context\"")) continue;
                    try
                    {
                        Dictionary<string, object> row = js.Deserialize<Dictionary<string, object>>(line);
                        if (row == null) continue;
                        string t = AsStr(row, "type");
                        string ts = AsStr(row, "timestamp");
                        DateTime dtUtc;
                        bool hasTime = TryParseIsoUtc(ts, out dtUtc);
                        if (hasTime)
                        {
                            long ms = ToUnixMs(dtUtc);
                            if (ms > s.updatedUnixMs)
                            {
                                s.updatedUnixMs = ms;
                                s.updatedIso = dtUtc.ToString("o");
                            }
                        }

                        Dictionary<string, object> payload = AsDict(row.ContainsKey("payload") ? row["payload"] : null);
                        if (payload == null) continue;

                        if (t == "session_meta")
                        {
                            string cwd = AsStr(payload, "cwd");
                            if (!string.IsNullOrEmpty(cwd)) s.cwd = cwd;
                            string sid = AsStr(payload, "session_id") ?? AsStr(payload, "id");
                            if (!string.IsNullOrEmpty(sid)) s.id = "codex:" + sid;
                        }
                        else if (t == "turn_context")
                        {
                            string m = AsStr(payload, "model");
                            if (!string.IsNullOrEmpty(m)) s.model = m;
                            if (string.IsNullOrEmpty(s.cwd))
                            {
                                string cwd = AsStr(payload, "cwd");
                                if (!string.IsNullOrEmpty(cwd)) s.cwd = cwd;
                            }
                        }
                        else if (t == "token_usage_record")
                        {
                            Dictionary<string, object> u = AsDict(payload.ContainsKey("turn_token_usage") ? payload["turn_token_usage"] : null)
                                ?? AsDict(payload.ContainsKey("usage") ? payload["usage"] : null);
                            if (u != null)
                            {
                                long cached = ToLong(u.ContainsKey("cached_input_tokens") ? u["cached_input_tokens"] : null);
                                long inp = Math.Max(0L, ToLong(u.ContainsKey("input_tokens") ? u["input_tokens"] : null) - cached);
                                long outp = ToLong(u.ContainsKey("output_tokens") ? u["output_tokens"] : null);
                                TokenEvent ev = new TokenEvent();
                                ev.unixMs = hasTime ? ToUnixMs(dtUtc) : ToUnixMs(fi.LastWriteTimeUtc);
                                ev.inputTokens = inp;
                                ev.outputTokens = outp;
                                ev.cachedTokens = cached;
                                ev.model = s.model;
                                pf.tokenEvents.Add(ev);
                                s.totalTokens += inp + outp;
                            }
                        }
                        else if (t == "response_item")
                        {
                            string role = AsStr(payload, "role");
                            if (role == "user" || role == "assistant")
                            {
                                string txt = ExtractCodexContent(payload.ContainsKey("content") ? payload["content"] : null);
                                if (!string.IsNullOrEmpty(txt) && !txt.StartsWith("# AGENTS.md"))
                                {
                                    if (role == "user" && string.IsNullOrEmpty(s.title)) s.title = ShortenTitle(txt);
                                    allMsgs.Add(new SessionMessage { role = role, text = TruncateMessage(txt), timestamp = ts ?? "" });
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }

            s.messageCount = allMsgs.Count;
            s.recentMessages = allMsgs.Count > 6 ? allMsgs.GetRange(allMsgs.Count - 6, 6) : allMsgs;
            if (allMsgs.Count > 0) s.preview = allMsgs[allMsgs.Count - 1].text;
            if (string.IsNullOrEmpty(s.title)) s.title = "Codex 会话";
            pf.summary = s;
            return pf;
        }

        private static string FormatCountdown(int seconds)
        {
            if (seconds <= 0) return "";
            int h = seconds / 3600;
            int m = (seconds % 3600) / 60;
            if (h > 0) return string.Format("{0}h {1}m 后重置", h, m);
            return string.Format("{0}m 后重置", Math.Max(1, m));
        }

        private static EngineTelemetry BuildEngineTelemetry(string id, List<ParsedSessionFile> parsedFiles, AppSettings settings)
        {
            ResolvedEngineBinary bin = CliResolver.ResolveEngine(id);
            EngineTelemetry t = new EngineTelemetry();
            t.id = id;
            t.name = bin.name;
            t.shortName = bin.shortName;
            t.available = bin.available;
            t.resolvedPath = bin.displayPath;
            t.version = bin.version;
            t.isRunning = CliResolver.IsProcessRunning(id);

            long budget = 1000000L;
            if (settings != null && settings.budgets5h != null && settings.budgets5h.ContainsKey(id))
            {
                budget = settings.budgets5h[id];
            }
            t.windowBudget5h = budget;

            DateTime nowUtc = DateTime.UtcNow;
            DateTime todayLocalStartUtc = DateTime.Now.Date.ToUniversalTime();
            long todayMs = ToUnixMs(todayLocalStartUtc);
            long win5hStartMs = ToUnixMs(nowUtc.AddHours(-5));
            long nowMs = ToUnixMs(nowUtc);

            long earliestIn5hMs = long.MaxValue;
            long latestActivityMs = 0;

            for (int i = 0; i < parsedFiles.Count; i++)
            {
                ParsedSessionFile pf = parsedFiles[i];
                if (pf.summary.updatedUnixMs >= todayMs) t.sessionsToday++;
                if (pf.summary.updatedUnixMs > latestActivityMs)
                {
                    latestActivityMs = pf.summary.updatedUnixMs;
                    if (!string.IsNullOrEmpty(pf.summary.model)) t.activeModel = pf.summary.model;
                }
                for (int j = 0; j < pf.tokenEvents.Count; j++)
                {
                    TokenEvent ev = pf.tokenEvents[j];
                    if (!string.IsNullOrEmpty(ev.model) && string.IsNullOrEmpty(t.activeModel))
                    {
                        t.activeModel = ev.model;
                    }
                    if (ev.unixMs >= todayMs)
                    {
                        t.turnsToday++;
                        t.inputTokensToday += ev.inputTokens;
                        t.outputTokensToday += ev.outputTokens;
                        t.cachedTokensToday += ev.cachedTokens;
                    }
                    if (ev.unixMs >= win5hStartMs)
                    {
                        t.tokens5h += ev.inputTokens + ev.outputTokens;
                        if (ev.unixMs < earliestIn5hMs) earliestIn5hMs = ev.unixMs;
                    }
                }
            }

            if (earliestIn5hMs != long.MaxValue)
            {
                long resetAtMs = earliestIn5hMs + 5L * 3600L * 1000L;
                int left = (int)Math.Max(0L, (resetAtMs - nowMs) / 1000L);
                t.resetSecondsLeft = left;
                t.resetText = FormatCountdown(left);
            }
            else
            {
                t.resetSecondsLeft = 0;
                t.resetText = "5h 窗口满血空闲";
            }

            if (latestActivityMs > 0)
            {
                t.lastActiveIso = UnixEpoch.AddMilliseconds(latestActivityMs).ToString("o");
                if (!t.isRunning && (nowMs - latestActivityMs) < 25000L)
                {
                    t.isRunning = true;
                }
            }
            else
            {
                t.lastActiveIso = "";
            }

            int pct = budget > 0 ? (int)Math.Min(100L, Math.Round((double)t.tokens5h * 100.0 / (double)budget)) : 0;
            t.quotaPercent = pct;
            if (!t.available) t.statusLabel = "未安装";
            else if (t.isRunning) t.statusLabel = "运行中";
            else t.statusLabel = "就绪";
            return t;
        }

        public static DesktopSnapshot CollectSnapshot(AppSettings settings)
        {
            DesktopSnapshot snap = new DesktopSnapshot();
            snap.generatedAtMs = ToUnixMs(DateTime.UtcNow);
            snap.settings = settings ?? new AppSettings();
            snap.workspaceDir = snap.settings.workspaceDir;
            snap.startupEnabled = ShortcutHelper.StartupEnabled();
            snap.desktopShortcutExists = ShortcutHelper.DesktopShortcutExists();

            string branch;
            List<string> changedFiles;
            CliResolver.ReadGitWorkspaceSummary(snap.workspaceDir, out branch, out changedFiles);
            snap.gitBranch = branch;
            snap.gitChangedFiles = changedFiles;

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            List<FileInfo> agyFiles = FindRecentFiles(Path.Combine(home, ".gemini", "antigravity", "brain"), "transcript.jsonl", 10);
            List<ParsedSessionFile> agyParsed = new List<ParsedSessionFile>();
            for (int i = 0; i < agyFiles.Count; i++) agyParsed.Add(GetOrParseFile(agyFiles[i], ParseAgyTranscript));

            List<FileInfo> claudeFiles = FindRecentFiles(Path.Combine(home, ".claude", "projects"), "*.jsonl", 10);
            List<ParsedSessionFile> claudeParsed = new List<ParsedSessionFile>();
            for (int i = 0; i < claudeFiles.Count; i++) claudeParsed.Add(GetOrParseFile(claudeFiles[i], ParseClaudeSession));

            List<FileInfo> codexFiles = FindRecentFiles(Path.Combine(home, ".codex", "sessions"), "*.jsonl", 8);
            List<ParsedSessionFile> codexParsed = new List<ParsedSessionFile>();
            for (int i = 0; i < codexFiles.Count; i++) codexParsed.Add(GetOrParseFile(codexFiles[i], ParseCodexSession));

            List<ParsedSessionFile> geminiParsed = new List<ParsedSessionFile>();

            snap.engines.Add(BuildEngineTelemetry("agy", agyParsed, snap.settings));
            snap.engines.Add(BuildEngineTelemetry("claude", claudeParsed, snap.settings));
            snap.engines.Add(BuildEngineTelemetry("codex", codexParsed, snap.settings));
            snap.engines.Add(BuildEngineTelemetry("gemini", geminiParsed, snap.settings));

            List<SessionSummary> allSessions = new List<SessionSummary>();
            for (int i = 0; i < agyParsed.Count && i < 4; i++) allSessions.Add(agyParsed[i].summary);
            for (int i = 0; i < claudeParsed.Count && i < 4; i++) allSessions.Add(claudeParsed[i].summary);
            for (int i = 0; i < codexParsed.Count && i < 4; i++) allSessions.Add(codexParsed[i].summary);

            allSessions.Sort(delegate(SessionSummary a, SessionSummary b)
            {
                return b.updatedUnixMs.CompareTo(a.updatedUnixMs);
            });
            if (allSessions.Count > 12) allSessions.RemoveRange(12, allSessions.Count - 12);
            snap.sessions = allSessions;

            return snap;
        }

        public static RedactionResult BuildHandoffBrief(DesktopSnapshot snap, string sessionId, bool includeGit, string userGoal)
        {
            SessionSummary target = null;
            if (snap != null && snap.sessions != null)
            {
                for (int i = 0; i < snap.sessions.Count; i++)
                {
                    if (snap.sessions[i].id == sessionId)
                    {
                        target = snap.sessions[i];
                        break;
                    }
                }
                if (target == null && snap.sessions.Count > 0)
                {
                    target = snap.sessions[0];
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Cross-Agent 上下文交接简报 (AgentDock)");
            if (target != null)
            {
                sb.AppendLine("- 来源工具: " + target.engine + (string.IsNullOrEmpty(target.model) ? "" : " (" + target.model + ")"));
                sb.AppendLine("- 会话主题: " + target.title);
                if (!string.IsNullOrEmpty(target.cwd)) sb.AppendLine("- 工作目录: " + target.cwd);
                sb.AppendLine();
                sb.AppendLine("## 最近对话上下文");
                for (int i = 0; i < target.recentMessages.Count; i++)
                {
                    SessionMessage m = target.recentMessages[i];
                    sb.AppendLine("### [" + m.role.ToUpperInvariant() + "]");
                    sb.AppendLine(m.text);
                    sb.AppendLine();
                }
            }

            if (includeGit && snap != null && snap.gitChangedFiles != null && snap.gitChangedFiles.Count > 0)
            {
                sb.AppendLine("## 当前工作区 Git 改动 (" + snap.workspaceDir + ")");
                if (!string.IsNullOrEmpty(snap.gitBranch)) sb.AppendLine("- 分支: " + snap.gitBranch);
                for (int i = 0; i < snap.gitChangedFiles.Count; i++)
                {
                    sb.AppendLine("- `" + snap.gitChangedFiles[i] + "`");
                }
                sb.AppendLine();
            }

            if (!string.IsNullOrWhiteSpace(userGoal))
            {
                sb.AppendLine("## 接下来请你执行");
                sb.AppendLine(userGoal.Trim());
            }
            else
            {
                sb.AppendLine("## 接下来请你执行");
                sb.AppendLine("请基于以上上下文继续推进当前工作，并先确认关键边界与改动方案。");
            }

            return Redactor.Redact(sb.ToString());
        }
    }
}
