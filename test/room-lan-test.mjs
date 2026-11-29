/** Sala curta resolvida por broadcast LAN e transferência real CLI -> CLI. */
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs/promises';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawn } from 'node:child_process';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const cli = path.join(root, 'fastsend.js');
const tmp = await fs.mkdtemp(path.join(os.tmpdir(), 'fastsend-room-lan-'));
const src = path.join(tmp, 'origem.txt');
const dst = path.join(tmp, 'destino', 'recebido.txt');
const roomsHost = path.join(tmp, 'rooms-host.json');
const roomsJoiner = path.join(tmp, 'rooms-joiner.json');
const content = 'FastSend sala curta ' + crypto.randomUUID();

function freePort() {
  return new Promise((resolve, reject) => {
    const server = net.createServer();
    server.once('error', reject);
    server.listen(0, '127.0.0.1', () => {
      const port = server.address().port;
      server.close(() => resolve(port));
    });
  });
}

function run(args, env) {
  return new Promise((resolve, reject) => {
    const child = spawn(process.execPath, [cli, ...args], {
      cwd: root,
      env: { ...process.env, ...env },
      stdio: ['ignore', 'pipe', 'pipe'],
    });
    let out = '';
    let err = '';
    child.stdout.on('data', (c) => { out += c.toString(); });
    child.stderr.on('data', (c) => { err += c.toString(); });
    child.once('error', reject);
    child.once('exit', (code) => resolve({ code, out, err }));
  });
}

await fs.mkdir(path.dirname(dst), { recursive: true });
await fs.writeFile(src, content, 'utf8');

const port = await freePort();
const uiHost = await freePort();
const uiJoin = await freePort();
const hostEnv = { FASTSEND_CLI_ROOMS: roomsHost };
const child = spawn(process.execPath, [cli, 'send', src, '--port', String(port), '--ui-port', String(uiHost)], {
  cwd: root,
  env: { ...process.env, ...hostEnv },
  stdio: ['ignore', 'pipe', 'pipe'],
});
let hostOut = '';
child.stdout.on('data', (c) => { hostOut += c.toString(); });
child.stderr.on('data', (c) => { hostOut += c.toString(); });

try {
  const deadline = Date.now() + 10000;
  let match = null;
  while (Date.now() < deadline) {
    match = hostOut.match(/SALA \(6 caracteres\): ([0-9A-Z]{6})/);
    if (match) break;
    await new Promise((resolve) => setTimeout(resolve, 200));
  }
  assert.ok(match, `Host não anunciou a sala:\n${hostOut}`);
  const room = match[1];

  const joined = await run(['join', room, dst, '--workers', '4', '--ui-port', String(uiJoin), '--force'], {
    FASTSEND_CLI_ROOMS: roomsJoiner,
  });
  assert.equal(joined.code, 0, `join falhou:\n${joined.out}\n${joined.err}`);
  assert.equal(await fs.readFile(dst, 'utf8'), content);

  const saved = JSON.parse(await fs.readFile(roomsJoiner, 'utf8'));
  assert.equal(saved.rooms[0].code, room, 'sala curta não foi aprendida pela rede local');
  assert.match(saved.rooms[0].invite, /^FS-/);
  console.log('OK: sala de 6 caracteres resolvida na LAN e arquivo transferido.');
} finally {
  child.kill('SIGTERM');
  await new Promise((resolve) => child.once('exit', resolve));
  await fs.rm(tmp, { recursive: true, force: true });
}
