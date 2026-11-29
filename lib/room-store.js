/** Equivalente ao RoomStore.cs: código curto -> convite FS-... completo. */
import fs from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import { isRoomCode, normalizeRoomCode } from './room-code.js';

const MAX_ROOMS = 24;

export function defaultRoomStorePath() {
  if (process.env.FASTSEND_CLI_ROOMS) return path.resolve(process.env.FASTSEND_CLI_ROOMS);
  return path.join(os.homedir(), 'AppData', 'Roaming', 'FastSend', 'rooms.json');
}

async function readRooms(filePath) {
  try {
    const raw = await fs.readFile(filePath, 'utf8');
    const data = JSON.parse(raw);
    return Array.isArray(data.rooms) ? data.rooms : [];
  } catch {
    return [];
  }
}

export async function saveRoom(code, invite, filePath = defaultRoomStorePath()) {
  const normalized = normalizeRoomCode(code);
  if (!isRoomCode(normalized)) throw new Error('Código de sala inválido.');
  if (typeof invite !== 'string' || !invite.trim()) throw new Error('Convite completo inválido.');
  const rooms = (await readRooms(filePath)).filter((r) => normalizeRoomCode(r.code) !== normalized);
  rooms.unshift({ code: normalized, invite, createdAt: new Date().toISOString() });
  await fs.mkdir(path.dirname(filePath), { recursive: true });
  await fs.writeFile(filePath, JSON.stringify({ rooms: rooms.slice(0, MAX_ROOMS) }, null, 2), 'utf8');
  return normalized;
}

export async function findRoom(code, filePath = defaultRoomStorePath()) {
  const normalized = normalizeRoomCode(code);
  if (!isRoomCode(normalized)) return null;
  const rooms = await readRooms(filePath);
  return rooms.find((r) => normalizeRoomCode(r.code) === normalized)?.invite ?? null;
}
