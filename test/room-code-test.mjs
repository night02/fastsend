/** Código curto da sala e resolução local, com os mesmos vetores do C#. */
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { isRoomCode, newRoomCode, normalizeRoomCode, roomCodeFromBytes } from '../lib/room-code.js';
import { findRoom, saveRoom } from '../lib/room-store.js';

const tmp = await fs.mkdtemp(path.join(os.tmpdir(), 'fastsend-room-'));
const roomsFile = path.join(tmp, 'rooms.json');

assert.equal(roomCodeFromBytes(Buffer.from('abcdef01', 'hex')), 'NWVVR1');
assert.equal(isRoomCode('NWVVR1'), true);
assert.equal(isRoomCode('nwvvr1'), true);
assert.equal(isRoomCode('FS-NWVVR1'), false);
assert.equal(normalizeRoomCode('nw-vv r1'), 'NWVVR1');
assert.equal(normalizeRoomCode('ILOOUL'), '1100V1');
assert.equal(newRoomCode().length, 6);

await saveRoom('nwvvr1', 'FS-TESTE-COMPLETO', roomsFile);
assert.equal(await findRoom('NWVVR1', roomsFile), 'FS-TESTE-COMPLETO');
assert.equal(await findRoom('AAAAAA', roomsFile), null);

console.log('OK: código de sala de 6 caracteres e armazenamento local funcionaram.');
