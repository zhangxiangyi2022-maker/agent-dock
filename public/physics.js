// Dual-Mode Physics Controller:
// - In default 'minimal' (cc-switch) mode: RAF loop is completely paused (0% idle CPU/GPU, zero motion distraction).
// - In optional 'liquid' (iOS 26) mode: runs 60/120Hz pointer-tracked crystal bevels + Force-Touch 3-phase tactile press!

const pointer = {
  targetX: -999,
  targetY: -999,
  x: -999,
  y: -999,
  vx: 0,
  vy: 0,
  active: false,
  insideWindow: false,
  down: false,
};

let liquidEnabled = false;
let rafId = 0;
let activePressedKey = null;
let activePressedStartedAt = 0;

const springStates = new Map();
let trackedGlass = [];
let rectsDirty = true;
let canvasEl = null;
let ctx = null;
let viewW = 1280;
let viewH = 840;
let dpr = 1;
let initialized = false;
let clock = 0;

let audioCtx = null;
function playForceTouchTaptic(isRelease) {
  if (!liquidEnabled) return;
  try {
    const Ctor = window.AudioContext || window.webkitAudioContext;
    if (!Ctor) return;
    if (!audioCtx) audioCtx = new Ctor();
    if (audioCtx.state === 'suspended') {
      void audioCtx.resume().catch(() => undefined);
    }
    const now = audioCtx.currentTime;
    const osc = audioCtx.createOscillator();
    const gain = audioCtx.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(isRelease ? 172 : 136, now);
    osc.frequency.exponentialRampToValueAtTime(isRelease ? 68 : 46, now + (isRelease ? 0.008 : 0.011));
    gain.gain.setValueAtTime(isRelease ? 0.028 : 0.042, now);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + (isRelease ? 0.009 : 0.012));
    osc.connect(gain);
    gain.connect(audioCtx.destination);
    osc.start(now);
    osc.stop(now + 0.014);
  } catch {
    // Optional audio
  }
}

const ambientOrbs = [
  { rx: 0.16, ry: 0.18, ampX: 0.08, ampY: 0.07, freqX: 0.28, freqY: 0.24, phase: 0.3, radius: 0.42, light: [165, 206, 252], dark: [28, 64, 142] },
  { rx: 0.82, ry: 0.22, ampX: 0.07, ampY: 0.09, freqX: 0.23, freqY: 0.30, phase: 2.1, radius: 0.40, light: [204, 215, 248], dark: [46, 56, 118] },
  { rx: 0.48, ry: 0.84, ampX: 0.10, ampY: 0.07, freqX: 0.21, freqY: 0.26, phase: 3.9, radius: 0.38, light: [168, 228, 232], dark: [18, 78, 110] },
];

const ripples = [];

function getOrCreateSpring(key) {
  let s = springStates.get(key);
  if (!s) {
    s = { tx: 0, ty: 0, vx: 0, vy: 0, sx: 1, sy: 1, vsx: 0, vsy: 0, lift: 0, vlift: 0, press: 0, vpress: 0 };
    springStates.set(key, s);
  }
  return s;
}

function resizeCanvas() {
  viewW = Math.max(320, window.innerWidth || 1280);
  viewH = Math.max(240, window.innerHeight || 840);
  dpr = Math.min(2, window.devicePixelRatio || 1);
  if (!canvasEl) canvasEl = document.getElementById('fluid-canvas');
  if (canvasEl && liquidEnabled) {
    const scale = 0.5 * dpr;
    canvasEl.width = Math.max(160, Math.round(viewW * scale));
    canvasEl.height = Math.round(viewH * scale);
    ctx = canvasEl.getContext('2d', { alpha: false });
    if (ctx) ctx.setTransform(scale, 0, 0, scale, 0, 0);
  }
  rectsDirty = true;
}

function measureTrackedRects() {
  for (let i = 0; i < trackedGlass.length; i++) {
    const item = trackedGlass[i];
    if (!item.node.isConnected) continue;
    const r = item.node.getBoundingClientRect();
    item.left = r.left;
    item.top = r.top;
    item.width = r.width;
    item.height = r.height;
  }
  rectsDirty = false;
}

export function syncPhysicsTargets() {
  if (!liquidEnabled) {
    trackedGlass = [];
    return;
  }
  const nodes = document.querySelectorAll('[data-glass]');
  trackedGlass = [];
  for (let i = 0; i < nodes.length; i++) {
    const node = nodes[i];
    const key = node.getAttribute('data-phys-key') || `auto-${i}`;
    const pressKind = node.getAttribute('data-press') || (node.tagName === 'BUTTON' ? 'pill' : '');
    trackedGlass.push({
      node,
      key,
      pressKind,
      magnetic: node.hasAttribute('data-magnetic'),
      magStrength: parseFloat(node.getAttribute('data-magnetic') || '0') || 0.16,
      left: 0,
      top: 0,
      width: 0,
      height: 0,
      spring: getOrCreateSpring(key),
    });
  }
  rectsDirty = true;
  measureTrackedRects();
}

function clearInlineTransforms() {
  const nodes = document.querySelectorAll('[data-glass]');
  for (let i = 0; i < nodes.length; i++) {
    const n = nodes[i];
    n.style.removeProperty('--prox');
    n.style.removeProperty('--press');
    n.style.transform = '';
  }
}

export function setLiquidActive(enabled) {
  const next = Boolean(enabled);
  if (liquidEnabled === next) {
    if (liquidEnabled) syncPhysicsTargets();
    return;
  }
  liquidEnabled = next;
  if (!canvasEl) canvasEl = document.getElementById('fluid-canvas');

  if (!liquidEnabled) {
    if (rafId) {
      cancelAnimationFrame(rafId);
      rafId = 0;
    }
    clearInlineTransforms();
    trackedGlass = [];
    return;
  }

  resizeCanvas();
  syncPhysicsTargets();
  startLoop();
}

function spawnRipple(x, y, strength = 1.0) {
  if (ripples.length > 6) ripples.shift();
  ripples.push({
    x,
    y,
    r: 8,
    maxR: 175 + strength * 85,
    alpha: Math.min(0.28, 0.16 * strength),
  });
}

function drawFluidLightField(speed) {
  if (!ctx) return;
  const isDark = document.documentElement.getAttribute('data-theme') === 'dark';

  ctx.globalCompositeOperation = 'source-over';
  ctx.fillStyle = isDark ? '#090c13' : '#edf1f7';
  ctx.fillRect(0, 0, viewW, viewH);

  ctx.globalCompositeOperation = isDark ? 'screen' : 'source-over';
  const minDim = Math.max(560, Math.min(viewW, viewH));

  for (let i = 0; i < ambientOrbs.length; i++) {
    const o = ambientOrbs[i];
    const cx = viewW * (o.rx + Math.sin(clock * o.freqX + o.phase) * o.ampX);
    const cy = viewH * (o.ry + Math.cos(clock * o.freqY + o.phase) * o.ampY);
    const rad = minDim * o.radius;
    const rgb = isDark ? o.dark : o.light;
    const alpha0 = isDark ? 0.25 : 0.34;

    const g = ctx.createRadialGradient(cx, cy, 0, cx, cy, rad);
    g.addColorStop(0, `rgba(${rgb[0]}, ${rgb[1]}, ${rgb[2]}, ${alpha0})`);
    g.addColorStop(0.55, `rgba(${rgb[0]}, ${rgb[1]}, ${rgb[2]}, ${(alpha0 * 0.38).toFixed(3)})`);
    g.addColorStop(1, `rgba(${rgb[0]}, ${rgb[1]}, ${rgb[2]}, 0)`);
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.arc(cx, cy, rad, 0, Math.PI * 2);
    ctx.fill();
  }

  if (pointer.active) {
    const pressBoost = pointer.down ? 0.14 : 0;
    const boost = Math.min(0.15, speed * 0.006) + pressBoost;
    const wakeR = (pointer.down ? 230 : 270) + speed * 2.2;
    const cg = ctx.createRadialGradient(pointer.x, pointer.y, 0, pointer.x, pointer.y, wakeR);
    if (isDark) {
      cg.addColorStop(0, `rgba(148, 212, 255, ${(0.20 + boost).toFixed(3)})`);
      cg.addColorStop(0.45, `rgba(99, 132, 232, ${(0.10 + boost * 0.4).toFixed(3)})`);
      cg.addColorStop(1, 'rgba(59, 130, 246, 0)');
    } else {
      cg.addColorStop(0, `rgba(255, 255, 255, ${(0.58 + boost).toFixed(3)})`);
      cg.addColorStop(0.40, `rgba(147, 208, 252, ${(0.24 + boost * 0.4).toFixed(3)})`);
      cg.addColorStop(1, 'rgba(147, 197, 253, 0)');
    }
    ctx.fillStyle = cg;
    ctx.beginPath();
    ctx.arc(pointer.x, pointer.y, wakeR, 0, Math.PI * 2);
    ctx.fill();
  }

  for (let i = ripples.length - 1; i >= 0; i--) {
    const rp = ripples[i];
    rp.r += (rp.maxR - rp.r) * 0.072 + 1.5;
    rp.alpha *= 0.945;
    if (rp.alpha < 0.006 || rp.r >= rp.maxR) {
      ripples.splice(i, 1);
      continue;
    }
    ctx.strokeStyle = isDark
      ? `rgba(224, 242, 254, ${rp.alpha.toFixed(3)})`
      : `rgba(255, 255, 255, ${Math.min(0.82, rp.alpha * 2.0).toFixed(3)})`;
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.arc(rp.x, rp.y, rp.r, 0, Math.PI * 2);
    ctx.stroke();
  }
}

function findDeepestPressableTarget(evTarget) {
  if (!evTarget || typeof evTarget.closest !== 'function') return null;
  const glassNode = evTarget.closest('[data-glass]');
  if (!glassNode || glassNode.disabled) return null;
  return glassNode.getAttribute('data-phys-key') || null;
}

function triggerReleasePop(key) {
  if (!key) return;
  const item = trackedGlass.find((g) => g.key === key);
  if (!item) return;
  const sp = item.spring;
  if (item.pressKind === 'pill' || item.pressKind === 'switch') {
    sp.vsx += 0.065;
    sp.vsy += 0.085;
    sp.vlift -= 1.2;
  } else if (item.pressKind === 'row') {
    sp.vsx += 0.025;
    sp.vsy += 0.032;
  }
}

function stepPhysicsFrame(dtSec) {
  if (!liquidEnabled) return;
  if (rectsDirty) measureTrackedRects();
  clock += dtSec;

  if (pointer.active) {
    pointer.vx = (pointer.vx + (pointer.targetX - pointer.x) * 0.28) * 0.68;
    pointer.vy = (pointer.vy + (pointer.targetY - pointer.y) * 0.28) * 0.68;
    pointer.x += pointer.vx;
    pointer.y += pointer.vy;
  }
  const speed = Math.hypot(pointer.vx, pointer.vy);
  drawFluidLightField(speed);

  const now = performance.now();
  const holdDurationMs = pointer.down && activePressedStartedAt > 0 ? now - activePressedStartedAt : 0;
  const holdBloom = Math.min(1, Math.max(0, (holdDurationMs - 140) / 220));

  for (let i = 0; i < trackedGlass.length; i++) {
    const item = trackedGlass[i];
    const node = item.node;
    if (item.width <= 1 || item.height <= 1) continue;

    const w = item.width;
    const h = item.height;
    const localX = pointer.x - item.left;
    const localY = pointer.y - item.top;

    const clampX = Math.max(0, Math.min(w, localX));
    const clampY = Math.max(0, Math.min(h, localY));
    const outDist = Math.hypot(localX - clampX, localY - clampY);
    const prox = pointer.active ? Math.max(0, Math.min(1, 1 - outDist / 195)) : 0;

    const sp = item.spring;
    const isPressedThis = pointer.down && activePressedKey === item.key && !node.disabled;

    const targetPress = isPressedThis ? 1 : 0;
    sp.vpress = (sp.vpress + (targetPress - sp.press) * 0.38) * 0.60;
    sp.press = Math.max(0, Math.min(1.18, sp.press + sp.vpress));
    const p = Math.min(1, sp.press);

    if (prox > 0.004 || p > 0.004) {
      const centerX = w * 0.5;
      const centerY = h * 0.5;
      const causticX = centerX - (localX - centerX) * 0.55;
      const causticY = centerY - (localY - centerY) * 0.55;

      node.style.setProperty('--mx', `${localX.toFixed(1)}px`);
      node.style.setProperty('--my', `${localY.toFixed(1)}px`);
      node.style.setProperty('--cx', `${causticX.toFixed(1)}px`);
      node.style.setProperty('--cy', `${causticY.toFixed(1)}px`);
      node.style.setProperty('--prox', Math.min(1, prox + p * 0.35).toFixed(3));
      node.style.setProperty('--press', p.toFixed(3));
    } else {
      node.style.setProperty('--prox', '0');
      node.style.setProperty('--press', '0');
    }

    if (item.magnetic || item.pressKind) {
      const centerX = w * 0.5;
      const centerY = h * 0.5;
      const isHovered = pointer.insideWindow && outDist <= 10;

      let targetTX = 0;
      let targetTY = 0;
      let targetSX = 1;
      let targetSY = 1;
      let targetLift = 0;

      if ((isHovered || isPressedThis) && !node.disabled && item.magnetic) {
        const stick = 1 + p * 0.4;
        targetTX = Math.max(-4.5, Math.min(4.5, (localX - centerX) * item.magStrength * stick));
        targetTY = Math.max(-3.2, Math.min(3.2, (localY - centerY) * item.magStrength * stick));
        targetSX = 1.024;
        targetSY = 1.024;
      }

      if (p > 0.002) {
        if (item.pressKind === 'pill' || item.pressKind === 'switch') {
          targetSX = targetSX * (1 - p) + (0.95 + holdBloom * 0.03) * p;
          targetSY = targetSY * (1 - p) + (0.905 + holdBloom * 0.02) * p;
          targetLift += 1.5 * p;
        } else if (item.pressKind === 'row') {
          targetSX = targetSX * (1 - p) + 0.986 * p;
          targetSY = targetSY * (1 - p) + 0.976 * p;
        }
      }

      sp.vx = (sp.vx + (targetTX - sp.tx) * 0.26) * 0.66;
      sp.vy = (sp.vy + (targetTY - sp.ty) * 0.26) * 0.66;
      sp.tx += sp.vx;
      sp.ty += sp.vy;

      sp.vsx = (sp.vsx + (targetSX - sp.sx) * 0.30) * 0.64;
      sp.vsy = (sp.vsy + (targetSY - sp.sy) * 0.30) * 0.64;
      sp.sx += sp.vsx;
      sp.sy += sp.vsy;

      sp.vlift = (sp.vlift + (targetLift - sp.lift) * 0.28) * 0.66;
      sp.lift += sp.vlift;

      const settled =
        Math.abs(sp.tx) < 0.04 &&
        Math.abs(sp.ty) < 0.04 &&
        Math.abs(sp.sx - 1) < 0.001 &&
        Math.abs(sp.sy - 1) < 0.001 &&
        Math.abs(sp.lift) < 0.04;

      if (settled) {
        if (node.style.transform) node.style.transform = '';
      } else {
        node.style.transform = `translate3d(${sp.tx.toFixed(2)}px, ${(sp.ty + sp.lift).toFixed(2)}px, 0) scale(${sp.sx.toFixed(4)}, ${sp.sy.toFixed(4)})`;
      }
    }
  }
}

function startLoop() {
  if (rafId || !liquidEnabled) return;
  let prevTs = performance.now();
  function loop(ts) {
    if (!liquidEnabled) {
      rafId = 0;
      return;
    }
    const dt = Math.min(0.05, Math.max(0.004, (ts - prevTs) / 1000));
    prevTs = ts;
    stepPhysicsFrame(dt);
    rafId = requestAnimationFrame(loop);
  }
  rafId = requestAnimationFrame(loop);
}

export function initLiquidPhysics() {
  if (initialized) return;
  initialized = true;

  window.addEventListener('resize', resizeCanvas, { passive: true });
  window.addEventListener('scroll', () => { rectsDirty = true; }, { passive: true, capture: true });

  window.addEventListener('pointermove', (ev) => {
    if (!liquidEnabled) return;
    if (!pointer.active) {
      pointer.x = ev.clientX;
      pointer.y = ev.clientY;
    }
    pointer.targetX = ev.clientX;
    pointer.targetY = ev.clientY;
    pointer.active = true;
    pointer.insideWindow = true;
  }, { passive: true });

  window.addEventListener('pointerdown', (ev) => {
    if (!liquidEnabled) return;
    if (ev.button !== undefined && ev.button !== 0) return;
    measureTrackedRects();
    pointer.targetX = ev.clientX;
    pointer.targetY = ev.clientY;
    pointer.x = ev.clientX;
    pointer.y = ev.clientY;
    pointer.active = true;
    pointer.insideWindow = true;
    pointer.down = true;
    activePressedStartedAt = performance.now();
    activePressedKey = findDeepestPressableTarget(ev.target);
    if (activePressedKey) {
      const hit = trackedGlass.find((g) => g.key === activePressedKey);
      if (hit) hit.spring.vpress += 0.34;
      playForceTouchTaptic(false);
    }
    spawnRipple(ev.clientX, ev.clientY, 1.3);
  }, { passive: true });

  const handlePointerRelease = () => {
    if (!pointer.down) return;
    pointer.down = false;
    if (activePressedKey) {
      triggerReleasePop(activePressedKey);
      playForceTouchTaptic(true);
      activePressedKey = null;
    }
    activePressedStartedAt = 0;
  };

  window.addEventListener('pointerup', handlePointerRelease, { passive: true });
  window.addEventListener('pointercancel', handlePointerRelease, { passive: true });
  window.addEventListener('blur', handlePointerRelease, { passive: true });

  document.addEventListener('pointerleave', () => {
    pointer.insideWindow = false;
  });

  window.__simulateLiquidPointer = (x, y, press = false) => {
    if (!liquidEnabled) return;
    resizeCanvas();
    measureTrackedRects();
    pointer.active = true;
    pointer.insideWindow = true;
    pointer.x = x - 30;
    pointer.y = y - 16;
    pointer.targetX = x;
    pointer.targetY = y;
    pointer.down = Boolean(press);
    if (press) {
      const elAtPt = document.elementFromPoint(x, y);
      activePressedKey = findDeepestPressableTarget(elAtPt);
      activePressedStartedAt = performance.now() - 180;
    }
    spawnRipple(x, y, 1.25);
    for (let i = 0; i < 22; i++) {
      stepPhysicsFrame(1 / 60);
    }
  };
}
