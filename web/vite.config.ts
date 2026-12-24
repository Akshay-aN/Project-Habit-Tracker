import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import pkg from './package.json' with { type: 'json' };

// base './' so the built app works from any folder or sub-path (GitHub Pages, Netlify, IIS…)
const apiTarget = process.env.API_URL ?? 'http://localhost:5050';

export default defineConfig({
  plugins: [react()],
  base: './',
  // The version shown in the app comes from package.json (see src/lib/version.ts).
  define: { __APP_VERSION__: JSON.stringify(pkg.version) },
  // The API runs separately (dotnet run, port 5050). Proxying /api keeps the app and API on one
  // origin, so the session cookie is first-party and no CORS is needed.
  server: { host: true, proxy: { '/api': apiTarget } },
  preview: { host: true, proxy: { '/api': apiTarget } },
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
