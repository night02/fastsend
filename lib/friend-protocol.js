/**
 * Canal de controle de amizade — equivalente a FriendProtocol.cs + FriendService.cs.
 * FCTRL + salt(16) + keyId(8) = SHA256(root)[0..8]; CtrlMsg em JSON dentro de
 * frames AES-GCM com chave HKDF-SHA256("fastsend-v1", 16 bytes).
 */

import net from 'node:net';
import crypto from 'node:crypto';
import {
  deriveKey,
  SocketReader,
  writeAll,
  sendFrame,
  recvFrame,
} from './protocol.js';
import { parseEndpoints, serializeEndpoints, withRemote } from './friend-code.js';
import { normalizeRoomCode } from './room-code.js';
import { loadProfile, addOrUpdateContact } from './profile-store.js';

export const CONTROL_PORT = 7781;
export const CTRL_MAGIC = Buffer.from('FCTRL', 'ascii');
export const HELLO_LENGTH = 8 + 16 + 8;
const TYPE_JSON = 1;

/** CtrlProto.KeyId: 16 caracteres hex (8 bytes) do SHA-256 da raiz. */
export function ctrlKeyId(root) {
  return crypto.createHash('sha256').update(root).digest('hex').slice(0, 16);
}

function makeHello(root) {
  const salt = crypto.randomBytes(16);
  const hello = Buffer.alloc(HELLO_LENGTH);
  CTRL_MAGIC.copy(hello, 0);
  salt.copy(hello, 8);
  Buffer.from(ctrlKeyId(root), 'hex').copy(hello, 24);
  return { hello, key: deriveKey(root, salt) };
}

export async function writeCtrlHello(socket, root) {
  const { hello, key } = makeHello(root);
  await writeAll(socket, hello);
  return key;
}

/**
 * Contraparte de CtrlProto.ReadHelloAsync.
 * resolveRoot(keyId) deve retornar { root, source } ou null.
 */
export async function readCtrlHello(reader, resolveRoot) {
  const hello = await reader.read(HELLO_LENGTH);
  if (!hello.subarray(0, CTRL_MAGIC.length).equals(CTRL_MAGIC)) {
    throw new Error('Conexão não é do FastSend (FCTRL).');
  }
  const keyId = hello.subarray(24, 32).toString('hex').toLowerCase();
  const found = resolveRoot(keyId);
  if (!found || !found.root) {
    throw new Error('Esta conexão não é de um contato conhecido.');
  }
  return { key: deriveKey(found.root, hello.subarray(8, 24)), keyId, source: found.source };
}

export async function sendCtrl(socket, key, msg) {
  const payload = Buffer.concat([
    Buffer.from([TYPE_JSON]),
    Buffer.from(JSON.stringify(msg), 'utf8'),
  ]);
  await sendFrame(socket, key, payload);
}

export async function recvCtrl(reader, key) {
  const pt = await recvFrame(reader, key);
  if (!pt.length || pt[0] !== TYPE_JSON) throw new Error('Esperava mensagem CtrlMsg JSON.');
  return JSON.parse(pt.subarray(1).toString('utf8'));
}

export async function connectAny(endpoints, timeout = 2500) {
  let lastError = null;
  for (const ep of endpoints || []) {
    const socket = net.createConnection({ host: ep.host, port: ep.port });
    socket.setNoDelay(true);
    try {
      await new Promise((resolve, reject) => {
        const timer = setTimeout(() => reject(new Error(`timeout em ${ep.host}:${ep.port}`)), timeout);
        const cleanup = () => clearTimeout(timer);
        socket.once('connect', () => { cleanup(); resolve(); });
        socket.once('error', (err) => { cleanup(); reject(err); });
      });
      return socket;
    } catch (err) {
      socket.destroy();
      lastError = err;
    }
  }
  throw lastError || new Error('Nenhum endereço do convite estava alcançável.');
}

function normalizePeer(msg) {
  const id = String(msg.id ?? '').trim();
  const name = String(msg.name ?? '').trim() || 'Amigo';
  const avatar = String(msg.avatar ?? '').trim() || '#6366F1';
  return { id, name, avatar };
}

/**
 * CtrlMsg friend_request -> friend_reply, exatamente como SendFriendRequestAsync.
 * Retorna o contato que deve ser salvo localmente.
 */
export async function sendFriendRequest({ invite, profile, endpoints }) {
  const socket = await connectAny(invite.endpoints.length ? invite.endpoints : endpoints);
  const reader = new SocketReader(socket);
  try {
    const key = await writeCtrlHello(socket, invite.token);
    await sendCtrl(socket, key, {
      op: 'friend_request',
      id: profile.id,
      name: profile.nickname,
      avatar: profile.avatar,
      endpoints: serializeEndpoints(endpoints),
    });
    const reply = await recvCtrl(reader, key);
    if (reply.ok !== true) throw new Error(reply.error || 'Pedido de amizade recusado.');

    const secret = Buffer.from(String(reply.secret ?? ''), 'hex');
    if (secret.length !== 16) throw new Error('Resposta sem chave secreta válida.');
    return {
      id: String(reply.id ?? invite.id).replace(/-/g, '').toUpperCase(),
      name: String(reply.name ?? 'Amigo').trim() || 'Amigo',
      avatar: String(reply.avatar ?? '#6366F1').trim() || '#6366F1',
      endpoints: parseEndpoints(reply.endpoints),
      secret: secret.toString('hex'),
      inviteKeyId: ctrlKeyId(invite.token),
      addedAt: new Date().toISOString(),
    };
  } finally {
    socket.destroy();
  }
}

/** Pergunta a um amigo o convite completo de uma sala de 6 caracteres. */
export async function requestRoom({ contact, code }) {
  const socket = await connectAny(contact.endpoints);
  const reader = new SocketReader(socket);
  try {
    const key = await writeCtrlHello(socket, Buffer.from(contact.secret, 'hex'));
    await sendCtrl(socket, key, { op: 'room_lookup', code: normalizeRoomCode(code) });
    const reply = await recvCtrl(reader, key);
    return reply.ok === true && typeof reply.invite === 'string' ? reply.invite : null;
  } catch {
    return null;
  } finally {
    socket.destroy();
  }
}

export async function pingContact({ contact, profile }) {
  const socket = await connectAny(contact.endpoints);
  const reader = new SocketReader(socket);
  try {
    const key = await writeCtrlHello(socket, Buffer.from(contact.secret, 'hex'));
    await sendCtrl(socket, key, { op: 'ping', id: profile.id, name: profile.nickname });
    const reply = await recvCtrl(reader, key);
    return reply.op === 'pong' && reply.ok === true
      ? { online: true, message: reply.name || contact.name }
      : { online: false, message: reply.error || 'Resposta inesperada.' };
  } finally {
    socket.destroy();
  }
}

/** Resolve a raiz do hello: convites ativos primeiro, depois segredos de contatos. */
async function makeResolver(profilePath) {
  const state = await loadProfile(profilePath);
  return (keyId) => {
    const invite = state.invites.find((t) => ctrlKeyId(Buffer.from(String(t.token), 'hex')) === keyId);
    if (invite) return { root: Buffer.from(String(invite.token), 'hex'), source: 'invite' };
    const contact = state.contacts.find((c) => ctrlKeyId(Buffer.from(String(c.secret), 'hex')) === keyId);
    if (contact) return { root: Buffer.from(String(contact.secret), 'hex'), source: 'contact' };
    return null;
  };
}

/**
 * Servidor de controle headless (friend serve).
 * Aceita pedidos de amizade (autoaceite por padrão, como no desktop sem UI)
 * e responde ping, usando o mesmo handshake do C#.
 */
export function startControlServer({
  port = CONTROL_PORT,
  profilePath,
  publicHost,
  endpoints,
  onFriendRequest,
  roomLookup,
  log = () => {},
} = {}) {
  const server = net.createServer((socket) => {
    socket.setNoDelay(true);
    socket.setTimeout(15000);
    const reader = new SocketReader(socket);

    (async () => {
      try {
        const resolveRoot = await makeResolver(profilePath);
        const { key, keyId, source } = await readCtrlHello(reader, resolveRoot);
        const msg = await recvCtrl(reader, key);
        const remoteIp = socket.remoteAddress?.replace(/^::ffff:/, '');
        const state = await loadProfile(profilePath);

        if (msg.op === 'friend_request') {
          const peer = normalizePeer(msg);
          if (!peer.id) {
            await sendCtrl(socket, key, { ok: false, error: 'Pedido sem identidade.' });
            return;
          }
          const accepted = onFriendRequest ? await onFriendRequest(peer, keyId) : true;
          if (!accepted) {
            await sendCtrl(socket, key, { ok: false, error: 'Pedido recusado.' });
            return;
          }

          const secret = crypto.randomBytes(16);
          const contact = {
            id: peer.id.replace(/-/g, '').toUpperCase(),
            name: peer.name,
            avatar: peer.avatar,
            endpoints: withRemote(parseEndpoints(msg.endpoints), remoteIp, port),
            secret: secret.toString('hex'),
            inviteKeyId: source === 'invite' ? keyId : null,
            addedAt: new Date().toISOString(),
          };
          await addOrUpdateContact(contact, profilePath);
          log(`Pedido aceito de ${peer.name} (${contact.id}).`);

          await sendCtrl(socket, key, {
            op: 'friend_reply',
            ok: true,
            id: state.id,
            name: state.nickname,
            avatar: state.avatar,
            endpoints: serializeEndpoints(endpoints || []),
            secret: secret.toString('hex'),
          });
          return;
        }

        if (msg.op === 'ping') {
          await sendCtrl(socket, key, {
            op: 'pong',
            ok: true,
            id: state.id,
            name: state.nickname,
            avatar: state.avatar,
            lastSeen: new Date().toISOString(),
          });
          return;
        }

        if (msg.op === 'room_lookup') {
          const code = normalizeRoomCode(msg.code);
          const invite = roomLookup ? await roomLookup(code) : null;
          await sendCtrl(socket, key, {
            op: 'room_reply',
            ok: Boolean(invite),
            code,
            invite,
            error: invite ? null : 'Sala não encontrada neste contato.',
          });
          return;
        }

        if (msg.op === 'connect_request' || msg.op === 'transfer_invite') {
          await sendCtrl(socket, key, {
            ok: false,
            error: 'Este CLI aceita amizade e ping; para transferências use "join <codigo FS-...>".',
          });
          return;
        }

        await sendCtrl(socket, key, { ok: false, error: 'Operação desconhecida.' });
      } catch (err) {
        log(`Conexão de controle encerrada: ${err.message}`);
      } finally {
        socket.destroy();
      }
    })();
  });

  return new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '0.0.0.0', () => resolve(server));
  });
}
