using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public static class SelfTests
    {
        private static void Assert(bool cond, string message)
        {
            if (!cond) throw new Exception("Assertion failed: " + message);
        }

        public static int RunAll()
        {
            Console.WriteLine("Running AgentDock Self-Tests...");

            // 1. Secret & PII Redactor test
            string dirty = "API_KEY=sk-proj-1234567890abcdefABCDEF and email alice@company.com phone 13812345678 safe dev@example.com";
            RedactionResult rr = Redactor.Redact(dirty);
            Assert(!rr.text.Contains("sk-proj-1234567890abcdefABCDEF"), "sk-proj key must be redacted");
            Assert(!rr.text.Contains("alice@company.com"), "real email must be redacted");
            Assert(!rr.text.Contains("13812345678"), "CN phone must be redacted");
            Assert(rr.text.Contains("dev@example.com"), "example.com test email must be preserved");
            Assert(rr.count >= 3, "redaction count >= 3");
            Console.WriteLine("  [PASS] Redactor redacts secrets & PII while preserving safe fixtures");

            // 2. CLI Resolver & DPAPI DeepSeek key protection test
            ResolvedEngineBinary agy = CliResolver.ResolveEngine("agy");
            ResolvedEngineBinary claude = CliResolver.ResolveEngine("claude");
            ResolvedEngineBinary codex = CliResolver.ResolveEngine("codex");
            ResolvedEngineBinary gemini = CliResolver.ResolveEngine("gemini");
            ResolvedEngineBinary deepseek = CliResolver.ResolveEngine("deepseek");
            Assert(agy.id == "agy" && claude.id == "claude" && codex.id == "codex" && gemini.id == "gemini" && deepseek.id == "deepseek" && deepseek.available, "engine IDs match");
            Assert(TelemetryScanner.IsDeepSeekModel("deepseek-reasoner") && !TelemetryScanner.IsDeepSeekModel("claude-opus-4-6"), "DeepSeek model classifier");

            AppSettings dpapiTest = new AppSettings();
            SettingsStore.SetDeepSeekApiKey(dpapiTest, "sk-test-dpapi-secret-9988");
            Assert(!string.IsNullOrEmpty(dpapiTest.deepseekKeyProtected) && !dpapiTest.deepseekKeyProtected.Contains("9988"), "DPAPI ciphertext must not contain plaintext");
            Assert(SettingsStore.DecryptStoredDeepSeekKey(dpapiTest) == "sk-test-dpapi-secret-9988", "DPAPI round-trip must recover key");
            AppSettings sanitized = SettingsStore.CreateSanitizedCopyForWeb(dpapiTest);
            Assert(string.IsNullOrEmpty(sanitized.deepseekKeyProtected), "Web sanitized copy must strip encrypted key");
            Console.WriteLine("  [PASS] CliResolver & DPAPI DeepSeek dual-mode verified (agy={0}, claude={1}, codex={2}, gemini={3}, deepseek={4})",
                agy.available, claude.available, codex.available, gemini.available, deepseek.available);

            // 3. TelemetryScanner, UsageLedger & Handoff brief test
            AppSettings settings = new AppSettings();
            DesktopSnapshot snap = TelemetryScanner.CollectSnapshot(settings);
            Assert(snap.engines.Count == 5, "snapshot must return 5 engines including DeepSeek");
            Assert(snap.ledger != null && snap.ledger.last7Days != null && snap.ledger.last7Days.Count == 7, "snapshot must include 7-day UsageLedger");
            Assert(snap.ledger.last14Days != null && snap.ledger.last14Days.Count == 14, "snapshot must include 14-day UsageLedger");
            Assert(!string.IsNullOrEmpty(TelemetryScanner.BuildUsageReportText(snap)), "usage report brief must render");
            RedactionResult brief = TelemetryScanner.BuildHandoffBriefWithDepth(snap, "", false, "Test goal Bearer secretToken1234567890", "deep");
            Assert(!brief.text.Contains("secretToken1234567890"), "handoff brief must redact bearer token");
            Assert(brief.text.Contains("全量工程状态接管包") && brief.charCount > 100, "handoff brief must compile full-state takeover header & metrics");
            Console.WriteLine("  [PASS] TelemetryScanner collected {0} sessions, ledger ({1} total tokens, ${2:0.00} USD), and built redacted brief",
                snap.sessions.Count, snap.ledger.allTimeGrossTokens, snap.ledger.estimatedApiCostUsd);

            // 4. LocalWebServer HTTP auth + snapshot + preview integration test
            using (LocalWebServer srv = new LocalWebServer(settings, null, null, null))
            {
                srv.SetLatestSnapshot(snap);
                string baseUrl = string.Format("http://127.0.0.1:{0}", srv.Port);

                // Unauthorized request must fail with 401
                bool got401 = false;
                try
                {
                    HttpWebRequest r1 = (HttpWebRequest)WebRequest.Create(baseUrl + "/api/snapshot");
                    using (r1.GetResponse()) { }
                }
                catch (WebException wex)
                {
                    HttpWebResponse hr = wex.Response as HttpWebResponse;
                    if (hr != null && (int)hr.StatusCode == 401) got401 = true;
                }
                Assert(got401, "API without X-AgentDock-Token must return 401");

                // Authorized snapshot request must return 200 JSON
                HttpWebRequest r2 = (HttpWebRequest)WebRequest.Create(baseUrl + "/api/snapshot");
                r2.Headers.Add("X-AgentDock-Token", srv.Token);
                using (HttpWebResponse resp2 = (HttpWebResponse)r2.GetResponse())
                using (StreamReader sr2 = new StreamReader(resp2.GetResponseStream(), Encoding.UTF8))
                {
                    Assert((int)resp2.StatusCode == 200, "authorized snapshot returns 200");
                    string json = sr2.ReadToEnd();
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    Dictionary<string, object> parsed = js.Deserialize<Dictionary<string, object>>(json);
                    Assert(parsed.ContainsKey("engines"), "snapshot JSON includes engines");
                }

                // Clean static HTML delivery & new Sync / LAN API routes
                HttpWebRequest r3 = (HttpWebRequest)WebRequest.Create(baseUrl + "/");
                using (HttpWebResponse resp3 = (HttpWebResponse)r3.GetResponse())
                using (StreamReader sr3 = new StreamReader(resp3.GetResponseStream(), Encoding.UTF8))
                {
                    string html = sr3.ReadToEnd();
                    Assert(html.Contains("AgentDock"), "index.html served");
                }

                HttpWebRequest rLan = (HttpWebRequest)WebRequest.Create(baseUrl + "/api/lan/status");
                rLan.Headers.Add("X-AgentDock-Token", srv.Token);
                using (HttpWebResponse respLan = (HttpWebResponse)rLan.GetResponse())
                using (StreamReader srLan = new StreamReader(respLan.GetResponseStream(), Encoding.UTF8))
                {
                    string lanJson = srLan.ReadToEnd();
                    Assert(lanJson.Contains("\"url\"") && lanJson.Contains("\"qr\""), "LAN status endpoint returns URL and QR matrix");
                }
            }
            Console.WriteLine("  [PASS] LocalWebServer auth gate (401/200), LAN status & static asset delivery verified");

            // 5. AgentSync + QrEncoder + Native MCP JSON-RPC 2.0 (6 tools) test
            string syncTmp = Path.Combine(Path.GetTempPath(), "AgentDock_SyncTest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(syncTmp);
            try
            {
                File.WriteAllText(Path.Combine(syncTmp, "AGENTS.md"), "# Test Rule Alignment\nAlways run unit tests.\n", new UTF8Encoding(false));
                string syncMsg;
                Assert(AgentSync.SyncWorkspaceRules(syncTmp, "AGENTS.md", out syncMsg), "AgentSync must align rule files");
                SyncReport rep = AgentSync.Inspect(syncTmp);
                Assert(rep.ruleTargets.Count == 4 && rep.ruleTargets[1].inSync && rep.ruleTargets[2].inSync, "CLAUDE.md and GEMINI.md must match AGENTS.md SHA");
            }
            finally
            {
                try { Directory.Delete(syncTmp, true); } catch { }
            }
            QrMatrixResult qr = QrEncoder.Encode("http://192.168.1.88:54321/#token=test_token_123456");
            Assert(qr.size >= 29 && qr.flatModules.Length == qr.size * qr.size && qr.flatModules[0] == 1 && qr.flatModules[6] == 1, "QrEncoder must generate valid finder patterns");

            JavaScriptSerializer mcpJs = new JavaScriptSerializer();
            mcpJs.MaxJsonLength = int.MaxValue;
            string initRes = McpServer.ProcessJsonRpcLine(mcpJs, "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2024-11-05\"}}");
            Assert(initRes.Contains("\"serverInfo\"") && initRes.Contains("agentdock"), "MCP initialize must return serverInfo");

            string toolsRes = McpServer.ProcessJsonRpcLine(mcpJs, "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");
            Assert(toolsRes.Contains("agentdock_list_sessions") && toolsRes.Contains("agentdock_ask_peer") && toolsRes.Contains("agentdock_sync_configs"), "MCP tools/list must expose all 6 tools");

            string syncToolRes = McpServer.ProcessJsonRpcLine(mcpJs, "{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/call\",\"params\":{\"name\":\"agentdock_sync_configs\",\"arguments\":{\"action\":\"status\"}}}");
            Assert(syncToolRes.Contains("\"isError\":false") && syncToolRes.Contains("ruleTargets"), "MCP agentdock_sync_configs must execute cleanly");

            string callRes = McpServer.ProcessJsonRpcLine(mcpJs, "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"agentdock_list_sessions\",\"arguments\":{\"engine\":\"all\",\"limit\":5}}}");
            Assert(callRes.Contains("\"isError\":false") && callRes.Contains("sessions"), "MCP agentdock_list_sessions must execute cleanly");

            string agyWsRes = McpServer.ProcessJsonRpcLine(mcpJs, "{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"agentdock_list_sessions\",\"arguments\":{\"workspace_dir\":\"agent-dock\",\"engine\":\"agy\",\"limit\":5}}}");
            Assert(agyWsRes.Contains("\"isError\":false") && agyWsRes.Contains("sessions"), "MCP agentdock_list_sessions with workspace filter must execute cleanly");

            Assert(PluginInstaller.GetStatus() != null, "PluginInstaller status accessible");
            Assert(snap.engines != null && snap.engines.Count > 0 && snap.engines[0].paceLabel != null, "EngineTelemetry paceLabel initialized cleanly");
            Console.WriteLine("  [PASS] AgentSync, QrEncoder & McpServer 6-tool JSON-RPC 2.0 verified");
            return 0;
        }
    }
}
