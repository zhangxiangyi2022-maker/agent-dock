import { initLiquidPhysics, setLiquidActive, syncPhysicsTargets } from './physics.js';

const SVG_NS = 'http://www.w3.org/2000/svg';

const initialParams = new URLSearchParams(window.location.search);
const themeParam = initialParams.get('theme');
const skinParam = initialParams.get('skin');
const viewParam = initialParams.get('view');
const simPtrParam = initialParams.get('simPtr');
const simPressParam = initialParams.get('simPress') === '1';

const tokenMatch = (window.location.hash || '').match(/token=([^&]+)/);
const API_TOKEN = tokenMatch ? decodeURIComponent(tokenMatch[1]) : '';
if (API_TOKEN) {
  window.history.replaceState({}, '', '/');
}

const initialTheme = themeParam === 'dark' || themeParam === 'light'
  ? themeParam
  : (localStorage.getItem('agentdock_theme') || 'light');
const initialSkin = skinParam === 'liquid' || skinParam === 'minimal'
  ? skinParam
  : (localStorage.getItem('agentdock_skin') || 'minimal');
const initialView = viewParam === 'engines' || viewParam === 'settings' || viewParam === 'handoff'
  ? viewParam
  : 'handoff';

document.documentElement.setAttribute('data-theme', initialTheme);
document.documentElement.setAttribute('data-skin', initialSkin);

const TIERS = [
  { label: '300K', value: 300000 },
  { label: '800K', value: 800000 },
  { label: '1.5M', value: 1500000 },
  { label: '3.0M', value: 3000000 },
];

const ICONS = {
  handoff: ['M4 6h8.5L10 3.5M12 10H3.5L6 12.5'],
  gauge: ['M3.2 11.5a6 6 0 1 1 9.6 0', 'M8 8l2.8-2.2'],
  sliders: ['M2.5 4.5h11M2.5 8h11M2.5 11.5h11', 'M5.5 3v3M10.5 6.5v3M6.5 10v3'],
  sync: ['M2.5 8a5.5 5.5 0 0 1 9.3-3.9L13.5 5.5M13.5 2v3.5H10', 'M13.5 8a5.5 5.5 0 0 1-9.3 3.9L2.5 10.5M2.5 14v-3.5H6'],
  copy: ['M5.5 5.5h7v8h-7z', 'M3.5 10.5h-1v-8h7v1'],
  terminal: ['M3 5l3.5 3L3 11', 'M8 11h5'],
  shield: ['M8 2L3 4.2v3.6c0 3.2 2.1 5.5 5 6.2 2.9-.7 5-3 5-6.2V4.2L8 2z'],
  sun: ['M8 3.2V1.5M8 14.5v-1.7M3.2 8H1.5M14.5 8h-1.7M4.6 4.6L3.4 3.4M12.6 12.6l-1.2-1.2M11.4 4.6l1.2-1.2M3.4 12.6l1.2-1.2', 'M10.5 8a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0z'],
  moon: ['M12.5 9.8A5 5 0 0 1 6.2 3.5a5 5 0 1 0 6.3 6.3z'],
  sparkle: ['M8 2l1.4 4.1L13.5 7.5 9.4 8.9 8 13 6.6 8.9 2.5 7.5 6.6 6.1 8 2z'],
  desktop: ['M2.5 3.5h11v7h-11z', 'M6 13h4M8 10.5V13'],
};

const state = {
  theme: initialTheme,
  skin: initialSkin,
  view: initialView, // 'handoff' | 'engines' | 'settings'
  engineFilter: '',
  snapshot: null,
  selectedSessionId: '',
  targetEngine: 'claude',
  includeGit: true,
  handoffDepth: 'standard',
  userGoal: '',
  briefText: '',
  distilledSessionId: '',
  distilledText: '',
  summarizing: false,
  redactionCount: 0,
  charCount: 0,
  milestoneCount: 0,
  touchedFileCount: 0,
  showRawMarkdown: false,
  compareLeft: 'claude',
  compareRight: 'codex',
  comparePrompt: '',
  comparing: false,
  compareResult: null,
  syncStatus: null,
  lanStatus: null,
  toast: '',
  toastTimer: null,
};

function el(tag, props, ...children) {
  const node = document.createElement(tag);
  if (props) {
    if (props.id) node.id = props.id;
    if (props.className) node.className = props.className;
    if (props.text !== undefined) node.textContent = props.text;
    if (props.value !== undefined) node.value = props.value;
    if (props.placeholder) node.placeholder = props.placeholder;
    if (props.type) node.type = props.type;
    if (props.src) node.src = props.src;
    if (props.alt) node.alt = props.alt;
    if (props.disabled !== undefined) node.disabled = props.disabled;
    if (props.title) node.title = props.title;
    if (props.role) node.setAttribute('role', props.role);
    if (props.ariaChecked !== undefined) node.setAttribute('aria-checked', String(props.ariaChecked));
    if (props.style) node.setAttribute('style', props.style);
    if (props.glass) node.setAttribute('data-glass', '');
    if (props.press) node.setAttribute('data-press', props.press);
    if (props.physKey) node.setAttribute('data-phys-key', props.physKey);
    if (props.magnetic !== undefined) node.setAttribute('data-magnetic', String(props.magnetic));
    if (props.onClick) node.addEventListener('click', props.onClick);
    if (props.onInput) node.addEventListener('input', props.onInput);
    if (props.onChange) node.addEventListener('change', props.onChange);
  }
  for (const child of children) {
    if (child === null || child === undefined || child === false) continue;
    node.appendChild(typeof child === 'string' ? document.createTextNode(child) : child);
  }
  return node;
}

function icon(name, size = 13.5) {
  const svg = document.createElementNS(SVG_NS, 'svg');
  svg.setAttribute('width', String(size));
  svg.setAttribute('height', String(size));
  svg.setAttribute('viewBox', '0 0 16 16');
  svg.setAttribute('fill', 'none');
  svg.setAttribute('stroke', 'currentColor');
  svg.setAttribute('stroke-width', '1.45');
  svg.setAttribute('stroke-linecap', 'round');
  svg.setAttribute('stroke-linejoin', 'round');
  for (const d of ICONS[name] || []) {
    const p = document.createElementNS(SVG_NS, 'path');
    p.setAttribute('d', d);
    svg.appendChild(p);
  }
  return svg;
}

function clear(node) {
  while (node.firstChild) node.removeChild(node.firstChild);
}

function setTheme(next) {
  state.theme = next;
  localStorage.setItem('agentdock_theme', next);
  document.documentElement.setAttribute('data-theme', next);
  render();
}

function setSkin(next, persistServer = true) {
  state.skin = next;
  localStorage.setItem('agentdock_skin', next);
  document.documentElement.setAttribute('data-skin', next);
  setLiquidActive(next === 'liquid');
  render();
  if (persistServer) {
    void api('/api/settings', { method: 'POST', body: JSON.stringify({ uiSkin: next }) }).catch(() => undefined);
  }
}

function showToast(msg) {
  state.toast = msg;
  if (state.toastTimer) clearTimeout(state.toastTimer);
  renderToastOnly();
  state.toastTimer = setTimeout(() => {
    state.toast = '';
    renderToastOnly();
  }, 2600);
}

function renderToastOnly() {
  const existing = document.getElementById('ad-toast');
  if (existing) existing.remove();
  if (state.toast) {
    document.body.appendChild(el('div', { id: 'ad-toast', className: 'toast', text: state.toast }));
  }
}

async function api(path, options = {}) {
  const headers = new Headers(options.headers || {});
  if (API_TOKEN) headers.set('X-AgentDock-Token', API_TOKEN);
  if (options.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }
  const resp = await fetch(path, { ...options, headers });
  if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
  return resp.json();
}

function fmtTokens(n) {
  if (!n || n <= 0) return '0';
  if (n >= 1000000000) return `${(n / 1000000000).toFixed(2)}B`;
  if (n >= 1000000) return `${(n / 1000000).toFixed(2)}M`;
  if (n >= 1000) return `${(n / 1000).toFixed(1)}K`;
  return String(n);
}

function fmtRelativeTime(unixMs) {
  if (!unixMs) return '';
  const diffSec = Math.max(0, Math.floor((Date.now() - unixMs) / 1000));
  if (diffSec < 60) return '刚刚';
  if (diffSec < 3600) return `${Math.floor(diffSec / 60)} 分钟前`;
  if (diffSec < 86400) return `${Math.floor(diffSec / 3600)} 小时前`;
  return `${Math.floor(diffSec / 86400)} 天前`;
}

async function refreshSnapshot(force = false) {
  try {
    const snap = await api(force ? '/api/snapshot?force=1' : '/api/snapshot');
    state.snapshot = snap;
    if (!skinParam && snap.settings && (snap.settings.uiSkin === 'liquid' || snap.settings.uiSkin === 'minimal')) {
      if (snap.settings.uiSkin !== state.skin && !localStorage.getItem('agentdock_skin')) {
        state.skin = snap.settings.uiSkin;
        document.documentElement.setAttribute('data-skin', state.skin);
        setLiquidActive(state.skin === 'liquid');
      }
    }
    if (!state.selectedSessionId && snap.sessions && snap.sessions.length > 0) {
      state.selectedSessionId = snap.sessions[0].id;
      const firstSource = snap.sessions[0].engine;
      const otherAvail = (snap.engines || []).find((e) => e.available && e.id !== firstSource);
      if (otherAvail) state.targetEngine = otherAvail.id;
    }
    await refreshHandoffPreview();
    render();
    if (simPtrParam && state.skin === 'liquid' && typeof window.__simulateLiquidPointer === 'function') {
      const parts = simPtrParam.split(',').map(Number);
      if (parts.length >= 2 && Number.isFinite(parts[0]) && Number.isFinite(parts[1])) {
        requestAnimationFrame(() => window.__simulateLiquidPointer(parts[0], parts[1], simPressParam));
      }
    }
  } catch (err) {
    const root = document.getElementById('root');
    if (root && !state.snapshot) {
      clear(root);
      root.appendChild(
        el(
          'div',
          { className: 'boot-state', style: 'flex-direction:column;gap:10px;' },
          el('div', { text: `连接中断 (${err && err.message ? err.message : 'ERR'})` }),
          el('button', { type: 'button', className: 'btn primary', text: '重试连接', onClick: () => void refreshSnapshot(true) })
        )
      );
    }
  }
}

async function refreshHandoffPreview() {
  const data = await api('/api/handoff/preview', {
    method: 'POST',
    body: JSON.stringify({
      sessionId: state.selectedSessionId,
      includeGit: state.includeGit,
      userGoal: state.userGoal,
      depth: state.handoffDepth,
    }),
  });
  state.briefText = data.text || '';
  state.redactionCount = data.count || 0;
  state.charCount = data.charCount || state.briefText.length;
  state.milestoneCount = data.milestoneCount || 0;
  state.touchedFileCount = data.touchedFileCount || 0;
}

async function updateSettings(patch) {
  const res = await api('/api/settings', {
    method: 'POST',
    body: JSON.stringify(patch),
  });
  if (res.snapshot) state.snapshot = res.snapshot;
  render();
}

function renderSwitch(checked, labelText, physKey, onToggle) {
  return el(
    'div',
    { className: 'switch-label', onClick: () => onToggle(!checked) },
    el(
      'button',
      {
        type: 'button',
        role: 'switch',
        ariaChecked: checked,
        className: `clean-switch${checked ? ' on' : ''}`,
        glass: true,
        press: 'switch',
        physKey,
      },
      el('span', { className: 'clean-switch-thumb' })
    ),
    labelText ? el('span', { text: labelText }) : null
  );
}

function renderSidebar(snap) {
  const engines = snap.engines || [];
  const sessions = snap.sessions || [];

  const nav = el(
    'div',
    { className: 'sb-nav' },
    el(
      'button',
      {
        type: 'button',
        className: `sb-item${state.view === 'handoff' ? ' active' : ''}`,
        glass: true,
        press: 'row',
        physKey: 'nav-handoff',
        onClick: () => {
          state.view = 'handoff';
          render();
        },
      },
      el('span', { className: 'sb-item-left' }, icon('handoff', 14), el('span', { text: '跨端接力' })),
      el('span', { className: 'sb-count', text: String(sessions.length) })
    ),
    el(
      'button',
      {
        type: 'button',
        className: `sb-item${state.view === 'compare' ? ' active' : ''}`,
        glass: true,
        press: 'row',
        physKey: 'nav-compare',
        onClick: () => {
          state.view = 'compare';
          render();
        },
      },
      el('span', { className: 'sb-item-left' }, icon('sparkle', 14), el('span', { text: '双模对比 PK' }))
    ),
    el(
      'button',
      {
        type: 'button',
        className: `sb-item${state.view === 'collab' ? ' active' : ''}`,
        glass: true,
        press: 'row',
        physKey: 'nav-collab',
        onClick: () => {
          state.view = 'collab';
          void loadCollabData();
          render();
        },
      },
      el('span', { className: 'sb-item-left' }, icon('desktop', 14), el('span', { text: '同步与手机' }))
    ),
    el(
      'button',
      {
        type: 'button',
        className: `sb-item${state.view === 'engines' ? ' active' : ''}`,
        glass: true,
        press: 'row',
        physKey: 'nav-engines',
        onClick: () => {
          state.view = 'engines';
          render();
        },
      },
      el('span', { className: 'sb-item-left' }, icon('gauge', 14), el('span', { text: '用量与账单' })),
      el('span', { className: 'sb-count mono', text: snap.ledger && snap.ledger.allTimeGrossTokens > 0 ? fmtTokens(snap.ledger.allTimeGrossTokens) : `${engines.filter((e) => e.isRunning).length}/${engines.length}` })
    ),
    el(
      'button',
      {
        type: 'button',
        className: `sb-item${state.view === 'settings' ? ' active' : ''}`,
        glass: true,
        press: 'row',
        physKey: 'nav-settings',
        onClick: () => {
          state.view = 'settings';
          render();
        },
      },
      el('span', { className: 'sb-item-left' }, icon('sliders', 14), el('span', { text: '偏好设置' }))
    )
  );

  const engList = el('div', { className: 'sb-engines' });
  for (const eng of engines) {
    const pct = Math.min(100, Math.max(0, eng.quotaPercent || 0));
    const dotCls = !eng.available ? 'status-dot' : pct >= 85 ? 'status-dot warn' : eng.isRunning ? 'status-dot on' : 'status-dot';
    const selected = state.view === 'handoff' && state.engineFilter === eng.id;
    engList.appendChild(
      el(
        'button',
        {
          type: 'button',
          className: `sb-eng-row${selected ? ' active' : ''}`,
          title: '点击按该引擎筛选近期会话（再次点击恢复全部）',
          onClick: () => {
            if (state.view !== 'handoff') state.view = 'handoff';
            state.engineFilter = state.engineFilter === eng.id ? '' : eng.id;
            render();
          },
        },
        el(
          'div',
          { className: 'sb-eng-top' },
          el('span', { className: 'sb-eng-name' }, el('span', { className: dotCls }), el('span', { text: eng.shortName })),
          el('span', { style: 'color:var(--muted);font-size:11px;', text: !eng.available ? '--' : `${pct}%` })
        ),
        el(
          'div',
          { className: 'sb-mini-track' },
          pct > 0 ? el('div', { className: `sb-mini-fill${pct >= 85 ? ' warn' : ''}`, style: `width:${pct}%;` }) : null
        )
      )
    );
  }

  return el(
    'aside',
    { className: 'sidebar', glass: true, physKey: 'sidebar-shell' },
    el(
      'div',
      { className: 'sb-brand' },
      el(
        'div',
        { className: 'sb-brand-left' },
        el('img', { className: 'sb-logo', src: '/icon.png', alt: 'AgentDock' }),
        el('span', { className: 'sb-title', text: 'AgentDock' })
      ),
      el('span', { className: 'sb-ver mono', text: 'v1.4' })
    ),
    nav,
    el('div', { className: 'sb-section-label', text: '本地引擎 (点击筛选)' }),
    engList,
    el(
      'div',
      { className: 'sb-footer' },
      el('div', { className: 'mono', style: 'white-space:nowrap;overflow:hidden;text-overflow:ellipsis;', text: snap.gitBranch ? `⎇ ${snap.gitBranch}` : '本地工作区就绪' }),
      el('div', { text: '127.0.0.1 零外网 · 自动脱敏' })
    )
  );
}

function renderTopbar(snap) {
  const engines = snap.engines || [];
  const settings = snap.settings || {};
  const availIdle = engines.filter((e) => e.available).sort((a, b) => a.quotaPercent - b.quotaPercent);
  const highLoad = engines.filter((e) => e.quotaPercent >= 85).length;
  const best = availIdle[0];

  const titles = {
    handoff: '跨端无损接力',
    compare: '双模型并发对照 (PK)',
    collab: 'AgentSync 同步 · 手机遥控',
    engines: 'Token 用量账单与 5h 监控',
    settings: '偏好设置',
  };
  const ledger = snap.ledger || {};
  const hint = highLoad > 0 && best
    ? `${highLoad} 个引擎接近 5h 上限 · 推荐切流至 ${best.name} (${best.quotaPercent}%)`
    : ledger.allTimeGrossTokens > 0
      ? `今日 ${fmtTokens(ledger.todayGrossTokens)} · 历史累计 ${fmtTokens(ledger.allTimeGrossTokens)} Token`
      : `${engines.filter((e) => e.isRunning).length} 个引擎运行中`;

  const isLiquid = state.skin === 'liquid';

  return el(
    'header',
    { className: 'topbar' },
    el(
      'div',
      { className: 'topbar-left' },
      el('div', { className: 'topbar-title', text: titles[state.view] || 'AgentDock' }),
      el('div', { className: 'topbar-hint', text: hint })
    ),
    el(
      'div',
      { className: 'topbar-actions' },
      el(
        'button',
        {
          type: 'button',
          className: `btn${isLiquid ? ' skin-active' : ''}`,
          glass: true,
          press: 'pill',
          magnetic: 0.16,
          physKey: 'top-skin-toggle',
          title: '在极简 cc-switch 风格与 iOS 26 液态玻璃皮肤之间切换',
          onClick: () => {
            const next = isLiquid ? 'minimal' : 'liquid';
            setSkin(next, true);
            showToast(next === 'liquid' ? '已开启液态玻璃皮肤' : '已切换至极简工具风格');
          },
        },
        icon('sparkle', 12.5),
        isLiquid ? '液态玻璃 · 开' : '液态玻璃'
      ),
      el(
        'button',
        {
          type: 'button',
          className: 'btn',
          glass: true,
          press: 'pill',
          magnetic: 0.16,
          physKey: 'top-dock-toggle',
          onClick: async () => {
            await api('/api/dock/toggle', { method: 'POST', body: '{}' });
            await refreshSnapshot(false);
          },
        },
        el('span', { className: `status-dot${settings.dockVisible ? ' on' : ''}` }),
        settings.dockVisible ? '悬浮条 · 开' : '唤出悬浮条'
      ),
      el(
        'button',
        {
          type: 'button',
          className: 'btn icon-only',
          glass: true,
          press: 'pill',
          magnetic: 0.16,
          physKey: 'top-theme-toggle',
          title: state.theme === 'light' ? '切换深色模式' : '切换浅色模式',
          onClick: () => setTheme(state.theme === 'light' ? 'dark' : 'light'),
        },
        icon(state.theme === 'light' ? 'moon' : 'sun', 13.5)
      ),
      el(
        'button',
        {
          type: 'button',
          className: 'btn primary',
          glass: true,
          press: 'pill',
          magnetic: 0.18,
          physKey: 'top-sync-btn',
          onClick: () => void refreshSnapshot(true).then(() => showToast('已同步最新状态')),
        },
        icon('sync', 12),
        '同步'
      )
    )
  );
}

function renderHandoffView(snap) {
  const engines = snap.engines || [];
  const allSessions = snap.sessions || [];
  const filteredSessions = state.engineFilter
    ? allSessions.filter((s) => s.engine === state.engineFilter)
    : allSessions;

  const sessionRows = el('div', { className: 'session-rows' });
  for (let i = 0; i < filteredSessions.length; i++) {
    const s = filteredSessions[i];
    sessionRows.appendChild(
      el(
        'div',
        {
          className: `sess-row${s.id === state.selectedSessionId ? ' selected' : ''}`,
          onClick: async () => {
            state.selectedSessionId = s.id;
            await refreshHandoffPreview();
            render();
          },
        },
        el(
          'div',
          { className: 'sess-row-top' },
          el('span', { className: 'eng-tag mono', text: `${s.engine.toUpperCase()} · ${s.model || 'cli'}` }),
          el('span', { text: fmtRelativeTime(s.updatedUnixMs) })
        ),
        el('div', { className: 'sess-row-title', text: s.title || '未命名会话' }),
        el('div', { className: 'sess-row-foot mono', text: `${s.messageCount} 轮 · ${s.cwd || fmtTokens(s.totalTokens)}` })
      )
    );
  }
  if (filteredSessions.length === 0) {
    sessionRows.appendChild(el('div', { style: 'padding:20px 14px;color:var(--muted);font-size:12.5px;', text: '暂无匹配的本地会话。' }));
  }

  const leftCol = el(
    'div',
    { className: 'session-col' },
    el(
      'div',
      { className: 'col-subhead' },
      el('span', { text: state.engineFilter ? `筛选: ${state.engineFilter.toUpperCase()} (${filteredSessions.length})` : `近期对话 (${allSessions.length})` }),
      state.engineFilter
        ? el('button', {
            type: 'button',
            className: 'filter-link',
            text: '显示全部',
            onClick: () => {
              state.engineFilter = '';
              render();
            },
          })
        : null
    ),
    sessionRows
  );

  const currentSession = allSessions.find((x) => x.id === state.selectedSessionId) || filteredSessions[0] || null;
  const recentMsgs = currentSession && currentSession.recentMessages ? currentSession.recentMessages.slice(-5) : [];

  const transcript = el('div', { className: 'transcript-scroll' });
  if (recentMsgs.length > 0) {
    for (const m of recentMsgs) {
      const isUser = m.role === 'user';
      transcript.appendChild(
        el(
          'div',
          { className: 'turn-item' },
          el('div', { className: `turn-role mono${isUser ? ' user' : ''}`, text: isUser ? 'USER' : 'AGENT' }),
          el('div', { className: 'turn-text', text: m.text || '' })
        )
      );
    }
  } else {
    transcript.appendChild(el('div', { style: 'color:var(--muted);', text: '从左侧选择任意会话，自动提取上下文并生成脱敏接力单。' }));
  }

  const segTargets = el('div', { className: 'seg-group' });
  for (const eng of engines) {
    segTargets.appendChild(
      el('button', {
        type: 'button',
        className: `seg-btn${state.targetEngine === eng.id ? ' active' : ''}`,
        disabled: !eng.available,
        text: eng.shortName,
        onClick: () => {
          state.targetEngine = eng.id;
          render();
        },
      })
    );
  }

  const targetObj = engines.find((e) => e.id === state.targetEngine);
  const targetLabel = targetObj ? targetObj.shortName : state.targetEngine.toUpperCase();
  const curId = currentSession ? currentSession.id : '';
  const hasDistilled = Boolean(state.distilledText && state.distilledSessionId === curId);
  const activeBrief = hasDistilled ? state.distilledText : state.briefText;

  const gitLabel = snap.gitBranch
    ? `附带 Git (${snap.gitChangedFiles.length})`
    : '附带 Git';

  const rightCol = el(
    'div',
    { className: 'detail-col' },
    el(
      'div',
      { className: 'detail-head' },
      el(
        'div',
        { style: 'min-width:0;' },
        el('div', { className: 'detail-title', text: currentSession ? currentSession.title : '跨端上下文接力' }),
        el('div', {
          className: 'detail-meta mono',
          text: currentSession
            ? `来源: ${currentSession.engine.toUpperCase()} · ${currentSession.model || 'cli'} · ${currentSession.cwd || snap.workspaceDir}`
            : snap.workspaceDir || '',
        })
      ),
      el(
        'div',
        { style: 'display:flex;align-items:center;gap:6px;flex-shrink:0;' },
        el(
          'button',
          {
            type: 'button',
            className: `btn${hasDistilled ? ' skin-active' : ''}`,
            style: 'height:26px;padding:0 9px;font-size:11.5px;',
            disabled: state.summarizing,
            title: '优先调用本机离线小模型 (Ollama) 提炼全量对话脉络，未安装时自动回退至 DeepSeek API',
            onClick: async () => {
              if (hasDistilled) {
                state.distilledText = '';
                state.distilledSessionId = '';
                render();
                showToast('已恢复原始全量工程接管包');
                return;
              }
              state.summarizing = true;
              render();
              showToast('正在调用本机小模型 / DeepSeek 智能浓缩上下文...');
              try {
                const r = await api('/api/handoff/summarize', {
                  method: 'POST',
                  body: JSON.stringify({ text: state.briefText }),
                });
                if (r.ok && r.text) {
                  state.distilledSessionId = curId;
                  state.distilledText = r.text;
                  state.showRawMarkdown = true;
                }
                showToast(r.message || '已完成浓缩');
              } catch (err) {
                showToast(`浓缩失败: ${err.message}`);
              } finally {
                state.summarizing = false;
                render();
              }
            },
          },
          icon('sparkle', 11.5),
          state.summarizing ? '浓缩中...' : hasDistilled ? '还原全量包' : 'AI 浓缩'
        ),
        el(
          'button',
          {
            type: 'button',
            className: 'btn',
            style: 'height:26px;padding:0 9px;font-size:11.5px;',
            title: '复制 /agentdock MCP 跨端直呼指令',
            onClick: async () => {
              const mcpCmd = `/agentdock 请通过 MCP 在同目录隔离条件下读取 session_id="${curId}" 接着往下开发`;
              await api('/api/handoff/send', {
                method: 'POST',
                body: JSON.stringify({ action: 'copy', targetEngine: state.targetEngine, text: mcpCmd }),
              });
              showToast('已复制 /agentdock MCP 直呼指令！');
            },
          },
          '/mcp 直呼'
        ),
        el(
          'span',
          { className: 'shield-pill' },
          icon('shield', 12),
          hasDistilled
            ? `AI 浓缩 · ${(activeBrief.length / 1000).toFixed(1)}K 字`
            : `脉络 ${state.milestoneCount} · 文件 ${state.touchedFileCount} · ${(state.charCount / 1000).toFixed(1)}K 字`
        )
      )
    ),
    transcript,
    state.showRawMarkdown
      ? el(
          'div',
          { className: 'raw-editor-wrap' },
          el('textarea', {
            className: 'raw-textarea mono',
            value: activeBrief,
            onInput: (ev) => {
              if (hasDistilled) state.distilledText = ev.target.value;
              else state.briefText = ev.target.value;
            },
          })
        )
      : null,
    el(
      'div',
      { className: 'action-dock' },
      el('input', {
        className: 'clean-input',
        value: state.userGoal,
        placeholder: '补充给下一个 AI 工具的接力指令（选填，回车或失焦自动更新简报）...',
        onInput: (ev) => {
          state.userGoal = ev.target.value;
          state.distilledText = '';
        },
        onChange: () => void refreshHandoffPreview().then(render),
      }),
      el(
        'div',
        { className: 'dock-bottom-row' },
        el(
          'div',
          { className: 'dock-left-opts' },
          renderSwitch(state.includeGit, gitLabel, 'handoff-git-switch', async (nextVal) => {
            state.includeGit = nextVal;
            state.distilledText = '';
            await refreshHandoffPreview();
            render();
          }),
          el(
            'div',
            { className: 'seg-group', title: '选择工程现场接管包深度' },
            el('button', {
              type: 'button',
              className: `seg-btn${state.handoffDepth === 'standard' ? ' active' : ''}`,
              text: '标准接管',
              onClick: async () => {
                state.handoffDepth = 'standard';
                state.distilledText = '';
                await refreshHandoffPreview();
                render();
              },
            }),
            el('button', {
              type: 'button',
              className: `seg-btn${state.handoffDepth === 'deep' ? ' active' : ''}`,
              text: '全量深潜',
              onClick: async () => {
                state.handoffDepth = 'deep';
                state.distilledText = '';
                await refreshHandoffPreview();
                render();
              },
            })
          ),
          el('button', {
            type: 'button',
            className: 'btn',
            style: 'height:26px;padding:0 9px;font-size:11.5px;',
            text: state.showRawMarkdown ? '收起接管单' : '预览接管单',
            onClick: () => {
              state.showRawMarkdown = !state.showRawMarkdown;
              render();
            },
          })
        ),
        el(
          'div',
          { className: 'dock-right-cta' },
          el('span', { style: 'font-size:11.5px;color:var(--muted);', text: '目标:' }),
          segTargets,
          el(
            'button',
            {
              type: 'button',
              className: 'btn',
              glass: true,
              press: 'pill',
              magnetic: 0.16,
              physKey: 'btn-copy-brief',
              onClick: async () => {
                const res = await api('/api/handoff/send', {
                  method: 'POST',
                  body: JSON.stringify({ action: 'copy', targetEngine: state.targetEngine, text: activeBrief }),
                });
                showToast(res.message || '已复制脱敏接管包');
              },
            },
            icon('copy', 12),
            '复制'
          ),
          el(
            'button',
            {
              type: 'button',
              className: 'btn',
              glass: true,
              press: 'pill',
              magnetic: 0.16,
              physKey: 'btn-launch-cli',
              title: '拉起目标命令行终端并自动注入接管包',
              onClick: async () => {
                const res = await api('/api/handoff/send', {
                  method: 'POST',
                  body: JSON.stringify({ action: 'launch', launchMode: 'cli', targetEngine: state.targetEngine, text: activeBrief }),
                });
                showToast(res.message || '已在终端拉起目标引擎');
              },
            },
            icon('terminal', 12),
            '终端 CLI'
          ),
          el(
            'button',
            {
              type: 'button',
              className: 'btn primary',
              glass: true,
              press: 'pill',
              magnetic: 0.18,
              physKey: 'btn-launch-desktop',
              title: '复制接管包并直接打开目标 Desktop 桌面客户端（Ctrl+V 粘贴无缝接手）',
              onClick: async () => {
                const res = await api('/api/handoff/send', {
                  method: 'POST',
                  body: JSON.stringify({ action: 'launch', launchMode: 'desktop', targetEngine: state.targetEngine, text: activeBrief }),
                });
                showToast(res.message || `已唤起 ${targetLabel} 桌面端`);
              },
            },
            icon('desktop', 12.5),
            `唤起 ${targetLabel} 桌面端`
          )
        )
      )
    )
  );

  return el('div', { className: 'handoff-split' }, leftCol, rightCol);
}

function renderEnginesView(snap) {
  const engines = snap.engines || [];
  const ledger = snap.ledger || {};
  const runningCount = engines.filter((e) => e.isRunning).length;
  const total5h = engines.reduce((s, e) => s + (e.tokens5h || 0), 0);

  const kpi = el(
    'div',
    { className: 'kpi-strip', glass: true, physKey: 'engines-kpi' },
    el(
      'div',
      { className: 'kpi-cell' },
      el('div', { className: 'kpi-label', text: '今日消耗总吞吐' }),
      el('div', { className: 'kpi-val', text: fmtTokens(ledger.todayGrossTokens || 0) }),
      el('div', { className: 'kpi-sub', text: `净消耗 ${fmtTokens(ledger.todayNetTokens || 0)} · 今日 ${ledger.todaySessions || 0} 场会话` })
    ),
    el(
      'div',
      { className: 'kpi-cell' },
      el('div', { className: 'kpi-label', text: '历史共计总吞吐' }),
      el('div', { className: 'kpi-val', text: fmtTokens(ledger.allTimeGrossTokens || 0) }),
      el('div', { className: 'kpi-sub', text: `净消耗 ${fmtTokens(ledger.allTimeNetTokens || 0)} · 累计 ${ledger.allTimeSessions || 0} 场会话` })
    ),
    el(
      'div',
      { className: 'kpi-cell' },
      el('div', { className: 'kpi-label', text: '折算 API 等值账单' }),
      el('div', { className: 'kpi-val', text: `$${Number(ledger.estimatedApiCostUsd || 0).toFixed(2)}` }),
      el('div', { className: 'kpi-sub', text: `缓存命中已省 $${Number(ledger.estimatedCacheSavedUsd || 0).toFixed(2)}` })
    ),
    el(
      'div',
      { className: 'kpi-cell' },
      el('div', { className: 'kpi-label', text: '近 5h 窗口消耗' }),
      el('div', { className: 'kpi-val', text: fmtTokens(total5h) }),
      el('div', { className: 'kpi-sub', text: `${runningCount} / ${engines.length} 个引擎运行中` })
    )
  );

  const days14 = Array.isArray(ledger.last14Days) && ledger.last14Days.length > 0 ? ledger.last14Days : (Array.isArray(ledger.last7Days) ? ledger.last7Days : []);
  let trendPanel = null;
  if (days14.length > 0) {
    const maxDay = Math.max(1, ...days14.map((d) => (d.netTokens || 0) + (d.cachedTokens || 0)));
    const barCols = el('div', { className: 'trend-bars', style: `grid-template-columns:repeat(${days14.length},minmax(0,1fr));` });
    days14.forEach((d, idx) => {
      const tot = (d.netTokens || 0) + (d.cachedTokens || 0);
      const h = tot <= 0 ? 3 : Math.max(6, Math.round(44 * (tot / maxDay)));
      const isToday = idx === days14.length - 1;
      barCols.appendChild(
        el(
          'div',
          { className: 'trend-col', title: `${d.date || ''}: ${fmtTokens(tot)}` },
          el('div', { className: `trend-bar${isToday ? ' today' : ''}`, style: `height:${h}px;background:${isToday ? '#22d3ee' : tot > 0 ? 'var(--text)' : 'var(--border)'};opacity:${isToday ? '1' : tot > 0 ? '0.88' : '0.45'};` }),
          idx % 3 === 0 || isToday ? el('span', { className: 'mono', style: 'font-size:9.5px;color:var(--muted);', text: isToday ? '今日' : (d.shortLabel || '') }) : el('span', { style: 'font-size:9.5px;', text: ' ' })
        )
      );
    });
    trendPanel = el(
      'div',
      { className: 'trend-panel', glass: true, physKey: 'engines-trend' },
      el(
        'div',
        { className: 'trend-head' },
        el('span', { text: `近 ${days14.length} 天 Token 消费战报 (${ledger.allTimeRequests || 0} 请求 · ~$${Number(ledger.estimatedApiCostUsd || 0).toFixed(2)})` }),
        el('span', { className: 'mono', style: 'color:var(--muted);font-weight:500;', text: `本月 ${fmtTokens(ledger.monthGrossTokens || 0)} · 活跃 ${ledger.activeDays14d || 0} 天` })
      ),
      barCols
    );
  }

  const list = el('div', { className: 'list-panel', glass: true, physKey: 'engines-list-panel' });
  for (const eng of engines) {
    const pct = Math.min(100, Math.max(0, eng.quotaPercent || 0));
    const isWarn = pct >= 85;
    const tierSeg = el('div', { className: 'seg-group', title: '设置 5h 窗口参考预算' });
    for (const t of TIERS) {
      const active = Math.abs((eng.windowBudget5h || 0) - t.value) < 50000;
      tierSeg.appendChild(
        el('button', {
          type: 'button',
          className: `seg-btn${active ? ' active' : ''}`,
          text: t.label,
          onClick: () => {
            const budgets = { ...(snap.settings.budgets5h || {}), [eng.id]: t.value };
            void updateSettings({ budgets5h: budgets }).then(() => showToast(`${eng.shortName} 5h 预算已设为 ${t.label}`));
          },
        })
      );
    }

    const engAllTimeGross = (eng.allTimeNetTokens || 0) + (eng.allTimeCachedTokens || 0);

    list.appendChild(
      el(
        'div',
        { className: 'engine-row' },
        el(
          'div',
          null,
          el(
            'div',
            { className: 'er-info-top' },
            el('span', { className: `status-dot${!eng.available ? '' : isWarn ? ' warn' : eng.isRunning ? ' on' : ''}` }),
            el('span', { text: eng.name }),
            eng.desktopAvailable ? el('span', { className: 'er-badge live', text: 'Desktop' }) : null,
            el('span', { className: `er-badge${eng.isRunning ? ' live' : ''}`, text: !eng.available ? '未安装' : eng.isRunning ? '活跃' : '待命' })
          ),
          el('div', { className: 'er-sub mono', text: !eng.available ? '未检测到本地客户端' : `${eng.activeModel || eng.desktopAppName || 'ready'}${eng.version ? ` · ${eng.version}` : ''}` })
        ),
        el(
          'div',
          { className: 'er-meter' },
          el(
            'div',
            { className: 'er-meter-head' },
            el('span', { text: `5h 窗口: ${fmtTokens(eng.tokens5h)} / ${fmtTokens(eng.windowBudget5h)}` }),
            el('span', { className: 'er-pct', text: `${pct}%` })
          ),
          el('div', { className: 'er-track' }, pct > 0 ? el('div', { className: `er-fill${isWarn ? ' warn' : ''}`, style: `width:${pct}%;` }) : null),
          el(
            'div',
            { className: 'er-meter-foot' },
            el('span', { text: `今日 ${eng.sessionsToday} 会话 · 历史累计 ${fmtTokens(engAllTimeGross)} (${eng.allTimeSessions || 0} 场)` }),
            el('span', { text: `${eng.paceLabel ? `${eng.paceLabel} · ` : ''}${eng.resetText || '5h 窗口满血空闲'}` })
          )
        ),
        el(
          'div',
          { className: 'er-controls' },
          tierSeg,
          el('button', {
            type: 'button',
            className: `btn${state.targetEngine === eng.id ? ' primary' : ''}`,
            disabled: !eng.available,
            text: state.targetEngine === eng.id ? '默认目标' : '设为目标',
            onClick: () => {
              state.targetEngine = eng.id;
              render();
            },
          })
        )
      )
    );
  }

  return el('div', { className: 'page-body' }, kpi, trendPanel, list);
}

function renderSettingsView(snap) {
  const settings = snap.settings || {};
  const wsInput = el('input', {
    className: 'clean-input mono',
    style: 'width:320px;',
    value: snap.workspaceDir || '',
    placeholder: '工作区目录路径',
  });

  const skinSeg = el(
    'div',
    { className: 'seg-group' },
    el('button', {
      type: 'button',
      className: `seg-btn${state.skin === 'minimal' ? ' active' : ''}`,
      text: '极简工具风 (cc-switch)',
      onClick: () => setSkin('minimal', true),
    }),
    el('button', {
      type: 'button',
      className: `seg-btn${state.skin === 'liquid' ? ' active' : ''}`,
      text: '液态玻璃 (iOS 26)',
      onClick: () => setSkin('liquid', true),
    })
  );

  const dsKeyInput = el('input', {
    type: 'password',
    className: 'clean-input mono',
    style: 'width:210px;',
    placeholder: snap.deepseekKeyConfigured ? '已加密配置 (留空保存可切回网页版)' : '填入 DeepSeek API Key (选填)',
  });
  const dsModel = settings.deepseekModel === 'deepseek-reasoner' ? 'deepseek-reasoner' : 'deepseek-chat';
  const dsModelSeg = el(
    'div',
    { className: 'seg-group' },
    el('button', {
      type: 'button',
      className: `seg-btn${dsModel === 'deepseek-chat' ? ' active' : ''}`,
      text: 'V3 (chat)',
      onClick: () => void updateSettings({ deepseekModel: 'deepseek-chat' }),
    }),
    el('button', {
      type: 'button',
      className: `seg-btn${dsModel === 'deepseek-reasoner' ? ' active' : ''}`,
      text: 'R1 (reasoner)',
      onClick: () => void updateSettings({ deepseekModel: 'deepseek-reasoner' }),
    })
  );

  const ollamaInput = el('input', {
    className: 'clean-input mono',
    style: 'width:220px;',
    value: settings.ollamaEndpoint || 'http://127.0.0.1:11434',
    placeholder: 'http://127.0.0.1:11434',
  });

  const pStat = snap.pluginStatus || {};
  const panel = el(
    'div',
    { className: 'list-panel', glass: true, physKey: 'settings-panel' },
    el(
      'div',
      { className: 'setting-row' },
      el(
        'div',
        null,
        el('div', { className: 'set-title', text: '原生 /agentdock 插件与 MCP 跨端直读（免手动复制）' }),
        el('div', { className: 'set-desc', text: `${pStat.summaryText || '一键注入 MCP 至 AGY / Claude / Codex / Gemini'} — 装好后新开对话敲 /agentdock 即可直读指定 Session` })
      ),
      el('button', {
        type: 'button',
        className: 'btn primary',
        text: pStat.antigravityInstalled && pStat.claudeInstalled && pStat.codexInstalled ? '✓ 更新全平台 MCP' : '⚡ 一键安装全平台',
        onClick: async () => {
          const res = await api('/api/plugin/install', { method: 'POST', body: '{}' });
          if (res.snapshot) state.snapshot = res.snapshot;
          render();
          showToast(res.message || 'MCP 插件安装完成');
        },
      })
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '默认一键接手方式' }), el('div', { className: 'set-desc', text: '优先直接唤起 Desktop 桌面客户端 (Antigravity / Claude / ChatGPT / Gemini / DeepSeek 桌面端)' })),
      renderSwitch(settings.preferDesktopLaunch !== false, '', 'set-pref-desk', (v) => void updateSettings({ preferDesktopLaunch: v }))
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '本机离线小模型浓缩 (Ollama)' }), el('div', { className: 'set-desc', text: '点击「AI 浓缩」时优先免费调用本机 Ollama 模型提炼完整会话脉络' })),
      el(
        'div',
        { style: 'display:flex;gap:8px;align-items:center;' },
        ollamaInput,
        el('button', {
          type: 'button',
          className: 'btn primary',
          text: '保存',
          onClick: () => void updateSettings({ ollamaEndpoint: ollamaInput.value }).then(() => showToast('Ollama 接口地址已保存')),
        })
      )
    ),
    el(
      'div',
      { className: 'setting-row' },
      el(
        'div',
        null,
        el('div', { className: 'set-title', text: 'DeepSeek 双模兜底接入' }),
        el('div', { className: 'set-desc', text: snap.deepseekModeLabel || '有 Key 时以 Claude Code 兼容终端启动；无 Key 时自动复制接管包并打开 chat.deepseek.com' })
      ),
      el(
        'div',
        { style: 'display:flex;gap:8px;align-items:center;flex-wrap:wrap;' },
        dsModelSeg,
        dsKeyInput,
        el('button', {
          type: 'button',
          className: 'btn primary',
          text: '保存',
          onClick: () => void updateSettings({ deepseekApiKey: dsKeyInput.value }).then(() => showToast('DeepSeek 配置已更新')),
        })
      )
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '视觉风格 (UI Skin)' }), el('div', { className: 'set-desc', text: '默认采用零干扰 cc-switch 极简分割线风格（0 后台动效开销）；可随时切换为 iOS 26 实时折射液态玻璃皮肤' })),
      skinSeg
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '显示桌面顶部悬浮状态条' }), el('div', { className: 'set-desc', text: '在屏幕顶部常驻紧凑多引擎状态条，支持拖拽记忆位置与一键复制接力简报' })),
      renderSwitch(Boolean(settings.dockVisible), '', 'set-dock-vis', async () => {
        await api('/api/dock/toggle', { method: 'POST', body: '{}' });
        await refreshSnapshot(false);
      })
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '悬浮状态条始终置顶' }), el('div', { className: 'set-desc', text: '保持桌面状态条位于普通窗口上方' })),
      renderSwitch(settings.dockTopMost !== false, '', 'set-dock-top', (v) => void updateSettings({ dockTopMost: v }))
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '开机自动静默启动' }), el('div', { className: 'set-desc', text: '登录 Windows 时自动在系统托盘后台就绪' })),
      renderSwitch(Boolean(snap.startupEnabled), '', 'set-startup', async (v) => {
        await updateSettings({ startupEnabled: v });
        showToast(v ? '已开启开机自启' : '已关闭开机自启');
      })
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '默认 Git 工作区目录' }), el('div', { className: 'set-desc', text: '拉起目标 CLI 终端及扫描未提交 Git 变更时使用的本地目录' })),
      el(
        'div',
        { style: 'display:flex;gap:8px;align-items:center;' },
        wsInput,
        el('button', {
          type: 'button',
          className: 'btn primary',
          text: '保存路径',
          onClick: () => void updateSettings({ workspaceDir: wsInput.value }).then(() => refreshHandoffPreview().then(() => { render(); showToast('工作区目录已更新'); })),
        })
      )
    ),
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: '桌面快捷方式' }), el('div', { className: 'set-desc', text: '在桌面生成或修复透明丝带图标的 AgentDock 启动方式' })),
      el('button', {
        type: 'button',
        className: 'btn',
        text: '重新生成快捷方式',
        onClick: async () => {
          const r = await api('/api/shortcut/desktop', { method: 'POST', body: '{}' });
          showToast(r.message || '桌面快捷方式已更新');
        },
      })
    )
  );

  return el('div', { className: 'page-body' }, panel);
}

async function loadCollabData() {
  try {
    const [syncRes, lanRes] = await Promise.all([api('/api/sync/status'), api('/api/lan/status')]);
    state.syncStatus = syncRes;
    state.lanStatus = lanRes;
    render();
  } catch {
    /* ignore transient */
  }
}

function buildQrSvgElement(qrObj, pixelSize = 136) {
  if (!qrObj || !qrObj.size || !Array.isArray(qrObj.flatModules)) return null;
  const n = qrObj.size;
  const pad = 2;
  const total = n + pad * 2;
  const svg = document.createElementNS(SVG_NS, 'svg');
  svg.setAttribute('width', String(pixelSize));
  svg.setAttribute('height', String(pixelSize));
  svg.setAttribute('viewBox', `0 0 ${total} ${total}`);
  svg.setAttribute('class', 'qr-svg');
  const bg = document.createElementNS(SVG_NS, 'rect');
  bg.setAttribute('width', String(total));
  bg.setAttribute('height', String(total));
  bg.setAttribute('fill', '#ffffff');
  bg.setAttribute('rx', '1.5');
  svg.appendChild(bg);
  for (let r = 0; r < n; r++) {
    for (let c = 0; c < n; c++) {
      if (qrObj.flatModules[r * n + c] === 1) {
        const cell = document.createElementNS(SVG_NS, 'rect');
        cell.setAttribute('x', String(c + pad));
        cell.setAttribute('y', String(r + pad));
        cell.setAttribute('width', '1');
        cell.setAttribute('height', '1');
        cell.setAttribute('fill', '#0f172a');
        svg.appendChild(cell);
      }
    }
  }
  return svg;
}

function renderCompareView(snap) {
  const peerList = ['claude', 'codex', 'gemini', 'deepseek'];
  const leftSeg = el('div', { className: 'seg-group' });
  const rightSeg = el('div', { className: 'seg-group' });
  for (const id of peerList) {
    const lbl = id === 'claude' ? 'Claude' : id === 'codex' ? 'Codex' : id === 'gemini' ? 'Gemini' : 'DeepSeek';
    leftSeg.appendChild(el('button', {
      type: 'button',
      className: `seg-btn${state.compareLeft === id ? ' active' : ''}`,
      text: lbl,
      onClick: () => { state.compareLeft = id; render(); },
    }));
    rightSeg.appendChild(el('button', {
      type: 'button',
      className: `seg-btn${state.compareRight === id ? ' active' : ''}`,
      text: lbl,
      onClick: () => { state.compareRight = id; render(); },
    }));
  }

  const promptInput = el('input', {
    type: 'text',
    className: 'clean-input',
    value: state.comparePrompt,
    placeholder: '输入审查或方案对比提示词，例如：核对当前分支的并发锁安全性并给出最小改动建议',
    onInput: (e) => { state.comparePrompt = e.target.value; },
  });

  const runBtn = el('button', {
    type: 'button',
    className: 'btn primary',
    disabled: state.comparing,
    text: state.comparing ? '双模型并发运行中...' : '⚡ 并发双机 PK (只读沙箱)',
    onClick: async () => {
      if (!state.comparePrompt.trim()) {
        showToast('请先输入需要对比的提示词');
        return;
      }
      state.comparing = true;
      render();
      try {
        state.compareResult = await api('/api/peer/compare', {
          method: 'POST',
          body: JSON.stringify({ leftEngine: state.compareLeft, rightEngine: state.compareRight, prompt: state.comparePrompt }),
        });
      } catch (err) {
        showToast(`并发对比失败: ${err.message}`);
      } finally {
        state.comparing = false;
        render();
      }
    },
  });

  const ctrlCard = el(
    'div',
    { className: 'trend-panel', glass: true },
    el('div', { className: 'pk-toolbar' }, el('span', { className: 'muted-xs', text: '左侧:' }), leftSeg, el('span', { className: 'muted-xs', text: 'VS' }), rightSeg, runBtn),
    el('div', { style: 'margin-top:10px;' }, promptInput),
    state.compareResult && state.compareResult.verifyChecklist
      ? el('div', { className: 'pk-check', text: state.compareResult.verifyChecklist })
      : null
  );

  const dc = state.compareResult;
  const cols = dc
    ? el(
        'div',
        { className: 'pk-cols' },
        [dc.left, dc.right].map((side) =>
          el(
            'div',
            { className: 'list-panel pk-pane', glass: true },
            el(
              'div',
              { className: 'pk-pane-head' },
              el('span', { style: 'font-weight:700;', text: side ? `${side.engineName || side.engineId} · ${(side.elapsedMs / 1000).toFixed(1)}s` : '--' }),
              el('span', { className: 'mono muted-xs', text: side ? (side.modeUsed || '') : '' })
            ),
            el('pre', { className: 'pk-output', text: side ? (side.output || '(无输出)') : '' })
          )
        )
      )
    : el('div', { className: 'list-panel pk-empty', text: '选好左右两位引擎并输入问题，点击上方「并发双机 PK」即可只读沙箱同屏对比思路与 Diff 评审（对标 f5 + Addy 核对机制）。' });

  return el('div', { className: 'page-body' }, ctrlCard, cols);
}

function renderCollabView(snap) {
  const syncSt = state.syncStatus;
  const lanSt = state.lanStatus;
  if (!syncSt || !lanSt) {
    void loadCollabData();
  }

  const ruleRows = (syncSt && Array.isArray(syncSt.ruleTargets) ? syncSt.ruleTargets : []).map((r) =>
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title mono', text: `${r.fileName} (${r.engineLabel})` }), el('div', { className: 'set-desc', text: r.exists ? `${r.bytes} bytes · hash ${r.shaShort} · ${r.inSync ? '已对齐' : '存在差异'}` : '未创建（点击对齐自动同步）' })),
      el('span', { className: `er-badge${r.inSync ? ' live' : ''}`, text: r.inSync ? '✓ 已对齐' : r.exists ? '有差异' : '缺失' })
    )
  );

  const syncPanel = el(
    'div',
    { className: 'list-panel', glass: true },
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: 'AgentSync 跨工具规则与 MCP 同步' }), el('div', { className: 'set-desc', text: (syncSt && syncSt.statusMessage) || '正在扫描规则文件与 MCP...' })),
      el(
        'div',
        { style: 'display:flex;gap:8px;flex-wrap:wrap;' },
        el('button', {
          type: 'button',
          className: 'btn primary',
          text: '一键对齐 4 端规则',
          onClick: async () => {
            try {
              const res = await api('/api/sync/rules', { method: 'POST', body: JSON.stringify({}) });
              if (res.status) state.syncStatus = res.status;
              render();
              showToast(res.message || '规则已同步');
            } catch (err) {
              showToast(`同步失败: ${err.message}`);
            }
          },
        }),
        el('button', {
          type: 'button',
          className: 'btn',
          text: '同步 JSON MCP 配置',
          onClick: async () => {
            try {
              const res = await api('/api/sync/mcp', { method: 'POST', body: '{}' });
              if (res.status) state.syncStatus = res.status;
              render();
              showToast(res.message || 'MCP 配置已同步');
            } catch (err) {
              showToast(`同步失败: ${err.message}`);
            }
          },
        })
      )
    ),
    ...ruleRows
  );

  const qrSvg = lanSt && lanSt.qr ? buildQrSvgElement(lanSt.qr, 132) : null;
  const lanPanel = el(
    'div',
    { className: 'list-panel', glass: true },
    el(
      'div',
      { className: 'setting-row' },
      el('div', null, el('div', { className: 'set-title', text: 'Pocket 手机局域网安全扫码控制台' }), el('div', { className: 'set-desc', text: lanSt && lanSt.enabled ? `已启用无线代理 (${lanSt.ip}:${lanSt.port}) · 全 API 强制随机 Token 鉴权` : '默认仅 127.0.0.1 本机访问；开启后可在同 Wi-Fi / Tailscale 下手机扫码查额度、调 PK、拉起对话' })),
      el('button', {
        type: 'button',
        className: `btn${lanSt && lanSt.enabled ? ' primary' : ''}`,
        text: lanSt && lanSt.enabled ? '关闭手机远程' : '开启手机扫码',
        onClick: async () => {
          const next = !(lanSt && lanSt.enabled);
          state.lanStatus = await api('/api/lan/toggle', { method: 'POST', body: JSON.stringify({ enabled: next }) });
          render();
          showToast(next ? '已开启局域网手机控制台' : '已切回仅本机 127.0.0.1 访问');
        },
      })
    ),
    lanSt && lanSt.enabled
      ? el(
          'div',
          { className: 'lan-qr-row' },
          qrSvg ? el('div', { className: 'qr-frame' }, qrSvg) : null,
          el(
            'div',
            { className: 'lan-meta' },
            el('div', { className: 'set-title', text: '手机相机扫码直达' }),
            el('div', { className: 'mono lan-url', text: lanSt.url || '' }),
            el('button', {
              type: 'button',
              className: 'btn',
              text: '复制带 Token 访问地址',
              onClick: async () => {
                if (navigator.clipboard && lanSt.url) {
                  await navigator.clipboard.writeText(lanSt.url);
                  showToast('已复制局域网授权链接');
                }
              },
            })
          )
        )
      : null
  );

  return el('div', { className: 'page-body' }, syncPanel, lanPanel);
}

function render() {
  const root = document.getElementById('root');
  if (!root || !state.snapshot) return;

  const prevSessScroll = root.querySelector('.session-rows') ? root.querySelector('.session-rows').scrollTop : 0;
  const prevTransScroll = root.querySelector('.transcript-scroll') ? root.querySelector('.transcript-scroll').scrollTop : 0;

  clear(root);

  const snap = state.snapshot;
  const sidebar = renderSidebar(snap);
  const topbar = renderTopbar(snap);
  const body = state.view === 'engines'
    ? renderEnginesView(snap)
    : state.view === 'compare'
      ? renderCompareView(snap)
      : state.view === 'collab'
        ? renderCollabView(snap)
        : state.view === 'settings'
          ? renderSettingsView(snap)
          : renderHandoffView(snap);

  root.appendChild(el('div', { className: 'app-shell' }, sidebar, el('main', { className: 'main-area' }, topbar, body)));

  const nextSess = root.querySelector('.session-rows');
  const nextTrans = root.querySelector('.transcript-scroll');
  if (nextSess) nextSess.scrollTop = prevSessScroll;
  if (nextTrans) nextTrans.scrollTop = prevTransScroll;

  renderToastOnly();
  syncPhysicsTargets();
}

initLiquidPhysics();
setLiquidActive(initialSkin === 'liquid');
void refreshSnapshot(false);

setInterval(() => {
  const activeTag = document.activeElement ? document.activeElement.tagName : '';
  if (activeTag === 'INPUT' || activeTag === 'TEXTAREA') return;
  void api('/api/snapshot')
    .then((snap) => {
      state.snapshot = snap;
      render();
    })
    .catch(() => undefined);
}, 6000);
