import crypto from 'node:crypto';
import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawn } from 'node:child_process';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..');
const dir = await fs.mkdtemp(path.join(os.tmpdir(), 'fastsend-cli-'));
const src = path.join(dir, 'orig.bin');
const dst = path.join(dir, 'copy.bin');
const data = crypto.randomBytes(3 * 1024 * 1024 + 777);
await fs.writeFile(src, data);

const port = 20000 + Math.floor(Math.random() * 500);
const uiSend = 21000 + Math.floor(Math.random() * 500);
const uiRecv = uiSend + 1;

const sender = spawn(process.execPath, [
  path.join(root, 'fastsend.js'),
  'send', src,
  '--port', String(port),
  '--chunk-size', '1',
  '--ui-port', String(uiSend),
], { cwd: root, stdio: ['ignore', 'pipe', 'pipe'] });

let out = '';
const inviteCode = await new Promise((resolve, reject) => {
  const timer = setTimeout(() => reject(new Error('timeout esperando o código')), 15000);
  sender.stdout.on('data', (chunk) => {
    out += chunk.toString();
    const m = out.match(/FS-[0-9A-Z-]{20,}/);
    if (m) { clearTimeout(timer); resolve(m[0]); }
  });
  sender.stderr.on('data', (c) => { out += c.toString(); });
  sender.on('exit', (code) => reject(new Error('sender saiu ' + code + ': ' + out)));
});

const receiver = spawn(process.execPath, [
  path.join(root, 'fastsend.js'),
  'join', inviteCode, dst,
  '--workers', '3',
  '--ui-port', String(uiRecv),
], { cwd: root, stdio: ['ignore', 'pipe', 'pipe'] });

let recvOut = '';
receiver.stdout.on('data', (c) => { recvOut += c.toString(); });
receiver.stderr.on('data', (c) => { recvOut += c.toString(); });

const code = await new Promise((resolve) => receiver.on('exit', resolve));
sender.kill('SIGTERM');

const ok = code === 0 && (await fs.readFile(dst)).equals(data);
console.log(ok ? 'OK CLI: envio e recebimento funcionaram.' : 'FALHOU CLI:\n' + recvOut);

await fs.rm(dir, { recursive: true, force: true });
process.exitCode = ok ? 0 : 1;
