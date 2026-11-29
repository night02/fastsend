/** Código curto da sala: 6 caracteres Crockford Base32, igual ao RoomCode.cs. */
import crypto from 'node:crypto';

export const ROOM_CODE_ALPHABET = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';
export const ROOM_CODE_LENGTH = 6;

const ALIASES = { I: '1', L: '1', O: '0', U: 'V' };

export function normalizeRoomCode(input) {
  const text = String(input ?? '').trim().toUpperCase().replace(/[-\s]/g, '');
  return [...text].map((c) => ALIASES[c] ?? c).join('');
}

export function isRoomCode(input) {
  const code = normalizeRoomCode(input);
  return code.length === ROOM_CODE_LENGTH && [...code].every((c) => ROOM_CODE_ALPHABET.includes(c));
}

export function newRoomCode() {
  let code = '';
  for (let i = 0; i < ROOM_CODE_LENGTH; i++) {
    code += ROOM_CODE_ALPHABET[crypto.randomInt(ROOM_CODE_ALPHABET.length)];
  }
  return code;
}

/** Codificação determinística para vetores de paridade com o C#. */
export function roomCodeFromBytes(bytes) {
  if (bytes.length !== 4) throw new Error('roomCodeFromBytes espera 4 bytes.');
  const value = bytes.readUInt32BE(0);
  let code = '';
  for (let i = 0; i < ROOM_CODE_LENGTH; i++) {
    code += ROOM_CODE_ALPHABET[(value >>> (25 - 5 * i)) & 31];
  }
  return code;
}
