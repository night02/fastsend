import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseCode, buildCode } from '../lib/code.js';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..');
const selftest = path.join(root, 'FastSend.App', 'bin', 'Release', 'net10.0-windows', 'win-x64', 'selftest.txt');
const text = fs.readFileSync(selftest, 'utf8');
const code = text.match(/FS-[0-9A-Z-]+/)?.[0];
if (!code) throw new Error('código não encontrado no selftest.txt');

const parsed = parseCode(code);
console.log('Node leu código do C#:', {
  keyBytes: parsed.key.length,
  port: parsed.port,
  endpoints: parsed.endpoints,
  chunkMB: parsed.chunkSizeMB,
});

const rebuilt = buildCode({
  key: parsed.key,
  port: parsed.port,
  endpoints: parsed.endpoints,
  chunkSizeMB: parsed.chunkSizeMB,
});
console.log('Código reconstruído idêntico:', rebuilt === code);
if (rebuilt !== code) process.exitCode = 1;
