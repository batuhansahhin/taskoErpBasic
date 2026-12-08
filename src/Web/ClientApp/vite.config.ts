import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

const target =
  process.env['services__webapi__https__0'] ||
  process.env['services__webapi__http__0'] ||
  'http://localhost:5106';

const proxyOptions = { target, secure: false, changeOrigin: true };

// https://vitejs.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: parseInt(process.env.PORT || '5188', 10),
    proxy: {
      '/api': proxyOptions,
      '/mock-marketplaces': proxyOptions,
      '/openapi': proxyOptions,
      '/scalar': proxyOptions,
      '/weatherforecast': proxyOptions,
      '/WeatherForecast': proxyOptions,
    },
  },
  build: {
    outDir: 'build',
  },
});
