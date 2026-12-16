import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import path from 'path';
import {defineConfig} from 'vite';
import {VitePWA} from 'vite-plugin-pwa';

export default defineConfig(() => {
  return {
    base: '/Commonspoly2026/',
    plugins: [
      react(),
      tailwindcss(),
      VitePWA({
        registerType: 'prompt',
        includeAssets: ['apple-touch-icon.png', 'icon.svg', 'og-image.jpg'],
        manifest: {
          id: '/Commonspoly2026/',
          name: 'Commonspoly Edición Verde',
          short_name: 'Commonspoly',
          description:
            'Videojuego cooperativo 3D de gestión de bienes comunes y recursos públicos basado en la Edición Verde de Commonspoly.',
          theme_color: '#064e3b',
          background_color: '#0f172a',
          display: 'standalone',
          start_url: '/Commonspoly2026/',
          scope: '/Commonspoly2026/',
          icons: [
            {
              src: './pwa-192x192.png',
              sizes: '192x192',
              type: 'image/png',
              purpose: 'any',
            },
            {
              src: './pwa-512x512.png',
              sizes: '512x512',
              type: 'image/png',
              purpose: 'any',
            },
            {
              src: './pwa-maskable-512x512.png',
              sizes: '512x512',
              type: 'image/png',
              purpose: 'maskable',
            },
          ],
          shortcuts: [
            {
              name: 'Partida Rápida',
              short_name: 'Jugar',
              url: '/Commonspoly2026/?action=quick-start',
              icons: [{ src: './pwa-192x192.png', sizes: '192x192', type: 'image/png' }],
            },
            {
              name: 'Reto Diario',
              short_name: 'Reto Diario',
              url: '/Commonspoly2026/?action=daily-challenge',
              icons: [{ src: './pwa-192x192.png', sizes: '192x192', type: 'image/png' }],
            },
            {
              name: 'Manual de Reglas',
              short_name: 'Reglas',
              url: '/Commonspoly2026/?action=rules',
              icons: [{ src: './pwa-192x192.png', sizes: '192x192', type: 'image/png' }],
            },
          ],
        },
        workbox: {
          maximumFileSizeToCacheInBytes: 6 * 1024 * 1024,
          globPatterns: ['**/*.{js,css,html,ico,png,jpg,svg,woff,woff2,mp3,wav,ogg}'],
          runtimeCaching: [
            {
              urlPattern: /\.(?:mp3|wav|ogg)$/i,
              handler: 'CacheFirst',
              options: {
                cacheName: 'commonspoly-audio-cache',
                expiration: {
                  maxEntries: 30,
                  maxAgeSeconds: 60 * 60 * 24 * 180,
                },
                cacheableResponse: {
                  statuses: [0, 200],
                },
              },
            },
            {
              urlPattern: /\.(?:png|jpg|jpeg|svg|webp|glb|gltf)$/i,
              handler: 'CacheFirst',
              options: {
                cacheName: 'commonspoly-assets-cache',
                expiration: {
                  maxEntries: 50,
                  maxAgeSeconds: 60 * 60 * 24 * 180,
                },
                cacheableResponse: {
                  statuses: [0, 200],
                },
              },
            },
            {
              urlPattern: /^https:\/\/fonts\.googleapis\.com\/.*/i,
              handler: 'CacheFirst',
              options: {
                cacheName: 'google-fonts-cache',
                expiration: {
                  maxEntries: 10,
                  maxAgeSeconds: 60 * 60 * 24 * 365,
                },
                cacheableResponse: {
                  statuses: [0, 200],
                },
              },
            },
            {
              urlPattern: /^https:\/\/fonts\.gstatic\.com\/.*/i,
              handler: 'CacheFirst',
              options: {
                cacheName: 'gstatic-fonts-cache',
                expiration: {
                  maxEntries: 10,
                  maxAgeSeconds: 60 * 60 * 24 * 365,
                },
                cacheableResponse: {
                  statuses: [0, 200],
                },
              },
            },
          ],
        },
        devOptions: {
          enabled: true,
          type: 'module',
        },
      }),
    ],
    resolve: {
      alias: {
        '@': path.resolve(import.meta.dirname, '.'),
      },
    },
    build: {
      rollupOptions: {
        output: {
          manualChunks(id: string) {
            if (id.includes('/src/i18n/locales/')) {
              const file = id.split('/').pop()?.replace(/\.[tj]s$/, '') ?? 'locale';
              if (file !== 'es' && file !== 'en') return `locale-${file}`;
            }
            if (id.includes('/src/i18n/content/')) {
              const file = id.split('/').pop()?.replace(/\.[tj]s$/, '') ?? 'content';
              if (file !== 'es' && file !== 'en' && file !== 'index' && file !== 'types') {
                return `locale-content-${file}`;
              }
            }
            if (id.includes('/node_modules/react/') || id.includes('/node_modules/react-dom/') || id.includes('/node_modules/scheduler/')) {
              return 'react-vendor';
            }
            if (id.includes('/node_modules/gsap/')) {
              return 'gsap';
            }
            if (id.includes('/src/data/')) {
              return 'game-data';
            }
            if (id.includes('/src/store/')) {
              return 'game-store';
            }
            if (!id.includes('node_modules')) return undefined;
            if (id.includes('/three/')) return 'three';
            if (id.includes('/recharts/') || id.includes('/d3-') || id.includes('/d3/')) return 'charts';
            if (id.includes('/firebase/') || id.includes('/@firebase/')) return 'firebase';
            if (id.includes('/motion/') || id.includes('/framer-motion/') || id.includes('/lucide-react/') || id.includes('/canvas-confetti/')) {
              return 'ui';
            }
            if (id.includes('/i18next')) return 'i18n-core';
            return undefined;
          },
        },
      },
    },
    server: {
      // HMR is disabled in AI Studio via DISABLE_HMR env var.
      // Do not modify—file watching is disabled to prevent flickering during agent edits.
      hmr: process.env.DISABLE_HMR !== 'true',
      // Disable file watching when DISABLE_HMR is true to save CPU during agent edits.
      watch: process.env.DISABLE_HMR === 'true' ? null : {},
    },
  };
});
