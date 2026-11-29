/** Descoberta local por UDP broadcast, equivalente ao DiscoveryService.cs. */
import dgram from 'node:dgram';
import { isRoomCode, normalizeRoomCode } from './room-code.js';

export const DISCOVERY_PORT = 7784;

function broadcastSocket(onBind) {
  const socket = dgram.createSocket({ type: 'udp4', reuseAddr: true });
  socket.once('error', () => {});
  socket.bind(0, '0.0.0.0', () => {
    socket.setBroadcast(true);
    onBind?.(socket);
  });
  return socket;
}

function sendAd(socket, text) {
  try {
    const payload = Buffer.from(text, 'utf8');
    socket.send(payload, DISCOVERY_PORT, '255.255.255.255');
  } catch {}
}

export function startRoomBeacon(code, invite, intervalMs = 3000) {
  const normalized = normalizeRoomCode(code);
  if (!isRoomCode(normalized)) throw new Error('Código de sala inválido.');
  let current = invite;
  let timer = null;
  const socket = broadcastSocket(() => {
    const announce = () => sendAd(socket, `FSROOM1|${normalized}|${current}`);
    announce();
    timer = setInterval(announce, intervalMs);
  });
  return {
    update(nextInvite) { current = nextInvite; },
    close() {
      if (timer) clearInterval(timer);
      try { socket.close(); } catch {}
    },
  };
}

export function startNicknameBeacon(profile, tokenHex, controlPort, intervalMs = 3000) {
  const clean = String(profile.nickname ?? 'Amigo').replace(/[|\r\n]/g, ' ').slice(0, 24);
  let timer = null;
  const socket = broadcastSocket(() => {
    const announce = () => sendAd(socket, [
      'FSNICK1',
      profile.id,
      clean,
      profile.avatar || '#6366F1',
      String(controlPort),
      tokenHex,
    ].join('|'));
    announce();
    timer = setInterval(announce, intervalMs);
  });
  return {
    close() {
      if (timer) clearInterval(timer);
      try { socket.close(); } catch {}
    },
  };
}

export function listenForRoom(code, timeoutMs = 5000) {
  return new Promise((resolve) => {
    const wanted = normalizeRoomCode(code);
    if (!isRoomCode(wanted)) return resolve(null);
    let done = false;
    const socket = dgram.createSocket({ type: 'udp4', reuseAddr: true });
    const finish = (value) => {
      if (done) return;
      done = true;
      clearTimeout(timer);
      try { socket.close(); } catch {}
      resolve(value);
    };
    const timer = setTimeout(() => finish(null), timeoutMs);
    socket.on('message', (msg) => {
      const parts = msg.toString('utf8').split('|');
      if (parts[0] === 'FSROOM1' && normalizeRoomCode(parts[1]) === wanted && parts[2]) {
        finish(parts[2]);
      }
    });
    socket.once('error', () => finish(null));
    socket.bind(DISCOVERY_PORT, '0.0.0.0', () => {
      try {
        const ask = Buffer.from(`FSASK1|${wanted}`);
        socket.send(ask, DISCOVERY_PORT, '255.255.255.255');
      } catch {}
    });
  });
}

export function listenNearby(timeoutMs = 5000) {
  return new Promise((resolve) => {
    const peers = new Map();
    let done = false;
    const socket = dgram.createSocket({ type: 'udp4', reuseAddr: true });
    const finish = () => {
      if (done) return;
      done = true;
      clearTimeout(timer);
      try { socket.close(); } catch {}
      resolve([...peers.values()]);
    };
    const timer = setTimeout(finish, timeoutMs);
    socket.on('message', (msg, rinfo) => {
      const parts = msg.toString('utf8').split('|');
      if (parts[0] !== 'FSNICK1' || parts.length < 6) return;
      const token = parts[5];
      if (!/^[0-9A-Fa-f]{32}$/.test(token)) return;
      const port = Number(parts[4]);
      if (!Number.isInteger(port) || port <= 0) return;
      peers.set(parts[1], {
        id: parts[1],
        name: parts[2] || 'Amigo',
        avatar: parts[3] || '#6366F1',
        port,
        token,
        endpoints: [{ host: rinfo.address, port }],
      });
    });
    socket.once('error', () => finish());
    socket.bind(DISCOVERY_PORT, '0.0.0.0');
  });
}
