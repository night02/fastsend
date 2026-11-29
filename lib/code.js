/**
 * Código de convite FastSend.
 *
 * Formato: FS-XXXX-XXXX-...  (Base32 Crockford, grupos de 4)
 *
 * Payload binário:
 *   [0] versão (1)
 *   [1] papel (1 = host envia o arquivo)
 *   [2..17] chave mestra (16 bytes)
 *   [18..19] porta TCP (uint16 BE)
 *   [20] quantidade de endpoints IPv4
 *   [21..] endpoints (4 bytes cada)
 *   [..] chunk size em MB (uint8)
 *   [..] checksum XOR ^ 0xA5
 */

const ALPHABET = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';
const DECODE = new Map([...ALPHABET].map((c, i) => [c, i]));

export function encodeBase32(buf) {
  let bits = 0;
  let value = 0;
  let out = '';
  for (const b of buf) {
    value = (value << 8) | b;
    bits += 8;
    while (bits >= 5) {
      out += ALPHABET[(value >>> (bits - 5)) & 31];
      bits -= 5;
    }
  }
  if (bits > 0) out += ALPHABET[(value << (5 - bits)) & 31];
  return out;
}

export function decodeBase32(str) {
  let bits = 0;
  let value = 0;
  const out = [];
  for (const raw of str.toUpperCase()) {
    const ch = raw === '-' || raw === ' ' ? '' : raw;
    if (!ch) continue;

    let v = DECODE.get(ch);
    if (v === undefined) {
      if (ch === 'I' || ch === 'L') v = 1;
      else if (ch === 'O') v = 0;
      else if (ch === 'U') v = 27;
      else throw new Error(`Caractere inválido no código: ${ch}`);
    }
    value = (value << 5) | v;
    bits += 5;
    if (bits >= 8) {
      out.push((value >>> (bits - 8)) & 0xff);
      bits -= 8;
    }
  }
  return Buffer.from(out);
}

function ipv4(host) {
  const parts = String(host).split('.').map(Number);
  if (parts.length !== 4 || parts.some((p) => !Number.isInteger(p) || p < 0 || p > 255)) {
    throw new Error(`Endpoint IPv4 inválido: ${host}`);
  }
  return parts;
}

export function buildCode({ key, port, endpoints, chunkSizeMB }) {
  if (!Buffer.isBuffer(key) || key.length !== 16) {
    throw new Error('A chave do convite precisa ter 16 bytes.');
  }
  const eps = (endpoints || []).slice(0, 8);
  if (!eps.length) throw new Error('Nenhum endereço para colocar no convite.');

  const body = Buffer.alloc(22 + 4 * eps.length);
  let o = 0;
  body[o++] = 1; // versão
  body[o++] = 1; // papel: host envia
  key.copy(body, o);
  o += 16;
  body.writeUInt16BE(port, o);
  o += 2;
  body[o++] = eps.length;
  for (const ep of eps) {
    for (const part of ipv4(ep.host)) body[o++] = part;
  }
  body[o++] = Math.min(255, Math.max(1, Math.round(chunkSizeMB)));

  const checksum = body.reduce((a, b) => a ^ b, 0) ^ 0xa5;
  const full = Buffer.concat([body, Buffer.from([checksum])]);
  const raw = encodeBase32(full);
  const groups = raw.match(/.{1,4}/g) || [raw];
  return `FS-${groups.join('-')}`;
}

export function parseCode(input) {
  const str = String(input || '').trim().toUpperCase();
  if (!str.startsWith('FS-')) {
    throw new Error('Código inválido. Esperado algo como FS-ABCD-EFGH-...');
  }
  const buf = decodeBase32(str.slice(3));
  if (buf.length < 23 || buf.length > 23 + 4 * 8) {
    throw new Error('Código truncado ou corrompido.');
  }

  const body = buf.subarray(0, -1);
  const checksum = buf[buf.length - 1];
  const expected = body.reduce((a, b) => a ^ b, 0) ^ 0xa5;
  if (checksum !== expected) {
    throw new Error('Código inválido (checksum não confere).');
  }

  let o = 0;
  const version = body[o++];
  const role = body[o++];
  if (version !== 1 || role !== 1) {
    throw new Error('Versão de código não suportada.');
  }

  const key = Buffer.from(body.subarray(o, o + 16));
  o += 16;
  const port = body.readUInt16BE(o);
  o += 2;
  const count = body[o++];

  const endpoints = [];
  for (let i = 0; i < count; i++) {
    const host = [body[o++], body[o++], body[o++], body[o++]].join('.');
    endpoints.push({ host, port });
  }
  const chunkSizeMB = body[o++] || 16;

  return { key, port, endpoints, chunkSizeMB, role };
}
