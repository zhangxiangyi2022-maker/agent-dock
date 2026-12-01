import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';

const MIME_MAP = {
  '.mp4': 'video/mp4',
  '.webm': 'video/webm',
  '.mov': 'video/quicktime',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.webp': 'image/webp',
  '.gif': 'image/gif',
};

export class WallpaperServer {
  constructor() {
    this.port = 0;
    this.activeFile = '';
    this.server = null;
  }

  async start() {
    if (this.server && this.port > 0) return this.port;
    return new Promise((resolve) => {
      this.server = http.createServer((req, res) => this.handleRequest(req, res));
      this.server.listen(0, '127.0.0.1', () => {
        const addr = this.server.address();
        this.port = typeof addr === 'object' && addr ? addr.port : 0;
        resolve(this.port);
      });
    });
  }

  setActiveFile(filePath) {
    if (filePath && fs.existsSync(filePath)) {
      this.activeFile = path.resolve(filePath);
    } else {
      this.activeFile = '';
    }
  }

  getActiveMediaInfo() {
    if (!this.activeFile || !fs.existsSync(this.activeFile) || !this.port) {
      return { url: '', kind: 'none', fileName: '' };
    }
    const ext = path.extname(this.activeFile).toLowerCase();
    const isVideo = ext === '.mp4' || ext === '.webm' || ext === '.mov';
    const bust = fs.statSync(this.activeFile).mtimeMs | 0;
    return {
      url: `http://127.0.0.1:${this.port}/wallpaper?v=${bust}&ext=${encodeURIComponent(ext)}`,
      kind: isVideo ? 'video' : 'image',
      fileName: path.basename(this.activeFile),
    };
  }

  handleRequest(req, res) {
    res.setHeader('Access-Control-Allow-Origin', '*');
    res.setHeader('Cache-Control', 'no-cache');

    const urlObj = new URL(req.url || '/', `http://127.0.0.1:${this.port}`);
    let targetFile = this.activeFile;

    if (urlObj.pathname === '/thumb') {
      const qPath = urlObj.searchParams.get('p') || '';
      if (qPath && fs.existsSync(qPath)) targetFile = path.resolve(qPath);
    }

    if (!targetFile || !fs.existsSync(targetFile)) {
      res.writeHead(404);
      res.end('Not found');
      return;
    }

    const ext = path.extname(targetFile).toLowerCase();
    const mime = MIME_MAP[ext] || 'application/octet-stream';
    const stat = fs.statSync(targetFile);
    const total = stat.size;
    const range = req.headers.range;

    if (range) {
      const match = /bytes=(\d*)-(\d*)/.exec(range);
      const start = match && match[1] ? parseInt(match[1], 10) : 0;
      const end = match && match[2] ? Math.min(total - 1, parseInt(match[2], 10)) : total - 1;
      if (start >= total || start > end) {
        res.writeHead(416, { 'Content-Range': `bytes */${total}` });
        res.end();
        return;
      }
      res.writeHead(206, {
        'Content-Range': `bytes ${start}-${end}/${total}`,
        'Accept-Ranges': 'bytes',
        'Content-Length': end - start + 1,
        'Content-Type': mime,
      });
      fs.createReadStream(targetFile, { start, end }).pipe(res);
      return;
    }

    res.writeHead(200, {
      'Accept-Ranges': 'bytes',
      'Content-Length': total,
      'Content-Type': mime,
    });
    fs.createReadStream(targetFile).pipe(res);
  }

  // Auto-discover local Steam Wallpaper Engine Workshop videos/images + Pictures/Videos
  discoverLocalWallpapers() {
    const items = [];
    const seen = new Set();

    const candidateWorkshopDirs = [
      'C:\\Program Files (x86)\\Steam\\steamapps\\workshop\\content\\431960',
      'D:\\SteamLibrary\\steamapps\\workshop\\content\\431960',
      'E:\\SteamLibrary\\steamapps\\workshop\\content\\431960',
      'F:\\SteamLibrary\\steamapps\\workshop\\content\\431960',
      'D:\\Steam\\steamapps\\workshop\\content\\431960',
      'E:\\Steam\\steamapps\\workshop\\content\\431960',
    ];

    for (const wsDir of candidateWorkshopDirs) {
      if (!fs.existsSync(wsDir)) continue;
      try {
        const subDirs = fs.readdirSync(wsDir, { withFileTypes: true }).filter((d) => d.isDirectory()).slice(0, 80);
        for (const sub of subDirs) {
          const itemDir = path.join(wsDir, sub.name);
          const projPath = path.join(itemDir, 'project.json');
          let title = `Wallpaper #${sub.name}`;
          let mainFile = '';
          let previewFile = '';

          if (fs.existsSync(projPath)) {
            try {
              const pj = JSON.parse(fs.readFileSync(projPath, 'utf8'));
              if (pj.title) title = pj.title;
              if (pj.file) mainFile = path.join(itemDir, pj.file);
              if (pj.preview) previewFile = path.join(itemDir, pj.preview);
            } catch {
              // ignore malformed project.json
            }
          }

          if (!mainFile || !fs.existsSync(mainFile)) {
            const files = fs.readdirSync(itemDir);
            const vid = files.find((f) => /\.(mp4|webm)$/i.test(f));
            const img = files.find((f) => /\.(jpg|jpeg|png|webp)$/i.test(f) && !/^preview\./i.test(f));
            if (vid) mainFile = path.join(itemDir, vid);
            else if (img) mainFile = path.join(itemDir, img);
          }

          if (mainFile && fs.existsSync(mainFile)) {
            const ext = path.extname(mainFile).toLowerCase();
            if (!MIME_MAP[ext] || seen.has(mainFile)) continue;
            seen.add(mainFile);
            const thumb = previewFile && fs.existsSync(previewFile) ? previewFile : (!/\.(mp4|webm|mov)$/i.test(mainFile) ? mainFile : '');
            items.push({
              id: sub.name,
              title,
              filePath: mainFile,
              kind: /\.(mp4|webm|mov)$/i.test(mainFile) ? 'video' : 'image',
              thumbUrl: thumb && this.port ? `http://127.0.0.1:${this.port}/thumb?p=${encodeURIComponent(thumb)}` : '',
              source: 'Wallpaper Engine',
            });
          }
          if (items.length >= 36) break;
        }
      } catch {
        // ignore permission issues
      }
    }

    // Also check Windows Web/Wallpaper default backgrounds as clean starter images
    const winWallDir = 'C:\\Windows\\Web\\Wallpaper\\Windows';
    if (fs.existsSync(winWallDir)) {
      try {
        for (const f of fs.readdirSync(winWallDir)) {
          if (/\.(jpg|jpeg|png)$/i.test(f)) {
            const full = path.join(winWallDir, f);
            if (!seen.has(full)) {
              seen.add(full);
              items.push({
                id: `win-${f}`,
                title: `Windows 原生 · ${path.basename(f, path.extname(f))}`,
                filePath: full,
                kind: 'image',
                thumbUrl: this.port ? `http://127.0.0.1:${this.port}/thumb?p=${encodeURIComponent(full)}` : '',
                source: 'System',
              });
            }
          }
        }
      } catch {}
    }

    return items;
  }

  stop() {
    if (this.server) {
      try { this.server.close(); } catch {}
      this.server = null;
    }
  }
}
