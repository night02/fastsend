import crypto from 'node:crypto';
import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { startSender } from '../lib/sender.js';
import { startReceiver } from '../lib/receiver.js';

const dir = await fs.mkdtemp(path.join(os.tmpdir(), 'fastsend-test-'));
const src = path.join(dir, 'orig.bin');
const dst = path.join(dir, 'copy.bin');

const data = crypto.randomBytes(12 * 1024 * 1024 + 4321);
await fs.writeFile(src, data);

const key = crypto.randomBytes(16);
const port = 19000 + Math.floor(Math.random() * 500);
const chunkSize = 2 * 1024 * 1024;

const server = await startSender({
  file: src,
  port,
  key,
  chunkSize,
  update: () => {},
});

const share = `fastsend://127.0.0.1:${port}/#${key.toString('base64url')}`;

await startReceiver({
  share,
  output: dst,
  workers: 4,
  force: false,
  update: () => {},
});

const out = await fs.readFile(dst);
const ok = out.equals(data);

console.log(ok ? 'OK: arquivo idêntico e hash conferido.' : 'FALHOU: conteúdo divergente.');

await new Promise((resolve) => server.close(resolve));
await fs.rm(dir, { recursive: true, force: true });
process.exitCode = ok ? 0 : 1;
