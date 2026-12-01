import React, { useEffect, useState } from 'react';
import { Sparkles, Copy, ChevronUp, X, Zap, ArrowRight } from 'lucide-react';

function fmtTokens(n) {
  const v = Number(n || 0);
  if (v <= 0) return '0';
  if (v >= 1e9) return `${(v / 1e9).toFixed(2)}B`;
  if (v >= 1e6) return `${(v / 1e6).toFixed(2)}M`;
  if (v >= 1e3) return `${(v / 1e3).toFixed(1)}K`;
  return String(v);
}

export default function DynamicIsland({ snapshot, settings, onToggleTheme }) {
  const [expanded, setExpanded] = useState(false);
  const [showIdle, setShowIdle] = useState(false);
  const [copied, setCopied] = useState(false);

  const isFrosted = settings?.theme === 'frosted';
  const allEngines = snapshot?.engines || [];
  const activeEngines = allEngines.filter((e) => e.isActive);
  const hiddenCount = Math.max(0, allEngines.length - activeEngines.length);
  const visibleEngines = showIdle
    ? allEngines.filter((e) => e.available)
    : activeEngines;

  const hotEng = activeEngines.find((e) => e.remainingPercent <= 18);
  const coolBest = allEngines
    .filter((e) => e.available && e.remainingPercent >= 50 && (!hotEng || e.id !== hotEng.id))
    .sort((a, b) => b.remainingPercent - a.remainingPercent)[0];

  const changeExpanded = (next) => {
    setExpanded(next);
    window.agentdock?.setIslandExpanded?.(next);
  };

  useEffect(() => {
    window.__forceIslandExpand = (val) => setExpanded(Boolean(val));
    const off = window.agentdock?.onIslandCollapse?.(() => setExpanded(false));
    return () => off && off();
  }, []);

  const handleCopyReport = async () => {
    const sessId = snapshot?.sessions?.[0]?.id || '';
    const res = await window.agentdock?.buildHandoff?.(sessId, '');
    if (res?.text) {
      await window.agentdock?.copyText?.(res.text);
      setCopied(true);
      setTimeout(() => setCopied(false), 1600);
    }
  };

  const openMain = (tab = 'console') => {
    setExpanded(false);
    window.agentdock?.openMainFromIsland?.(tab);
  };

  if (!expanded) {
    return (
      <div className="w-full h-full flex items-center justify-center px-2 py-1.5">
        <div
          style={{
            background: 'var(--bg-island)',
            borderColor: 'var(--border-strong)',
            color: 'var(--fg-primary)',
          }}
          className="drag-region h-11 px-3.5 rounded-full border shadow-lg backdrop-blur-xl flex items-center gap-2.5 transition-all duration-200"
        >
          <img
            src="./icon.png"
            alt="AgentDock"
            className="w-4 h-4 rounded-sm shrink-0"
            onError={(e) => {
              e.currentTarget.style.display = 'none';
            }}
          />

          {visibleEngines.length === 0 ? (
            <button
              onClick={() => changeExpanded(true)}
              style={{ color: 'var(--fg-secondary)' }}
              className="no-drag text-xs font-medium hover:opacity-80 cursor-pointer"
            >
              模型待命 · 无活跃消耗
            </button>
          ) : (
            <div className="no-drag flex items-center gap-2">
              {visibleEngines.slice(0, 4).map((eng) => {
                const warn = eng.remainingPercent <= 20;
                return (
                  <button
                    key={eng.id}
                    onClick={() => changeExpanded(true)}
                    className="flex items-center gap-1.5 px-1.5 py-0.5 rounded-full hover:bg-black/5 dark:hover:bg-white/5 transition cursor-pointer"
                    title={`${eng.name} · 剩余 ${eng.remainingPercent}%`}
                  >
                    <span
                      className={`w-1.5 h-1.5 rounded-full ${
                        warn ? 'bg-amber-500' : eng.isRunning ? 'bg-emerald-500' : 'bg-slate-400'
                      }`}
                    />
                    <span className="text-xs font-semibold tracking-tight">
                      {eng.id === 'deepseek' ? 'DS' : eng.shortName}
                    </span>
                    <span
                      style={{ color: warn ? '#d97706' : 'var(--fg-secondary)' }}
                      className="text-[11px] font-mono font-bold"
                    >
                      {eng.remainingPercent}%
                    </span>
                  </button>
                );
              })}
            </div>
          )}

          {hotEng && coolBest && (
            <button
              onClick={() => openMain('console')}
              className="no-drag flex items-center gap-1 px-2 py-0.5 rounded-full text-[11px] font-semibold bg-amber-500/15 text-amber-500 border border-amber-500/30 cursor-pointer"
            >
              <Zap className="w-3 h-3" />
              切{coolBest.shortName}
            </button>
          )}

          <div style={{ background: 'var(--border-subtle)' }} className="w-px h-3.5 mx-0.5" />

          <div className="no-drag flex items-center gap-1.5">
            <button
              onClick={() => changeExpanded(true)}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)' }}
              className="px-2.5 py-1 rounded-full border text-[11px] font-medium hover:opacity-85 transition cursor-pointer"
            >
              额度
            </button>
            <button
              onClick={() => openMain('console')}
              style={{
                background: isFrosted ? '#18181b' : '#f4f4f5',
                color: isFrosted ? '#ffffff' : '#111827',
              }}
              className="px-2.5 py-1 rounded-full text-[11px] font-semibold hover:opacity-90 transition cursor-pointer"
            >
              总控台
            </button>
            <button
              onClick={() => window.agentdock?.hideIsland?.()}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-muted)' }}
              className="w-6 h-6 rounded-full border flex items-center justify-center hover:text-rose-500 transition cursor-pointer"
              title="隐藏灵动岛到系统托盘 (Alt+Shift+A 呼出)"
            >
              <X className="w-3.5 h-3.5" />
            </button>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="w-full h-full p-2.5 flex justify-center items-start">
      <div
        style={{
          background: 'var(--bg-island)',
          borderColor: 'var(--border-strong)',
          color: 'var(--fg-primary)',
        }}
        className="w-full max-w-[420px] rounded-[22px] border shadow-2xl backdrop-blur-2xl p-4 flex flex-col gap-3"
      >
        {/* Top Reference Header: ✦ 模型额度 | 液态磨砂 / 瑞士精密 | 复制 | 收起 | × */}
        <div className="drag-region flex items-center justify-between">
          <div className="flex items-center gap-2">
            <img
              src="./icon.png"
              alt="AgentDock"
              className="w-4 h-4 rounded-sm shrink-0"
              onError={(e) => {
                e.currentTarget.style.display = 'none';
              }}
            />
            <span className="text-[15px] font-bold tracking-tight">模型额度</span>
          </div>
          <div className="no-drag flex items-center gap-1.5">
            <button
              onClick={onToggleTheme}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)' }}
              className="px-2.5 py-1 rounded-full border text-[11px] font-medium hover:opacity-80 transition cursor-pointer"
              title="一键切换浅色「液态磨砂」与深色「瑞士精密」"
            >
              {isFrosted ? '液态磨砂' : '瑞士精密'}
            </button>
            <button
              onClick={handleCopyReport}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)' }}
              className="px-2.5 py-1 rounded-full border text-[11px] font-medium flex items-center gap-1 hover:opacity-80 transition cursor-pointer"
            >
              <Copy className="w-3 h-3" />
              {copied ? '已复制' : '复制'}
            </button>
            <button
              onClick={() => changeExpanded(false)}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
              className="w-6 h-6 rounded-full border flex items-center justify-center hover:opacity-80 cursor-pointer"
              title="收起为胶囊条"
            >
              <ChevronUp className="w-3.5 h-3.5" />
            </button>
            <button
              onClick={() => window.agentdock?.hideIsland?.()}
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-muted)' }}
              className="w-6 h-6 rounded-full border flex items-center justify-center hover:text-rose-500 cursor-pointer"
              title="隐藏到托盘 (Alt+Shift+A 呼出)"
            >
              <X className="w-3.5 h-3.5" />
            </button>
          </div>
        </div>

        {/* Sub-header */}
        <div style={{ color: 'var(--fg-muted)' }} className="flex items-center justify-between text-xs">
          <span>竖线为时间基准</span>
          <span>5h 剩余 · 重置倒计时</span>
        </div>

        {/* Active Engine Rows */}
        <div className="no-drag flex flex-col gap-3 max-h-[250px] overflow-y-auto pr-0.5">
          {visibleEngines.length === 0 ? (
            <div
              style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)', color: 'var(--fg-secondary)' }}
              className="rounded-xl border p-3 text-xs leading-relaxed"
            >
              当前未检测到正在运行或有今日消耗的 AI 引擎（已自动隐藏零用量项）。在总控台拉起终端后会自动显示。
            </div>
          ) : (
            visibleEngines.map((eng) => {
              const warn = eng.remainingPercent <= 20;
              return (
                <div key={eng.id} className="flex flex-col gap-1.5">
                  <div className="flex items-center justify-between">
                    <div className="flex items-center gap-1.5 min-w-0">
                      <span className="text-[13px] font-bold shrink-0">{eng.name}</span>
                      <span style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-mono truncate max-w-[185px]">
                        · {eng.activeModel}
                      </span>
                    </div>
                    <div className="flex items-center gap-2 shrink-0">
                      <span
                        style={{ color: warn ? '#f59e0b' : 'var(--fg-muted)' }}
                        className="text-[11px] font-medium"
                      >
                        {eng.paceStatus}
                      </span>
                      <span
                        style={{ color: warn ? '#f59e0b' : 'var(--fg-primary)' }}
                        className="text-xs font-mono font-bold"
                      >
                        {eng.remainingPercent}%
                      </span>
                    </div>
                  </div>

                  {/* 5h Bar + Vertical Time-Baseline Tick */}
                  <div className="grid grid-cols-[24px_1fr_84px] items-center gap-2">
                    <span style={{ color: 'var(--fg-muted)' }} className="text-[11px]">
                      5h
                    </span>
                    <div className="relative h-3 flex items-center">
                      <div
                        style={{ background: 'var(--bar-track)' }}
                        className="w-full h-[5.5px] rounded-full overflow-hidden"
                      >
                        <div
                          style={{
                            width: `${Math.max(3, eng.remainingPercent)}%`,
                            background: warn ? '#f59e0b' : 'var(--bar-fill)',
                          }}
                          className="h-full rounded-full transition-all duration-300"
                        />
                      </div>
                      <div
                        style={{
                          left: `${Math.min(97, Math.max(3, (eng.timeLeftFrac || 0.5) * 100))}%`,
                          background: 'var(--bar-tick)',
                        }}
                        className="absolute top-0.5 w-[1.5px] h-2.5 rounded-full pointer-events-none"
                        title="5h 窗口时间进度基准线"
                      />
                    </div>
                    <div className="flex items-center justify-end gap-1.5 font-mono text-[11px]">
                      <span className="font-bold">{eng.remainingPercent}%</span>
                      <span style={{ color: 'var(--fg-muted)' }} className="min-w-[40px] text-right">
                        {eng.resetLabel}
                      </span>
                    </div>
                  </div>
                </div>
              );
            })
          )}
        </div>

        {(hiddenCount > 0 || showIdle) && (
          <button
            onClick={() => setShowIdle(!showIdle)}
            style={{ color: 'var(--fg-muted)' }}
            className="no-drag text-left text-[11px] hover:underline cursor-pointer"
          >
            {showIdle ? '收起未启动/零用量引擎 ▴' : `已自动隐藏 ${hiddenCount} 个未启动/零用量引擎 · 查看全部`}
          </button>
        )}

        <div style={{ background: 'var(--border-subtle)' }} className="h-px w-full" />

        {/* Footer */}
        <div className="no-drag flex items-center justify-between text-xs">
          <span style={{ color: 'var(--fg-secondary)' }} className="font-mono text-[11px]">
            今日 {fmtTokens(snapshot?.ledger?.todayGrossTokens)} · 本月 {fmtTokens(snapshot?.ledger?.monthGrossTokens)}
          </span>
          <button
            onClick={() => openMain('console')}
            className="font-semibold flex items-center gap-1 hover:opacity-80 transition cursor-pointer"
          >
            进入多 AI 分屏总控台
            <ArrowRight className="w-3.5 h-3.5" />
          </button>
        </div>
      </div>
    </div>
  );
}
