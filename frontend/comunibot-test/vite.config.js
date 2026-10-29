import { defineConfig } from 'vite';

// Proxy local: no requiere habilitar CORS en la API.
export default defineConfig({
  server: {
    host: '127.0.0.1', port: 5173, strictPort: true,
    proxy: {
      '/api': { target: 'http://localhost:5105', changeOrigin: true },
      '/chat': { target: 'http://localhost:5105', changeOrigin: true },
    },
  },
});
