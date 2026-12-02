import { parentPort } from 'node:worker_threads';
import { collectSnapshot } from './telemetry-engine.mjs';

parentPort?.on('message', (msg) => {
  if (msg?.type === 'collect') {
    try {
      const snap = collectSnapshot(msg.settings);
      parentPort?.postMessage({ id: msg.id, ok: true, snap });
    } catch (err) {
      parentPort?.postMessage({ id: msg.id, ok: false, error: String(err?.message || err) });
    }
  }
});
