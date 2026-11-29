#!/usr/bin/env node
import os from 'node:os';
import fs from 'node:fs/promises';
import path from 'node:path';
import crypto from 'node:crypto';
import readline from 'node:readline/promises';
import { listSendEntries, startSender } from './lib/sender.js';
import { startReceiver } from './lib/receiver.js';
import { startUi, setStatus, stopUi } from './lib/ui.js';
import { buildCode, parseCode } from './lib/code.js';
import {
  buildFriendCode,
  parseFriendCode,
  buildControlEndpoints,
  shortId,
  DEFAULT_CONTROL_PORT,
} from './lib/friend-code.js';
import {
  defaultProfilePath,
  getProfile,
  updateProfile,
  addInviteToken,
  addOrUpdateContact,
  removeContact,
  resolveContact,
} from './lib/profile-store.js';
import {
  ctrlKeyId,
  sendFriendRequest,
  pingContact,
  requestRoom,
  startControlServer,
} from './lib/friend-protocol.js';
import { isRoomCode, newRoomCode, normalizeRoomCode } from './lib/room-code.js';
import { findRoom, removeRoom, saveRoom, ROOM_TTL_MS } from './lib/room-store.js';
import {
  listenForRoom,
  listenNearby,
  startNicknameBeacon,
  startRoomBeacon,
} from './lib/lan-discovery.js';

const args = process.argv.slice(2);
const cmd = args[0];

function opt(name, fallback) {
  const i = args.indexOf(`--${name}`);
  return i >= 0 ? args[i + 1] : fallback;
}
function hasFlag(name) {
  return args.includes(`--${name}`);
}
function sendPaths() {
  const paths = [];
  for (let i = 1; i < args.length; i += 1) {
    const arg = args[i];
    if (arg.startsWith('--')) {
      if (i + 1 < args.length && !args[i + 1].startsWith('--')) i += 1;
      continue;
    }
    paths.push(arg);
  }
  return paths;
}
function mbToBytes(value, fallback) {
  const n = Number(value ?? fallback);
  if (!Number.isFinite(n) || n <= 0) throw new Error(`--chunk-size inválido: ${value}`);
  return Math.floor(n * 1024 * 1024);
}
function lanIps() {
  const list = [];
  for (const [name, addrs] of Object.entries(os.networkInterfaces())) {
    for (const a of addrs || []) {
      if (a.family === 'IPv4' && !a.internal) list.push({ name, address: a.address });
    }
  }
  return list.length ? list : [{ name: 'localhost', address: '127.0.0.1' }];
}
function usage() {
  console.log(`FastSend - transferência 1:1 de arquivos próprios/licenciados

Uso:
  node fastsend.js send <arquivo> [outroArquivo ...] [--port 7777] [--chunk-size 16] [--ui-port 7788]
  node fastsend.js join <sala-6-caracteres|FS-...> <destino> [--workers 8] [--ui-port 7789] [--force]
  node fastsend.js recv <link> <destino> ...   (compatibilidade com link antigo)

  node fastsend.js profile                       (ver perfil local)
  node fastsend.js profile nickname <nome>       (definir apelido)
  node fastsend.js profile avatar <#RRGGBB>      (definir cor/avatar)
  node fastsend.js friend invite [--port 7781] [--public-host host/ip]
  node fastsend.js friend serve  [--port 7781] [--public-host host/ip] [--auto-accept]
                                  (pede confirmação no terminal; --auto-accept aceita sem prompt)
  node fastsend.js friend add <codigo FSF-...> [--port 7781]
  node fastsend.js friend nearby
  node fastsend.js friend add-nick <nick>
  node fastsend.js friend list [--json]
  node fastsend.js friend invites
  node fastsend.js friend ping <id|FSU-...|nome>
  node fastsend.js friend remove <id|FSU-...|nome>

Exemplo - quem tem o arquivo:
  node fastsend.js send "D:\\Filmes\\meu_video.mp4"

Exemplo - quem recebe:
  node fastsend.js join "FS-ABCD-EFGH-..." "C:\\Downloads\\meu_video.mp4"

Dica: para amigos fora da sua rede, use Tailscale/WireGuard antes de gerar o convite.
O perfil e os contatos do CLI ficam em %APPDATA%/FastSend/cli-profile.json (sem servidor/conta).
`);
}

async function runReceiver({ target, share, output, label }) {
  const workers = Math.max(1, Number(opt('workers', 8)) || 8);
  const uiPort = Number(opt('ui-port', 7789));
  const force = hasFlag('force');

  await startUi(uiPort);
  setStatus({ mode: 'recv', status: 'conectando', startedAt: Date.now() });

  console.log('\n=== FastSend: recebendo ===');
  console.log(`Origem   : ${label}`);
  console.log(`Destino  : ${path.resolve(output)}`);
  console.log(`Conexões : ${workers}`);
  console.log(`Interface: http://127.0.0.1:${uiPort}\n`);

  await startReceiver({ target, share, output, workers, force, update: setStatus });

  console.log('\nConcluído e verificado. Até mais!\n');
  await stopUi();
}

function controlPort() {
  const port = Number(opt('port', DEFAULT_CONTROL_PORT));
  if (!Number.isInteger(port) || port < 1 || port > 65535) throw new Error(`--port inválido: ${opt('port')}`);
  return port;
}

async function showProfile() {
  const profile = await getProfile(defaultProfilePath());
  console.log('=== Perfil local (CLI) ===');
  console.log(`Arquivo   : ${defaultProfilePath()}`);
  console.log(`ID        : ${profile.id}`);
  console.log(`ID curto  : ${shortId(profile.id)}`);
  console.log(`Nickname  : ${profile.nickname}`);
  console.log(`Avatar    : ${profile.avatar}`);
  console.log(`Criado em : ${profile.createdAt}`);
}

async function friendInvite() {
  const port = controlPort();
  const profile = await getProfile(defaultProfilePath());
  const token = crypto.randomBytes(16);
  await addInviteToken(token, defaultProfilePath());
  const endpoints = await buildControlEndpoints(port, opt('public-host'));
  const code = buildFriendCode({
    id: profile.id,
    nickname: profile.nickname,
    avatar: profile.avatar,
    port,
    endpoints,
    token,
  });

  console.log('=== Convite de amizade ===');
  console.log('CÓDIGO PARA MANDAR AO OUTRO PC:\n');
  console.log('  ' + code + '\n');
  console.log(`Válido por 7 dias. O outro PC roda: node fastsend.js friend add "<codigo>"`);
  console.log('\nEndereços no convite:');
  for (const ep of endpoints) console.log(`  ${ep.host}:${ep.port}`);
  console.log('\nMantenha "node fastsend.js friend serve" rodando para aceitar o pedido.');
  console.log('Em terminal sem interação, use "friend serve --auto-accept".\n');
}

async function friendServe() {
  const port = controlPort();
  const profile = await getProfile(defaultProfilePath());
  const endpoints = await buildControlEndpoints(port, opt('public-host'));
  const autoAccept = hasFlag('auto-accept');
  const prompt = autoAccept ? null : readline.createInterface({ input: process.stdin, output: process.stdout });
  const nickToken = crypto.randomBytes(16);
  await addInviteToken(nickToken, defaultProfilePath());
  const beacon = startNicknameBeacon(profile, nickToken.toString('hex'), port);
  const server = await startControlServer({
    port,
    endpoints,
    profilePath: defaultProfilePath(),
    roomLookup: (code) => findRoom(code),
    onFriendRequest: autoAccept
      ? undefined
      : async (peer) => {
          console.log(`\nPedido de amizade: ${peer.name} (${shortId(peer.id)})`);
          if (!process.stdin.isTTY) {
            console.log('Sem terminal interativo: recusado. Use --auto-accept para aceitar sem prompt.');
            return false;
          }
          const answer = (await prompt.question('Aceitar? [s/N] ')).trim().toLowerCase();
          return answer === 's' || answer === 'sim';
        },
    log: (line) => console.log(`[controle] ${line}`),
  });

  console.log('=== Serviço de amizade (CLI) ===');
  console.log(`Perfil    : ${profile.nickname} (${shortId(profile.id)})`);
  console.log(`Porta     : ${port} — ${autoAccept ? 'aceitação automática' : 'confirmação no terminal'}.`);
  console.log(`Endereços : ${endpoints.map((e) => `${e.host}:${e.port}`).join(', ')}`);
  console.log('Nick anunciado na rede local para pedidos por nick.');
  console.log('Ctrl+C para sair.\n');

  const shutdown = () => {
    console.log('\nEncerrando serviço de amizade...');
    prompt?.close();
    beacon.close();
    server.close();
    process.exit(0);
  };
  process.on('SIGINT', shutdown);
  process.on('SIGTERM', shutdown);
}

async function friendAdd() {
  const input = args[2];
  if (!input) throw new Error('Informe o convite: node fastsend.js friend add <FSF-...>');
  const invite = parseFriendCode(input);
  const profile = await getProfile(defaultProfilePath());
  const port = controlPort();
  const endpoints = await buildControlEndpoints(port, opt('public-host'));
  const contact = await sendFriendRequest({ invite, profile, endpoints });
  await addOrUpdateContact(contact, defaultProfilePath());

  console.log('=== Amigo adicionado ===');
  console.log(`Nome    : ${contact.name}`);
  console.log(`ID      : ${contact.id} (${shortId(contact.id)})`);
  console.log(`Avatar  : ${contact.avatar}`);
  console.log(`Chave   : ${ctrlKeyId(Buffer.from(contact.secret, 'hex'))}`);
  console.log(`Endereços: ${contact.endpoints.map((e) => `${e.host}:${e.port}`).join(', ') || '—'}`);
}

async function friendNearby() {
  const peers = await listenNearby(Number(opt('wait', 5000)) || 5000);
  console.log(`=== Pessoas por perto (${peers.length}) ===`);
  if (!peers.length) {
    console.log('Ninguém encontrado. Deixe "friend serve" rodando no outro PC, na mesma rede.');
    return;
  }
  for (const p of peers) {
    console.log(`\n${p.name}  [${shortId(p.id)}]`);
    console.log(`  Endereço: ${p.endpoints.map((e) => `${e.host}:${e.port}`).join(', ')}`);
  }
  console.log('\nUse: node fastsend.js friend add-nick "<nick>"');
}

async function friendAddNick() {
  const query = args[2];
  if (!query) throw new Error('Informe o nick: node fastsend.js friend add-nick <nick>');
  const peers = await listenNearby(Number(opt('wait', 5000)) || 5000);
  const peer = peers.find((p) => p.name.toLowerCase() === String(query).toLowerCase())
    ?? peers.find((p) => p.name.toLowerCase().includes(String(query).toLowerCase()));
  if (!peer) throw new Error(`Ninguém com o nick "${query}" foi encontrado na rede local.`);

  const profile = await getProfile(defaultProfilePath());
  const port = controlPort();
  const endpoints = await buildControlEndpoints(port, opt('public-host'));
  const contact = await sendFriendRequest({
    invite: {
      id: peer.id,
      name: peer.name,
      avatar: peer.avatar,
      port: peer.port,
      endpoints: peer.endpoints,
      token: Buffer.from(peer.token, 'hex'),
    },
    profile,
    endpoints,
  });
  await addOrUpdateContact(contact, defaultProfilePath());
  console.log(`Pedido aceito! ${contact.name} (${shortId(contact.id)}) foi adicionado.`);
}

async function friendList() {
  const profile = await getProfile(defaultProfilePath());
  if (hasFlag('json')) {
    console.log(JSON.stringify(profile.contacts, null, 2));
    return;
  }
  console.log(`=== Contatos (${profile.contacts.length}) ===`);
  if (!profile.contacts.length) {
    console.log('Nenhum contato. Use "friend add <FSF-...>" ou "friend invite".');
    return;
  }
  for (const c of profile.contacts) {
    console.log(`\n${c.name}  [${shortId(c.id)}]`);
    console.log(`  ID       : ${c.id}`);
    console.log(`  Avatar   : ${c.avatar}`);
    console.log(`  Chave    : ${ctrlKeyId(Buffer.from(c.secret, 'hex'))}`);
    console.log(`  Endereços: ${c.endpoints.map((e) => `${e.host}:${e.port}`).join(', ') || '—'}`);
    console.log(`  Desde    : ${c.addedAt}`);
  }
}

async function friendInvites() {
  const profile = await getProfile(defaultProfilePath());
  console.log(`=== Convites ativos (${profile.invites.length}) ===`);
  for (const invite of profile.invites) {
    const token = Buffer.from(String(invite.token), 'hex');
    const expires = Date.parse(invite.createdAt) + 7 * 24 * 60 * 60 * 1000;
    console.log(`${ctrlKeyId(token)}  expira em ${new Date(expires).toISOString()}`);
  }
}

async function friendRemove() {
  const query = args[2];
  if (!query) throw new Error('Informe o contato: node fastsend.js friend remove <id|FSU-...|nome>');
  const profile = await getProfile(defaultProfilePath());
  const contact = resolveContact(profile.contacts, query);
  if (!contact) throw new Error(`Contato não encontrado: ${query}`);
  const { revoked } = await removeContact(contact.id, defaultProfilePath());
  console.log(`Contato removido: ${contact.name} (${shortId(contact.id)}).`);
  console.log(revoked.length
    ? `Convites/tokens revogados: ${revoked.join(', ')}`
    : 'Nenhum convite local ligado a este contato.');
}

async function friendPing() {
  const query = args[2];
  if (!query) throw new Error('Informe o contato: node fastsend.js friend ping <id|FSU-...|nome>');
  const profile = await getProfile(defaultProfilePath());
  const contact = resolveContact(profile.contacts, query);
  if (!contact) throw new Error(`Contato não encontrado: ${query}`);
  const result = await pingContact({ contact, profile });
  console.log(result.online
    ? `● online — ${result.message}`
    : `● offline — ${result.message}`);
}

async function resolveRoomInput(input) {
  const raw = String(input ?? '').trim().toUpperCase();
  if (raw.startsWith('FS-')) return raw;
  if (!isRoomCode(raw)) throw new Error('Informe uma sala de 6 caracteres ou um código FS-....');
  const code = normalizeRoomCode(raw);

  const saved = await findRoom(code);
  if (saved) return saved;

  const lan = await listenForRoom(code, 5000);
  if (lan) {
    await saveRoom(code, lan);
    return lan;
  }

  const profile = await getProfile(defaultProfilePath());
  for (const contact of profile.contacts) {
    const found = await requestRoom({ contact, code });
    if (found) {
      await saveRoom(code, found);
      return found;
    }
  }
  throw new Error(`Não encontrei a sala ${code}. Mantenha o host aberto.`);
}

async function main() {
  if (!cmd || cmd === '--help' || cmd === '-h') {
    usage();
    return;
  }

  if (cmd === 'profile' || cmd === 'whoami') {
    const sub = cmd === 'whoami' ? 'show' : (args[1] || 'show');
    if (sub === 'show') {
      await showProfile();
    } else if (sub === 'nickname') {
      const value = args[2];
      if (!value) throw new Error('Informe o nickname: node fastsend.js profile nickname <nome>');
      const profile = await updateProfile({ nickname: value }, defaultProfilePath());
      console.log(`Nickname definido: ${profile.nickname}`);
    } else if (sub === 'avatar') {
      const value = args[2];
      if (!value) throw new Error('Informe a cor: node fastsend.js profile avatar <#RRGGBB>');
      const profile = await updateProfile({ avatar: value }, defaultProfilePath());
      console.log(`Avatar definido: ${profile.avatar}`);
    } else if (sub === 'id') {
      const profile = await getProfile(defaultProfilePath());
      console.log(`${profile.id}\n${shortId(profile.id)}`);
    } else {
      throw new Error(`Subcomando desconhecido: profile ${sub}`);
    }
    return;
  }

  if (cmd === 'friend') {
    const sub = args[1];
    if (sub === 'invite') await friendInvite();
    else if (sub === 'serve' || sub === 'listen') await friendServe();
    else if (sub === 'add') await friendAdd();
    else if (sub === 'nearby') await friendNearby();
    else if (sub === 'add-nick') await friendAddNick();
    else if (sub === 'list') await friendList();
    else if (sub === 'invites') await friendInvites();
    else if (sub === 'remove' || sub === 'rm') await friendRemove();
    else if (sub === 'ping') await friendPing();
    else throw new Error('Use: friend <invite|serve|add|list|invites|ping|remove>');
    return;
  }

  if (cmd === 'send') {
    const files = sendPaths();
    if (!files.length) throw new Error('Informe o arquivo: node fastsend.js send <arquivo>');
    for (const source of files) {
      const st = await fs.stat(path.resolve(source)).catch(() => null);
      if (!st) throw new Error(`Caminho não encontrado: ${source}`);
      if (!st.isFile() && !st.isDirectory()) throw new Error(`Caminho não é arquivo nem pasta: ${source}`);
    }

    const port = Number(opt('port', 7777));
    const chunkSizeMB = Number(opt('chunk-size', 16));
    const chunkSize = mbToBytes(chunkSizeMB, 16);
    const uiPort = Number(opt('ui-port', 7788));
    const key = crypto.randomBytes(16);
    const ips = lanIps();
    const endpoints = ips.map((ip) => ({ host: ip.address, port }));
    const code = buildCode({ key, port, endpoints, chunkSizeMB });
    const roomCode = await saveRoom(newRoomCode(), code);

    await startUi(uiPort);
    setStatus({ share: roomCode, code, roomCode });
    const beacon = startRoomBeacon(roomCode, code);

    const server = await startSender({ file: files[0], files, port, key, chunkSize, update: setStatus });

    console.log('\n=== FastSend: sala criada ===');
    console.log(`SALA (6 caracteres): ${roomCode}`);
    console.log(`Código FS-... completo: ${code}\n`);
    const listed = await listSendEntries(files);
    if (listed.length === 1 && listed[0] === path.basename(path.resolve(files[0]))) {
      console.log(`Arquivo : ${path.resolve(files[0])}`);
    } else {
      console.log(`Arquivos (${listed.length}):`);
      for (const name of listed) console.log(`  ${name}`);
      console.log(`Origens : ${files.map((source) => path.resolve(source)).join(', ')}`);
    }
    console.log(`Chunks  : ${chunkSizeMB.toFixed(0)} MB`);
    console.log(`Interface: http://127.0.0.1:${uiPort}`);
    console.log('\nEndereços que entrei no convite:');
    for (const ip of ips) console.log(`  [${ip.name}] ${ip.address}:${port}`);
    console.log('O outro PC roda: node fastsend.js join "' + roomCode + '" "<destino>"');
    console.log('Na mesma rede a sala é encontrada automaticamente. Fora dela, use Tailscale/DDNS.');
    console.log(`A sala expira em ${ROOM_TTL_MS / 60000} minutos e é revogada ao sair.\n`);
    console.log('Libere a porta no firewall e deixe esta janela aberta. Ctrl+C para sair.\n');

    let closing = false;
    const shutdown = async () => {
      if (closing) return;
      closing = true;
      console.log('\nEncerrando...');
      beacon.close();
      server.close();
      await removeRoom(roomCode).catch(() => {});
      await stopUi();
      process.exit(0);
    };
    process.on('SIGINT', shutdown);
    process.on('SIGTERM', shutdown);
    return;
  }

  if (cmd === 'join' || cmd === 'recv') {
    const input = args[1];
    const output = args[2];
    if (!input || !output) {
      throw new Error(
        cmd === 'join'
          ? 'Informe o código e o destino: node fastsend.js join <codigo> <destino>'
          : 'Informe o link e o destino: node fastsend.js recv <link> <destino>'
      );
    }

    if (String(input).trim().toUpperCase().startsWith('FS-') || isRoomCode(input)) {
      const fullCode = await resolveRoomInput(input);
      const invite = parseCode(fullCode);
      await runReceiver({
        target: { key: invite.key, endpoints: invite.endpoints },
        output,
        label: `sala ${invite.endpoints.map((e) => e.host).join(', ')}`,
      });
    } else {
      await runReceiver({ share: input, output, label: input });
    }
    return;
  }

  throw new Error(`Comando desconhecido: ${cmd}`);
}

main().catch(async (err) => {
  console.error('\nErro: ' + (err && err.message ? err.message : err));
  await stopUi().catch(() => {});
  process.exitCode = 1;
});
