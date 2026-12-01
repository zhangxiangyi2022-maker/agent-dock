#!/usr/bin/env node
// Pure Node.js JSON-RPC 2.0 5-Tool MCP Server (<50ms cold start, zero PowerShell!)
import readline from 'node:readline';
import { loadSettings } from './services/settings-store.mjs';
import { collectSnapshot, buildSessionHandoffPack } from './services/telemetry-engine.mjs';
import { syncWorkspaceRules, askPeerCli } from './services/ecosystem-manager.mjs';

const TOOLS = [
  {
    name: 'agentdock_list_sessions',
    description: 'List local AI coding sessions across Claude Code, Codex, Antigravity, Gemini CLI, and DeepSeek.',
    inputSchema: {
      type: 'object',
      properties: {
        engine: { type: 'string', description: 'all | claude | codex | agy | gemini | deepseek' },
        query: { type: 'string', description: 'Optional keyword or workspace directory filter' },
        limit: { type: 'integer', description: 'Max sessions (default 12)' },
      },
    },
  },
  {
    name: 'agentdock_read_session_handoff',
    description: 'Compile a redacted Full-State Session Takeover Pack (milestones, touched files, git diff, context) for a session_id.',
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
    description: 'Check real-time 5h remaining quotas, time-baseline ticks, reset timers, and 14-day token ledger across all local AI engines.',
    inputSchema: { type: 'object', properties: {} },
  },
  {
    name: 'agentdock_sync_configs',
    description: 'Align AGENTS.md, CLAUDE.md, GEMINI.md, and .cursorrules in the specified workspace directory with automatic .bak backups.',
    inputSchema: {
      type: 'object',
      properties: {
        workspace_dir: { type: 'string', description: 'Absolute path to project workspace directory' },
      },
      required: ['workspace_dir'],
    },
  },
  {
    name: 'agentdock_ask_peer',
    description: 'Consult a peer local CLI agent (codex | claude | gemini) in non-destructive mode for a second architectural/review opinion.',
    inputSchema: {
      type: 'object',
      properties: {
        peer: { type: 'string', description: 'codex | claude | gemini' },
        prompt: { type: 'string', description: 'Redacted question or review request' },
        cwd: { type: 'string', description: 'Optional workspace directory' },
      },
      required: ['peer', 'prompt'],
    },
  },
];

async function handleRpc(req) {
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
    let out = '';

    if (name === 'agentdock_list_sessions') {
      const snap = collectSnapshot(settings);
      const eng = (args.engine || 'all').toLowerCase();
      const q = (args.query || '').toLowerCase();
      const lim = Number(args.limit || 12);
      const list = snap.sessions
        .filter((s) => (eng === 'all' || s.engine === eng) && (!q || s.title.toLowerCase().includes(q) || s.cwd.toLowerCase().includes(q)))
        .slice(0, lim);
      out = JSON.stringify({ count: list.length, sessions: list });
    } else if (name === 'agentdock_read_session_handoff') {
      const snap = collectSnapshot(settings);
      out = buildSessionHandoffPack(snap, args.session_id, args.goal || '').text;
    } else if (name === 'agentdock_check_quotas') {
      const snap = collectSnapshot(settings);
      out = JSON.stringify({ engines: snap.engines, ledger: snap.ledger });
    } else if (name === 'agentdock_sync_configs') {
      out = JSON.stringify(syncWorkspaceRules(args.workspace_dir || settings.workspaceDir));
    } else if (name === 'agentdock_ask_peer') {
      const res = await askPeerCli({ peer: args.peer, prompt: args.prompt, cwd: args.cwd || settings.workspaceDir });
      out = res.output;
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
rl.on('line', async (line) => {
  const clean = line.replace(/^\uFEFF/, '').trim();
  if (!clean) return;
  try {
    const res = await handleRpc(JSON.parse(clean));
    if (res) process.stdout.write(JSON.stringify(res) + '\n');
  } catch (e) {
    process.stdout.write(JSON.stringify({ jsonrpc: '2.0', id: null, error: { code: -32700, message: e.message } }) + '\n');
  }
});
