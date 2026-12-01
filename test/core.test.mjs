import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { redactText } from '../electron/services/redactor.mjs';
import { collectSnapshot, buildSessionHandoffPack } from '../electron/services/telemetry-engine.mjs';
import { WallpaperServer } from '../electron/services/wallpaper-server.mjs';
import { buildInjectionExpression, REVERT_EXPRESSION, CdpBeautifier } from '../electron/services/cdp-beautifier.mjs';
import { PtyManager, AGENT_PROFILES } from '../electron/services/pty-manager.mjs';
import { DEFAULT_SETTINGS } from '../electron/services/settings-store.mjs';

test('Redactor strips API keys, JWTs, emails, and CN phone numbers', () => {
  const dirty = 'KEY=sk-proj-1234567890abcdefghijklmno mail bob@corp.io tel 13812345678 ok dev@example.com';
  const res = redactText(dirty);
  assert.ok(!res.text.includes('sk-proj-1234567890abcdefghijklmno'));
  assert.ok(!res.text.includes('bob@corp.io'));
  assert.ok(!res.text.includes('13812345678'));
  assert.ok(res.text.includes('dev@example.com'));
  assert.ok(res.count >= 3);
});

test('TelemetryEngine collects 5 engines, remaining %, timeLeftFrac, and 14-day ledger', () => {
  const snap = collectSnapshot(DEFAULT_SETTINGS);
  assert.equal(snap.engines.length, 5);
  assert.equal(snap.ledger.last14Days.length, 14);
  for (const eng of snap.engines) {
    assert.ok(eng.remainingPercent >= 0 && eng.remainingPercent <= 100);
    assert.ok(eng.timeLeftFrac > 0 && eng.timeLeftFrac <= 1);
  }
  const pack = buildSessionHandoffPack(snap, '', 'Continue with sk-secret1234567890abcdef');
  assert.ok(!pack.text.includes('sk-secret1234567890abcdef'));
});

test('WallpaperServer serves HTTP 206 Range streams & CdpBeautifier builds clean scripts', async () => {
  const tmpFile = path.join(os.tmpdir(), `ad-wp-${Date.now()}.mp4`);
  fs.writeFileSync(tmpFile, Buffer.from('0123456789ABCDEF0123456789ABCDEF'));

  const srv = new WallpaperServer();
  const port = await srv.start();
  assert.ok(port > 0);
  srv.setActiveFile(tmpFile);
  const info = srv.getActiveMediaInfo();
  assert.equal(info.kind, 'video');

  const res = await fetch(info.url, { headers: { Range: 'bytes=0-9' } });
  assert.equal(res.status, 206);
  const buf = Buffer.from(await res.arrayBuffer());
  assert.equal(buf.length, 10);

  const expr = buildInjectionExpression(DEFAULT_SETTINGS.cdp, info);
  assert.ok(expr.includes('agentdock-cdp-style'));
  assert.ok(expr.includes('agentdock-wp-host'));
  assert.ok(expr.includes('agentdock-domain-burst'));
  assert.ok(REVERT_EXPRESSION.includes('reverted: true'));

  const cdp = new CdpBeautifier(srv);
  const scan = await cdp.scanTargets();
  assert.ok(Array.isArray(scan.themes) && scan.themes.length === 8);
  assert.equal(scan.apps.length, 7);
  for (const id of ['antigravity', 'claude', 'codex', 'cursor', 'windsurf', 'trae', 'vscode']) {
    assert.ok(scan.apps.some((a) => a.id === id), `missing target app ${id}`);
  }
  assert.ok(AGENT_PROFILES.opencode && AGENT_PROFILES['cursor-agent']);

  srv.stop();
  fs.unlinkSync(tmpFile);
});

test('PtyManager spawns interactive Windows terminal pane and relays output', async () => {
  let output = '';
  const mgr = new PtyManager((_id, chunk) => {
    output += chunk;
  });

  const created = await mgr.createPane({ paneId: 't1', profileId: 'shell', cwd: process.cwd() });
  assert.equal(created.ok, true);
  mgr.writePane('t1', 'echo AGENTDOCK_PTY_OK\r\n');

  for (let i = 0; i < 28 && !output.includes('AGENTDOCK_PTY_OK'); i++) {
    await new Promise((r) => setTimeout(r, 100));
  }
  assert.ok(output.includes('AGENTDOCK_PTY_OK'));
  mgr.killAll();
});
