import React, { useEffect, useState } from 'react';
import { Copy, FolderGit2 } from 'lucide-react';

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
      showToast(res?.message || '已完成安装');
    } finally {
      setBusyInstall(false);
    }
  };

  const handleSyncRules = async () => {
    const res = await window.agentdock?.syncRules?.(settings?.workspaceDir || '');
    showToast(res?.message || '已完成规则同步');
  };

  const handleOllamaSummarize = async () => {
    if (!handoffPreview) return;
    setBusyOllama(true);
    try {
      const res = await window.agentdock?.summarizeHandoff?.(handoffPreview, '');
      if (res?.ok && res.summary) {
        setHandoffPreview(`# 浓缩摘要 (${res.model})\n\n${res.summary}\n\n---\n\n${handoffPreview}`);
      }
      showToast(res?.message || '已完成浓缩');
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
    showToast('已保存设置');
  };

  const budgetRows = [
    { id: 'claude', label: 'Claude 5h' },
    { id: 'codex', label: 'Codex 5h' },
    { id: 'agy', label: 'Antigravity 5h' },
    { id: 'gemini', label: 'Gemini 5h' },
    { id: 'deepseek', label: 'DeepSeek 5h' },
  ];

  return (
    <div className="flex-1 overflow-y-auto">
      <div className="max-w-4xl mx-auto px-8 py-7 flex flex-col gap-8">
        {/* Section 1: 1-Click MCP & Rules Sync */}
        <section className="grid grid-cols-1 md:grid-cols-2 gap-8">
          <div className="flex flex-col justify-between gap-3">
            <div>
              <span className="text-[13px] font-semibold">跨端接管插件 (/agentdock)</span>
              <p style={{ color: 'var(--fg-secondary)' }} className="text-xs mt-1 leading-relaxed">
                一键注册至 Claude Code、Codex、Cursor、Gemini 与 Antigravity。
              </p>
            </div>
            <div>
              <button
                onClick={handleInstallMcp}
                disabled={busyInstall}
                style={{ background: 'var(--btn-ink-bg)', color: 'var(--btn-ink-fg)' }}
                className="px-3.5 py-1.5 rounded-md text-xs font-medium hover:opacity-90 transition cursor-pointer"
              >
                一键安装至本机工具
              </button>
            </div>
          </div>

          <div className="flex flex-col justify-between gap-3">
            <div>
              <span className="text-[13px] font-semibold">工程规则对齐</span>
              <p style={{ color: 'var(--fg-secondary)' }} className="text-xs mt-1 leading-relaxed">
                双向同步目录内的 AGENTS.md、CLAUDE.md、GEMINI.md 与 .cursorrules。
              </p>
            </div>
            <div className="flex items-center gap-2">
              <button
                onClick={onPickWorkspace}
                style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
                className="px-2.5 py-1.5 rounded-md border text-xs font-mono flex items-center gap-1.5 truncate max-w-[200px] cursor-pointer"
              >
                <FolderGit2 className="w-3.5 h-3.5 shrink-0 opacity-70" />
                <span className="truncate">{settings?.workspaceDir?.split(/[\\/]/).pop() || '选择目录'}</span>
              </button>
              <button
                onClick={handleSyncRules}
                style={{ background: 'var(--bg-pill)', color: 'var(--fg-primary)' }}
                className="px-3 py-1.5 rounded-md text-xs font-medium hover:opacity-80 cursor-pointer shrink-0"
              >
                同步规则
              </button>
            </div>
          </div>
        </section>

        <hr style={{ borderColor: 'var(--border-subtle)' }} className="border-0 border-t" />

        {/* Section 2: Session Handoff Preview */}
        <section className="flex flex-col gap-3">
          <div className="flex items-center justify-between gap-3 flex-wrap">
            <span className="text-[13px] font-semibold">会话交接单</span>

            <div className="flex items-center gap-2">
              <select
                value={selectedSessionId}
                onChange={(e) => setSelectedSessionId(e.target.value)}
                style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
                className="h-8 px-2.5 rounded-md border text-xs max-w-[260px] truncate outline-none"
              >
                {sessions.map((s) => {
                  const cleanTitle = String(s.title || '').replace(/\s+/g, ' ').trim();
                  const shortTitle = cleanTitle.length > 26 ? `${cleanTitle.slice(0, 26)}…` : cleanTitle;
                  return (
                    <option key={s.id} value={s.id} className="bg-stone-900 text-stone-100">
                      [{s.engine.toUpperCase()}] {shortTitle}
                    </option>
                  );
                })}
              </select>

              <button
                onClick={handleOllamaSummarize}
                disabled={busyOllama || !handoffPreview}
                style={{ background: 'var(--bg-pill)', color: 'var(--fg-primary)' }}
                className="px-2.5 py-1.5 rounded-md text-xs font-medium hover:opacity-80 disabled:opacity-40 cursor-pointer"
              >
                {busyOllama ? '浓缩中...' : '离线浓缩'}
              </button>

              <button
                onClick={async () => {
                  await window.agentdock?.copyText?.(handoffPreview);
                  showToast('已复制接管单');
                }}
                style={{ background: 'var(--btn-ink-bg)', color: 'var(--btn-ink-fg)' }}
                className="px-3 py-1.5 rounded-md text-xs font-medium flex items-center gap-1.5 hover:opacity-90 cursor-pointer"
              >
                <Copy className="w-3 h-3" />
                复制
              </button>
            </div>
          </div>

          <textarea
            value={handoffPreview}
            onChange={(e) => setHandoffPreview(e.target.value)}
            rows={6}
            style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
            className="w-full p-3.5 rounded-lg border text-xs font-mono leading-relaxed outline-none resize-y"
            placeholder="选择会话后自动生成脱敏接管单..."
          />
        </section>

        <hr style={{ borderColor: 'var(--border-subtle)' }} className="border-0 border-t" />

        {/* Section 3: Engine Keys & 5h Budgets */}
        <section className="flex flex-col gap-4 pb-4">
          <div className="flex items-center justify-between">
            <span className="text-[13px] font-semibold">密钥与额度校准</span>
            <button
              onClick={handleSaveEngineConfig}
              style={{ background: 'var(--btn-ink-bg)', color: 'var(--btn-ink-fg)' }}
              className="px-3.5 py-1.5 rounded-md text-xs font-medium hover:opacity-90 cursor-pointer"
            >
              保存
            </button>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-4 text-xs">
            <label className="flex flex-col gap-1.5">
              <span style={{ color: 'var(--fg-secondary)' }}>DeepSeek API Key（可选）</span>
              <input
                type="password"
                value={dsKey}
                onChange={(e) => setDsKey(e.target.value)}
                placeholder="sk-..."
                style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
                className="h-9 px-3 rounded-md border font-mono outline-none"
              />
            </label>
            <label className="flex flex-col gap-1.5">
              <span style={{ color: 'var(--fg-secondary)' }}>DeepSeek 模型</span>
              <input
                type="text"
                value={dsModel}
                onChange={(e) => setDsModel(e.target.value)}
                placeholder="deepseek-chat"
                style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
                className="h-9 px-3 rounded-md border font-mono outline-none"
              />
            </label>
          </div>

          <div className="grid grid-cols-2 md:grid-cols-5 gap-3 text-xs">
            {budgetRows.map((row) => (
              <label key={row.id} className="flex flex-col gap-1.5">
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
                  style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)', color: 'var(--fg-primary)' }}
                  className="h-8 px-2.5 rounded-md border font-mono outline-none"
                />
              </label>
            ))}
          </div>
        </section>
      </div>
    </div>
  );
}
