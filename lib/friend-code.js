/**
 * Convite de amizade FSF-... — equivalente a FastSend.App/FriendCode.cs.
 *
 * Formato (Base32 Crockford, grupos de 4, prefixo FSF-):
 *   [0] versão (2)
 *   [1] papel (2 = amizade)
 *   [2..17] id do perfil (16 bytes)
 *   [18..19] porta de controle (uint16 BE, 7781 por padrão)
 *   [20] quantidade de endpoints IPv4
 *   [21..] endpoints (4 bytes cada)
 *   [..] tamanho do nickname (1 byte) + nickname UTF-8 (até 31 bytes)
 *   [..] tamanho do avatar (1 byte) + avatar UTF-8 (até 15 bytes)
 *   [..] token do convite (16 bytes)
 *   [..] checksum XOR ^ 0xA5
 */

import os from 'node:os';
import dns from 'node:dns/promises';
import { encodeBase32, decodeBase32 } from './code.js';

export const FRIEND_PREFIX = 'FSF-';
export const DEFAULT_CONTROL_PORT = 7781;

function utf8Limit(text, maxBytes) {
  const safe = String(text ?? '');
  const bytes = Buffer.from(safe, 'utf8');
  if (bytes.length <= maxBytes) return bytes;

  // C# trunca por unidades UTF-16 e remove o último caractere até caber.
  let chars = safe.slice(0, maxBytes);
  while (Buffer.byteLength(chars, 'utf8') > maxBytes && chars.length > 0) {
    chars = chars.slice(0, -1);
  }
  return Buffer.from(chars, 'utf8');
}

function normalizeId(value) {
  const clean = String(value ?? '').replace(/-/g, '');
  if (!/^[0-9a-fA-F]{32}$/.test(clean)) {
    throw new Error('ID de perfil inválido (esperados 32 caracteres hexadecimais).');
  }
  return clean.toUpperCase();
}

function ipv4(host) {
  if (!/^\d{1,3}(?:\.\d{1,3}){3}$/.test(String(host))) {
    throw new Error(`Endpoint IPv4 inválido: ${host}`);
  }
  const parts = String(host).split('.').map(Number);
  if (parts.some((p) => !Number.isInteger(p) || p < 0 || p > 255)) {
    throw new Error(`Endpoint IPv4 inválido: ${host}`);
  }
  return parts;
}

function groups(raw) {
  return (raw.match(/.{1,4}/g) || [raw]).join('-');
}

export function buildFriendCode({ id, nickname, avatar, port, endpoints, token }) {
  const idBytes = Buffer.from(normalizeId(id), 'hex');
  if (!Buffer.isBuffer(token) || token.length !== 16) {
    throw new Error('O token do convite precisa ter 16 bytes.');
  }

  const nick = utf8Limit(nickname ?? 'Amigo', 31);
  const avatarBytes = utf8Limit(avatar ?? '#6366F1', 15);
  const eps = (endpoints || []).slice(0, 8);
  if (!eps.length) throw new Error('Nenhum endereço disponível para o convite.');

  const body = Buffer.alloc(21 + 4 * eps.length + 1 + nick.length + 1 + avatarBytes.length + 16);
  let o = 0;
  body[o++] = 2; // versão
  body[o++] = 2; // papel: amizade
  idBytes.copy(body, o);
  o += 16;
  body.writeUInt16BE(port, o);
  o += 2;
  body[o++] = eps.length;
  for (const ep of eps) {
    for (const part of ipv4(ep.host)) body[o++] = part;
  }
  body[o++] = nick.length;
  nick.copy(body, o);
  o += nick.length;
  body[o++] = avatarBytes.length;
  avatarBytes.copy(body, o);
  o += avatarBytes.length;
  token.copy(body, o);
  o += 16;

  const checksum = body.reduce((a, b) => a ^ b, 0) ^ 0xa5;
  const full = Buffer.concat([body, Buffer.from([checksum])]);
  return FRIEND_PREFIX + groups(encodeBase32(full));
}

export function parseFriendCode(input) {
  const str = String(input ?? '').trim().toUpperCase();
  if (!str.startsWith(FRIEND_PREFIX)) {
    throw new Error('Código inválido. Esperado FSF-XXXX-...');
  }

  const buf = decodeBase32(str.slice(FRIEND_PREFIX.length));
  if (buf.length < 40 || buf.length > 120) {
    throw new Error('Código de amizade truncado.');
  }

  const body = buf.subarray(0, -1);
  if (buf[buf.length - 1] !== (body.reduce((a, b) => a ^ b, 0) ^ 0xa5)) {
    throw new Error('Checksum do código não confere.');
  }

  let o = 0;
  const version = body[o++];
  const role = body[o++];
  if (version !== 2 || role !== 2) {
    throw new Error('Este não é um convite de amizade.');
  }

  const id = body.subarray(o, o + 16).toString('hex').toUpperCase();
  o += 16;
  const port = body.readUInt16BE(o);
  o += 2;
  const count = body[o++];

  const endpoints = [];
  for (let i = 0; i < count; i++) {
    if (o + 4 > body.length) throw new Error('Endereços incompletos.');
    endpoints.push({ host: [body[o++], body[o++], body[o++], body[o++]].join('.'), port });
  }

  if (o >= body.length) throw new Error('Nome incompleto.');
  const nickLen = body[o++];
  if (o + nickLen > body.length) throw new Error('Nome inválido.');
  const nickname = body.subarray(o, o + nickLen).toString('utf8');
  o += nickLen;

  if (o >= body.length) throw new Error('Avatar incompleto.');
  const avatarLen = body[o++];
  if (o + avatarLen > body.length) throw new Error('Avatar inválido.');
  const avatar = body.subarray(o, o + avatarLen).toString('utf8');
  o += avatarLen;

  if (o + 16 > body.length) throw new Error('Token incompleto.');
  const token = Buffer.from(body.subarray(o, o + 16));
  return { id, nickname, avatar, port, endpoints, token };
}

function isTailscale(host) {
  const b = ipv4(host);
  return b[0] === 100 && b[1] >= 64 && b[1] <= 127;
}

function isPrivate(host) {
  const b = ipv4(host);
  return (
    b[0] === 10 ||
    (b[0] === 172 && b[1] >= 16 && b[1] <= 31) ||
    (b[0] === 192 && b[1] === 168) ||
    (b[0] === 169 && b[1] === 254)
  );
}

/** Ordem igual a RemoteAccess.BuildEndpoints: Tailscale, host público, demais IPs, privados. */
export async function buildControlEndpoints(port, publicHost) {
  const hosts = [];
  for (const addrs of Object.values(os.networkInterfaces())) {
    for (const a of addrs || []) {
      if (a.family === 'IPv4' && !a.internal && !hosts.includes(a.address)) hosts.push(a.address);
    }
  }

  const publicIps = [];
  const configured = String(publicHost ?? '').trim().replace(/:\d+$/, '');
  if (configured) {
    try {
      const resolved = await dns.lookup(configured, { family: 4, all: true });
      for (const a of resolved.slice(0, 2)) publicIps.push(a.address);
    } catch {
      // DDNS pode estar temporariamente indisponível; o convite segue com os IPs locais.
    }
  }

  const unique = [];
  for (const host of [
    ...hosts.filter(isTailscale),
    ...publicIps,
    ...hosts.filter((h) => !isTailscale(h) && !isPrivate(h)),
    ...hosts.filter((h) => isPrivate(h)),
  ]) {
    if (!unique.includes(host)) unique.push(host);
  }
  if (!unique.length) unique.push('127.0.0.1');
  return unique.slice(0, 8).map((host) => ({ host, port }));
}

/** Serialização usada em CtrlMsg.endpoints (CtrlProto.SerializeEndpoints). */
export function serializeEndpoints(endpoints) {
  return (endpoints || []).slice(0, 8).map((e) => `${e.host}:${e.port}`).join(',');
}

/** Contraparte de CtrlProto.ParseEndpoints / ParseEndpoint. */
export function parseEndpoints(value) {
  if (!value || !String(value).trim()) return [];
  const out = [];
  for (const piece of String(value).split(',')) {
    const text = piece.trim();
    const at = text.lastIndexOf(':');
    if (at <= 0 || at === text.length - 1) continue;
    const host = text.slice(0, at);
    const port = Number(text.slice(at + 1));
    if (Number.isInteger(port) && port > 0 && port <= 65535) out.push({ host, port });
  }
  return out.slice(0, 8);
}

/** CtrlProto.WithRemote: garante que o IP visto pelo servidor venha primeiro. */
export function withRemote(endpoints, remoteIp, port) {
  const list = [];
  for (const ep of endpoints || []) {
    if (!list.some((e) => e.host === ep.host && e.port === ep.port)) list.push(ep);
  }
  const kept = list.slice(0, 8);
  if (remoteIp) {
    const index = kept.findIndex((e) => e.host === remoteIp && e.port === port);
    if (index >= 0) kept.splice(index, 1);
    kept.unshift({ host: remoteIp, port });
  }
  return kept.slice(0, 8);
}

export function shortId(id) {
  const clean = String(id ?? '').replace(/-/g, '').toUpperCase();
  return 'FSU-' + (clean.length >= 8 ? clean.slice(0, 8) : clean.padEnd(8, '0'));
}
