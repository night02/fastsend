import http from 'node:http';

let state = { status: 'iniciando', mode: '—' };
let server = null;

export function setStatus(patch) {
  Object.assign(state, patch);
}

export function getStatus() {
  return { ...state, now: Date.now() };
}

const HTML = `<!doctype html>
<html lang="pt-br">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>FastSend</title>
<style>
  :root { color-scheme: dark; }
  * { box-sizing: border-box; }
  body {
    margin: 0; min-height: 100vh; padding: 32px 20px;
    font-family: ui-sans-serif, system-ui, -apple-system, "Segoe UI", sans-serif;
    background: radial-gradient(circle at 20% 0%, #1b2a41 0%, #0b0f16 55%, #07090d 100%);
    color: #e8eef7;
  }
  .box { max-width: 860px; margin: 0 auto; }
  h1 { margin: 0 0 4px; font-size: 30px; letter-spacing: -0.5px; }
  h1 span { color: #4cc9f0; }
  .sub { color: #8ea2bb; margin-bottom: 24px; font-size: 14px; }
  .card {
    background: rgba(255,255,255,.045); border: 1px solid rgba(255,255,255,.09);
    border-radius: 16px; padding: 22px; margin-bottom: 16px;
    box-shadow: 0 18px 50px rgba(0,0,0,.35);
  }
  .row { display: flex; gap: 12px; align-items: center; flex-wrap: wrap; }
  .file { font-size: 18px; font-weight: 650; word-break: break-all; }
  .badge {
    padding: 5px 10px; border-radius: 999px; font-size: 12px; font-weight: 700;
    background: rgba(76,201,240,.14); color: #7ddcff; border: 1px solid rgba(76,201,240,.3);
  }
  .bar { height: 14px; border-radius: 999px; background: rgba(255,255,255,.08); overflow: hidden; margin: 18px 0 8px; }
  .fill { height: 100%; width: 0%; border-radius: 999px; transition: width .35s ease;
    background: linear-gradient(90deg, #4cc9f0, #4895ef, #7b2cbf); }
  .pctline { display: flex; justify-content: space-between; color: #9fb3cc; font-size: 13px; }
  .grid { display: grid; grid-template-columns: repeat(auto-fit,minmax(140px,1fr)); gap: 12px; margin-top: 18px; }
  .stat { background: rgba(0,0,0,.22); border-radius: 12px; padding: 14px; }
  .stat b { display: block; font-size: 20px; margin-top: 4px; }
  .stat small { color: #8ea2bb; }
  .link {
    display: flex; gap: 8px; margin-top: 14px;
  }
  .link input {
    flex: 1; min-width: 0; padding: 11px 13px; border-radius: 10px;
    border: 1px solid rgba(255,255,255,.12); background: #0c121c; color: #d7e6f7;
    font-family: ui-monospace, Consolas, monospace; font-size: 13px;
  }
  button {
    padding: 11px 16px; border: 0; border-radius: 10px; cursor: pointer;
    background: #4cc9f0; color: #04121b; font-weight: 750;
  }
  button:hover { filter: brightness(1.08); }
  .status { margin-top: 14px; font-size: 14px; color: #9fb3cc; }
  .warn { color: #ffcf77; font-size: 13px; margin-top: 10px; }
</style>
</head>
<body>
<div class="box">
  <h1>Fast<span>Send</span></h1>
  <div class="sub">Transferência direta 1:1 · criptografada · retomável</div>

  <div class="card">
    <div class="row">
      <div class="file" id="file">—</div>
      <div class="badge" id="mode">—</div>
    </div>

    <div class="bar"><div class="fill" id="fill"></div></div>
    <div class="pctline"><span id="done">0%</span><span id="total">—</span></div>

    <div class="grid">
      <div class="stat"><small>Velocidade</small><b id="speed">—</b></div>
      <div class="stat"><small>ETA</small><b id="eta">—</b></div>
      <div class="stat"><small>Conexões</small><b id="conns">0</b></div>
      <div class="stat" id="chunkStat"><small>Chunks</small><b id="chunks">—</b></div>
    </div>

    <div class="link" id="linkWrap" style="display:none">
      <input id="share" readonly>
      <button onclick="copyLink()">Copiar</button>
    </div>

    <div class="status" id="status">iniciando…</div>
    <div class="warn">Use apenas com arquivos seus ou que você tenha licença para compartilhar.</div>
  </div>
</div>

<script>
function fmt(n) {
  if (!Number.isFinite(n)) return '—';
  const u = ['B','KB','MB','GB','TB'];
  let i = 0;
  while (n >= 1024 && i < u.length - 1) { n /= 1024; i++; }
  return n.toFixed(i ? 1 : 0) + ' ' + u[i];
}
function dur(sec) {
  if (!Number.isFinite(sec) || sec < 0) return '—';
  if (sec < 60) return Math.ceil(sec) + 's';
  if (sec < 3600) return Math.floor(sec/60) + 'm ' + Math.ceil(sec%60) + 's';
  return Math.floor(sec/3600) + 'h ' + Math.floor((sec%3600)/60) + 'm';
}
function copyLink() {
  const v = document.getElementById('share').value;
  navigator.clipboard.writeText(v).then(() => {
    const b = document.querySelector('button');
    b.textContent = 'Copiado!';
    setTimeout(() => { b.textContent = 'Copiar'; }, 1200);
  });
}
async function tick() {
  try {
    const r = await fetch('/api/status?t=' + Date.now(), { cache: 'no-store' });
    const s = await r.json();

    const sending = s.mode === 'send';
    const done = sending ? (s.served || 0) : (s.downloaded || 0);
    const total = s.total || s.size || 0;
    const p = total ? Math.min(100, done / total * 100) : 0;

    document.getElementById('file').textContent = s.file || '—';
    document.getElementById('mode').textContent = sending ? 'ENVIANDO' : (s.mode === 'recv' ? 'RECEBENDO' : '—');
    document.getElementById('fill').style.width = p.toFixed(1) + '%';
    document.getElementById('done').textContent = p.toFixed(1) + '%';
    document.getElementById('total').textContent = fmt(done) + ' / ' + fmt(total);
    document.getElementById('conns').textContent = s.connections || 0;
    document.getElementById('status').textContent = s.status || '—';

    const elapsed = Math.max(0.1, (Date.now() - (s.startedAt || Date.now())) / 1000);
    const speed = done / elapsed;
    document.getElementById('speed').textContent = fmt(speed) + '/s';
    document.getElementById('eta').textContent = speed > 0 ? dur((total - done) / speed) : '—';

    const cs = document.getElementById('chunkStat');
    if (!sending && s.chunksTotal) {
      cs.style.display = '';
      document.getElementById('chunks').textContent = (s.chunksDone || 0) + ' / ' + s.chunksTotal;
    } else {
      cs.style.display = 'none';
    }

    const lw = document.getElementById('linkWrap');
    if (s.share) {
      lw.style.display = '';
      const inp = document.getElementById('share');
      if (inp.value !== s.share) inp.value = s.share;
    } else {
      lw.style.display = 'none';
    }
  } catch (e) {
    document.getElementById('status').textContent = 'sem conexão com o app';
  }
}
tick();
setInterval(tick, 500);
</script>
</body>
</html>`;

export async function startUi(port) {
  server = http.createServer((req, res) => {
    if (req.url && req.url.startsWith('/api/status')) {
      res.setHeader('Content-Type', 'application/json; charset=utf-8');
      res.setHeader('Cache-Control', 'no-store');
      res.end(JSON.stringify(getStatus()));
      return;
    }
    res.setHeader('Content-Type', 'text/html; charset=utf-8');
    res.end(HTML);
  });
  await new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '127.0.0.1', resolve);
  });
  return server;
}

export async function stopUi() {
  if (!server) return;
  await new Promise((resolve) => server.close(resolve));
  server = null;
}
