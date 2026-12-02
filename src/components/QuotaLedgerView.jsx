import React from 'react';
import { Copy } from 'lucide-react';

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
    const text = `14天用量汇总 | 累计 ${fmt(ledger.allTimeGrossTokens)} tokens (~$${ledger.estimatedApiCostUsd || 0}) | 今日 ${fmt(ledger.todayGrossTokens)} | 近7天 ${fmt(ledger.weekGrossTokens)}`;
    await window.agentdock?.copyText?.(text);
    showToast('已复制用量摘要');
  };

  return (
    <div className="flex-1 overflow-y-auto">
      <div className="max-w-4xl mx-auto px-8 py-7 flex flex-col gap-8">
        {/* Section 1: 14-Day Summary & Bar Chart */}
        <section className="flex flex-col gap-5">
          <div className="flex items-center justify-between">
            <span className="text-[13px] font-semibold">近 14 天趋势</span>
            <button
              onClick={copySummary}
              style={{ color: 'var(--fg-secondary)' }}
              className="px-2.5 py-1 rounded-md text-xs hover:bg-black/5 dark:hover:bg-white/5 flex items-center gap-1.5 cursor-pointer"
            >
              <Copy className="w-3 h-3" />
              复制摘要
            </button>
          </div>

          <div className="flex items-end justify-between flex-wrap gap-4">
            <div className="flex items-baseline gap-2.5">
              <span className="text-3xl font-semibold font-mono tracking-tight tabular-nums">
                {fmt(ledger.allTimeGrossTokens)}
              </span>
              <span style={{ color: 'var(--fg-muted)' }} className="text-xs">
                累计 tokens
              </span>
            </div>
            <div className="text-right font-mono text-xs" style={{ color: 'var(--fg-secondary)' }}>
              <span>{(ledger.allTimeRequests || 0).toLocaleString()} 次调用 · </span>
              <span style={{ color: 'var(--fg-primary)' }} className="font-semibold">
                ~${Number(ledger.estimatedApiCostUsd || 0).toFixed(2)}
              </span>
            </div>
          </div>

          <div className="h-24 grid grid-cols-14 items-end gap-2 pt-2">
            {days14.map((d, idx) => {
              const tot = (d.netTokens || 0) + (d.cachedTokens || 0);
              const isToday = idx === days14.length - 1;
              const hPct = tot <= 0 ? 5 : Math.max(10, Math.round((tot / maxDay) * 100));
              return (
                <div key={d.date} className="h-full flex flex-col justify-end items-center gap-1.5">
                  <div
                    style={{
                      height: `${hPct}%`,
                      background: isToday ? 'var(--accent)' : tot > 0 ? 'var(--bar-fill)' : 'var(--bar-track)',
                    }}
                    className="w-full rounded-sm transition-all duration-300"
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
            className="grid grid-cols-2 sm:grid-cols-4 border-t pt-4 gap-4"
          >
            {[
              { k: '今日', v: fmt(ledger.todayGrossTokens) },
              { k: '近 7 天', v: fmt(ledger.weekGrossTokens) },
              { k: '本月', v: fmt(ledger.monthGrossTokens) },
              { k: '活跃天数', v: `${ledger.activeDays14d || 0} 天` },
            ].map((c) => (
              <div key={c.k}>
                <div style={{ color: 'var(--fg-muted)' }} className="text-xs">
                  {c.k}
                </div>
                <div className="text-base font-semibold font-mono tabular-nums mt-0.5">{c.v}</div>
              </div>
            ))}
          </div>
        </section>

        <hr style={{ borderColor: 'var(--border-subtle)' }} className="border-0 border-t" />

        {/* Section 2: 5-Hour Rolling Windows */}
        <section className="flex flex-col gap-3 pb-4">
          <span className="text-[13px] font-semibold">5 小时窗口额度</span>
          <div style={{ borderColor: 'var(--border-subtle)' }} className="divide-y border-t border-b">
            {engines
              .filter((e) => e.available || e.tokens5h > 0)
              .map((eng) => {
                const warn = eng.remainingPercent <= 20;
                return (
                  <div
                    key={eng.id}
                    style={{ borderColor: 'var(--border-subtle)' }}
                    className="py-3.5 grid grid-cols-[180px_1fr_96px] items-center gap-5"
                  >
                    <div className="min-w-0">
                      <div className="flex items-center gap-2">
                        <span
                          style={{
                            background: warn ? 'var(--accent)' : eng.isRunning ? '#2e7d5b' : 'var(--fg-muted)',
                          }}
                          className="w-1.5 h-1.5 rounded-full shrink-0"
                        />
                        <span className="text-xs font-medium truncate">{eng.name}</span>
                      </div>
                      <div style={{ color: 'var(--fg-muted)' }} className="text-[11px] font-mono truncate mt-0.5">
                        {eng.activeModel}
                      </div>
                    </div>

                    <div className="flex flex-col gap-1.5">
                      <div className="flex justify-between text-[11px]" style={{ color: 'var(--fg-muted)' }}>
                        <span className="font-mono">
                          {fmt(eng.tokens5h)} / {fmt(eng.windowBudget5h)}
                        </span>
                        <span>{eng.paceStatus}</span>
                      </div>
                      <div className="relative h-2.5 flex items-center">
                        <div
                          style={{ background: 'var(--bar-track)' }}
                          className="w-full h-1 rounded-full overflow-hidden"
                        >
                          <div
                            style={{
                              width: `${Math.max(2, eng.remainingPercent)}%`,
                              background: warn ? 'var(--accent)' : 'var(--bar-fill)',
                            }}
                            className="h-full rounded-full"
                          />
                        </div>
                        <div
                          style={{
                            left: `${Math.min(97, Math.max(3, (eng.timeLeftFrac || 0.5) * 100))}%`,
                            background: 'var(--bar-tick)',
                          }}
                          className="absolute top-0 w-[1.5px] h-2.5"
                        />
                      </div>
                    </div>

                    <div className="text-right font-mono">
                      <div
                        style={{ color: warn ? 'var(--accent)' : 'var(--fg-primary)' }}
                        className="text-xs font-semibold tabular-nums"
                      >
                        {eng.remainingPercent}%
                      </div>
                      <div style={{ color: 'var(--fg-muted)' }} className="text-[10px]">
                        {eng.resetLabel}
                      </div>
                    </div>
                  </div>
                );
              })}
          </div>
        </section>
      </div>
    </div>
  );
}
