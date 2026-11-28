using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AgentDock
{
    public static class Redactor
    {
        private struct Rule
        {
            public Regex Pattern;
            public string Replacement;
            public bool PreserveHost;

            public Rule(string pattern, string replacement, bool preserveHost)
            {
                Pattern = new Regex(pattern, RegexOptions.Compiled);
                Replacement = replacement;
                PreserveHost = preserveHost;
            }
        }

        private static readonly List<Rule> Rules = new List<Rule>
        {
            new Rule(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z0-9 ]*PRIVATE KEY-----", "[REDACTED_PRIVATE_KEY]", false),
            new Rule(@"\b(?:sk-proj-[A-Za-z0-9_-]{16,}|sk-ant-[A-Za-z0-9_-]{16,}|sk-[A-Za-z0-9_-]{20,})\b", "[REDACTED_API_KEY]", false),
            new Rule(@"\bAIza[0-9A-Za-z_-]{30,}\b", "[REDACTED_GOOGLE_KEY]", false),
            new Rule(@"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{20,}\b", "[REDACTED_GITHUB_TOKEN]", false),
            new Rule(@"\bgithub_pat_[A-Za-z0-9_]{30,}\b", "[REDACTED_GITHUB_PAT]", false),
            new Rule(@"\bAKIA[0-9A-Z]{16}\b", "[REDACTED_AWS_KEY]", false),
            new Rule(@"\b(?:xoxb|xoxp|xoxa|xoxr)-[0-9A-Za-z-]{12,}\b", "[REDACTED_SLACK_TOKEN]", false),
            new Rule(@"\bhf_[A-Za-z0-9]{20,}\b", "[REDACTED_HF_TOKEN]", false),
            new Rule(@"\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b", "[REDACTED_JWT]", false),
            new Rule(@"(?i)\bBearer\s+[A-Za-z0-9._~+/=-]{16,}", "Bearer [REDACTED_TOKEN]", false),
            new Rule(@"(?i)\b([a-z][a-z0-9+.-]*://[^:\s/@]+:)([^@\s/]{4,})(@[^/\s]+)", "$1[REDACTED_PASS]$3", false),
            new Rule(@"(?i)\b(API_KEY|SECRET_KEY|ACCESS_TOKEN|AUTH_TOKEN|OPENAI_API_KEY|ANTHROPIC_API_KEY|GEMINI_API_KEY|PASSWORD|DB_PASSWORD)\s*([:=])\s*[""']?([^\s""']{8,})[""']?", "$1$2[REDACTED_SECRET]", false),
            new Rule(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", "[REDACTED_EMAIL]", true),
            new Rule(@"(?<!\d)1[3-9]\d{9}(?!\d)", "[REDACTED_PHONE]", false)
        };

        public static RedactionResult Redact(string input)
        {
            RedactionResult res = new RedactionResult();
            if (string.IsNullOrEmpty(input))
            {
                res.text = input ?? "";
                res.count = 0;
                return res;
            }

            string current = input;
            int count = 0;
            for (int i = 0; i < Rules.Count; i++)
            {
                Rule r = Rules[i];
                current = r.Pattern.Replace(current, delegate(Match m)
                {
                    if (r.PreserveHost)
                    {
                        string val = m.Value.ToLowerInvariant();
                        if (val.EndsWith("@example.com") || val.EndsWith("@example.org") || val.EndsWith("@users.noreply.github.com"))
                        {
                            return m.Value;
                        }
                    }
                    count++;
                    if (r.Replacement.Contains("$1"))
                    {
                        return m.Result(r.Replacement);
                    }
                    return r.Replacement;
                });
            }

            res.text = current;
            res.count = count;
            return res;
        }
    }
}
