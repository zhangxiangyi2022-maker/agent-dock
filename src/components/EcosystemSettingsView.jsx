import React, { useEffect, useState } from 'react';
import {
  PlugZap,
  RefreshCcw,
  Sparkles,
  Copy,
  KeyRound,
  Gauge,
  FolderGit2,
  CheckCircle2,
} from 'lucide-react';

export default function EcosystemSettingsView({
  snapshot,
  settings,
  onUpdateSettings,
  onPickWorkspace,
  showToast,
}) {
  const sessions = snapshot?.sessions || [];
  const [selectedSessionId, setSelectedSessionId] = useState(sessions[0]?.id || '');
  const [handoffPreview, setHandoffPreview] = useState('');
  const [busyOllama, setBusyOllama] = useState(false);
  const [busyInstall, setBusyInstall] = useState(false);

  const [dsKey, setDsKey] = useState(settings?.deepseekApiKey || '');
  const [dsModel, setDsModel] = useState(settings?.deepseekModel || 'deepseek-chat');
  const [budgets, setBudgets] = useState(settings?.budgets5h || {});

  useEffect(() => {
    setDsKey(settings?.deepseekApiKey || '');
    setDsModel(settings?.deepseekModel || 'deepseek-chat');
    setBudgets(settings?.budgets5h || {});
  }, [settings?.deepseekApiKey, settings?.deepseekModel, settings?.budgets5h]);

  useEffect(() => {
    if (!selectedSessionId && sessions[0]?.id) {
      setSelectedSessionId(sessions[0].id);
    }
  }, [sessions, selectedSessionId]);

  useEffect(() => {
    let cancelled = false;
    if (!selectedSessionId) return;
    window.agentdock?.buildHandoff?.(selectedSessionId, '').then((res) => {
      if (!cancelled && res?.text) setHandoffPreview(res.text);
    });
    return () => {
      cancelled = true;
    };
  }, [selectedSessionId]);

  const handleInstallMcp = async () => {
    setBusyInstall(true);
    try {
      const res = await window.agentdock?.installMcp?.();
      showToast(res?.message || '已完成 MCP 与技能安装');
    } finally {
      setBusyInstall(false);
    }
  };

  const handleSyncRules = async () => {
    const res = await window.agentdock?.syncRules?.(settings?.workspaceDir || '');
    showToast(res?.message || '已执行规则同步');
  };

  const handleOllamaSummarize = async () => {
    if (!handoffPreview) return;
    setBusyOllama(true);
    try {
      const res = await window.agentdock?.summarizeHandoff?.(handoffPreview, '');
      if (res?.ok && res.summary) {
        setHandoffPreview(`# ✨ 本机离线 Ollama (${res.model}) 架构浓缩简报\n\n${res.summary}\n\n---\n\n${handoffPreview}`);
      }
      showToast(res?.message || '已完成浓缩尝试');
    } finally {
      setBusyOllama(false);
    }
  };

  const handleSaveEngineConfig = async () => {
    await onUpdateSettings({
      deepseekApiKey: dsKey.trim(),
      deepseekModel: dsModel.trim() || 'deepseek-chat',
      budgets5h: budgets,
    });
    showToast('已保存 DeepSeek 终端配置与 5h 额度预算校准');
  };

  const budgetRows = [
    { id: 'claude', label: 'Claude Code 5h 预算' },
    { id: 'codex', label: 'Codex / GPT 5h 预算' },
    { id: 'agy', label: 'Antigravity 5h 预算' },
    { id: 'gemini', label: 'Gemini CLI 5h 预算' },
    { id: 'deepseek', label: 'DeepSeek 5h 预算' },
  ];

  return (
    <div className="flex-1 overflow-y-auto p-5 flex flex-col gap-5">
      {/* Row 1: 1-Click MCP & Skill Installer + AgentSync Rules Alignment */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <div
          style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
          className="rounded-2xl border p-4 flex flex-col justify-between gap-3"
        >
          <div>
            <div className="flex items-center gap-2">
              <PlugZap className="w-4 h-4 text-blue-500" />
              <span className="text-sm font-bold">一键注册 /agentdock 技能 & 5 工具 MCP 服务</span>
            </div>
            <p style={{ color: 'var(--fg-secondary)' }} className="text-xs mt-1.5 leading-relaxed">
              自动将纯 Node.js 极速 MCP 服务（<code className="font-mono">list_sessions</code>、<code className="font-mono">read_session_handoff</code>、<code className="font-mono">check_quotas</code>、<code className="font-mono">sync_configs</code>、<code className="font-mono">ask_peer</code>）与 <code className="font-mono">/agentdock</code> 斜杠技能注册进 <strong>Claude Code、Codex、Cursor、Gemini CLI 与 Antigravity</strong>（写入前自动生成 <code className="font-mono">.agentdock.bak</code> 备份）。
            </p>
          </div>
          <div className="flex items-center justify-between gap-2 pt-1">
            <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-mono">
              冷启动 &lt;50ms · 零仓库入侵
            </span>
            <button
              onClick={handleInstallMcp}
              disabled={busyInstall}
              className="px-4 py-1.5 rounded-xl bg-blue-600 text-white text-xs font-semibold flex items-center gap-1.5 hover:bg-blue-500 transition cursor-pointer"
            >
              <CheckCircle2 className="w-3.5 h-3.5" />
              一键装入 5 大宿主工具
            </button>
          </div>
        </div>

        <div
          style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
          className="rounded-2xl border p-4 flex flex-col justify-between gap-3"
        >
          <div>
            <div className="flex items-center gap-2">
              <RefreshCcw className="w-4 h-4 text-emerald-500" />
              <span className="text-sm font-bold">AgentSync 工作区规则一键四端对齐</span>
            </div>
            <p style={{ color: 'var(--fg-secondary)' }} className="text-xs mt-1.5 leading-relaxed">
              以当前工程目录下最新修改的规则文件为基准，自动将 <strong>AGENTS.md ↔ CLAUDE.md ↔ GEMINI.md ↔ .cursorrules</strong> 双向同步一致，改一次规矩四家 Agent 同时生效。
            </p>
          </div>
          <div className="flex items-center justify-between gap-2 pt-1">
            <button
              onClick={onPickWorkspace}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
              className="px-2.5 py-1 rounded-xl border text-[11px] font-mono flex items-center gap-1.5 truncate max-w-[260px] cursor-pointer"
            >
              <FolderGit2 className="w-3.5 h-3.5 text-blue-500 shrink-0" />
              <span className="truncate">{settings?.workspaceDir || '选择工作目录'}</span>
            </button>
            <button
              onClick={handleSyncRules}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-strong)', color: 'var(--fg-primary)' }}
              className="px-3.5 py-1.5 rounded-xl border text-xs font-semibold flex items-center gap-1.5 hover:opacity-85 cursor-pointer shrink-0"
            >
              <RefreshCcw className="w-3.5 h-3.5 text-emerald-500" />
              立即对齐四端规则
            </button>
          </div>
        </div>
      </div>

      {/* Row 2: Live Session Handoff Inspector + Offline Ollama Summarizer */}
      <div
        style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
        className="rounded-2xl border p-4 flex flex-col gap-3"
      >
        <div className="flex items-center justify-between gap-3 flex-wrap">
          <div className="flex items-center gap-2">
            <Sparkles className="w-4 h-4 text-amber-500" />
            <span className="text-sm font-bold">跨端接管单透视 & 本机离线 Ollama 一键浓缩</span>
          </div>

          <div className="flex items-center gap-2 flex-wrap">
            <select
              value={selectedSessionId}
              onChange={(e) => setSelectedSessionId(e.target.value)}
              style={{ background: 'var(--bg-canvas)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
              className="h-8 px-2.5 rounded-xl border text-xs max-w-[280px] truncate outline-none"
            >
              {sessions.map((s) => {
                const cleanTitle = String(s.title || '').replace(/\s+/g, ' ').trim();
                const shortTitle = cleanTitle.length > 26 ? `${cleanTitle.slice(0, 26)}…` : cleanTitle;
                return (
                  <option key={s.id} value={s.id} className="bg-zinc-900 text-zinc-100">
                    [{s.engine.toUpperCase()}] {shortTitle}
                  </option>
                );
              })}
            </select>

            <button
              onClick={handleOllamaSummarize}
              disabled={busyOllama || !handoffPreview}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-strong)' }}
              className="px-3 py-1.5 rounded-xl border text-xs font-semibold flex items-center gap-1.5 hover:opacity-85 disabled:opacity-40 cursor-pointer"
              title="连接 127.0.0.1:11434 本机免费小模型压缩长上下文"
            >
              <Sparkles className="w-3.5 h-3.5 text-amber-500" />
              {busyOllama ? '浓缩中...' : '✨ AI 离线浓缩'}
            </button>

            <button
              onClick={async () => {
                await window.agentdock?.copyText?.(handoffPreview);
                showToast('已复制脱敏接管单至剪贴板');
              }}
              className="px-3 py-1.5 rounded-xl bg-blue-600 text-white text-xs font-semibold flex items-center gap-1.5 hover:bg-blue-500 cursor-pointer"
            >
              <Copy className="w-3.5 h-3.5" />
              复制接管单
            </button>
          </div>
        </div>

        <textarea
          value={handoffPreview}
          onChange={(e) => setHandoffPreview(e.target.value)}
          rows={7}
          style={{ background: 'var(--bg-canvas)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
          className="w-full p-3 rounded-xl border text-xs font-mono leading-relaxed outline-none resize-y"
          placeholder="选择任意本地会话后自动生成脱敏接管单..."
        />
      </div>

      {/* Row 3: DeepSeek Compatible Terminal Config & 5h Budget Calibration */}
      <div
        style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
        className="rounded-2xl border p-4 flex flex-col gap-4"
      >
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <Gauge className="w-4 h-4 text-cyan-400" />
            <span className="text-sm font-bold">DeepSeek 终端直连与 5h 滚动窗口额度校准</span>
          </div>
          <button
            onClick={handleSaveEngineConfig}
            className="px-4 py-1.5 rounded-xl bg-blue-600 text-white text-xs font-semibold hover:bg-blue-500 cursor-pointer"
          >
            保存配置
          </button>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-3 text-xs">
          <label className="flex flex-col gap-1">
            <span style={{ color: 'var(--fg-secondary)' }} className="flex items-center gap-1">
              <KeyRound className="w-3 h-3" />
              DeepSeek API Key（留空则走系统环境变量，仅存本机本地配置）
            </span>
            <input
              type="password"
              value={dsKey}
              onChange={(e) => setDsKey(e.target.value)}
              placeholder="sk-..."
              style={{ background: 'var(--bg-canvas)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
              className="h-9 px-3 rounded-xl border font-mono outline-none"
            />
          </label>
          <label className="flex flex-col gap-1">
            <span style={{ color: 'var(--fg-secondary)' }}>DeepSeek 默认模型名</span>
            <input
              type="text"
              value={dsModel}
              onChange={(e) => setDsModel(e.target.value)}
              placeholder="deepseek-chat / deepseek-reasoner"
              style={{ background: 'var(--bg-canvas)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
              className="h-9 px-3 rounded-xl border font-mono outline-none"
            />
          </label>
        </div>

        <div className="grid grid-cols-2 md:grid-cols-5 gap-3 text-xs">
          {budgetRows.map((row) => (
            <label key={row.id} className="flex flex-col gap-1">
              <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] truncate">
                {row.label}
              </span>
              <input
                type="number"
                step="100000"
                min="100000"
                value={budgets[row.id] ?? 1000000}
                onChange={(e) =>
                  setBudgets((prev) => ({ ...prev, [row.id]: Math.max(50000, Number(e.target.value) || 1000000) }))
                }
                style={{ background: 'var(--bg-canvas)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
                className="h-8 px-2.5 rounded-xl border font-mono outline-none"
              />
            </label>
          ))}
        </div>
      </div>
    </div>
  );
}
