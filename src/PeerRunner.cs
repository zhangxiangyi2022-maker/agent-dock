using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public class PeerRunResult
    {
        public string engineId { get; set; }
        public string engineName { get; set; }
        public bool ok { get; set; }
        public long elapsedMs { get; set; }
        public string output { get; set; }
        public string modeUsed { get; set; }
    }

    public class DualCompareResult
    {
        public string workspaceDir { get; set; }
        public string gitBranch { get; set; }
        public int changedFileCount { get; set; }
        public PeerRunResult left { get; set; }
        public PeerRunResult right { get; set; }
        public string verifyChecklist { get; set; }
    }

    // Mirrors antigravity-codex + f5 + Addy Osmani verification mindset:
    // allows read-only direct peer invocation via CLI/API and side-by-side parallel comparison.
    public static class PeerRunner
    {
        public static PeerRunResult RunSinglePeer(string engineId, string workspaceDir, string prompt, AppSettings settings, int timeoutMs)
        {
            PeerRunResult res = new PeerRunResult();
            res.engineId = (engineId ?? "codex").Trim().ToLowerInvariant();
            string cleanPrompt = Redactor.Redact(prompt ?? "").text.Trim();
            if (string.IsNullOrEmpty(cleanPrompt))
            {
                res.ok = false;
                res.output = "提问内容不能为空。";
                return res;
            }

            string safeCwd = (!string.IsNullOrEmpty(workspaceDir) && Directory.Exists(workspaceDir))
                ? workspaceDir
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            Stopwatch sw = Stopwatch.StartNew();

            if (res.engineId == "deepseek")
            {
                res = RunDeepSeekApi(cleanPrompt, settings, Math.Min(timeoutMs, 35000));
                sw.Stop();
                res.elapsedMs = sw.ElapsedMilliseconds;
                return res;
            }

            string targetCliId = res.engineId == "agy" ? "gemini" : res.engineId;
            ResolvedEngineBinary bin = CliResolver.ResolveEngine(targetCliId);
            res.engineName = string.IsNullOrEmpty(bin.shortName) ? res.engineId.ToUpperInvariant() : bin.shortName;

            if (!bin.cliAvailable || string.IsNullOrEmpty(bin.executablePath))
            {
                sw.Stop();
                res.ok = false;
                res.elapsedMs = sw.ElapsedMilliseconds;
                res.output = string.Format("未在本机检测到可用的 `{0}` CLI 可执行文件。", targetCliId);
                return res;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.WorkingDirectory = safeCwd;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardInput = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                if (targetCliId == "codex")
                {
                    res.modeUsed = "codex exec --sandbox read-only";
                    string baseScript = !string.IsNullOrEmpty(bin.scriptPath) ? (CliResolver.QuoteArg(bin.scriptPath) + " ") : "";
                    psi.FileName = bin.executablePath;
                    psi.Arguments = baseScript + "exec --sandbox read-only --skip-git-repo-check -C " + CliResolver.QuoteArg(safeCwd) + " " + CliResolver.QuoteArg(cleanPrompt);
                }
                else if (targetCliId == "claude")
                {
                    res.modeUsed = "claude -p --permission-mode plan";
                    psi.FileName = bin.executablePath;
                    psi.Arguments = "-p " + CliResolver.QuoteArg(cleanPrompt) + " --permission-mode plan";
                }
                else if (targetCliId == "gemini")
                {
                    res.modeUsed = "gemini -p --approval-mode plan";
                    string baseScript = !string.IsNullOrEmpty(bin.scriptPath) ? (CliResolver.QuoteArg(bin.scriptPath) + " ") : "";
                    psi.FileName = bin.executablePath;
                    psi.Arguments = baseScript + "-p " + CliResolver.QuoteArg(cleanPrompt) + " --approval-mode plan --output-format text";
                }
                else
                {
                    sw.Stop();
                    res.ok = false;
                    res.elapsedMs = sw.ElapsedMilliseconds;
                    res.output = "暂不支持直调未知引擎: " + res.engineId;
                    return res;
                }

                StringBuilder outBuf = new StringBuilder();
                StringBuilder errBuf = new StringBuilder();

                using (Process proc = new Process())
                {
                    proc.StartInfo = psi;
                    proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs ev)
                    {
                        if (ev.Data != null && outBuf.Length < 24000) outBuf.AppendLine(ev.Data);
                    };
                    proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs ev)
                    {
                        if (ev.Data != null && errBuf.Length < 8000) errBuf.AppendLine(ev.Data);
                    };

                    proc.Start();
                    try { proc.StandardInput.Close(); } catch { }
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    bool finished = proc.WaitForExit(Math.Max(5000, timeoutMs));
                    if (!finished)
                    {
                        try { proc.Kill(); } catch { }
                        sw.Stop();
                        res.ok = false;
                        res.elapsedMs = sw.ElapsedMilliseconds;
                        res.output = string.Format("执行超时 ({0}s)。已输出部分内容:\n{1}", timeoutMs / 1000, Redactor.Redact(outBuf.ToString()).text);
                        return res;
                    }
                    proc.WaitForExit();
                    sw.Stop();
                    res.elapsedMs = sw.ElapsedMilliseconds;
                    string rawOut = outBuf.ToString().Trim();
                    string rawErr = errBuf.ToString().Trim();
                    if (proc.ExitCode == 0 && !string.IsNullOrEmpty(rawOut))
                    {
                        res.ok = true;
                        res.output = Redactor.Redact(rawOut).text;
                    }
                    else
                    {
                        res.ok = !string.IsNullOrEmpty(rawOut);
                        string combined = !string.IsNullOrEmpty(rawOut) ? rawOut : rawErr;
                        res.output = Redactor.Redact(string.IsNullOrEmpty(combined) ? ("退出码: " + proc.ExitCode) : combined).text;
                    }
                    return res;
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                res.ok = false;
                res.elapsedMs = sw.ElapsedMilliseconds;
                res.output = "调用外援失败: " + ex.Message;
                return res;
            }
        }

        private static PeerRunResult RunDeepSeekApi(string prompt, AppSettings settings, int timeoutMs)
        {
            PeerRunResult res = new PeerRunResult();
            res.engineId = "deepseek";
            res.engineName = "DeepSeek";
            string dsMode;
            string apiKey = SettingsStore.GetEffectiveDeepSeekKey(settings, out dsMode);
            string model = (settings != null && settings.deepseekModel == "deepseek-reasoner") ? "deepseek-reasoner" : "deepseek-chat";
            res.modeUsed = "DeepSeek API (" + model + ")";

            if (string.IsNullOrEmpty(apiKey))
            {
                res.ok = false;
                res.output = "尚未配置 DeepSeek API Key，无法无头直调 DeepSeek（可在设置页加密填入或换选 Codex/Claude/Gemini）。";
                return res;
            }

            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                JavaScriptSerializer js = new JavaScriptSerializer();
                string body = js.Serialize(new Dictionary<string, object>
                {
                    { "model", model },
                    { "temperature", 0.2 },
                    { "messages", new object[]
                        {
                            new Dictionary<string, object> { { "role", "system" }, { "content", "You are a concise senior engineer giving a second opinion / code review in Chinese." } },
                            new Dictionary<string, object> { { "role", "user" }, { "content", prompt } }
                        }
                    }
                });

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.deepseek.com/chat/completions");
                req.Method = "POST";
                req.Timeout = timeoutMs;
                req.ContentType = "application/json";
                req.Headers.Add("Authorization", "Bearer " + apiKey);
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                using (Stream st = req.GetRequestStream()) st.Write(bytes, 0, bytes.Length);

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string raw = sr.ReadToEnd();
                    Dictionary<string, object> root = js.Deserialize<Dictionary<string, object>>(raw);
                    object choicesObj = root != null && root.ContainsKey("choices") ? root["choices"] : null;
                    System.Collections.ArrayList al = choicesObj as System.Collections.ArrayList;
                    if (al != null && al.Count > 0)
                    {
                        Dictionary<string, object> c0 = al[0] as Dictionary<string, object>;
                        Dictionary<string, object> msg = c0 != null && c0.ContainsKey("message") ? c0["message"] as Dictionary<string, object> : null;
                        string content = msg != null && msg.ContainsKey("content") && msg["content"] != null ? msg["content"].ToString() : "";
                        res.ok = !string.IsNullOrEmpty(content);
                        res.output = Redactor.Redact(content.Trim()).text;
                        return res;
                    }
                }
                res.ok = false;
                res.output = "DeepSeek API 未返回有效内容。";
                return res;
            }
            catch (Exception ex)
            {
                res.ok = false;
                res.output = "DeepSeek 调用异常: " + ex.Message;
                return res;
            }
        }

        // Concurrent dual-engine comparison (f5 parity) + workspace verification anchor (Addy Osmani mindset)
        public static DualCompareResult RunParallelCompare(
            string leftEngine,
            string rightEngine,
            string workspaceDir,
            string prompt,
            AppSettings settings,
            int timeoutMs)
        {
            DualCompareResult dc = new DualCompareResult();
            dc.workspaceDir = workspaceDir ?? "";
            string branch;
            List<string> changed;
            CliResolver.ReadGitWorkspaceSummary(workspaceDir, out branch, out changed);
            dc.gitBranch = branch ?? "";
            dc.changedFileCount = changed != null ? changed.Count : 0;

            string gitContext = "";
            if (changed != null && changed.Count > 0)
            {
                string diffExcerpt = CliResolver.ReadGitDiffExcerpt(workspaceDir, 1800);
                if (!string.IsNullOrEmpty(diffExcerpt))
                {
                    gitContext = "\n\n[当前工作区未提交 Git Diff 摘要供参考]:\n" + diffExcerpt;
                }
            }
            string fullPrompt = (prompt ?? "") + gitContext;

            PeerRunResult rLeft = null;
            PeerRunResult rRight = null;
            ManualResetEvent doneLeft = new ManualResetEvent(false);
            ManualResetEvent doneRight = new ManualResetEvent(false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                try { rLeft = RunSinglePeer(leftEngine, workspaceDir, fullPrompt, settings, timeoutMs); }
                finally { doneLeft.Set(); }
            });
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { rRight = RunSinglePeer(rightEngine, workspaceDir, fullPrompt, settings, timeoutMs); }
                finally { doneRight.Set(); }
            });

            WaitHandle.WaitAll(new WaitHandle[] { doneLeft, doneRight });
            dc.left = rLeft ?? new PeerRunResult { engineId = leftEngine, ok = false, output = "未执行" };
            dc.right = rRight ?? new PeerRunResult { engineId = rightEngine, ok = false, output = "未执行" };
            dc.verifyChecklist = string.Format(
                "合并前自查（拒绝理解债）：分支 `{0}` 当前有 {1} 处本地未提交变更；请先核对两侧推理假设与边界测试，再决定采用哪一侧思路。",
                string.IsNullOrEmpty(dc.gitBranch) ? "无 Git" : dc.gitBranch,
                dc.changedFileCount
            );
            return dc;
        }
    }
}
