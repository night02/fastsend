/**
 * Perfil local do CLI (sem servidor/conta), no mesmo espírito de ProfileStore.cs.
 * Arquivo padrão: %APPDATA%/FastSend/cli-profile.json
 * Sobrescrita para testes: FASTSEND_CLI_PROFILE=<caminho>
 */

import fs from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import crypto from 'node:crypto';

export const INVITE_TTL_MS = 7 * 24 * 60 * 60 * 1000;

// Mesmo cálculo de CtrlProto.KeyId, sem depender do módulo de protocolo.
function inviteKeyId(token) {
  return crypto.createHash('sha256').update(token).digest('hex').slice(0, 16);
}

const PALETTE = ['#6366F1', '#22D3EE', '#34D399', '#FBBF24', '#FB7185', '#A78BFA', '#60A5FA'];

export function defaultProfilePath() {
  if (process.env.FASTSEND_CLI_PROFILE) return path.resolve(process.env.FASTSEND_CLI_PROFILE);
  const appData = process.env.APPDATA || path.join(os.homedir(), 'AppData', 'Roaming');
  return path.join(appData, 'FastSend', 'cli-profile.json');
}

function newId() {
  return crypto.randomBytes(16).toString('hex').toUpperCase();
}

function defaultState() {
  const id = newId();
  return {
    version: 1,
    id,
    nickname: 'Usuario' + id.slice(0, 4),
    avatar: PALETTE[crypto.randomInt(PALETTE.length)],
    createdAt: new Date().toISOString(),
    contacts: [],
    invites: [],
  };
}

/** Carrega, normaliza e remove convites expirados (7 dias, como PruneInvites). */
export async function loadProfile(profilePath = defaultProfilePath()) {
  let state;
  try {
    state = JSON.parse(await fs.readFile(profilePath, 'utf8'));
  } catch {
    state = null;
  }

  if (!state || typeof state !== 'object' || !/^[0-9a-fA-F]{32}$/.test(String(state.id ?? '').replace(/-/g, ''))) {
    state = defaultState();
    state.id = state.id.replace(/-/g, '').toUpperCase();
  } else {
    state.id = String(state.id).replace(/-/g, '').toUpperCase();
  }

  const nickname = String(state.nickname ?? '').trim();
  state.nickname = nickname ? [...nickname].slice(0, 24).join('') : 'Usuario' + state.id.slice(0, 4);
  state.avatar = String(state.avatar ?? '').trim() || PALETTE[0];
  state.createdAt = state.createdAt || new Date().toISOString();
  state.contacts = Array.isArray(state.contacts) ? state.contacts.filter((c) => c && c.id && c.secret) : [];
  state.invites = Array.isArray(state.invites) ? state.invites : [];

  const cutoff = Date.now() - INVITE_TTL_MS;
  state.invites = state.invites.filter((t) => {
    const when = Date.parse(t?.createdAt);
    return Number.isFinite(when) && when >= cutoff && /^[0-9a-fA-F]{32}$/.test(String(t.token ?? ''));
  });

  return state;
}

export async function saveProfile(state, profilePath = defaultProfilePath()) {
  await fs.mkdir(path.dirname(profilePath), { recursive: true });
  const tmp = `${profilePath}.tmp-${process.pid}-${crypto.randomBytes(4).toString('hex')}`;
  await fs.writeFile(tmp, JSON.stringify(state, null, 2) + '\n', { encoding: 'utf8', mode: 0o600 });
  await fs.rename(tmp, profilePath);
  return state;
}

export async function getProfile(profilePath) {
  return loadProfile(profilePath);
}

export async function updateProfile({ nickname, avatar }, profilePath) {
  const state = await loadProfile(profilePath);
  if (nickname !== undefined) {
    const name = String(nickname ?? '').trim();
    state.nickname = (name ? [...name].slice(0, 24).join('') : 'Usuario' + state.id.slice(0, 4));
  }
  if (avatar !== undefined) {
    const color = String(avatar ?? '').trim();
    state.avatar = color || PALETTE[0];
  }
  await saveProfile(state, profilePath);
  return state;
}

export async function addInviteToken(token, profilePath) {
  if (!Buffer.isBuffer(token) || token.length !== 16) throw new Error('O token do convite precisa ter 16 bytes.');
  const state = await loadProfile(profilePath);
  state.invites.push({ token: token.toString('hex'), createdAt: new Date().toISOString() });
  await saveProfile(state, profilePath);
  return state;
}

export async function addOrUpdateContact(contact, profilePath) {
  const state = await loadProfile(profilePath);
  const index = state.contacts.findIndex((c) => c.id === contact.id);
  if (index >= 0) state.contacts[index] = contact;
  else state.contacts.push(contact);
  state.contacts.sort((a, b) => String(a.name).localeCompare(String(b.name), 'pt-BR', { sensitivity: 'base' }));
  await saveProfile(state, profilePath);
  return state;
}

/** Remove o contato e revoga o convite/token local que o criou (se armazenado). */
export async function removeContact(id, profilePath) {
  const state = await loadProfile(profilePath);
  const contact = state.contacts.find((c) => c.id === id);
  if (!contact) return { state, contact: null, revoked: [] };

  state.contacts = state.contacts.filter((c) => c.id !== id);
  const revoked = [];
  if (contact.inviteKeyId) {
    state.invites = state.invites.filter((invite) => {
      const keyId = inviteKeyId(Buffer.from(String(invite.token), 'hex'));
      const match = keyId === String(contact.inviteKeyId).toLowerCase();
      if (match) revoked.push(keyId);
      return !match;
    });
  }
  await saveProfile(state, profilePath);
  return { state, contact, revoked };
}

export function resolveContact(contacts, query) {
  const raw = String(query ?? '').trim();
  if (!raw) return null;
  const upper = raw.toUpperCase();
  const needle = upper.startsWith('FSU-') ? upper.slice(4) : upper.replace(/-/g, '');
  return (
    contacts.find((c) => c.id === needle) ||
    (needle.length >= 4 ? contacts.find((c) => c.id.startsWith(needle)) : null) ||
    contacts.find((c) => String(c.name).toLowerCase() === raw.toLowerCase()) ||
    null
  );
}
