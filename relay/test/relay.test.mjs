import test from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import net from 'node:net';

function waitListening(proc) {
  return new Promise((resolve, reject) => {
    let buf = '';
    proc.stdout.on('data', d => { buf += d.toString(); const m = buf.match(/"port":(\d+)/); if (m) resolve(Number(m[1])); });
    proc.stderr.on('data', d => buf += d.toString());
    proc.on('exit', code => reject(new Error('relay exited ' + code + ' ' + buf)));
    setTimeout(() => reject(new Error('timeout ' + buf)), 5000);
  });
}

function connectJson(port, hello) {
  return new Promise((resolve, reject) => {
    const sock = net.createConnection({ host: '127.0.0.1', port });
    let buf = Buffer.alloc(0);
    const messages = [];
    sock.on('connect', () => sock.write(JSON.stringify(hello) + '\n'));
    sock.on('data', (d) => {
      buf = Buffer.concat([buf, d]);
      while (true) {
        const idx = buf.indexOf(10); // \n
        if (idx < 0) break;
        const line = buf.slice(0, idx).toString('utf8').trim();
        buf = buf.slice(idx + 1);
        if (line) { try { messages.push(JSON.parse(line)); } catch {} }
        const paired = messages.find(m => m.op === 'paired');
        if (paired) { resolve({ sock, messages, rest: buf }); return; }
      }
    });
    sock.on('error', reject);
    setTimeout(() => reject(new Error('no paired: ' + JSON.stringify(messages))), 5000);
  });
}

test('relay pairs and pipes bytes', async () => {
  const proc = spawn(process.execPath, ['src/server.js'], { cwd: process.cwd(), env: { ...process.env, PORT: '0', HOST: '127.0.0.1' }, stdio: ['ignore', 'pipe', 'pipe'] });
  const port = await waitListening(proc);
  const session = 'sess_' + 'a'.repeat(20);
  const [s, r] = await Promise.all([
    connectJson(port, { op: 'hello', v: 1, role: 'sender', session }),
    connectJson(port, { op: 'hello', v: 1, role: 'receiver', session }),
  ]);
  assert.ok(s.messages.find(m => m.op === 'paired'));
  assert.ok(r.messages.find(m => m.op === 'paired'));

  const got = new Promise(resolve => {
    let b = Buffer.alloc(0);
    r.sock.on('data', d => { b = Buffer.concat([b, d]); if (b.length >= 4) resolve(b.slice(0, 4)); });
    if (r.rest.length) r.sock.emit('data', r.rest);
  });
  s.sock.write(Buffer.from([1,2,3,4]));
  assert.deepEqual(await got, Buffer.from([1,2,3,4]));
  s.sock.destroy(); r.sock.destroy(); proc.kill();
});
