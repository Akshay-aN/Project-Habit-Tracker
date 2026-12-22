import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// base './' so the built app works from any folder or sub-path (GitHub Pages, Netlify, IIS…)
export default defineConfig({
  plugins: [react()],
  base: './',
  server: { host: true },
  preview: { host: true },
  build: {
    rollupOptions: {
      // The service worker is written in TypeScript (src/sw.ts) and built to a fixed name, dist/sw.js.
      input: { main: 'index.html', sw: 'src/sw.ts' },
      output: {
        entryFileNames: (chunk) => (chunk.name === 'sw' ? 'sw.js' : 'assets/[name]-[hash].js'),
      },
    },
  },
});
