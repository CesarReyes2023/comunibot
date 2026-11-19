import { writeFileSync } from 'node:fs';

const value = process.env.COMUNIBOT_API_ORIGIN;
if (!value) throw new Error('Define COMUNIBOT_API_ORIGIN con el origen HTTPS de Railway.');
const origin = new URL(value);
if (origin.protocol !== 'https:' || origin.username || origin.password ||
    origin.pathname !== '/' || origin.search || origin.hash) {
  throw new Error('COMUNIBOT_API_ORIGIN debe ser un origen HTTPS sin credenciales, ruta ni parametros.');
}
writeFileSync(new URL('../vercel.json', import.meta.url), JSON.stringify({
  $schema: 'https://openapi.vercel.sh/vercel.json',
  framework: 'vite',
  buildCommand: 'npm run build',
  outputDirectory: 'dist',
  rewrites: [
    { source: '/api/:path*', destination: origin.origin + '/api/:path*' },
    { source: '/chat', destination: origin.origin + '/chat' }
  ],
  headers: [
    { source: '/api/:path*', headers: [{ key: 'Cache-Control', value: 'no-store' }] },
    { source: '/chat', headers: [{ key: 'Cache-Control', value: 'no-store' }] }
  ]
}, null, 2) + '\n');
console.log('vercel.json configurado para desplegar desde frontend/comunibot-test.');