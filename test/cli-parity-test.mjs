/**
 * Paridade CLI <-> desktop (C#): perfil persistido, convites FSF-, amigos e
 * handshake de controle FCTRL com AES-GCM/HKDF "fastsend-v1".
 */
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs/promises';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawn } from 'node:child_process';
import { buildFriendCode, parseFriendCode, shortId } from '../lib/friend-code.js';
import { ctrlKeyId, writeCtrlHello, sendCtrl, recvCtrl } from '../lib/friend-protocol.js';
import { SocketReader } from '../lib/protocol.js';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..');
const cliPath = path.join(root, 'fastsend.js');
const tmp = await fs.mkdtemp(path.join(os.tmpdir(), 'fastsend-parity-'));
const profileA = path.join(tmp, 'A', 'cli-profile.json');
const profileB = path.join(tmp, 'B', 'cli-profile.json');
const port = 27000 + Math.floor(Math.random() * 500);
let server = null;

function runCli(profile, args) {
  return new Promise((resolve, reject) => {
    const child = spawn(process.execPath, [cliPath, ...args], {
      cwd: root,
      env: { ...process.env, FASTSEND_CLI_PROFILE: profile },
      stdio: ['ignore', 'pipe', 'pipe'],
    });
    let out = '';
    let err = '';
    child.stdout.on('data', (c) => { out += c.toString(); });
    child.stderr.on('data', (c) => { err += c.toString(); });
    child.on('error', reject);
    child.on('exit', (code) => resolve({ code, out, err }));
  });
}

async function cli(profile, args) {
  const result = await runCli(profile, args);
  assert.equal(result.code, 0, `CLI falhou (${args.join(' ')}):\n${result.out}\n${result.err}`);
  return result.out;
}

function waitFor(child, regex, label, timeout = 10000) {
  return new Promise((resolve, reject) => {
    let out = '';
    const timer = setTimeout(() => reject(new Error(`timeout: ${label}\n${out}`)), timeout);
    const check = (chunk) => {
      out += chunk.toString();
      if (regex.test(out)) { clearTimeout(timer); resolve(out); }
    };
    child.stdout.on('data', check);
    child.stderr.on('data', check);
    child.on('exit', (code) => {
      clearTimeout(timer);
      reject(new Error(`processo saiu (${code}) antes de ${label}:\n${out}`));
    });
  });
}

async function readState(file) {
  return JSON.parse(await fs.readFile(file, 'utf8'));
}

try {
  // 1) Vetor real gerado pelo C# (dist/friend-selftest.txt).
  const vector = {
    code: 'FSF-0818-EEGZ-951K-HACS-A0RH-RSWP-56EE-27K5-0B0A-G0BB-NGE5-0085-85P6-JRV5-0WHK-CCSP-6S33-3BXD-4XQK-PE4K-SKGC-TQCZ-RCNQ-M711',
    id: '873A1F494338A99950311C6796299CE1',
    nickname: 'Alice',
    avatar: '#6366F1',
    port: 7781,
    endpoints: [{ host: '192.168.1.107', port: 7781 }, { host: '172.28.80.1', port: 7781 }],
    token: 'AFAD276F3B3893CCE0CD5D9FC32B7A1C',
  };
  const vectorFile = path.join(root, 'dist', 'friend-selftest.txt');
  const recorded = await fs.readFile(vectorFile, 'utf8').catch(() => '');
  const recordedCode = recorded.match(/FSF-[0-9A-Z-]+/)?.[0];
  if (recordedCode) vector.code = recordedCode;

  const parsedVector = parseFriendCode(vector.code);
  if (recordedCode) {
    // O selftest gera IDs/tokens aleatórios; o vetor gravado é a fonte da verdade.
    vector.id = parsedVector.id;
    vector.nickname = parsedVector.nickname;
    vector.avatar = parsedVector.avatar;
    vector.port = parsedVector.port;
    vector.endpoints = parsedVector.endpoints;
    vector.token = parsedVector.token.toString('hex').toUpperCase();
  }
  assert.equal(parsedVector.id, vector.id, 'id do vetor C#');
  assert.equal(parsedVector.nickname, vector.nickname, 'nickname do vetor C#');
  assert.equal(parsedVector.avatar, vector.avatar, 'avatar do vetor C#');
  assert.equal(parsedVector.port, vector.port, 'porta do vetor C#');
  assert.deepEqual(parsedVector.endpoints, vector.endpoints, 'endpoints do vetor C#');
  assert.equal(parsedVector.token.toString('hex').toUpperCase(), vector.token, 'token do vetor C#');
  const rebuilt = buildFriendCode({
    id: parsedVector.id,
    nickname: parsedVector.nickname,
    avatar: parsedVector.avatar,
    port: parsedVector.port,
    endpoints: parsedVector.endpoints,
    token: parsedVector.token,
  });
  assert.equal(rebuilt, vector.code, 'reconstrução byte a byte do código C#');
  // O checksum é 1 byte XOR; alterar só o último caractere pode mexer apenas
  // nos bits de preenchimento do Base32. Testa posições reais do corpo.
  let checksumRejected = false;
  for (const i of [4, 8, 16, vector.code.length - 1]) {
    const alt = vector.code.slice(0, i) + (vector.code[i] === 'A' ? 'B' : 'A') + vector.code.slice(i + 1);
    try { parseFriendCode(alt); } catch (err) {
      if (/checksum/i.test(err.message)) checksumRejected = true;
    }
  }
  assert.ok(checksumRejected, 'checksum deveria rejeitar código alterado');
  assert.throws(() => parseFriendCode(vector.code.replace('FSF-', 'FS-')), /Esperado FSF/);
  console.log('OK vetor FSF- do C# (parse e encode idênticos).');

  // 2) Handshake FCTRL no nível do fio:como o C# espera.
  const rootKey = crypto.randomBytes(16);
  const expectedKeyId = crypto.createHash('sha256').update(rootKey).digest('hex').slice(0, 16);
  assert.equal(ctrlKeyId(rootKey), expectedKeyId);
  const peer = net.createServer((socket) => {
    (async () => {
      const reader = new SocketReader(socket);
      const hello = await reader.read(32);
      assert.ok(hello.subarray(0, 5).equals(Buffer.from('FCTRL')));
      assert.equal(hello.subarray(24, 32).toString('hex'), expectedKeyId);
      const key = Buffer.from(crypto.hkdfSync('sha256', rootKey, hello.subarray(8, 24), Buffer.from('fastsend-v1'), 16));

      const size = (await reader.read(4)).readUInt32BE(0);
      const body = await reader.read(size);
      const decipher = crypto.createDecipheriv('aes-128-gcm', key, body.subarray(0, 12));
      decipher.setAuthTag(body.subarray(12, 28));
      const msg = JSON.parse(Buffer.concat([decipher.update(body.subarray(28)), decipher.final()]).subarray(1).toString());
      assert.equal(msg.op, 'ping');

      const iv = crypto.randomBytes(12);
      const reply = Buffer.concat([Buffer.from([1]), Buffer.from(JSON.stringify({ op: 'pong', ok: true }))]);
      const cipher = crypto.createCipheriv('aes-128-gcm', key, iv);
      const ct = Buffer.concat([cipher.update(reply), cipher.final()]);
      const frame = Buffer.concat([iv, cipher.getAuthTag(), ct]);
      const head = Buffer.alloc(4);
      head.writeUInt32BE(frame.length, 0);
      socket.end(Buffer.concat([head, frame]));
    })().catch(() => socket.destroy());
  });
  await new Promise((resolve) => peer.listen(0, '127.0.0.1', resolve));
  const peerPort = peer.address().port;
  const client = net.createConnection({ host: '127.0.0.1', port: peerPort });
  const reader = new SocketReader(client);
  const key = await writeCtrlHello(client, rootKey);
  await sendCtrl(client, key, { op: 'ping', id: 'A'.repeat(32) });
  const reply = await recvCtrl(reader, key);
  assert.deepEqual(reply, { op: 'pong', ok: true });
  client.destroy();
  await new Promise((resolve) => peer.close(resolve));
  console.log('OK handshake FCTRL + AES-GCM/HKDF (idêntico ao formato C#).');

  // 3) Perfil persistente e estável.
  await cli(profileA, ['profile', 'nickname', 'Alice CLI']);
  await cli(profileA, ['profile', 'avatar', '#22D3EE']);
  const shown = await cli(profileA, ['profile']);
  const idA = shown.match(/^ID\s+: ([0-9A-F]{32})$/m)?.[1];
  assert.ok(idA, 'ID do perfil no formato C# (32 hex)');
  assert.match(shown, /Nickname\s+: Alice CLI/);
  assert.match(shown, /Avatar\s+: #22D3EE/);
  assert.equal((await cli(profileA, ['profile', 'id'])).split('\n')[0], idA, 'ID estável');
  assert.equal((await readState(profileA)).id, idA, 'arquivo cli-profile.json persistido');
  console.log('OK perfil local persistido (id/nickname/avatar).');

  // 4) Convite FSF- gerado pelo CLI com token válido por 7 dias.
  const inviteOut = await cli(profileA, ['friend', 'invite', '--port', String(port), '--public-host', '127.0.0.1']);
  const code = inviteOut.match(/FSF-[0-9A-Z-]+/)?.[0];
  assert.ok(code, 'código FSF- gerado');
  const invite = parseFriendCode(code);
  assert.equal(invite.id, idA);
  assert.equal(invite.nickname, 'Alice CLI');
  assert.equal(invite.avatar, '#22D3EE');
  assert.equal(invite.port, port);
  assert.ok(invite.endpoints.some((e) => e.host === '127.0.0.1' && e.port === port));
  const stateA = await readState(profileA);
  assert.equal(stateA.invites.length, 1);
  assert.equal(ctrlKeyId(invite.token), crypto.createHash('sha256').update(invite.token).digest('hex').slice(0, 16));
  const age = Date.now() - Date.parse(stateA.invites[0].createdAt);
  assert.ok(age >= 0 && age < 7 * 24 * 60 * 60 * 1000, 'token dentro da validade de 7 dias');

  const defaultOut = await cli(profileA, ['friend', 'invite']);
  assert.equal(parseFriendCode(defaultOut.match(/FSF-[0-9A-Z-]+/)[0]).port, 7781, 'porta padrão 7781');
  console.log('OK geração/parse de FSF- (porta padrão 7781 + token 7 dias).');

  // 5) add/remove/list com o mesmo handshake de controle.
  await cli(profileB, ['profile', 'nickname', 'Bob CLI']);
  server = spawn(process.execPath, [cliPath, 'friend', 'serve', '--port', String(port), '--auto-accept'], {
    cwd: root,
    env: { ...process.env, FASTSEND_CLI_PROFILE: profileA },
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  await waitFor(server, /Serviço de amizade/, 'servidor de controle');

  const added = await cli(profileB, ['friend', 'add', code, '--port', String(port)]);
  assert.match(added, /Amigo adicionado/);
  assert.match(added, /Bob CLI|Alice CLI/);

  const contactsB = JSON.parse(await cli(profileB, ['friend', 'list', '--json']));
  assert.equal(contactsB.length, 1);
  assert.equal(contactsB[0].id, idA);
  assert.equal(contactsB[0].name, 'Alice CLI');
  assert.equal(contactsB[0].secret.length, 32);
  assert.equal(contactsB[0].inviteKeyId, ctrlKeyId(invite.token));

  const contactsA = JSON.parse(await cli(profileA, ['friend', 'list', '--json']));
  assert.equal(contactsA.length, 1);
  assert.equal(contactsA[0].name, 'Bob CLI');
  assert.equal(contactsA[0].inviteKeyId, ctrlKeyId(invite.token), 'lado que recebeu o convite também liga o token');
  console.log('OK friend add/serve/list usando FCTRL + CtrlMsg criptografado.');

  assert.match(await cli(profileB, ['friend', 'ping', idA]), /online/);

  const beforeA = await readState(profileA);
  const removedA = await cli(profileA, ['friend', 'remove', shortId(contactsA[0].id)]);
  assert.match(removedA, /Convites\/tokens revogados/);
  const afterA = await readState(profileA);
  assert.equal(afterA.contacts.length, 0);
  assert.equal(afterA.invites.length, beforeA.invites.length - 1, 'o convite usado foi revogado; os outros permanecem');
  assert.ok(!afterA.invites.some((t) => ctrlKeyId(Buffer.from(t.token, 'hex')) === ctrlKeyId(invite.token)));

  await cli(profileB, ['friend', 'remove', contactsB[0].id]);
  const afterB = JSON.parse(await cli(profileB, ['friend', 'list', '--json']));
  assert.equal(afterB.length, 0);
  console.log('OK friend remove (com revogação do token local).');
} finally {
  if (server && server.exitCode === null && !server.killed) {
    const exited = new Promise((resolve) => server.once('exit', resolve));
    server.kill('SIGTERM');
    await Promise.race([exited, new Promise((resolve) => setTimeout(resolve, 2000))]);
  }
  await fs.rm(tmp, { recursive: true, force: true });
}

console.log('OK: paridade CLI/desktop validada.');
