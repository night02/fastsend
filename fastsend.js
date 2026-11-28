#!/usr/bin/env node
import os from 'node:os';
import path from 'node:path';
import crypto from 'node:crypto';
import { startSender } from './lib/sender.js';
import { startReceiver } from './lib/receiver.js';
import { startUi, setStatus, stopUi } from './lib/ui.js';
import { buildCode, parseCode } from './lib/code.js';

const args = process.argv.slice(2);
const cmd = args[0];

function opt(name, fallback) {
  const i = args.indexOf(`--${name}`);
  return i >= 0 ? args[i + 1] : fallback;
}
function hasFlag(name) {
  return args.includes(`--${name}`);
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
  node fastsend.js send <arquivo> [--port 7777] [--chunk-size 16] [--ui-port 7788]
  node fastsend.js join <codigo FS-...> <destino> [--workers 8] [--ui-port 7789] [--force]
  node fastsend.js recv <link> <destino> ...   (compatibilidade com link antigo)

Exemplo - quem tem o arquivo:
  node fastsend.js send "D:\\Filmes\\meu_video.mp4"

Exemplo - quem recebe:
  node fastsend.js join "FS-ABCD-EFGH-..." "C:\\Downloads\\meu_video.mp4"

Dica: para amigos fora da sua rede, use Tailscale/WireGuard antes de gerar o convite.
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

async function main() {
  if (!cmd || cmd === '--help' || cmd === '-h') {
    usage();
    return;
  }

  if (cmd === 'send') {
    const file = args[1];
    if (!file) throw new Error('Informe o arquivo: node fastsend.js send <arquivo>');

    const port = Number(opt('port', 7777));
    const chunkSizeMB = Number(opt('chunk-size', 16));
    const chunkSize = mbToBytes(chunkSizeMB, 16);
    const uiPort = Number(opt('ui-port', 7788));
    const key = crypto.randomBytes(16);
    const ips = lanIps();
    const endpoints = ips.map((ip) => ({ host: ip.address, port }));
    const code = buildCode({ key, port, endpoints, chunkSizeMB });

    await startUi(uiPort);
    setStatus({ share: code, code });

    const server = await startSender({ file, port, key, chunkSize, update: setStatus });

    console.log('\n=== FastSend: convite criado ===');
    console.log(`Arquivo : ${path.resolve(file)}`);
    console.log(`Chunks  : ${chunkSizeMB.toFixed(0)} MB`);
    console.log(`Interface: http://127.0.0.1:${uiPort}`);
    console.log('\nEndereços que entrei no convite:');
    for (const ip of ips) console.log(`  [${ip.name}] ${ip.address}:${port}`);
    console.log('\nCÓDIGO PARA MANDAR AO OUTRO PC:\n');
    console.log('  ' + code + '\n');
    console.log('O outro PC roda: node fastsend.js join "<codigo>" "<destino>"');
    console.log('\nLibere a porta no firewall e deixe esta janela aberta. Ctrl+C para sair.\n');

    const shutdown = async () => {
      console.log('\nEncerrando...');
      server.close();
      await stopUi();
      process.exit(0);
    };
    process.on('SIGINT', shutdown);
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

    if (String(input).trim().toUpperCase().startsWith('FS-')) {
      const invite = parseCode(input);
      await runReceiver({
        target: { key: invite.key, endpoints: invite.endpoints },
        output,
        label: `convite ${invite.endpoints.map((e) => e.host).join(', ')}`,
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
