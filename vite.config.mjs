import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  base: './',
  plugins: [react(), tailwindcss()],
  esbuild: false,
  build: {
    target: 'esnext',
    minify: false,
    cssMinify: false,
    outDir: 'dist',
    emptyOutDir: true,
  },
  server: {
    port: 5179,
    strictPort: true,
  },
});
