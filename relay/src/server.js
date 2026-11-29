import net from 'node:net';
import http from 'node:http';

const PORT = Number(process.env.PORT || 8080);
const HOST = process.env.HOST || '0.0.0.0';
const SESSION_TTL_MS = Math.max(30_000, Number(process.env.SESSION_TTL_MS || 600_000));
const MAX_SESSIONS = Math.max(10, Number(process.env.MAX_SESSIONS || 1000));

const sessions = new Map(); // id -> {sender, receiver, timer, paired}

function log(msg, extra = {}) { console.log(JSON.stringify({ ts: new Date().toISOString(), msg, ...extra })); }
function safeDestroy(s) { try { s.destroy(); } catch {} }
function cleanup(id, reason = 'cleanup') {
  const s = sessions.get(id); if (!s) return;
  sessions.delete(id);
  if (s.timer) clearTimeout(s.timer);
  for (const p of [s.sender, s.receiver]) if (p) safeDestroy(p);
  log('cleanup', { session: id.slice(0, 8), reason });
}
function schedule(id) {
  const s = sessions.get(id); if (!s) return;
  if (s.timer) clearTimeout(s.timer);
  s.timer = setTimeout(() => cleanup(id, 'expired'), SESSION_TTL_MS);
  s.timer.unref?.();
}
function getOrCreate(id) {
  let s = sessions.get(id);
  if (s) { schedule(id); return s; }
  if (sessions.size >= MAX_SESSIONS) throw Object.assign(new Error('too_many_sessions'), { code: 'too_many_sessions' });
  s = { sender: null, receiver: null, timer: null, paired: false };
  sessions.set(id, s); schedule(id); return s;
}
function sendJson(sock, obj) { try { sock.write(JSON.stringify(obj) + '\n'); } catch {} }
function pairIfReady(id) {
  const s = sessions.get(id);
  if (!s || s.paired || !s.sender || !s.receiver) return;
  s.paired = true;
  sendJson(s.sender, { op: 'paired', role: 'sender' });
  sendJson(s.receiver, { op: 'paired', role: 'receiver' });
  // pipe opaque bytes after paired message flush; clients must switch after receiving paired.
  s.sender.pipe(s.receiver);
  s.receiver.pipe(s.sender);
  const onClose = () => cleanup(id, 'peer_closed');
  s.sender.on('close', onClose); s.receiver.on('close', onClose);
  s.sender.on('error', onClose); s.receiver.on('error', onClose);
  log('paired', { session: id.slice(0, 8) });
}

const server = net.createServer((socket) => {
  socket.setNoDelay(true);
  let buf = '';
  let helloDone = false;
  const onData = (chunk) => {
    if (helloDone) return;
    buf += chunk.toString('utf8');
    const idx = buf.indexOf('\n');
    if (idx < 0) { if (buf.length > 64 * 1024) socket.destroy(); return; }
    helloDone = true;
    socket.off('data', onData);
    const line = buf.slice(0, idx).trim();
    const rest = buf.slice(idx + 1);
    let msg;
    try { msg = JSON.parse(line); } catch { socket.destroy(); return; }
    if (msg?.op !== 'hello' || msg?.v !== 1) { sendJson(socket, { op: 'error', code: 'bad_hello', message: 'Expected hello v1' }); socket.destroy(); return; }
    const role = msg.role === 'sender' || msg.role === 'receiver' ? msg.role : null;
    const session = typeof msg.session === 'string' ? msg.session.trim() : '';
    if (!role || session.length < 16 || session.length > 128) { sendJson(socket, { op: 'error', code: 'bad_request', message: 'Invalid role/session' }); socket.destroy(); return; }
    let s;
    try { s = getOrCreate(session); } catch (e) { sendJson(socket, { op: 'error', code: e.code || 'server_error', message: e.message }); socket.destroy(); return; }
    const existing = role === 'sender' ? s.sender : s.receiver;
    if (existing && !existing.destroyed) { sendJson(socket, { op: 'error', code: 'role_taken', message: 'Role already connected' }); socket.destroy(); return; }
    if (role === 'sender') s.sender = socket; else s.receiver = socket;
    sendJson(socket, { op: 'waiting', role });
    log('hello', { session: session.slice(0, 8), role });
    pairIfReady(session);
    if (rest.length) socket.unshift(Buffer.from(rest, 'utf8'));
  };
  socket.on('data', onData);
  socket.on('error', () => {});
});

const health = http.createServer((req, res) => {
  if (req.url === '/healthz') { res.writeHead(200, { 'content-type': 'text/plain' }); res.end('ok'); return; }
  res.writeHead(404); res.end('not found');
});

server.listen(PORT, HOST, () => log('listening', { host: HOST, port: server.address().port }));
health.listen(PORT + 1, HOST, () => log('health', { host: HOST, port: PORT + 1 }));
