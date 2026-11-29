import crypto from 'node:crypto';

export const MAGIC = Buffer.from('FASTSEND', 'ascii');
export const TYPE_JSON = 1;
export const TYPE_CHUNK = 2;

export function deriveKey(master, salt) {
  return Buffer.from(
    crypto.hkdfSync('sha256', master, salt, Buffer.from('fastsend-v1', 'ascii'), 16)
  );
}

export function fileIdFromKey(master) {
  return crypto.createHash('sha256').update(master).digest().subarray(0, 16);
}

export function chunkAad(fileId, index) {
  const b = Buffer.alloc(24);
  fileId.copy(b, 0);
  b.writeBigUInt64BE(BigInt(index), 16);
  return b;
}

/**
 * Leitor com buffer: evita perder bytes quando um evento 'data' traz
 * mais dados do que a leitura atual precisa.
 */
export class SocketReader {
  constructor(socket) {
    this.socket = socket;
    this.chunks = [];
    this.pos = 0;
    this.length = 0;
    this.ended = false;
    this.error = null;
    this.waiters = [];

    socket.on('data', (chunk) => {
      this.chunks.push(chunk);
      this.length += chunk.length;
      this._pump();
    });
    socket.on('end', () => {
      this.ended = true;
      this._pump();
    });
    socket.on('error', (err) => {
      this.error = err;
      this.ended = true;
      this._pump();
    });
  }

  _consume(n) {
    const out = Buffer.allocUnsafe(n);
    let off = 0;
    while (off < n) {
      const c = this.chunks[0];
      const avail = c.length - this.pos;
      const take = Math.min(avail, n - off);
      c.copy(out, off, this.pos, this.pos + take);
      off += take;
      this.pos += take;
      if (this.pos >= c.length) {
        this.chunks.shift();
        this.pos = 0;
      }
    }
    this.length -= n;
    return out;
  }

  _pump() {
    while (this.waiters.length && this.length >= this.waiters[0].n) {
      const w = this.waiters.shift();
      w.resolve(this._consume(w.n));
    }
    if (this.ended && this.waiters.length) {
      const w = this.waiters.shift();
      w.reject(this.error || new Error('conexão fechada antes de completar a leitura'));
      // rejeita os demais aguardando
      while (this.waiters.length) {
        const w2 = this.waiters.shift();
        w2.reject(this.error || new Error('conexão fechada'));
      }
    }
  }

  read(n) {
    if (this.length >= n) {
      return Promise.resolve(this._consume(n));
    }
    if (this.ended) {
      return Promise.reject(this.error || new Error('conexão fechada'));
    }
    return new Promise((resolve, reject) => {
      this.waiters.push({ n, resolve, reject });
    });
  }
}

export async function writeAll(socket, buf) {
  if (socket.destroyed) throw new Error('socket fechado');
  const ok = socket.write(buf);
  if (ok) return;
  await new Promise((resolve, reject) => {
    const cleanup = () => {
      socket.off('drain', onDrain);
      socket.off('error', onErr);
      socket.off('close', onClose);
    };
    const onDrain = () => { cleanup(); resolve(); };
    const onErr = (e) => { cleanup(); reject(e); };
    const onClose = () => { cleanup(); reject(new Error('socket fechado durante escrita')); };
    socket.once('drain', onDrain);
    socket.once('error', onErr);
    socket.once('close', onClose);
  });
}

function encryptFrame(key, plaintext, aad) {
  const iv = crypto.randomBytes(12);
  const cipher = crypto.createCipheriv('aes-128-gcm', key, iv);
  cipher.setAAD(aad);
  const ct = Buffer.concat([cipher.update(plaintext), cipher.final()]);
  const tag = cipher.getAuthTag();
  const body = Buffer.concat([iv, tag, ct]);
  const len = Buffer.alloc(4);
  len.writeUInt32BE(body.length, 0);
  return Buffer.concat([len, body]);
}

export async function sendFrame(socket, key, plaintext, aad = Buffer.alloc(0)) {
  await writeAll(socket, encryptFrame(key, plaintext, aad));
}

export async function recvFrame(reader, key, aad = Buffer.alloc(0)) {
  const lenBuf = await reader.read(4);
  const len = lenBuf.readUInt32BE(0);
  if (len < 28 || len > 512 * 1024 * 1024) {
    throw new Error(`frame inválido (${len} bytes)`);
  }
  const body = await reader.read(len);
  const iv = body.subarray(0, 12);
  const tag = body.subarray(12, 28);
  const ct = body.subarray(28);
  const decipher = crypto.createDecipheriv('aes-128-gcm', key, iv);
  decipher.setAAD(aad);
  decipher.setAuthTag(tag);
  return Buffer.concat([decipher.update(ct), decipher.final()]);
}

export async function sendJson(socket, key, obj) {
  const payload = Buffer.concat([
    Buffer.from([TYPE_JSON]),
    Buffer.from(JSON.stringify(obj), 'utf8'),
  ]);
  await sendFrame(socket, key, payload);
}

export async function recvJson(reader, key) {
  const pt = await recvFrame(reader, key);
  if (pt.length === 0 || pt[0] !== TYPE_JSON) {
    throw new Error('esperava mensagem JSON, recebi outro tipo');
  }
  return JSON.parse(pt.subarray(1).toString('utf8'));
}

export function chunkPlaintext(index, data) {
  const b = Buffer.allocUnsafe(9 + data.length);
  b[0] = TYPE_CHUNK;
  b.writeBigUInt64BE(BigInt(index), 1);
  data.copy(b, 9);
  return b;
}

export function parseChunk(pt) {
  if (pt.length < 9 || pt[0] !== TYPE_CHUNK) {
    throw new Error('esperava chunk, recebi outro tipo');
  }
  const index = Number(pt.readBigUInt64BE(1));
  return { index, data: pt.subarray(9) };
}

export async function clientHandshake(socket, master) {
  const salt = crypto.randomBytes(16);
  await writeAll(socket, Buffer.concat([MAGIC, salt]));
  return deriveKey(master, salt);
}

export async function serverHandshake(reader, master) {
  const magic = await reader.read(8);
  if (!magic.equals(MAGIC)) throw new Error('magic inválido (não é FastSend)');
  const salt = await reader.read(16);
  return deriveKey(master, salt);
}
