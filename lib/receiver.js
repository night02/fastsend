import net from 'node:net';
import fs from 'node:fs/promises';
import { accessSync } from 'node:fs';
import crypto from 'node:crypto';
import path from 'node:path';
import {
  SocketReader,
  clientHandshake,
  sendJson,
  recvJson,
  recvFrame,
  parseChunk,
  chunkAad,
  fileIdFromKey,
} from './protocol.js';

class Scheduler {
  constructor(total, completed) {
    this.total = total;
    this.completed = new Set(completed);
    this.inflight = new Set();
    this.next = 0;
  }

  take() {
    while (this.next < this.total) {
      const i = this.next++;
      if (!this.completed.has(i)) {
        this.inflight.add(i);
        return i;
      }
    }
    return null;
  }

  done(i) {
    this.inflight.delete(i);
    this.completed.add(i);
  }

  fail(i) {
    this.inflight.delete(i);
    this.completed.delete(i);
    this.next = Math.min(this.next, i);
  }

  get remaining() {
    return this.total - this.completed.size;
  }
}

function parseShare(share) {
  let u;
  try {
    u = new URL(share);
  } catch {
    throw new Error('Link inválido. Esperado: fastsend://IP:PORTA/#CHAVE');
  }
  const port = Number(u.port || 7777);
  const key = Buffer.from((u.hash || '').slice(1), 'base64url');
  if (key.length !== 16) throw new Error('Chave do link inválida. Use um código FS-...');
  return { key, endpoints: [{ host: u.hostname, port }] };
}

async function connectedSocket(host, port, timeout = 2500) {
  const socket = net.createConnection({ host, port });
  socket.setNoDelay(true);
  try {
    await new Promise((resolve, reject) => {
      const timer = setTimeout(() => reject(new Error(`timeout ao conectar em ${host}:${port}`)), timeout);
      const cleanup = () => clearTimeout(timer);
      socket.once('connect', () => { cleanup(); resolve(); });
      socket.once('error', (err) => { cleanup(); reject(err); });
    });
    return socket;
  } catch (err) {
    socket.destroy();
    throw err;
  }
}

async function connectAny(endpoints) {
  let lastError = null;
  for (const ep of endpoints) {
    try {
      const socket = await connectedSocket(ep.host, ep.port);
      return socket;
    } catch (err) {
      lastError = err;
    }
  }
  throw lastError || new Error('Nenhum endereço do convite estava alcançável.');
}

async function fetchManifest(target, preferredChunk = 0) {
  const socket = await connectAny(target.endpoints);
  const reader = new SocketReader(socket);
  try {
    const connKey = await clientHandshake(socket, target.key);
    await sendJson(socket, connKey, { op: 'manifest', pv: 2, preferredChunk });
    const m = await recvJson(reader, connKey);
    if (!m.ok) throw new Error(m.error || 'Falha ao buscar manifesto.');
    return m;
  } finally {
    socket.destroy();
  }
}

function chunkLength(manifest, i) {
  const off = i * manifest.chunkSize;
  return Math.min(manifest.chunkSize, manifest.size - off);
}

async function loadState(statePath, fid, manifest) {
  try {
    const s = JSON.parse(await fs.readFile(statePath, 'utf8'));
    const same =
      s.fileId === fid.toString('hex') &&
      s.size === manifest.size &&
      s.chunkSize === manifest.chunkSize &&
      s.chunks === manifest.chunks;
    if (same) return new Set(Array.isArray(s.completed) ? s.completed : []);
  } catch {
    // Sem estado válido: começa do zero.
  }
  return null;
}

async function saveState(statePath, fid, manifest, completed) {
  const tmp = `${statePath}.tmp`;
  const body = JSON.stringify({
    fileId: fid.toString('hex'),
    size: manifest.size,
    chunkSize: manifest.chunkSize,
    chunks: manifest.chunks,
    completed: [...completed].sort((a, b) => a - b),
  });
  await fs.writeFile(tmp, body, 'utf8');
  await fs.rename(tmp, statePath);
}

async function fetchHash(target) {
  const socket = await connectAny(target.endpoints);
  const reader = new SocketReader(socket);
  try {
    const connKey = await clientHandshake(socket, target.key);
    await sendJson(socket, connKey, { op: 'hash' });
    const m = await recvJson(reader, connKey);
    if (!m.ok || !m.sha256) throw new Error('Hash final não disponível no host.');
    return m.sha256;
  } finally {
    socket.destroy();
  }
}

async function worker(ctx) {
  const { endpoints, key, fid, manifest, statePath, handle, scheduler, update } = ctx;
  const pipelineDepth = 16;

  while (scheduler.remaining > 0) {
    let socket = null;
    let connected = false;
    const inFlight = [];
    try {
      socket = await connectAny(endpoints);
      const reader = new SocketReader(socket);
      const connKey = await clientHandshake(socket, key);
      ctx.connections += 1;
      connected = true;
      update({ connections: ctx.connections, status: 'baixando' });

      let saved = 0;
      while (scheduler.remaining > 0 || inFlight.length > 0) {
        while (inFlight.length < pipelineDepth && scheduler.remaining > 0) {
          const i = scheduler.take();
          if (i === null) break;
          await sendJson(socket, connKey, { op: 'chunk', i });
          inFlight.push(i);
        }
        if (inFlight.length === 0) break;

        const expected = inFlight[0];
        const pt = await recvFrame(reader, connKey, chunkAad(fid, expected));
        const { index, data } = parseChunk(pt);
        if (index !== expected) throw new Error('servidor respondeu outro chunk');

        inFlight.shift();
        const off = index * manifest.chunkSize;
        await handle.write(data, 0, data.length, off);
        await handle.sync();
        scheduler.done(index);

        ctx.downloaded += data.length;
        update({
          downloaded: ctx.downloaded,
          chunksDone: scheduler.completed.size,
        });

        saved += 1;
        if (saved % 2 === 0 || (scheduler.remaining === 0 && inFlight.length === 0)) {
          await saveState(statePath, fid, manifest, scheduler.completed);
        }
      }

      if (connected) {
        ctx.connections -= 1;
        connected = false;
        update({ connections: ctx.connections });
      }
      socket.destroy();
      return;
    } catch (err) {
      if (socket) socket.destroy();
      if (connected) {
        ctx.connections = Math.max(0, ctx.connections - 1);
        connected = false;
      }
      for (const i of inFlight) scheduler.fail(i);
      inFlight.length = 0;

      ctx.failures += 1;
      update({
        connections: ctx.connections,
        status: `reconectando (${ctx.failures})`,
      });
      if (ctx.failures > 200) throw err;
      await new Promise((resolve) => setTimeout(resolve, Math.min(3000, 250 * ctx.failures)));
    }
  }
}

async function verifyFile(filePath, expectedHex) {
  const hash = crypto.createHash('sha256');
  const handle = await fs.open(filePath, 'r');
  const buf = Buffer.allocUnsafe(16 * 1024 * 1024);
  let off = 0;
  const size = (await handle.stat()).size;
  try {
    while (off < size) {
      const want = Math.min(buf.length, size - off);
      const { bytesRead } = await handle.read(buf, 0, want, off);
      if (!bytesRead) break;
      hash.update(buf.subarray(0, bytesRead));
      off += bytesRead;
    }
  } finally {
    await handle.close();
  }
  return hash.digest('hex') === expectedHex;
}

export async function startReceiver({ share, target, output, workers, force, update }) {
  const destTarget = target || parseShare(share);

  // Estimativa simples de RTT para escolher tamanho de chunk mais eficiente.
  let preferredChunk = 32 * 1024 * 1024;
  try {
    const t0 = Date.now();
    const s = await connectAny(destTarget.endpoints);
    const rtt = Date.now() - t0;
    s.destroy();
    preferredChunk = rtt < 10 ? 16 * 1024 * 1024
      : rtt < 50 ? 32 * 1024 * 1024
      : 64 * 1024 * 1024;
  } catch {
    // Mantém padrão.
  }

  const manifest = await fetchManifest(destTarget, preferredChunk);
  const fid = fileIdFromKey(destTarget.key);
  let expectedHash = manifest.sha256 || '';

  const dest = path.resolve(output);
  const partPath = `${dest}.part`;
  const statePath = `${partPath}.fastsend-state.json`;

  if (fsSyncExists(dest)) {
    if (!force) {
      throw new Error('Arquivo de destino já existe. Use --force para sobrescrever.');
    }
    await fs.rm(dest, { force: true });
  }

  let previous = await loadState(statePath, fid, manifest);
  const fresh = previous === null || !fsSyncExists(partPath);
  if (fresh) previous = null;
  const completed = previous || new Set();

  const handle = await fs.open(partPath, fresh ? 'w' : 'r+');
  const st = await handle.stat();
  if (st.size !== manifest.size) await handle.truncate(manifest.size);

  let downloaded = 0;
  for (const i of completed) downloaded += chunkLength(manifest, i);

  update({
    mode: 'recv',
    file: manifest.name,
    size: manifest.size,
    total: manifest.size,
    downloaded,
    chunksDone: completed.size,
    chunksTotal: manifest.chunks,
    connections: 0,
    status: fresh ? 'conectando' : 'retomando',
    startedAt: Date.now(),
  });

  const ctx = {
    endpoints: destTarget.endpoints,
    key: destTarget.key,
    fid,
    manifest,
    partPath,
    statePath,
    handle,
    update,
    connections: 0,
    failures: 0,
    downloaded,
  };
  const scheduler = new Scheduler(manifest.chunks, completed);
  ctx.scheduler = scheduler;

  try {
    const maxWorkers = Math.max(1, workers);
    const pool = [];
    let activeWorkers = 0;
    const spawn = () => { pool.push(worker(ctx)); activeWorkers++; };
    const initial = Math.min(2, maxWorkers);
    for (let i = 0; i < initial; i++) spawn();

    let lastBytes = downloaded;
    let lastTime = Date.now();
    let best = 0;
    const adaptive = setInterval(() => {
      if (scheduler.remaining <= 0) return;
      const now = Date.now();
      const dt = (now - lastTime) / 1000;
      if (dt <= 0) return;
      const tp = (ctx.downloaded - lastBytes) / 1024 / 1024 / dt;
      if (tp > best * 1.1 && activeWorkers < maxWorkers) spawn();
      best = Math.max(best, tp);
      lastBytes = ctx.downloaded;
      lastTime = now;
    }, 2000);

    await Promise.all(pool);
    clearInterval(adaptive);
    update({ status: 'verificando integridade' });
    if (!expectedHash) expectedHash = await fetchHash(destTarget);

    const ok = await verifyFile(partPath, expectedHash);
    if (!ok) throw new Error('Hash final divergente. O arquivo pode estar corrompido.');

    await handle.close();
    await fs.rename(partPath, dest);
    await fs.rm(statePath, { force: true });
    update({ status: 'concluído', downloaded: manifest.size });
  } finally {
    try { clearInterval(adaptive); } catch { }
    await handle.close().catch(() => {});
  }
}

function fsSyncExists(p) {
  try {
    accessSync(p);
    return true;
  } catch {
    return false;
  }
}
