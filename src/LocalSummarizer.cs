using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace AgentDock
{
    // On-demand AI Session Summarizer:
    // 1. Tries local offline Ollama model (http://127.0.0.1:11434, e.g. qwen2.5:3b / deepseek-r1 / llama3) — 100% local & free!
    // 2. Falls back to configured DeepSeek API (deepseek-chat) if available.
    // Never runs in the background — strictly invoked only when the user clicks "AI 智能浓缩".
    public static class LocalSummarizer
    {
        private const string SystemPrompt =
            "你是一个资深软件架构师交接助手。请把用户提供的跨 AI 会话现场浓缩为一份高密度、可直接让下一个 AI 工具立刻接手写代码的《工程接管简报》。" +
            "严格输出以下 4 节 Markdown（不要任何寒暄）：\n" +
            "1. **核心任务与当前进度**：一句话讲清最初目标及目前完成了百分之多少；\n" +
            "2. **关键设计约束与踩坑结论**：列出用户强调过的要求、已排除的错误方案；\n" +
            "3. **已改动/关联文件现场**：保留准确文件路径与关键改动点；\n" +
            "4. **接手后第一步精确行动**：告诉下一个 AI 立刻打开哪个文件、执行什么操作。";

        public static bool TrySummarize(string rawTakeoverPack, AppSettings settings, out string distilledMarkdown, out string statusMessage)
        {
            distilledMarkdown = "";
            statusMessage = "";

            string safeInput = Redactor.Redact(rawTakeoverPack ?? "").text;
            if (safeInput.Length > 26000)
            {
                safeInput = safeInput.Substring(0, 26000) + "\n...[后略]";
            }

            AppSettings eff = settings ?? SettingsStore.Load();

            // 1. Try Local Offline Ollama first
            string ollamaBase = string.IsNullOrEmpty(eff.ollamaEndpoint) ? "http://127.0.0.1:11434" : eff.ollamaEndpoint.TrimEnd('/');
            string localModel = DetectBestOllamaModel(ollamaBase);
            if (!string.IsNullOrEmpty(localModel))
            {
                string summary;
                string err;
                if (CallOllamaGenerate(ollamaBase, localModel, safeInput, out summary, out err))
                {
                    distilledMarkdown = "# AgentDock 本地小模型智能浓缩接管单 (`Ollama · " + localModel + "`)\n\n"
                        + Redactor.Redact(summary).text
                        + "\n\n---\n> *以上摘要由本机离线模型 `" + localModel + "` 自动提炼并完成本地隐私脱敏，请直接核对源码无缝接手。*";
                    statusMessage = "已通过本机模型 " + localModel + " 完成离线智能浓缩！";
                    return true;
                }
            }

            // 2. Fallback to DeepSeek API if user configured a key
            string modeNote;
            string dsKey = SettingsStore.GetEffectiveDeepSeekKey(eff, out modeNote);
            if (!string.IsNullOrEmpty(dsKey))
            {
                string dsOut;
                string dsErr;
                if (CallDeepSeekChat(dsKey, safeInput, out dsOut, out dsErr))
                {
                    distilledMarkdown = "# AgentDock AI 智能浓缩接管单 (`DeepSeek-V3`)\n\n"
                        + Redactor.Redact(dsOut).text
                        + "\n\n---\n> *以上摘要已自动脱敏，请直接核对当前工作区代码无缝接手。*";
                    statusMessage = "已通过 DeepSeek-V3 完成秒级智能浓缩！";
                    return true;
                }
                statusMessage = "AI 浓缩调用失败: " + dsErr;
                return false;
            }

            statusMessage = "未检测到本机 Ollama 服务（安装 Ollama 后运行 ollama run qwen2.5:3b 即可免费离线浓缩，或在设置填入 DeepSeek Key）";
            return false;
        }

        private static string DetectBestOllamaModel(string baseUrl)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(baseUrl + "/api/tags");
                req.Method = "GET";
                req.Timeout = 1200;
                req.ReadWriteTimeout = 1200;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    Dictionary<string, object> root = js.Deserialize<Dictionary<string, object>>(json);
                    if (root == null || !root.ContainsKey("models")) return null;

                    ArrayList arr = root["models"] as ArrayList;
                    object[] objArr = root["models"] as object[];
                    List<string> names = new List<string>();
                    if (arr != null)
                    {
                        for (int i = 0; i < arr.Count; i++)
                        {
                            Dictionary<string, object> m = arr[i] as Dictionary<string, object>;
                            if (m != null && m.ContainsKey("name") && m["name"] != null) names.Add(m["name"].ToString());
                        }
                    }
                    else if (objArr != null)
                    {
                        for (int i = 0; i < objArr.Length; i++)
                        {
                            Dictionary<string, object> m = objArr[i] as Dictionary<string, object>;
                            if (m != null && m.ContainsKey("name") && m["name"] != null) names.Add(m["name"].ToString());
                        }
                    }

                    if (names.Count == 0) return null;
                    string[] preferred = new string[] { "qwen2.5", "qwen3", "deepseek", "llama3", "gemma", "phi" };
                    for (int p = 0; p < preferred.Length; p++)
                    {
                        for (int i = 0; i < names.Count; i++)
                        {
                            if (names[i].IndexOf(preferred[p], StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                return names[i];
                            }
                        }
                    }
                    return names[0];
                }
            }
            catch
            {
                return null;
            }
        }

        private static bool CallOllamaGenerate(string baseUrl, string model, string contextPack, out string result, out string error)
        {
            result = "";
            error = "";
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                string payload = js.Serialize(new Dictionary<string, object>
                {
                    { "model", model },
                    { "system", SystemPrompt },
                    { "prompt", contextPack },
                    { "stream", false }
                });

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(baseUrl + "/api/generate");
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Timeout = 25000;
                req.ReadWriteTimeout = 25000;
                byte[] bodyBytes = Encoding.UTF8.GetBytes(payload);
                req.ContentLength = bodyBytes.Length;
                using (Stream s = req.GetRequestStream())
                {
                    s.Write(bodyBytes, 0, bodyBytes.Length);
                }
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    Dictionary<string, object> data = js.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                    if (data != null && data.ContainsKey("response") && data["response"] != null)
                    {
                        result = data["response"].ToString().Trim();
                        return !string.IsNullOrEmpty(result);
                    }
                }
                error = "Ollama 返回为空";
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool CallDeepSeekChat(string apiKey, string contextPack, out string result, out string error)
        {
            result = "";
            error = "";
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                object[] messages = new object[]
                {
                    new Dictionary<string, object> { { "role", "system" }, { "content", SystemPrompt } },
                    new Dictionary<string, object> { { "role", "user" }, { "content", contextPack } }
                };
                string payload = js.Serialize(new Dictionary<string, object>
                {
                    { "model", "deepseek-chat" },
                    { "messages", messages },
                    { "temperature", 0.2 },
                    { "max_tokens", 1400 }
                });

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.deepseek.com/chat/completions");
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Headers.Add("Authorization", "Bearer " + apiKey);
                req.Timeout = 25000;
                req.ReadWriteTimeout = 25000;
                byte[] bodyBytes = Encoding.UTF8.GetBytes(payload);
                req.ContentLength = bodyBytes.Length;
                using (Stream s = req.GetRequestStream())
                {
                    s.Write(bodyBytes, 0, bodyBytes.Length);
                }
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    Dictionary<string, object> data = js.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                    if (data != null && data.ContainsKey("choices"))
                    {
                        ArrayList choices = data["choices"] as ArrayList;
                        object[] choicesArr = data["choices"] as object[];
                        Dictionary<string, object> first = null;
                        if (choices != null && choices.Count > 0) first = choices[0] as Dictionary<string, object>;
                        else if (choicesArr != null && choicesArr.Length > 0) first = choicesArr[0] as Dictionary<string, object>;
                        if (first != null && first.ContainsKey("message"))
                        {
                            Dictionary<string, object> msg = first["message"] as Dictionary<string, object>;
                            if (msg != null && msg.ContainsKey("content") && msg["content"] != null)
                            {
                                result = msg["content"].ToString().Trim();
                                return !string.IsNullOrEmpty(result);
                            }
                        }
                    }
                }
                error = "DeepSeek 响应解析失败";
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
