using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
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
            public bool isFastPartial;
            public string filePath;
            public SessionSummary summary;
            public List<SessionMessage> fullMessages;
            public List<TokenEvent> tokenEvents;
        }

        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, ParsedSessionFile> FileCache = new Dictionary<string, ParsedSessionFile>();
        private static readonly Dictionary<string, ParsedSessionFile> FastFileCache = new Dictionary<string, ParsedSessionFile>();
        private static readonly Dictionary<string, ParsedSessionFile> SessionById = new Dictionary<string, ParsedSessionFile>();
        private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static readonly Regex JsonFilePathRegex = new Regex(
            "\"(?:Path|file_path|TargetFile|target_file)\"\\s*:\\s*\"([^\"]{3,260})\"",
            RegexOptions.Compiled
        );
        private static readonly Regex CodexPatchFileRegex = new Regex(
            "\\*\\*\\* (?:Update|Add|Delete) File:\\s*([^\\r\\n]{2,240})",
            RegexOptions.Compiled
        );
        private static readonly Regex DriveCodePathRegex = new Regex(
            "(?:^|[^A-Za-z0-9_])([A-Za-z]:[/\\\\][^\\r\\n\\t\"<>|*?]{3,210}\\.(?:cs|ps1|js|mjs|ts|tsx|jsx|css|html|json|py|md|rs|go|toml|cmd|vbs|yaml|yml))",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex FileUriRegex = new Regex(
            "file:///([A-Za-z]:/[^)\"\\s\\r\\n#]{4,220})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex ClaudeInpRegex = new Regex("\"input_tokens\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex ClaudeCacheCreateRegex = new Regex("\"cache_creation_input_tokens\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex ClaudeCacheReadRegex = new Regex("\"cache_read_input_tokens\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex ClaudeOutRegex = new Regex("\"output_tokens\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex JsonTsRegex = new Regex("\"timestamp\"\\s*:\\s*\"([^\"]{10,40})\"", RegexOptions.Compiled);
        private static readonly Regex JsonModelRegex = new Regex("\"model\"\\s*:\\s*\"([^\"]{2,80})\"", RegexOptions.Compiled);
        private static readonly Regex JsonCwdRegex = new Regex("\"cwd\"\\s*:\\s*\"([^\"]{2,260})\"", RegexOptions.Compiled);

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
            try { return Convert.ToInt64(obj); }
            catch { return 0; }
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
                return raw.Substring(start + 14, end - (start + 14)).Trim();
            }
            if (raw.Contains("<SYSTEM_MESSAGE>") && start < 0)
            {
                return "";
            }
            return raw.Trim();
        }

        private static string ShortenTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "未命名会话";
            string singleLine = raw.Replace("\r", " ").Replace("\n", " ").Trim();
            if (singleLine.Length > 52) singleLine = singleLine.Substring(0, 52) + "...";
            return Redactor.Redact(singleLine).text;
        }

        private static string CleanFullTurnText(string raw, int maxLen)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string clean = raw.Trim();
            if (clean.Length > maxLen) clean = clean.Substring(0, maxLen) + "\n... [长消息已适度裁剪]";
            return Redactor.Redact(clean).text;
        }

        private static void HarvestTouchedFilesFromLine(string rawLine, List<string> targetList, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(rawLine) || targetList.Count >= 256) return;
            // Skip oversized base64/payload lines to keep cold parsing sub-second
            if (rawLine.Length > 65536 || rawLine.IndexOf("data:image/", StringComparison.OrdinalIgnoreCase) >= 0) return;

            if (rawLine.Contains("Path\"") || rawLine.Contains("file_path\"") || rawLine.Contains("TargetFile\"") || rawLine.Contains("target_file\""))
            {
                string unescaped = rawLine.Replace("\\\"", "\"").Replace("\\\\", "\\");
                MatchCollection mc = JsonFilePathRegex.Matches(unescaped);
                for (int i = 0; i < mc.Count && targetList.Count < 256; i++)
                {
                    AddCleanPathIfCodeFile(mc[i].Groups[1].Value.Trim(), targetList, seen);
                }
            }

            if (rawLine.Contains(":\\") || rawLine.Contains(":/"))
            {
                string normLine = rawLine.Replace("\\\\", "\\").Replace("\\/", "/");
                MatchCollection mcDrv = DriveCodePathRegex.Matches(normLine);
                for (int i = 0; i < mcDrv.Count && targetList.Count < 256; i++)
                {
                    AddCleanPathIfCodeFile(mcDrv[i].Groups[1].Value.Trim(), targetList, seen);
                }
            }

            if (rawLine.Contains("file:///"))
            {
                MatchCollection mcUri = FileUriRegex.Matches(rawLine);
                for (int i = 0; i < mcUri.Count && targetList.Count < 256; i++)
                {
                    try
                    {
                        string decoded = Uri.UnescapeDataString(mcUri[i].Groups[1].Value).Replace('/', '\\').Trim();
                        AddCleanPathIfCodeFile(decoded, targetList, seen);
                    }
                    catch { }
                }
            }

            if (rawLine.Contains("*** "))
            {
                MatchCollection mc2 = CodexPatchFileRegex.Matches(rawLine);
                for (int i = 0; i < mc2.Count && targetList.Count < 256; i++)
                {
                    string p = mc2[i].Groups[1].Value.Replace("\\\\", "\\").Trim();
                    AddCleanPathIfCodeFile(p, targetList, seen);
                }
            }
        }

        private static void AddCleanPathIfCodeFile(string path, List<string> targetList, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(path)) return;
            path = path.Trim().TrimEnd('.', ',', ';', ')', ']', '`');
            if (string.IsNullOrEmpty(path)) return;
            if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return;
            if (path.Length >= 3 && path[1] == ':')
            {
                path = path.Replace('/', '\\');
                while (path.Contains("\\\\")) path = path.Replace("\\\\", "\\");
            }
            // Ignore internal scratch/brain logs, temp dirs, or system configs so only real project code files are listed
            if (path.IndexOf("\\.gemini\\", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (path.IndexOf("/.gemini/", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (path.IndexOf("\\AppData\\", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (path.IndexOf("\\Temp\\", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (path.IndexOf("\\node_modules\\", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) return;

            try
            {
                if (Path.IsPathRooted(path))
                {
                    string dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                }
            }
            catch { return; }

            string norm = Redactor.Redact(path).text;
            if (seen.Add(norm))
            {
                targetList.Add(norm);
            }
        }

        private static void BuildSessionMilestonesAndPreview(SessionSummary s, List<SessionMessage> allMsgs)
        {
            s.messageCount = allMsgs.Count;
            List<string> milestones = new List<string>();
            HashSet<string> seenM = new HashSet<string>();

            for (int i = 0; i < allMsgs.Count; i++)
            {
                if (allMsgs[i].role != "user") continue;
                string oneLine = (allMsgs[i].text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                if (oneLine.Length < 2) continue;
                if (oneLine.Length > 180) oneLine = oneLine.Substring(0, 180) + "...";
                if (seenM.Add(oneLine))
                {
                    milestones.Add(oneLine);
                }
            }

            // Keep initial mission (#1-#2) + latest steering instructions (up to 16 total)
            if (milestones.Count > 16)
            {
                List<string> compact = new List<string>();
                compact.Add(milestones[0]);
                compact.Add(milestones[1]);
                for (int i = milestones.Count - 14; i < milestones.Count; i++)
                {
                    compact.Add(milestones[i]);
                }
                milestones = compact;
            }
            s.keyMilestones = milestones;

            // Filter out tiny status-ping filler messages for the UI preview list while preserving substantive turns
            List<SessionMessage> substantive = FilterSubstantiveTurns(allMsgs, 8, 900);
            s.recentMessages = substantive;
            if (substantive.Count > 0)
            {
                s.preview = substantive[substantive.Count - 1].text;
            }
        }

        private static List<SessionMessage> FilterSubstantiveTurns(List<SessionMessage> allMsgs, int maxTurns, int perTurnMaxChars)
        {
            List<SessionMessage> filtered = new List<SessionMessage>();
            for (int i = 0; i < allMsgs.Count; i++)
            {
                SessionMessage m = allMsgs[i];
                string t = (m.text ?? "").Trim();
                if (string.IsNullOrEmpty(t)) continue;

                // Skip short progress pings from assistant unless it is the very last message
                bool isLast = (i == allMsgs.Count - 1);
                if (!isLast && m.role == "assistant" && t.Length < 36 &&
                    (t.Contains("稍等") || t.Contains("马上") || t.Contains("正在") || t.Contains("几秒后")))
                {
                    continue;
                }

                string clipped = t.Length > perTurnMaxChars ? t.Substring(0, perTurnMaxChars) + "\n..." : t;
                filtered.Add(new SessionMessage
                {
                    role = m.role,
                    text = clipped,
                    timestamp = m.timestamp
                });
            }

            if (filtered.Count > maxTurns)
            {
                return filtered.GetRange(filtered.Count - maxTurns, maxTurns);
            }
            return filtered;
        }

        private static List<FileInfo> FindRecentFiles(string rootDir, string pattern, int maxFiles)
        {
            List<FileInfo> list = new List<FileInfo>();
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir)) return list;

            try
            {
                // Fast direct probe for Antigravity brain transcripts to avoid walking thousands of PNG/artifact files
                if (string.Equals(pattern, "transcript.jsonl", StringComparison.OrdinalIgnoreCase))
                {
                    string[] subDirs = Directory.GetDirectories(rootDir);
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        try
                        {
                            string p = Path.Combine(subDirs[i], ".system_generated", "logs", "transcript.jsonl");
                            if (File.Exists(p))
                            {
                                FileInfo fi = new FileInfo(p);
                                if (fi.Length > 0) list.Add(fi);
                            }
                        }
                        catch { }
                    }
                }
                else
                {
                    string[] paths = Directory.GetFiles(rootDir, pattern, SearchOption.AllDirectories);
                    for (int i = 0; i < paths.Length; i++)
                    {
                        try
                        {
                            FileInfo fi = new FileInfo(paths[i]);
                            if (fi.Length > 0) list.Add(fi);
                        }
                        catch { }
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
            catch { }
            return list;
        }

        private static ParsedSessionFile GetOrParseFile(FileInfo fi, Func<FileInfo, ParsedSessionFile> parser)
        {
            return GetOrParseFile(fi, parser, null, false);
        }

        private static ParsedSessionFile GetOrParseFile(
            FileInfo fi,
            Func<FileInfo, ParsedSessionFile> fullParser,
            Func<FileInfo, ParsedSessionFile> fastParser,
            bool allowFastPartial)
        {
            string key = fi.FullName;
            long len = fi.Length;
            long ticks = fi.LastWriteTimeUtc.Ticks;
            bool useFast = allowFastPartial && fastParser != null && len > 512L * 1024L;

            lock (CacheLock)
            {
                ParsedSessionFile cached;
                if (FileCache.TryGetValue(key, out cached) && cached.fileLength == len && cached.lastWriteTicks == ticks)
                {
                    if (cached.summary != null && !string.IsNullOrEmpty(cached.summary.id))
                    {
                        SessionById[cached.summary.id] = cached;
                    }
                    return cached;
                }
                if (useFast && FastFileCache.TryGetValue(key, out cached) && cached.fileLength == len && cached.lastWriteTicks == ticks)
                {
                    if (cached.summary != null && !string.IsNullOrEmpty(cached.summary.id))
                    {
                        SessionById[cached.summary.id] = cached;
                    }
                    return cached;
                }
            }

            ParsedSessionFile fresh = useFast ? fastParser(fi) : fullParser(fi);
            fresh.fileLength = len;
            fresh.lastWriteTicks = ticks;
            fresh.isFastPartial = useFast;
            fresh.filePath = key;

            lock (CacheLock)
            {
                if (useFast)
                {
                    FastFileCache[key] = fresh;
                }
                else
                {
                    FileCache[key] = fresh;
                }
                if (fresh.summary != null && !string.IsNullOrEmpty(fresh.summary.id))
                {
                    SessionById[fresh.summary.id] = fresh;
                }
            }
            return fresh;
        }

        // Shared bounded Head+Tail reader for huge (>6MB) JSONL logs so cold MCP search stays under 2 seconds
        private static void ReadHeadAndTailLines(FileInfo fi, int headBytes, int tailBytes, Action<string> onLine)
        {
            using (FileStream fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long totalLen = fs.Length;
                int headReadCap = (int)Math.Min(headBytes, totalLen);
                byte[] buf = new byte[headReadCap];
                int got = 0;
                while (got < headReadCap)
                {
                    int n = fs.Read(buf, got, headReadCap - got);
                    if (n <= 0) break;
                    got += n;
                }
                int headEnd = got;
                if (totalLen > headReadCap)
                {
                    int lastNl = Array.LastIndexOf(buf, (byte)'\n', Math.Max(0, got - 1));
                    if (lastNl > 0) headEnd = lastNl + 1;
                }
                string headText = Encoding.UTF8.GetString(buf, 0, headEnd);
                using (StringReader srHead = new StringReader(headText))
                {
                    string hLine;
                    while ((hLine = srHead.ReadLine()) != null)
                    {
                        if (!string.IsNullOrEmpty(hLine)) onLine(hLine);
                    }
                }

                if (totalLen > headEnd)
                {
                    long tailStart = Math.Max(headEnd, totalLen - tailBytes);
                    fs.Seek(tailStart, SeekOrigin.Begin);
                    using (StreamReader srTail = new StreamReader(fs, Encoding.UTF8, true, 131072, true))
                    {
                        if (tailStart > headEnd) srTail.ReadLine(); // drop split leading line
                        string tLine;
                        while ((tLine = srTail.ReadLine()) != null)
                        {
                            if (!string.IsNullOrEmpty(tLine)) onLine(tLine);
                        }
                    }
                }
            }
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
            HashSet<string> seenFiles = new HashSet<string>();
            bool hasUserMsg = false;

            using (StreamReader sr = new StreamReader(fi.FullName, Encoding.UTF8))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    HarvestTouchedFilesFromLine(line, s.touchedFiles, seenFiles);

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
                                hasUserMsg = true;
                                if (string.IsNullOrEmpty(s.title)) s.title = ShortenTitle(text);
                                allMsgs.Add(new SessionMessage { role = "user", text = CleanFullTurnText(text, 2800), timestamp = created ?? "" });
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
                                allMsgs.Add(new SessionMessage { role = "assistant", text = CleanFullTurnText(content, 3200), timestamp = created ?? "" });
                            }
                        }
                    }
                    catch { }
                }
            }

            pf.fullMessages = allMsgs;
            s.cwd = InferWorkspaceFromTouchedFiles(s.touchedFiles);
            // Retain most recent touched files (latest active sub-repo) after scanning full history
            if (s.touchedFiles.Count > 48) s.touchedFiles.RemoveRange(0, s.touchedFiles.Count - 48);
            BuildSessionMilestonesAndPreview(s, allMsgs);
            // Only title sessions with real user turns; zero-user-turn subagent transcripts stay in usage ledger only
            if (string.IsNullOrEmpty(s.title) && hasUserMsg) s.title = "Antigravity 会话";
            pf.summary = s;
            return pf;
        }

        private static string InferWorkspaceFromTouchedFiles(List<string> touchedFiles)
        {
            if (touchedFiles == null || touchedFiles.Count == 0) return "";
            Dictionary<string, int> repoCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // Iterate chronologically and weight later files higher so active sub-repo wins in multi-project sessions
            for (int i = 0; i < touchedFiles.Count; i++)
            {
                string f = touchedFiles[i];
                if (string.IsNullOrEmpty(f)) continue;
                try
                {
                    if (!Path.IsPathRooted(f)) continue;
                    string dir = Directory.Exists(f) ? f : Path.GetDirectoryName(f);
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                    string matchedRoot = "";
                    string cur = dir;
                    for (int up = 0; up < 7 && !string.IsNullOrEmpty(cur); up++)
                    {
                        if (Directory.Exists(Path.Combine(cur, ".git")))
                        {
                            matchedRoot = cur;
                            break;
                        }
                        cur = Path.GetDirectoryName(cur);
                    }
                    string candidate = !string.IsNullOrEmpty(matchedRoot) ? matchedRoot : dir;
                    if (!string.IsNullOrEmpty(candidate) && Directory.Exists(candidate) && candidate.IndexOf("\\.gemini\\", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        int weight = (i >= touchedFiles.Count - 24) ? 4 : 1;
                        int old = repoCounts.ContainsKey(candidate) ? repoCounts[candidate] : 0;
                        repoCounts[candidate] = old + weight;
                    }
                }
                catch { }
            }

            string best = "";
            int bestScore = 0;
            foreach (KeyValuePair<string, int> kv in repoCounts)
            {
                if (kv.Value > bestScore)
                {
                    bestScore = kv.Value;
                    best = kv.Key;
                }
            }
            return best;
        }

        private static ParsedSessionFile ParseGeminiCliSession(FileInfo fi)
        {
            ParsedSessionFile pf = new ParsedSessionFile();
            pf.tokenEvents = new List<TokenEvent>();
            SessionSummary s = new SessionSummary();
            s.engine = "gemini";
            s.id = "gemini:" + Path.GetFileNameWithoutExtension(fi.Name);
            s.updatedUnixMs = ToUnixMs(fi.LastWriteTimeUtc);
            s.updatedIso = fi.LastWriteTimeUtc.ToString("o");

            // Companion .project_root file holds exact repo path
            try
            {
                DirectoryInfo chatsDir = fi.Directory;
                DirectoryInfo slugDir = chatsDir != null ? chatsDir.Parent : null;
                if (slugDir != null)
                {
                    string prFile = Path.Combine(slugDir.FullName, ".project_root");
                    if (File.Exists(prFile))
                    {
                        string rootTxt = File.ReadAllText(prFile, Encoding.UTF8).Trim();
                        if (!string.IsNullOrEmpty(rootTxt)) s.cwd = rootTxt;
                    }
                }
            }
            catch { }

            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            List<SessionMessage> allMsgs = new List<SessionMessage>();
            HashSet<string> seenFiles = new HashSet<string>();

            using (StreamReader sr = new StreamReader(fi.FullName, Encoding.UTF8))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    HarvestTouchedFilesFromLine(line, s.touchedFiles, seenFiles);
                    try
                    {
                        Dictionary<string, object> row = js.Deserialize<Dictionary<string, object>>(line);
                        if (row == null) continue;

                        string sid = AsStr(row, "sessionId");
                        if (!string.IsNullOrEmpty(sid)) s.id = "gemini:" + sid;

                        string ts = AsStr(row, "timestamp") ?? AsStr(row, "lastUpdated");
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

                        string t = AsStr(row, "type");
                        if (t == "user" || t == "gemini" || t == "model")
                        {
                            string txt = ExtractClaudeContent(row.ContainsKey("content") ? row["content"] : null);
                            if (string.IsNullOrEmpty(txt) && row.ContainsKey("content") && row["content"] != null)
                            {
                                txt = ExtractCodexContent(row["content"]);
                            }
                            if (!string.IsNullOrEmpty(txt) && txt.IndexOf("<session_context>", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                if (t == "user" && string.IsNullOrEmpty(s.title)) s.title = ShortenTitle(txt);
                                allMsgs.Add(new SessionMessage
                                {
                                    role = (t == "user") ? "user" : "assistant",
                                    text = CleanFullTurnText(txt, 2800),
                                    timestamp = ts ?? ""
                                });
                            }

                            string m = AsStr(row, "model");
                            if (!string.IsNullOrEmpty(m)) s.model = m;
                            Dictionary<string, object> tok = AsDict(row.ContainsKey("tokens") ? row["tokens"] : null);
                            if (tok != null)
                            {
                                long inp = ToLong(tok.ContainsKey("input") ? tok["input"] : null);
                                long outp = ToLong(tok.ContainsKey("output") ? tok["output"] : null);
                                long cached = ToLong(tok.ContainsKey("cached") ? tok["cached"] : null);
                                if (inp > 0 || outp > 0 || cached > 0)
                                {
                                    TokenEvent ev = new TokenEvent();
                                    ev.unixMs = hasTime ? ToUnixMs(dtUtc) : ToUnixMs(fi.LastWriteTimeUtc);
                                    ev.inputTokens = inp;
                                    ev.outputTokens = outp;
                                    ev.cachedTokens = cached;
                                    ev.model = s.model ?? "gemini";
                                    pf.tokenEvents.Add(ev);
                                    s.totalTokens += inp + outp;
                                }
                            }
                        }
                    }
                    catch { }
                }
            }

            if (string.IsNullOrEmpty(s.cwd)) s.cwd = InferWorkspaceFromTouchedFiles(s.touchedFiles);
            if (s.touchedFiles.Count > 48) s.touchedFiles.RemoveRange(0, s.touchedFiles.Count - 48);
            pf.fullMessages = allMsgs;
            BuildSessionMilestonesAndPreview(s, allMsgs);
            if (string.IsNullOrEmpty(s.title)) s.title = "Gemini CLI 会话";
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
            return ParseClaudeSessionCore(fi, false);
        }

        private static ParsedSessionFile ParseClaudeSessionFast(FileInfo fi)
        {
            return ParseClaudeSessionCore(fi, true);
        }

        private static void ProcessClaudeJsonlLine(
            string line,
            FileInfo fi,
            ParsedSessionFile pf,
            SessionSummary s,
            List<SessionMessage> allMsgs,
            HashSet<string> seenFiles,
            JavaScriptSerializer js)
        {
            if (string.IsNullOrEmpty(line)) return;
            HarvestTouchedFilesFromLine(line, s.touchedFiles, seenFiles);

            if (!line.Contains("\"assistant\"") && !line.Contains("\"user\"") && !line.Contains("\"custom-title\"")) return;
            // For oversized lines (>96KB, e.g. giant base64 screenshots or megabyte tool dumps), bypass full JSON AST deserialization
            if (line.Length > 98304)
            {
                if (line.Contains("\"assistant\"") && line.Contains("\"usage\""))
                {
                    string head = line.Substring(0, Math.Min(2048, line.Length));
                    string tail = line.Length > 4096 ? line.Substring(line.Length - 4096) : line;
                    string probe = head + "\n" + tail;

                    DateTime dtFastUtc = fi.LastWriteTimeUtc;
                    Match mTs = JsonTsRegex.Match(probe);
                    bool hasFastTime = mTs.Success && TryParseIsoUtc(mTs.Groups[1].Value, out dtFastUtc);
                    if (hasFastTime)
                    {
                        long ms = ToUnixMs(dtFastUtc);
                        if (ms > s.updatedUnixMs)
                        {
                            s.updatedUnixMs = ms;
                            s.updatedIso = dtFastUtc.ToString("o");
                        }
                    }

                    if (string.IsNullOrEmpty(s.cwd))
                    {
                        Match mCwd = JsonCwdRegex.Match(head);
                        if (mCwd.Success) s.cwd = mCwd.Groups[1].Value.Replace("\\\\", "\\");
                    }
                    string mod = "";
                    Match mMod = JsonModelRegex.Match(probe);
                    if (mMod.Success) { mod = mMod.Groups[1].Value; s.model = mod; }

                    long fInp = 0;
                    long fCache = 0;
                    long fOut = 0;
                    Match m1 = ClaudeInpRegex.Match(tail);
                    if (m1.Success) long.TryParse(m1.Groups[1].Value, out fInp);
                    Match m2 = ClaudeCacheCreateRegex.Match(tail);
                    if (m2.Success) { long cc = 0; long.TryParse(m2.Groups[1].Value, out cc); fInp += cc; }
                    Match m3 = ClaudeCacheReadRegex.Match(tail);
                    if (m3.Success) long.TryParse(m3.Groups[1].Value, out fCache);
                    Match m4 = ClaudeOutRegex.Match(tail);
                    if (m4.Success) long.TryParse(m4.Groups[1].Value, out fOut);

                    if (fInp > 0 || fOut > 0 || fCache > 0)
                    {
                        pf.tokenEvents.Add(new TokenEvent
                        {
                            unixMs = hasFastTime ? ToUnixMs(dtFastUtc) : ToUnixMs(fi.LastWriteTimeUtc),
                            inputTokens = fInp,
                            outputTokens = fOut,
                            cachedTokens = fCache,
                            model = mod
                        });
                        s.totalTokens += fInp + fOut;
                    }
                }
                return;
            }
            try
            {
                Dictionary<string, object> row = js.Deserialize<Dictionary<string, object>>(line);
                if (row == null) return;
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
                        allMsgs.Add(new SessionMessage { role = "user", text = CleanFullTurnText(text, 2800), timestamp = ts ?? "" });
                    }
                }
                else if (t == "assistant")
                {
                    Dictionary<string, object> msg = AsDict(row.ContainsKey("message") ? row["message"] : null);
                    if (msg == null) return;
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
                        allMsgs.Add(new SessionMessage { role = "assistant", text = CleanFullTurnText(text, 3200), timestamp = ts ?? "" });
                    }
                }
            }
            catch { }
        }

        private static ParsedSessionFile ParseClaudeSessionCore(FileInfo fi, bool fastHeadTail)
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
            HashSet<string> seenFiles = new HashSet<string>();

            if (fastHeadTail)
            {
                ReadHeadAndTailLines(fi, 131072, 524288, delegate(string ln)
                {
                    ProcessClaudeJsonlLine(ln, fi, pf, s, allMsgs, seenFiles, js);
                });
            }
            else
            {
                using (StreamReader sr = new StreamReader(fi.FullName, Encoding.UTF8, true, 131072))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        ProcessClaudeJsonlLine(line, fi, pf, s, allMsgs, seenFiles, js);
                    }
                }
            }

            if (s.touchedFiles.Count > 48) s.touchedFiles.RemoveRange(0, s.touchedFiles.Count - 48);
            pf.fullMessages = allMsgs;
            BuildSessionMilestonesAndPreview(s, allMsgs);
            if (IsDeepSeekModel(s.model))
            {
                s.engine = "deepseek";
                s.id = "deepseek:" + Path.GetFileNameWithoutExtension(fi.Name);
                if (string.IsNullOrEmpty(s.title)) s.title = "DeepSeek 会话";
            }
            else
            {
                if (string.IsNullOrEmpty(s.title)) s.title = "Claude Code 会话";
            }
            pf.summary = s;
            return pf;
        }

        public static bool IsDeepSeekModel(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return false;
            return modelName.IndexOf("deepseek", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<ParsedSessionFile> SplitClaudeAndDeepSeekEvents(List<ParsedSessionFile> rawClaudeFiles, bool wantDeepSeek)
        {
            List<ParsedSessionFile> result = new List<ParsedSessionFile>();
            for (int i = 0; i < rawClaudeFiles.Count; i++)
            {
                ParsedSessionFile src = rawClaudeFiles[i];
                List<TokenEvent> matchedEvents = new List<TokenEvent>();
                string lastMatchedModel = "";
                for (int j = 0; j < src.tokenEvents.Count; j++)
                {
                    TokenEvent ev = src.tokenEvents[j];
                    if (IsDeepSeekModel(ev.model) == wantDeepSeek)
                    {
                        matchedEvents.Add(ev);
                        if (!string.IsNullOrEmpty(ev.model)) lastMatchedModel = ev.model;
                    }
                }
                bool summaryMatches = (src.summary.engine == "deepseek") == wantDeepSeek;
                if (matchedEvents.Count > 0 || summaryMatches)
                {
                    ParsedSessionFile slice = new ParsedSessionFile();
                    slice.fileLength = src.fileLength;
                    slice.lastWriteTicks = src.lastWriteTicks;
                    slice.tokenEvents = matchedEvents;
                    slice.fullMessages = src.fullMessages;
                    SessionSummary copySum = new SessionSummary();
                    copySum.id = src.summary.id;
                    copySum.engine = wantDeepSeek ? "deepseek" : "claude";
                    copySum.title = src.summary.title;
                    copySum.cwd = src.summary.cwd;
                    copySum.model = !string.IsNullOrEmpty(lastMatchedModel) ? lastMatchedModel : src.summary.model;
                    copySum.updatedIso = src.summary.updatedIso;
                    copySum.updatedUnixMs = src.summary.updatedUnixMs;
                    copySum.messageCount = src.summary.messageCount;
                    copySum.totalTokens = src.summary.totalTokens;
                    copySum.preview = src.summary.preview;
                    copySum.touchedFiles = src.summary.touchedFiles;
                    copySum.keyMilestones = src.summary.keyMilestones;
                    copySum.recentMessages = src.summary.recentMessages;
                    slice.summary = copySum;
                    result.Add(slice);
                }
            }
            return result;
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
            return ParseCodexSessionCore(fi, false);
        }

        private static ParsedSessionFile ParseCodexSessionFast(FileInfo fi)
        {
            return ParseCodexSessionCore(fi, true);
        }

        private static void ProcessCodexJsonlLine(
            string line,
            FileInfo fi,
            ParsedSessionFile pf,
            SessionSummary s,
            List<SessionMessage> allMsgs,
            HashSet<string> seenFiles,
            JavaScriptSerializer js)
        {
            if (string.IsNullOrEmpty(line)) return;
            HarvestTouchedFilesFromLine(line, s.touchedFiles, seenFiles);

            if (!line.Contains("\"token_usage_record\"") && !line.Contains("\"response_item\"") && !line.Contains("\"session_meta\"") && !line.Contains("\"turn_context\"")) return;
            if (line.Length > 131072 && !line.Contains("\"token_usage_record\"")) return;
            try
            {
                Dictionary<string, object> row = js.Deserialize<Dictionary<string, object>>(line);
                if (row == null) return;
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
                if (payload == null) return;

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
                            allMsgs.Add(new SessionMessage { role = role, text = CleanFullTurnText(txt, 3000), timestamp = ts ?? "" });
                        }
                    }
                }
            }
            catch { }
        }

        private static ParsedSessionFile ParseCodexSessionCore(FileInfo fi, bool fastHeadTail)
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
            HashSet<string> seenFiles = new HashSet<string>();

            if (fastHeadTail)
            {
                ReadHeadAndTailLines(fi, 131072, 524288, delegate(string ln)
                {
                    ProcessCodexJsonlLine(ln, fi, pf, s, allMsgs, seenFiles, js);
                });
            }
            else
            {
                using (StreamReader sr = new StreamReader(fi.FullName, Encoding.UTF8, true, 131072))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        ProcessCodexJsonlLine(line, fi, pf, s, allMsgs, seenFiles, js);
                    }
                }
            }

            if (s.touchedFiles.Count > 48) s.touchedFiles.RemoveRange(0, s.touchedFiles.Count - 48);
            pf.fullMessages = allMsgs;
            BuildSessionMilestonesAndPreview(s, allMsgs);
            if (string.IsNullOrEmpty(s.title)) s.title = "Codex 会话";
            pf.summary = s;
            return pf;
        }

        private static string FormatCompactRate(long n)
        {
            if (n >= 1000000L) return string.Format("{0:0.0}M", n / 1000000.0);
            if (n >= 1000L) return string.Format("{0:0.#}k", n / 1000.0);
            return n.ToString();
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
            t.cliAvailable = bin.cliAvailable;
            t.desktopAvailable = bin.desktopAvailable;
            t.desktopAppName = bin.desktopAppName ?? "";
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
            long win15mStartMs = ToUnixMs(nowUtc.AddMinutes(-15));
            long nowMs = ToUnixMs(nowUtc);

            long earliestIn5hMs = long.MaxValue;
            long latestActivityMs = 0;
            long tokens15m = 0;

            for (int i = 0; i < parsedFiles.Count; i++)
            {
                ParsedSessionFile pf = parsedFiles[i];
                if (pf.tokenEvents.Count > 0 || pf.summary.messageCount > 0)
                {
                    t.allTimeSessions++;
                }
                if (pf.summary.updatedUnixMs >= todayMs && pf.tokenEvents.Count > 0) t.sessionsToday++;
                if (pf.summary.updatedUnixMs > latestActivityMs && pf.tokenEvents.Count > 0)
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
                    t.allTimeNetTokens += ev.inputTokens + ev.outputTokens;
                    t.allTimeCachedTokens += ev.cachedTokens;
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
                    if (ev.unixMs >= win15mStartMs)
                    {
                        tokens15m += ev.inputTokens + ev.outputTokens;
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
            t.burnTokensPerMin = tokens15m > 0 ? (long)Math.Round((double)tokens15m / 15.0) : 0L;
            if (t.burnTokensPerMin > 0 && budget > t.tokens5h)
            {
                t.etaMinutesLeft = (int)Math.Min(300L, Math.Max(1L, (budget - t.tokens5h) / t.burnTokensPerMin));
            }
            if (pct >= 100)
            {
                t.paceLabel = "5h 已满";
            }
            else if (t.burnTokensPerMin >= 1000L && t.etaMinutesLeft > 0 && t.etaMinutesLeft <= 90)
            {
                t.paceLabel = string.Format("~{0}/m · 约{1}m触顶", FormatCompactRate(t.burnTokensPerMin), t.etaMinutesLeft);
            }
            else if (t.burnTokensPerMin > 0)
            {
                t.paceLabel = string.Format("~{0}/m", FormatCompactRate(t.burnTokensPerMin));
            }
            else
            {
                t.paceLabel = "";
            }
            if (!t.available) t.statusLabel = "未安装";
            else if (t.isRunning) t.statusLabel = "运行中";
            else t.statusLabel = "就绪";
            return t;
        }

        public static DesktopSnapshot CollectSnapshot(AppSettings settings)
        {
            AppSettings rawSettings = settings ?? new AppSettings();
            DesktopSnapshot snap = new DesktopSnapshot();
            snap.generatedAtMs = ToUnixMs(DateTime.UtcNow);
            snap.settings = SettingsStore.CreateSanitizedCopyForWeb(rawSettings);
            snap.workspaceDir = rawSettings.workspaceDir;
            snap.startupEnabled = ShortcutHelper.StartupEnabled();
            snap.desktopShortcutExists = ShortcutHelper.DesktopShortcutExists();

            string dsModeLabel;
            string dsKey = SettingsStore.GetEffectiveDeepSeekKey(rawSettings, out dsModeLabel);
            snap.deepseekKeyConfigured = !string.IsNullOrEmpty(dsKey);
            snap.deepseekModeLabel = dsModeLabel;

            string branch;
            List<string> changedFiles;
            CliResolver.ReadGitWorkspaceSummary(snap.workspaceDir, out branch, out changedFiles);
            snap.gitBranch = branch;
            snap.gitChangedFiles = changedFiles;

            List<ParsedSessionFile> agyParsed;
            List<ParsedSessionFile> rawClaudeParsed;
            List<ParsedSessionFile> codexParsed;
            List<ParsedSessionFile> geminiParsed;
            IndexRecentSessionFiles(180, 220, 180, 120, "all", false, out agyParsed, out rawClaudeParsed, out codexParsed, out geminiParsed);

            List<ParsedSessionFile> claudeOnlyParsed = SplitClaudeAndDeepSeekEvents(rawClaudeParsed, false);
            List<ParsedSessionFile> deepseekParsed = SplitClaudeAndDeepSeekEvents(rawClaudeParsed, true);

            snap.engines.Add(BuildEngineTelemetry("agy", agyParsed, rawSettings));
            snap.engines.Add(BuildEngineTelemetry("claude", claudeOnlyParsed, rawSettings));
            snap.engines.Add(BuildEngineTelemetry("codex", codexParsed, rawSettings));
            snap.engines.Add(BuildEngineTelemetry("gemini", geminiParsed, rawSettings));

            EngineTelemetry dsTel = BuildEngineTelemetry("deepseek", deepseekParsed, rawSettings);
            ResolvedEngineBinary claudeCheck = CliResolver.ResolveEngine("claude");
            if (string.IsNullOrEmpty(dsTel.activeModel))
            {
                dsTel.activeModel = (snap.deepseekKeyConfigured && claudeCheck.cliAvailable)
                    ? (rawSettings.deepseekModel ?? "deepseek-chat") + " · CLI+桌面"
                    : "DeepSeek 桌面窗就绪";
            }
            snap.engines.Add(dsTel);

            // Compute Full-History & 7-Day Usage Ledger (Today + All-Time Total + Estimated API USD Value!)
            snap.ledger = BuildUsageLedger(new List<List<ParsedSessionFile>> { agyParsed, rawClaudeParsed, codexParsed, geminiParsed });
            snap.pluginStatus = PluginInstaller.GetStatus();

            List<SessionSummary> allSessions = new List<SessionSummary>();
            for (int i = 0; i < agyParsed.Count && i < 18; i++)
            {
                if (agyParsed[i].summary.messageCount > 0 && !string.IsNullOrEmpty(agyParsed[i].summary.title)) allSessions.Add(agyParsed[i].summary);
            }
            for (int i = 0; i < rawClaudeParsed.Count && i < 10; i++)
            {
                if (rawClaudeParsed[i].summary.messageCount > 0) allSessions.Add(rawClaudeParsed[i].summary);
            }
            for (int i = 0; i < codexParsed.Count && i < 10; i++)
            {
                if (codexParsed[i].summary.messageCount > 0) allSessions.Add(codexParsed[i].summary);
            }
            for (int i = 0; i < geminiParsed.Count && i < 8; i++)
            {
                if (geminiParsed[i].summary.messageCount > 0) allSessions.Add(geminiParsed[i].summary);
            }

            allSessions.Sort(delegate(SessionSummary a, SessionSummary b)
            {
                return b.updatedUnixMs.CompareTo(a.updatedUnixMs);
            });
            if (allSessions.Count > 24) allSessions.RemoveRange(24, allSessions.Count - 24);
            snap.sessions = allSessions;

            return snap;
        }

        private static void IndexRecentSessionFiles(
            int agyMax,
            int claudeMax,
            int codexMax,
            int geminiMax,
            string engineFilter,
            bool allowFastPartial,
            out List<ParsedSessionFile> agyParsed,
            out List<ParsedSessionFile> rawClaudeParsed,
            out List<ParsedSessionFile> codexParsed,
            out List<ParsedSessionFile> geminiParsed)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            bool all = string.IsNullOrEmpty(engineFilter) || string.Equals(engineFilter, "all", StringComparison.OrdinalIgnoreCase);

            agyParsed = new List<ParsedSessionFile>();
            if (all || string.Equals(engineFilter, "agy", StringComparison.OrdinalIgnoreCase))
            {
                List<FileInfo> agyFiles = FindRecentFiles(Path.Combine(home, ".gemini", "antigravity", "brain"), "transcript.jsonl", agyMax);
                for (int i = 0; i < agyFiles.Count; i++) agyParsed.Add(GetOrParseFile(agyFiles[i], ParseAgyTranscript, null, allowFastPartial));
            }

            rawClaudeParsed = new List<ParsedSessionFile>();
            if (all || string.Equals(engineFilter, "claude", StringComparison.OrdinalIgnoreCase) || string.Equals(engineFilter, "deepseek", StringComparison.OrdinalIgnoreCase))
            {
                List<FileInfo> claudeFiles = FindRecentFiles(Path.Combine(home, ".claude", "projects"), "*.jsonl", claudeMax);
                for (int i = 0; i < claudeFiles.Count; i++) rawClaudeParsed.Add(GetOrParseFile(claudeFiles[i], ParseClaudeSession, ParseClaudeSessionFast, allowFastPartial));
            }

            codexParsed = new List<ParsedSessionFile>();
            if (all || string.Equals(engineFilter, "codex", StringComparison.OrdinalIgnoreCase))
            {
                List<FileInfo> codexFiles = FindRecentFiles(Path.Combine(home, ".codex", "sessions"), "*.jsonl", codexMax);
                for (int i = 0; i < codexFiles.Count; i++) codexParsed.Add(GetOrParseFile(codexFiles[i], ParseCodexSession, ParseCodexSessionFast, allowFastPartial));
            }

            geminiParsed = new List<ParsedSessionFile>();
            if (all || string.Equals(engineFilter, "gemini", StringComparison.OrdinalIgnoreCase))
            {
                List<FileInfo> geminiFiles = FindRecentFiles(Path.Combine(home, ".gemini", "tmp"), "session-*.jsonl", geminiMax);
                for (int i = 0; i < geminiFiles.Count; i++) geminiParsed.Add(GetOrParseFile(geminiFiles[i], ParseGeminiCliSession, null, allowFastPartial));
            }
        }

        public static void EnsureRecentSessionsIndexed(int perEngineFiles)
        {
            EnsureRecentSessionsIndexed(perEngineFiles, "all", true);
        }

        public static void EnsureRecentSessionsIndexed(int perEngineFiles, string engineFilter)
        {
            EnsureRecentSessionsIndexed(perEngineFiles, engineFilter, true);
        }

        public static void EnsureRecentSessionsIndexed(int perEngineFiles, string engineFilter, bool allowFastPartial)
        {
            int cap = perEngineFiles <= 0 ? 28 : perEngineFiles;
            List<ParsedSessionFile> a;
            List<ParsedSessionFile> c;
            List<ParsedSessionFile> x;
            List<ParsedSessionFile> g;
            IndexRecentSessionFiles(cap, cap, cap, cap, engineFilter, allowFastPartial, out a, out c, out x, out g);
        }

        public static List<SessionSummary> QuerySessions(string workspaceFilter, string engineFilter, string keyword, int maxCount)
        {
            EnsureRecentSessionsIndexed(16, engineFilter, true);

            List<SessionSummary> list = new List<SessionSummary>();
            lock (CacheLock)
            {
                foreach (KeyValuePair<string, ParsedSessionFile> kv in SessionById)
                {
                    if (kv.Value == null || kv.Value.summary == null || kv.Value.summary.messageCount <= 0) continue;
                    SessionSummary sum = kv.Value.summary;
                    if (string.IsNullOrEmpty(sum.title)) continue;
                    if (!string.IsNullOrEmpty(engineFilter) && !string.Equals(engineFilter, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.Equals(sum.engine, engineFilter, StringComparison.OrdinalIgnoreCase)) continue;
                    }
                    if (!string.IsNullOrEmpty(workspaceFilter))
                    {
                        string wf = workspaceFilter.Trim().TrimEnd('\\', '/');
                        string cw = (sum.cwd ?? "").Trim().TrimEnd('\\', '/');
                        bool wsHit = !string.IsNullOrEmpty(cw) && cw.IndexOf(wf, StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!wsHit && sum.touchedFiles != null)
                        {
                            for (int f = 0; f < sum.touchedFiles.Count; f++)
                            {
                                if (sum.touchedFiles[f].IndexOf(wf, StringComparison.OrdinalIgnoreCase) >= 0) { wsHit = true; break; }
                            }
                        }
                        if (!wsHit) continue;
                    }
                    if (!string.IsNullOrEmpty(keyword))
                    {
                        string kw = keyword.Trim();
                        bool match = (!string.IsNullOrEmpty(sum.title) && sum.title.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                            || (!string.IsNullOrEmpty(sum.preview) && sum.preview.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                            || (!string.IsNullOrEmpty(sum.cwd) && sum.cwd.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0);
                        if (!match && sum.touchedFiles != null)
                        {
                            for (int f = 0; f < sum.touchedFiles.Count; f++)
                            {
                                if (sum.touchedFiles[f].IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) { match = true; break; }
                            }
                        }
                        if (!match) continue;
                    }
                    list.Add(sum);
                }
            }

            list.Sort(delegate(SessionSummary a, SessionSummary b) { return b.updatedUnixMs.CompareTo(a.updatedUnixMs); });
            if (maxCount > 0 && list.Count > maxCount) list.RemoveRange(maxCount, list.Count - maxCount);
            return list;
        }

        public static string ReadSessionTurnSlice(string sessionId, int startFromEnd, int count)
        {
            string hintEng = "all";
            int colonIdx = !string.IsNullOrEmpty(sessionId) ? sessionId.IndexOf(':') : -1;
            if (colonIdx > 0) hintEng = sessionId.Substring(0, colonIdx).ToLowerInvariant();
            EnsureRecentSessionsIndexed(28, hintEng, true);
            ParsedSessionFile pf = null;
            lock (CacheLock)
            {
                SessionById.TryGetValue(sessionId ?? "", out pf);
            }
            if (pf == null)
            {
                EnsureRecentSessionsIndexed(140, hintEng, true);
                lock (CacheLock)
                {
                    SessionById.TryGetValue(sessionId ?? "", out pf);
                }
            }
            if (pf != null && pf.isFastPartial && startFromEnd >= Math.Max(0, (pf.fullMessages != null ? pf.fullMessages.Count : 0) - 4) && !string.IsNullOrEmpty(pf.filePath) && File.Exists(pf.filePath))
            {
                Func<FileInfo, ParsedSessionFile> fullP = hintEng == "codex" ? (Func<FileInfo, ParsedSessionFile>)ParseCodexSession : (Func<FileInfo, ParsedSessionFile>)ParseClaudeSession;
                pf = GetOrParseFile(new FileInfo(pf.filePath), fullP, null, false);
            }
            if (pf == null || pf.fullMessages == null || pf.fullMessages.Count == 0)
            {
                return "未找到对应 session 记录或该会话暂无文字消息。";
            }

            int total = pf.fullMessages.Count;
            int take = Math.Max(1, Math.Min(30, count <= 0 ? 12 : count));
            int endExclusive = Math.Max(1, total - Math.Max(0, startFromEnd));
            int begin = Math.Max(0, endExclusive - take);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(string.Format("# Session `{0}` 历史轮次切片 (显示第 {1}~{2} 轮 / 共 {3} 轮)", sessionId, begin + 1, endExclusive, total));
            sb.AppendLine();
            for (int i = begin; i < endExclusive; i++)
            {
                SessionMessage m = pf.fullMessages[i];
                sb.AppendLine(string.Format("### [{0} #{1}] {2}", m.role == "user" ? "USER" : "ASSISTANT", i + 1, m.timestamp ?? ""));
                sb.AppendLine(m.text ?? "");
                sb.AppendLine();
            }
            return Redactor.Redact(sb.ToString()).text;
        }

        private static UsageLedger BuildUsageLedger(List<List<ParsedSessionFile>> groups)
        {
            UsageLedger led = new UsageLedger();
            DateTime todayLocal = DateTime.Now.Date;
            long todayStartMs = ToUnixMs(todayLocal.ToUniversalTime());
            long weekStartMs = ToUnixMs(todayLocal.AddDays(-6).ToUniversalTime());
            long day14StartMs = ToUnixMs(todayLocal.AddDays(-13).ToUniversalTime());
            long monthStartMs = ToUnixMs(new DateTime(todayLocal.Year, todayLocal.Month, 1).ToUniversalTime());

            long[] dayStarts = new long[7];
            for (int d = 0; d < 7; d++)
            {
                DateTime dayDt = todayLocal.AddDays(-6 + d);
                dayStarts[d] = ToUnixMs(dayDt.ToUniversalTime());
                led.last7Days.Add(new DailyUsageBucket
                {
                    date = dayDt.ToString("yyyy-MM-dd"),
                    shortLabel = d == 6 ? "今日" : dayDt.ToString("MM/dd")
                });
            }

            long[] day14Starts = new long[14];
            for (int d = 0; d < 14; d++)
            {
                DateTime dayDt = todayLocal.AddDays(-13 + d);
                day14Starts[d] = ToUnixMs(dayDt.ToUniversalTime());
                led.last14Days.Add(new DailyUsageBucket
                {
                    date = dayDt.ToString("yyyy-MM-dd"),
                    shortLabel = d == 13 ? "今日" : dayDt.ToString("MM/dd")
                });
            }

            for (int g = 0; g < groups.Count; g++)
            {
                List<ParsedSessionFile> files = groups[g];
                for (int i = 0; i < files.Count; i++)
                {
                    ParsedSessionFile pf = files[i];
                    if (pf.tokenEvents.Count > 0 || pf.summary.messageCount > 0)
                    {
                        led.allTimeSessions++;
                        if (pf.summary.updatedUnixMs >= todayStartMs) led.todaySessions++;
                    }
                    for (int j = 0; j < pf.tokenEvents.Count; j++)
                    {
                        TokenEvent ev = pf.tokenEvents[j];
                        long net = ev.inputTokens + ev.outputTokens;
                        long gross = net + ev.cachedTokens;
                        led.allTimeRequests++;
                        led.allTimeInputTokens += ev.inputTokens;
                        led.allTimeOutputTokens += ev.outputTokens;
                        led.allTimeNetTokens += net;
                        led.allTimeCachedTokens += ev.cachedTokens;

                        if (ev.unixMs >= todayStartMs)
                        {
                            led.todayInputTokens += ev.inputTokens;
                            led.todayOutputTokens += ev.outputTokens;
                            led.todayNetTokens += net;
                            led.todayCachedTokens += ev.cachedTokens;
                        }
                        if (ev.unixMs >= monthStartMs)
                        {
                            led.monthGrossTokens += gross;
                        }
                        if (ev.unixMs >= weekStartMs)
                        {
                            led.weekNetTokens += net;
                            led.weekGrossTokens += gross;
                            for (int d = 6; d >= 0; d--)
                            {
                                if (ev.unixMs >= dayStarts[d])
                                {
                                    led.last7Days[d].netTokens += net;
                                    led.last7Days[d].cachedTokens += ev.cachedTokens;
                                    break;
                                }
                            }
                        }
                        if (ev.unixMs >= day14StartMs)
                        {
                            for (int d = 13; d >= 0; d--)
                            {
                                if (ev.unixMs >= day14Starts[d])
                                {
                                    led.last14Days[d].netTokens += net;
                                    led.last14Days[d].cachedTokens += ev.cachedTokens;
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            for (int d = 0; d < led.last14Days.Count; d++)
            {
                if (led.last14Days[d].netTokens + led.last14Days[d].cachedTokens > 0) led.activeDays14d++;
            }

            led.todayGrossTokens = led.todayNetTokens + led.todayCachedTokens;
            led.allTimeGrossTokens = led.allTimeNetTokens + led.allTimeCachedTokens;

            // Blended flagship API reference valuation ($3/M input, $15/M output, $0.30/M cache read vs $3/M uncached)
            double rawInputCost = (led.allTimeInputTokens / 1000000.0) * 3.0;
            double rawOutputCost = (led.allTimeOutputTokens / 1000000.0) * 15.0;
            double cacheActualCost = (led.allTimeCachedTokens / 1000000.0) * 0.30;
            double cacheSaved = (led.allTimeCachedTokens / 1000000.0) * 2.70;
            led.estimatedApiCostUsd = Math.Round(rawInputCost + rawOutputCost + cacheActualCost, 2);
            led.estimatedCacheSavedUsd = Math.Round(cacheSaved, 2);

            return led;
        }

        public static string BuildUsageReportText(DesktopSnapshot snap)
        {
            UsageLedger lg = (snap != null && snap.ledger != null) ? snap.ledger : new UsageLedger();
            return string.Format(
                "AgentDock · {0} AI 算力消费战报\n总计: {1} tokens · {2} 次请求 · API 折算 ~${3:0.00} (缓存已省 ~${4:0.00})\n今日: {5} | 近7天: {6} | 本月: {7} | 累计: {1}\n缓存读取: {8} · 未缓存输入: {9} · 总输出: {10} · 近14天活跃 {11} 天",
                DateTime.Now.ToString("yyyy-MM"),
                FormatCompactRate(lg.allTimeGrossTokens),
                lg.allTimeRequests,
                lg.estimatedApiCostUsd,
                lg.estimatedCacheSavedUsd,
                FormatCompactRate(lg.todayGrossTokens),
                FormatCompactRate(lg.weekGrossTokens),
                FormatCompactRate(lg.monthGrossTokens),
                FormatCompactRate(lg.allTimeCachedTokens),
                FormatCompactRate(lg.allTimeInputTokens),
                FormatCompactRate(lg.allTimeOutputTokens),
                lg.activeDays14d
            );
        }

        public static RedactionResult BuildHandoffBrief(DesktopSnapshot snap, string sessionId, bool includeGit, string userGoal)
        {
            return BuildHandoffBriefWithDepth(snap, sessionId, includeGit, userGoal, "standard");
        }

        // Compiles a comprehensive Full-State Engineering Takeover Pack so the receiving AI can seamlessly continue mid-task!
        public static RedactionResult BuildHandoffBriefWithDepth(
            DesktopSnapshot snap,
            string sessionId,
            bool includeGit,
            string userGoal,
            string depthMode)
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

            int maxTurns = 14;
            int perTurnChars = 2400;
            int diffBudget = 3800;
            if (depthMode == "compact")
            {
                maxTurns = 6;
                perTurnChars = 900;
                diffBudget = 1200;
            }
            else if (depthMode == "deep")
            {
                maxTurns = 28;
                perTurnChars = 3200;
                diffBudget = 9500;
            }

            List<SessionMessage> turnsToInclude = new List<SessionMessage>();
            if (target != null)
            {
                ParsedSessionFile cachedFull = null;
                lock (CacheLock)
                {
                    SessionById.TryGetValue(target.id ?? "", out cachedFull);
                }
                if (cachedFull != null && cachedFull.fullMessages != null && cachedFull.fullMessages.Count > 0)
                {
                    turnsToInclude = FilterSubstantiveTurns(cachedFull.fullMessages, maxTurns, perTurnChars);
                }
                else if (target.recentMessages != null)
                {
                    turnsToInclude = FilterSubstantiveTurns(target.recentMessages, maxTurns, perTurnChars);
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# AgentDock 全量工程状态接管包 (Full-State Session Takeover Pack)");
            sb.AppendLine();
            sb.AppendLine("> **接手须知**：前序 AI 工具因窗口切换/配额原因移交当前开发现场。请勿寒暄或重新询问背景，直接依据下方【任务演进脉络】、【已修改文件】、【Git Diff 现场】与【最近完整对话】核对本地代码后无缝继续执行！");
            sb.AppendLine();

            int milestoneCnt = 0;
            int touchedCnt = 0;

            if (target != null)
            {
                sb.AppendLine("## 1. 会话现场概览");
                sb.AppendLine("- **前序引擎**: " + (target.engine ?? "").ToUpperInvariant() + (string.IsNullOrEmpty(target.model) ? "" : " (`" + target.model + "`)"));
                sb.AppendLine("- **任务主题**: " + target.title);
                sb.AppendLine("- **累计交互**: 共 " + target.messageCount + " 轮消息");
                string effCwd = !string.IsNullOrEmpty(target.cwd) ? target.cwd : (snap != null ? snap.workspaceDir : "");
                if (!string.IsNullOrEmpty(effCwd)) sb.AppendLine("- **工作区目录**: `" + effCwd + "`");
                sb.AppendLine();

                if (target.keyMilestones != null && target.keyMilestones.Count > 0)
                {
                    milestoneCnt = target.keyMilestones.Count;
                    sb.AppendLine("## 2. 初始目标与历次关键指令脉络 (防失忆锚点)");
                    for (int i = 0; i < target.keyMilestones.Count; i++)
                    {
                        string prefix = (i == 0) ? "**[初始需求]** " : string.Format("**[指令 #{0}]** ", i + 1);
                        sb.AppendLine((i + 1).ToString() + ". " + prefix + target.keyMilestones[i]);
                    }
                    sb.AppendLine();
                }

                if (target.touchedFiles != null && target.touchedFiles.Count > 0)
                {
                    touchedCnt = target.touchedFiles.Count;
                    sb.AppendLine("## 3. 本会话已触碰/修改的核心文件清单");
                    for (int i = 0; i < target.touchedFiles.Count; i++)
                    {
                        sb.AppendLine("- `" + target.touchedFiles[i] + "`");
                    }
                    sb.AppendLine();
                }
            }

            if (includeGit && snap != null)
            {
                string targetGitDir = (target != null && !string.IsNullOrEmpty(target.cwd) && Directory.Exists(target.cwd))
                    ? target.cwd
                    : snap.workspaceDir;

                string branch = snap.gitBranch;
                List<string> changed = snap.gitChangedFiles;
                if (!string.IsNullOrEmpty(targetGitDir) && !string.Equals(targetGitDir, snap.workspaceDir, StringComparison.OrdinalIgnoreCase))
                {
                    CliResolver.ReadGitWorkspaceSummary(targetGitDir, out branch, out changed);
                }

                if (changed != null && changed.Count > 0)
                {
                    sb.AppendLine("## 4. 当前工作区未提交 Git 状态与代码变更 (" + targetGitDir + ")");
                    if (!string.IsNullOrEmpty(branch)) sb.AppendLine("- **当前分支**: `" + branch + "`");
                    for (int i = 0; i < changed.Count; i++)
                    {
                        sb.AppendLine("- `" + changed[i] + "`");
                    }
                    string diffText = CliResolver.ReadGitDiffExcerpt(targetGitDir, diffBudget);
                    if (!string.IsNullOrEmpty(diffText))
                    {
                        sb.AppendLine();
                        sb.AppendLine("### 未提交关键 Diff 片段");
                        sb.AppendLine("```diff");
                        sb.AppendLine(diffText);
                        sb.AppendLine("```");
                    }
                    sb.AppendLine();
                }
            }

            if (turnsToInclude.Count > 0)
            {
                sb.AppendLine(string.Format("## 5. 最近 {0} 轮完整有效对话上下文", turnsToInclude.Count));
                sb.AppendLine();
                for (int i = 0; i < turnsToInclude.Count; i++)
                {
                    SessionMessage m = turnsToInclude[i];
                    sb.AppendLine(string.Format("### [{0}]", m.role == "user" ? "USER" : "ASSISTANT"));
                    sb.AppendLine(m.text);
                    sb.AppendLine();
                }
            }

            sb.AppendLine("## 6. 接手后立即执行任务");
            if (!string.IsNullOrWhiteSpace(userGoal))
            {
                sb.AppendLine(userGoal.Trim());
            }
            else
            {
                sb.AppendLine("1. 请先快速读取上方【已触碰文件清单】或未提交 Git 改动中的关键源码，确认当前落地状态；");
                sb.AppendLine("2. 紧接最后一轮对话未完成的事项直接推进，不要重复已完成的工作。");
            }

            RedactionResult redacted = Redactor.Redact(sb.ToString());
            redacted.charCount = redacted.text != null ? redacted.text.Length : 0;
            redacted.milestoneCount = milestoneCnt;
            redacted.touchedFileCount = touchedCnt;
            return redacted;
        }
    }
}
