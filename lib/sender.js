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

export async function startSender({ file, port, key, chunkSize, update }) {
  const fullPath = path.resolve(file);
  const st = await fs.stat(fullPath);
  if (!st.isFile()) throw new Error('O caminho informado não é um arquivo.');

  const size = st.size;
  const chunks = Math.max(1, Math.ceil(size / chunkSize));
  const fid = fileIdFromKey(key);

  update({
    mode: 'send',
    file: path.basename(fullPath),
    size,
    total: size,
    served: 0,
    connections: 0,
    status: 'esperando receptor',
    startedAt: Date.now(),
  });

  let manifestPromise = null;
  function getManifest() {
    if (!manifestPromise) manifestPromise = computeManifest();
    return manifestPromise;
  }

  async function computeManifest() {
    const hash = crypto.createHash('sha256');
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
    return {
      name: path.basename(fullPath),
      size,
      chunkSize,
      chunks,
      sha256: hash.digest('hex'),
    };
  }

  let connections = 0;
  let served = 0;
  const bump = () => update({ connections, served });

  const server = net.createServer((socket) => {
    socket.setNoDelay(true);
    const reader = new SocketReader(socket);
    let handle = null;
    let connected = false;

    (async () => {
      try {
        const connKey = await serverHandshake(reader, key);
        connections += 1;
        connected = true;
        bump();
        const readBuf = Buffer.allocUnsafe(chunkSize);

        while (true) {
          const msg = await recvJson(reader, connKey);

          if (msg.op === 'manifest') {
            const manifest = await getManifest();
            await sendJson(socket, connKey, { ok: true, ...manifest });
          } else if (msg.op === 'chunk') {
            const i = Number(msg.i);
            if (!Number.isSafeInteger(i) || i < 0 || i >= chunks) {
              await sendJson(socket, connKey, { ok: false, error: 'índice de chunk inválido' });
              continue;
            }
            if (!handle) handle = await fs.open(fullPath, 'r');
            const off = i * chunkSize;
            const len = Math.min(chunkSize, size - off);
            const { bytesRead } = await handle.read(readBuf, 0, len, off);
            const data = Buffer.from(readBuf.subarray(0, bytesRead));
            await sendFrame(socket, connKey, chunkPlaintext(i, data), chunkAad(fid, i));
            served += bytesRead;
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
