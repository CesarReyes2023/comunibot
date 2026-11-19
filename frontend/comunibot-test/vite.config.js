import { defineConfig } from 'vite';

const apiTarget = process.env.COMUNIBOT_TEST_API_URL || 'http://127.0.0.1:5105';
if (!['http://127.0.0.1:5105', 'http://127.0.0.1:5106'].includes(apiTarget)) throw new Error('Solo se permiten las APIs locales de desarrollo o pruebas.');

// Proxy local: no requiere habilitar CORS en la API.
export default defineConfig({
  server: {
    host: '127.0.0.1', port: 5180, strictPort: true,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: true },
      '/chat': { target: apiTarget, changeOrigin: true },
      '/swagger': { target: apiTarget, changeOrigin: true },
    },
  },
});
