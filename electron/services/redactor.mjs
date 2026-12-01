// Local Secret & PII Firewall before any cross-pane relay, MCP handoff, or export

const SAFE_DOMAINS = new Set(['example.com', 'localhost', 'qbitai.com', 'openai.com', 'anthropic.com', 'github.com']);

export function redactText(raw = '') {
  if (!raw || typeof raw !== 'string') {
    return { text: '', count: 0 };
  }
  let count = 0;
  let text = raw;

  const replaceCounted = (regex, replacer) => {
    text = text.replace(regex, (...args) => {
      const res = typeof replacer === 'function' ? replacer(...args) : replacer;
      if (res !== args[0]) count++;
      return res;
    });
  };

  // Private PEM blocks
  replaceCounted(/-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z0-9 ]*PRIVATE KEY-----/g, '[REDACTED_PRIVATE_KEY]');

  // Common API Keys (OpenAI sk-*, Anthropic sk-ant-*, GitHub ghp_/github_pat_, Google AIza*, Slack xox*)
  replaceCounted(/\b(sk-[A-Za-z0-9_-]{16,}|gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{24,}|AIza[0-9A-Za-z_-]{30,}|xox[baprs]-[A-Za-z0-9-]{16,})\b/g, '[REDACTED_API_KEY]');

  // Bearer / JWT tokens
  replaceCounted(/\bBearer\s+[A-Za-z0-9._~+/=-]{16,}\b/gi, 'Bearer [REDACTED_TOKEN]');
  replaceCounted(/\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b/g, '[REDACTED_JWT]');

  // Database connection URIs with passwords
  replaceCounted(/\b((?:postgres|postgresql|mysql|mongodb(?:\+srv)?|redis|rediss):\/\/[^:\s/]+:)([^@\s]+)(@[^\s]+)/gi, '$1[REDACTED_DB_PASS]$3');

  // Personal emails (preserve safe fixture domains)
  replaceCounted(/\b([A-Za-z0-9._%+-]+)@([A-Za-z0-9.-]+\.[A-Za-z]{2,})\b/g, (full, user, domain) => {
    if (SAFE_DOMAINS.has(domain.toLowerCase())) return full;
    return '[REDACTED_EMAIL]';
  });

  // Mainland China mobile numbers
  replaceCounted(/(?<![0-9])(1[3-9][0-9]{9})(?![0-9])/g, '[REDACTED_PHONE]');

  return { text, count };
}
