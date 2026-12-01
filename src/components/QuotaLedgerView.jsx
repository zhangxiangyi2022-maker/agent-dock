import React from 'react';
import { Copy, Sparkles } from 'lucide-react';

function fmt(n) {
  const v = Number(n || 0);
  if (v <= 0) return '0';
  if (v >= 1e9) return `${(v / 1e9).toFixed(2)}B`;
  if (v >= 1e6) return `${(v / 1e6).toFixed(2)}M`;
  if (v >= 1e3) return `${(v / 1e3).toFixed(1)}K`;
  return String(v);
}

export default function QuotaLedgerView({ snapshot, showToast }) {
  const engines = snapshot?.engines || [];
  const ledger = snapshot?.ledger || {};
  const days14 = ledger.last14Days || [];
  const maxDay = Math.max(1, ...days14.map((d) => (d.netTokens || 0) + (d.cachedTokens || 0)));

  const copySummary = async () => {
    const text = `AgentDock 14天 Token 战报 | 累计: ${fmt(ledger.allTimeGrossTokens)} tokens (~$${ledger.estimatedApiCostUsd || 0}) | 今日: ${fmt(ledger.todayGrossTokens)} | 近7天: ${fmt(ledger.weekGrossTokens)} | 缓存读取: ${fmt(ledger.allTimeCachedTokens)}`;
    await window.agentdock?.copyText?.(text);
    showToast('已复制 14 天精密消费战报至剪贴板');
  };

  return (
    <div className="flex-1 overflow-y-auto p-5 flex flex-col gap-5">
      {/* 1. 14-Day Precision Token Report Card */}
      <div
        style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
        className="rounded-2xl border p-5 flex flex-col gap-4"
      >
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <Sparkles className="w-4 h-4 text-cyan-400" />
            <span className="text-sm font-bold">14 天 Token 精密消费战报</span>
            <span className="px-2 py-0.5 rounded-full text-[10px] font-mono bg-cyan-500/15 text-cyan-400">
              本地 JSONL 只读核算
            </span>
          </div>
          <button
            onClick={copySummary}
            style={{ background: 'var(--bg-pill)', borderColor: 'var(--border-subtle)' }}
            className="px-3 py-1.5 rounded-xl border text-xs font-semibold flex items-center gap-1.5 hover:opacity-80 cursor-pointer"
          >
            <Copy className="w-3.5 h-3.5" />
            复制战报文本
          </button>
        </div>

        <div className="flex items-end justify-between">
          <div className="flex items-baseline gap-2">
            <span className="text-3xl font-extrabold font-mono tracking-tight">
              {fmt(ledger.allTimeGrossTokens)}
            </span>
            <span style={{ color: 'var(--fg-muted)' }} className="text-xs">
              tokens 累计总吞吐
            </span>
          </div>
          <div className="text-right font-mono">
            <div style={{ color: 'var(--fg-secondary)' }} className="text-xs font-semibold">
              {(ledger.allTimeRequests || 0).toLocaleString()} 次请求
            </div>
            <div className="text-sm font-bold text-emerald-500">
              ~${Number(ledger.estimatedApiCostUsd || 0).toFixed(2)} (缓存已省 ${Number(ledger.estimatedCacheSavedUsd || 0).toFixed(2)})
            </div>
          </div>
        </div>

        {/* 14-Day Trend Bars */}
        <div className="h-20 grid grid-cols-14 items-end gap-2 pt-2">
          {days14.map((d, idx) => {
            const tot = (d.netTokens || 0) + (d.cachedTokens || 0);
            const isToday = idx === days14.length - 1;
            const hPct = tot <= 0 ? 6 : Math.max(12, Math.round((tot / maxDay) * 100));
            return (
              <div key={d.date} className="h-full flex flex-col justify-end items-center gap-1">
                <div
                  style={{
                    height: `${hPct}%`,
                    background: isToday ? '#22d3ee' : tot > 0 ? 'var(--bar-fill)' : 'var(--bar-track)',
                  }}
                  className="w-full rounded-md transition-all duration-300"
                  title={`${d.date}: ${fmt(tot)}`}
                />
                <span style={{ color: 'var(--fg-muted)' }} className="text-[9px] font-mono">
                  {d.shortLabel}
                </span>
              </div>
            );
          })}
        </div>

        <div
          style={{ borderColor: 'var(--border-subtle)' }}
          className="grid grid-cols-4 border-t pt-3.5 gap-4"
        >
          {[
            { k: '今日吞吐', v: fmt(ledger.todayGrossTokens) },
            { k: '近 7 天', v: fmt(ledger.weekGrossTokens) },
            { k: '本月吞吐', v: fmt(ledger.monthGrossTokens) },
            { k: '近 14 天活跃', v: `${ledger.activeDays14d || 0} 天` },
          ].map((c) => (
            <div key={c.k}>
              <div style={{ color: 'var(--fg-muted)' }} className="text-[11px]">
                {c.k}
              </div>
              <div className="text-base font-bold font-mono mt-0.5">{c.v}</div>
            </div>
          ))}
        </div>

        <div style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-mono">
          缓存读取 {fmt(ledger.allTimeCachedTokens)} · 未缓存输入 {fmt(ledger.allTimeInputTokens)} · 总输出 {fmt(ledger.allTimeOutputTokens)}
        </div>
      </div>

      {/* 2. 5-Engine 5h Window Matrix with Time-Baseline Vertical Marker */}
      <div
        style={{ background: 'var(--bg-surface)', borderColor: 'var(--border-subtle)' }}
        className="rounded-2xl border divide-y"
      >
        {engines.map((eng) => {
          const warn = eng.remainingPercent <= 20;
          return (
            <div
              key={eng.id}
              style={{ borderColor: 'var(--border-subtle)' }}
              className="p-4 grid grid-cols-[260px_1fr_130px] items-center gap-4"
            >
              <div>
                <div className="flex items-center gap-2">
                  <span
                    className={`w-2 h-2 rounded-full ${
                      warn ? 'bg-amber-500' : eng.isRunning ? 'bg-emerald-500' : 'bg-slate-400'
                    }`}
                  />
                  <span className="text-sm font-bold">{eng.name}</span>
                  {eng.isRunning && (
                    <span className="px-1.5 py-0.5 rounded text-[10px] font-semibold bg-emerald-500/15 text-emerald-500">
                      运行中
                    </span>
                  )}
                </div>
                <div style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-mono mt-0.5 truncate">
                  {eng.activeModel} · 5h预算 {fmt(eng.windowBudget5h)}
                </div>
              </div>

              <div className="flex flex-col gap-1.5">
                <div className="flex justify-between text-xs">
                  <span style={{ color: 'var(--fg-secondary)' }}>
                    5h 已用 {fmt(eng.tokens5h)} / {fmt(eng.windowBudget5h)}（竖线为时间基准）
                  </span>
                  <span style={{ color: warn ? '#f59e0b' : 'var(--fg-muted)' }} className="font-medium">
                    {eng.paceStatus}
                  </span>
                </div>
                <div className="relative h-3.5 flex items-center">
                  <div
                    style={{ background: 'var(--bar-track)' }}
                    className="w-full h-2 rounded-full overflow-hidden"
                  >
                    <div
                      style={{
                        width: `${Math.max(2, eng.remainingPercent)}%`,
                        background: warn ? '#f59e0b' : 'var(--bar-fill)',
                      }}
                      className="h-full rounded-full"
                    />
                  </div>
                  <div
                    style={{
                      left: `${Math.min(97, Math.max(3, (eng.timeLeftFrac || 0.5) * 100))}%`,
                      background: 'var(--bar-tick)',
                    }}
                    className="absolute top-0 w-0.5 h-3.5 rounded-full"
                  />
                </div>
              </div>

              <div className="text-right font-mono">
                <div
                  style={{ color: warn ? '#f59e0b' : 'var(--fg-primary)' }}
                  className="text-sm font-bold"
                >
                  剩余 {eng.remainingPercent}%
                </div>
                <div style={{ color: 'var(--fg-muted)' }} className="text-[11px]">
                  重置: {eng.resetLabel}
                </div>
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
