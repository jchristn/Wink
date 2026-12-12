import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Wink dashboard build. The dev server and preview both listen on 8801 (plan D7).
// As nginx does in the Docker image, it passes API calls on to the server in WINK_SERVER_URL.
const serverUrl = process.env.WINK_SERVER_URL || 'http://127.0.0.1:8800';
const target = { target: serverUrl, xfwd: true };
const proxy = { '/api/': target, '/v1.0/': target, '/openapi.json': target, '/swagger': target };

export default defineConfig({
  plugins: [react()],
  server: {
    host: '127.0.0.1',
    port: 8801,
    strictPort: true,
    proxy
  },
  preview: {
    host: '127.0.0.1',
    port: 8801,
    strictPort: true,
    proxy
  },
  build: {
    outDir: 'dist',
    sourcemap: false,
    chunkSizeWarningLimit: 900,
    rollupOptions: {
      output: {
        manualChunks: {
          vendor: ['react', 'react-dom', 'react-router-dom'],
          i18n: ['i18next', 'react-i18next', 'i18next-browser-languagedetector']
        }
      }
    }
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.js'],
    css: false,
    include: ['src/**/*.test.{js,jsx}']
  }
});
