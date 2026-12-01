#!/usr/bin/env node
// Pure Node.js JSON-RPC 2.0 MCP Server (<50ms cold start, zero PowerShell!)
import readline from 'node:readline';
import { loadSettings } from './services/settings-store.mjs';
import { collectSnapshot, buildSessionHandoffPack } from './services/telemetry-engine.mjs';

const TOOLS = [
  {
    name: 'agentdock_list_sessions',
    description: 'List local AI coding sessions across Claude Code, Codex, Antigravity, Gemini CLI, and DeepSeek.',
    inputSchema: {
      type: 'object',
      properties: {
        engine: { type: 'string', description: 'all | claude | codex | agy | gemini | deepseek' },
        query: { type: 'string', description: 'Optional keyword filter' },
        limit: { type: 'integer', description: 'Max sessions (default 12)' },
      },
    },
  },
  {
    name: 'agentdock_read_session_handoff',
    description: 'Compile a redacted Full-State Session Takeover Pack for a given session_id.',
    inputSchema: {
      type: 'object',
      properties: {
        session_id: { type: 'string', description: 'Exact session ID' },
        goal: { type: 'string', description: 'Optional follow-up instruction' },
      },
      required: ['session_id'],
    },
  },
  {
    name: 'agentdock_check_quotas',
    description: 'Check real-time 5h remaining quotas, reset timers, and 14-day token ledger across all local AI engines.',
    inputSchema: { type: 'object', properties: {} },
  },
];

function handleRpc(req) {
  if (!req || typeof req !== 'object') return null;
  const { id, method, params } = req;
  if (id === undefined && String(method || '').startsWith('notifications/')) return null;

  if (method === 'initialize') {
    return {
      jsonrpc: '2.0',
      id,
      result: {
        protocolVersion: params?.protocolVersion || '2024-11-05',
        capabilities: { tools: {} },
        serverInfo: { name: 'agentdock', version: '2.0.0' },
      },
    };
  }
  if (method === 'ping') {
    return { jsonrpc: '2.0', id, result: {} };
  }
  if (method === 'tools/list') {
    return { jsonrpc: '2.0', id, result: { tools: TOOLS } };
  }
  if (method === 'tools/call') {
    const name = params?.name || '';
    const args = params?.arguments || {};
    const settings = loadSettings();
    const snap = collectSnapshot(settings);
    let out = '';

    if (name === 'agentdock_list_sessions') {
      const eng = (args.engine || 'all').toLowerCase();
      const q = (args.query || '').toLowerCase();
      const lim = Number(args.limit || 12);
      const list = snap.sessions
        .filter((s) => (eng === 'all' || s.engine === eng) && (!q || s.title.toLowerCase().includes(q) || s.cwd.toLowerCase().includes(q)))
        .slice(0, lim);
      out = JSON.stringify({ count: list.length, sessions: list });
    } else if (name === 'agentdock_read_session_handoff') {
      out = buildSessionHandoffPack(snap, args.session_id, args.goal || '').text;
    } else if (name === 'agentdock_check_quotas') {
      out = JSON.stringify({ engines: snap.engines, ledger: snap.ledger });
    } else {
      out = `Unknown tool: ${name}`;
    }

    return {
      jsonrpc: '2.0',
      id,
      result: { content: [{ type: 'text', text: out }], isError: false },
    };
  }

  return { jsonrpc: '2.0', id, error: { code: -32601, message: `Method not found: ${method}` } };
}

const rl = readline.createInterface({ input: process.stdin, crlfDelay: Infinity });
rl.on('line', (line) => {
  const clean = line.replace(/^\uFEFF/, '').trim();
  if (!clean) return;
  try {
    const res = handleRpc(JSON.parse(clean));
    if (res) process.stdout.write(JSON.stringify(res) + '\n');
  } catch (e) {
    process.stdout.write(JSON.stringify({ jsonrpc: '2.0', id: null, error: { code: -32700, message: e.message } }) + '\n');
  }
});
