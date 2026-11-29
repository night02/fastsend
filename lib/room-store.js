/** Equivalente ao RoomStore.cs: código curto -> convite FS-... completo. */
import fs from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import { isRoomCode, normalizeRoomCode } from './room-code.js';

const MAX_ROOMS = 24;

/** Mesma validade das salas curtas do desktop (30 minutos). */
export const ROOM_TTL_MS = 30 * 60 * 1000;

export function defaultRoomStorePath() {
  if (process.env.FASTSEND_CLI_ROOMS) return path.resolve(process.env.FASTSEND_CLI_ROOMS);
  return path.join(os.homedir(), 'AppData', 'Roaming', 'FastSend', 'rooms.json');
}

async function readRooms(filePath) {
  try {
    const raw = await fs.readFile(filePath, 'utf8');
    const data = JSON.parse(raw);
    const rooms = Array.isArray(data.rooms) ? data.rooms : [];
    const cutoff = Date.now() - ROOM_TTL_MS;
    return rooms.filter((room) => {
      const created = Date.parse(room?.createdAt);
      return Number.isFinite(created) && created >= cutoff;
    });
  } catch {
    return [];
  }
}

async function writeRooms(filePath, rooms) {
  await fs.mkdir(path.dirname(filePath), { recursive: true });
  await fs.writeFile(filePath, JSON.stringify({ rooms: rooms.slice(0, MAX_ROOMS) }, null, 2), 'utf8');
}

export async function saveRoom(code, invite, filePath = defaultRoomStorePath()) {
  const normalized = normalizeRoomCode(code);
  if (!isRoomCode(normalized)) throw new Error('Código de sala inválido.');
  if (typeof invite !== 'string' || !invite.trim()) throw new Error('Convite completo inválido.');
  const rooms = (await readRooms(filePath)).filter((r) => normalizeRoomCode(r.code) !== normalized);
  rooms.unshift({ code: normalized, invite, createdAt: new Date().toISOString() });
  await writeRooms(filePath, rooms);
  return normalized;
}

export async function removeRoom(code, filePath = defaultRoomStorePath()) {
  const normalized = normalizeRoomCode(code);
  if (!isRoomCode(normalized)) return false;
  const rooms = await readRooms(filePath);
  const kept = rooms.filter((r) => normalizeRoomCode(r.code) !== normalized);
  if (kept.length === rooms.length) return false;
  await writeRooms(filePath, kept);
  return true;
}

export async function findRoom(code, filePath = defaultRoomStorePath()) {
  const normalized = normalizeRoomCode(code);
  if (!isRoomCode(normalized)) return null;
  const rooms = await readRooms(filePath);
  return rooms.find((r) => normalizeRoomCode(r.code) === normalized)?.invite ?? null;
}
