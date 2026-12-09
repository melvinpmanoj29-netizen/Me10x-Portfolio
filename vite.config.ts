import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), 'VITE_');
  return { plugins: [react(), tailwindcss()], server: {
    watch: { ignored: ['**/server/**/bin/**', '**/server/**/obj/**'] },
    proxy: { '/api': { target: env.VITE_DEV_API_TARGET || 'http://localhost:5080', changeOrigin: true } },
  } };
});
