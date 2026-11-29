import net from 'node:net';
import fs from 'node:fs/promises';
import crypto from 'node:crypto';
import path from 'node:path';
import {
  SocketReader,
  serverHandshake,
  recvJson,
  sendJson,
  sendFrame,
  chunkAad,
  chunkPlaintext,
  fileIdFromKey,
} from './protocol.js';

function toPosixRelative(value) {
  const clean = String(value)
    .replace(/\\/g, '/')
    .split('/')
    .filter((part) => part && part !== '.' && part !== '..')
    .join('/');
  if (!clean || clean.startsWith('/') || /^[A-Za-z]:/.test(clean)) {
    throw new Error('Nome de arquivo inseguro no manifesto.');
  }
  return clean;
}

/** Achata arquivos/pastas em uma sequência linear de bytes, igual ao Archive.cs. */
async function buildArchive(sources) {
  const collected = [];

  for (const [index, source] of sources.entries()) {
    const full = path.resolve(source);
    const st = await fs.stat(full);

    if (st.isDirectory()) {
      const root = path.basename(full);
      const nested = [];
      const walk = async (dir, prefix) => {
        const entries = await fs.readdir(dir, { withFileTypes: true });
        entries.sort((a, b) => a.name.localeCompare(b.name, 'en', { numeric: true }));
        for (const entry of entries) {
          const child = path.join(dir, entry.name);
          // Símbolos link são ignorados: não saímos da raiz e não há ciclos.
          if (entry.isDirectory()) await walk(child, `${prefix}${entry.name}/`);
          else if (entry.isFile()) {
            const childStat = await fs.stat(child);
            nested.push({ full: child, rel: `${prefix}${entry.name}`, size: childStat.size });
          }
        }
      };
      await walk(full, '');
      nested.sort((a, b) => a.rel.localeCompare(b.rel, 'en', { numeric: true }));
      for (const item of nested) {
        collected.push({
          full: item.full,
          rel: toPosixRelative(`${index}-${root}/${item.rel}`),
          size: item.size,
        });
      }
    } else if (st.isFile()) {
      collected.push({ full, rel: toPosixRelative(path.basename(full)), size: st.size });
    } else {
      throw new Error(`Caminho não é arquivo nem pasta: ${source}`);
    }
  }

  if (!collected.length) throw new Error('Nenhum arquivo encontrado para envio.');

  // Nomes repetidos (arquivos ou pastas com o mesmo nome) ganham o índice do argumento.
  const counts = new Map();
  for (const item of collected) counts.set(item.rel, (counts.get(item.rel) ?? 0) + 1);
  const used = new Set();
  for (const [index, item] of collected.entries()) {
    if (counts.get(item.rel) > 1) item.rel = `${index}-${item.rel}`;
    while (used.has(item.rel)) item.rel = `${index}-${item.rel}`;
    used.add(item.rel);
  }

  let size = 0;
  const entries = collected.map((item) => {
    const entry = { p: item.rel, s: item.size, o: size, full: item.full };
    size += item.size;
    return entry;
  });
  return { entries, size, displayName: `${entries.length} arquivos` };
}

/** Leitura aleatória sobre a concatenação dos arquivos, com handles em cache. */
function archiveReader(entries) {
  const handles = new Map();

  async function read(offset, length) {
    const out = Buffer.allocUnsafe(Math.max(0, length));
    let done = 0;
    let pos = offset;
    while (done < length) {
      const entry = entries.find((e) => e.s > 0 && pos >= e.o && pos < e.o + e.s);
      if (!entry) break;
      let handle = handles.get(entry.full);
      if (!handle) {
        handle = await fs.open(entry.full, 'r');
        handles.set(entry.full, handle);
      }
      const want = Math.min(length - done, entry.o + entry.s - pos);
      const { bytesRead } = await handle.read(out, done, want, pos - entry.o);
      if (!bytesRead) throw new Error('Arquivo de origem mudou durante o envio.');
      done += bytesRead;
      pos += bytesRead;
    }
    return out.subarray(0, done);
  }

  async function close() {
    for (const handle of handles.values()) await handle.close().catch(() => {});
    handles.clear();
  }

  return { read, close };
}

async function isFile(source) {
  try {
    return (await fs.stat(path.resolve(source))).isFile();
  } catch {
    return false;
  }
}

/** Nomes que aparecerão no manifesto; usado pelo CLI para exibir a lista. */
export async function listSendEntries(sources) {
  if (!Array.isArray(sources) || !sources.length) return [];
  if (sources.length === 1 && await isFile(sources[0])) {
    return [path.basename(path.resolve(sources[0]))];
  }
  return (await buildArchive(sources)).entries.map((entry) => entry.p);
}

export async function startSender({ file, files, port, key, chunkSize, update }) {
  const sources = Array.isArray(files) && files.length ? files : null;
  let fullPath = null;
  let archive = null;

  if (!sources || (sources.length === 1 && await isFile(sources[0]))) {
    // Modo de arquivo único: manifesto e leitura exatamente como antes.
    fullPath = path.resolve(sources ? sources[0] : file);
    const st = await fs.stat(fullPath);
    if (!st.isFile()) throw new Error('O caminho informado não é um arquivo.');
  } else {
    archive = await buildArchive(sources);
  }

  const size = archive ? archive.size : (await fs.stat(fullPath)).size;
  const displayName = archive ? archive.displayName : path.basename(fullPath);
  let effectiveChunkSize = chunkSize > 0 ? chunkSize : 32 * 1024 * 1024;
  let chunks = Math.max(1, Math.ceil(size / effectiveChunkSize));
  let chunkSizeLocked = false;
  const fid = fileIdFromKey(key);

  update({
    mode: 'send',
    file: displayName,
    size,
    total: size,
    served: 0,
    connections: 0,
    status: 'esperando receptor',
    startedAt: Date.now(),
  });

  // Hash em segundo plano: permite responder manifesto sem bloquear o início.
  const hashPromise = (async () => {
    const hash = crypto.createHash('sha256');
    if (archive) {
      const reader = archiveReader(archive.entries);
      try {
        let off = 0;
        while (off < size) {
          const block = await reader.read(off, Math.min(16 * 1024 * 1024, size - off));
          if (!block.length) break;
          hash.update(block);
          off += block.length;
        }
      } finally {
        await reader.close();
      }
    } else {
      const handle = await fs.open(fullPath, 'r');
      const buf = Buffer.allocUnsafe(16 * 1024 * 1024);
      let off = 0;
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
    }
    return hash.digest('hex');
  })();

  let manifestPromise = null;
  async function getManifest(pv = 0, cs = effectiveChunkSize, ch = chunks) {
    if (pv < 2) {
      const sha = await hashPromise;
      if (!manifestPromise) {
        const manifest = {
          name: displayName,
          size,
          chunkSize: cs,
          chunks: ch,
          sha256: sha,
        };
        if (archive) manifest.files = archive.entries.map(({ p, s, o }) => ({ p, s, o }));
        manifestPromise = Promise.resolve(manifest);
      }
      const m = await manifestPromise;
      if (!m.sha256) m.sha256 = sha;
      return m;
    }

    if (hashPromise && (await Promise.race([hashPromise.then(() => true), Promise.resolve(false)]))) {
      const sha = await hashPromise;
      if (!manifestPromise) {
        const manifest = {
          name: displayName,
          size,
          chunkSize: cs,
          chunks: ch,
          sha256: sha,
        };
        if (archive) manifest.files = archive.entries.map(({ p, s, o }) => ({ p, s, o }));
        manifestPromise = Promise.resolve(manifest);
      }
      const m = await manifestPromise;
      if (!m.sha256) m.sha256 = sha;
      return m;
    }

    const manifest = {
      name: displayName,
      size,
      chunkSize: cs,
      chunks: ch,
      sha256: null,
    };
    if (archive) manifest.files = archive.entries.map(({ p, s, o }) => ({ p, s, o }));
    return manifest;
  }

  let connections = 0;
  let served = 0;
  const bump = () => update({ connections, served });

  const server = net.createServer((socket) => {
    socket.setNoDelay(true);
    const reader = new SocketReader(socket);
    let handle = null;
    let archiveHandle = null;
    let connected = false;

    (async () => {
      try {
        const connKey = await serverHandshake(reader, key);
        connections += 1;
        connected = true;
        bump();
        const readBuf = archive ? null : Buffer.allocUnsafe(effectiveChunkSize);

        while (true) {
          const msg = await recvJson(reader, connKey);

          if (msg.op === 'manifest') {
            if (msg.preferredChunk && !chunkSizeLocked) {
              const pc = Math.min(64 * 1024 * 1024, Math.max(8 * 1024 * 1024, Number(msg.preferredChunk)));
              if (Number.isFinite(pc)) {
                effectiveChunkSize = pc;
                chunks = Math.max(1, Math.ceil(size / effectiveChunkSize));
                chunkSizeLocked = true;
              }
            }
            const manifest = await getManifest(msg.pv || 0, effectiveChunkSize, chunks);
            await sendJson(socket, connKey, { ok: true, ...manifest });
          } else if (msg.op === 'hash') {
            const sha = await hashPromise;
            await sendJson(socket, connKey, { ok: true, sha256: sha });
          } else if (msg.op === 'chunk') {
            const i = Number(msg.i);
            if (!Number.isSafeInteger(i) || i < 0 || i >= chunks) {
              await sendJson(socket, connKey, { ok: false, error: 'índice de chunk inválido' });
              continue;
            }
            const off = i * effectiveChunkSize;
            const len = Math.min(effectiveChunkSize, size - off);
            let data;
            if (archive) {
              if (!archiveHandle) archiveHandle = archiveReader(archive.entries);
              data = await archiveHandle.read(off, len);
            } else {
              if (!handle) handle = await fs.open(fullPath, 'r');
              const { bytesRead } = await handle.read(readBuf, 0, len, off);
              data = Buffer.from(readBuf.subarray(0, bytesRead));
            }
            await sendFrame(socket, connKey, chunkPlaintext(i, data), chunkAad(fid, i));
            served += data.length;
            bump();
          } else if (msg.op === 'close') {
            break;
          } else {
            await sendJson(socket, connKey, { ok: false, error: 'operação desconhecida' });
          }
        }
      } catch {
        // Cliente desconectou / reboot rede / timeout: é normal durante retomada.
      } finally {
        if (handle) await handle.close().catch(() => {});
        if (archiveHandle) await archiveHandle.close();
        if (connected) {
          connections = Math.max(0, connections - 1);
          bump();
        }
        socket.destroy();
      }
    })();
  });

  await new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '0.0.0.0', resolve);
  });

  return server;
}
