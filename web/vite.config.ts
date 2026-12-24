import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { VitePWA } from 'vite-plugin-pwa';
import pkg from './package.json' with { type: 'json' };

// base './' so the built app works from any folder or sub-path (GitHub Pages, Netlify, IIS…)
const apiTarget = process.env.API_URL ?? 'http://localhost:5050';

export default defineConfig({
  plugins: [
    react(),
    // Installable app: writes the manifest, and builds src/sw.ts to dist/sw.js with the list of files to keep offline.
    VitePWA({
      strategies: 'injectManifest',
      srcDir: 'src',
      filename: 'sw.ts',
      injectRegister: false, // main.tsx registers it
      injectManifest: { globPatterns: ['**/*.{html,js,css,woff2,png,svg}'], rollupFormat: 'iife' },
      manifest: {
        name: 'Habit Tracker',
        short_name: 'Habits',
        description: 'Track your habits, build discipline and keep your streaks alive.',
        start_url: './',
        scope: './',
        display: 'standalone',
        orientation: 'any',
        background_color: '#f4f5f7',
        theme_color: '#15803d',
        icons: [
          { src: 'icon-192.png', sizes: '192x192', type: 'image/png', purpose: 'any' },
          { src: 'icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'any' },
          { src: 'icon-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
          { src: 'icon.svg', sizes: 'any', type: 'image/svg+xml' },
        ],
      },
    }),
  ],
  base: './',
  // The version shown in the app comes from package.json (see src/lib/version.ts).
  define: { __APP_VERSION__: JSON.stringify(pkg.version) },
  // The API runs separately (dotnet run, port 5050). Proxying /api keeps the app and API on one
  // origin, so the session cookie is first-party and no CORS is needed.
  server: { host: true, proxy: { '/api': apiTarget } },
  preview: { host: true, proxy: { '/api': apiTarget } },
});
