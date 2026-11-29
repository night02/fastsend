# FastSend Relay (MVP)

Relay/rendezvous TCP mínimo para o FastSend. Pareia dois peers pela mesma sessão e encaminha **bytes opacos** após o pareamento. O relay não interpreta o protocolo FastSend e não tem acesso ao conteúdo do arquivo (a criptografia ponta-a-ponta AES-128-GCM/HKDF continua no cliente FastSend).

> MVP: protocolo TCP simples com JSON line + pipe binário. Não é WSS/TLS nativo ainda; para internet pública, coloque atrás de um túnel/TLS (ex.: stunnel, reverse proxy TCP TLS, VPN, ou evoluir para WSS).

## Uso

```bat
cd fastsend\relay
node src/server.js
```

Variáveis:
- `PORT` (padrão `8080`) - porta TCP do relay
- `HOST` (padrão `0.0.0.0`)
- `SESSION_TTL_MS` (padrão `600000`)
- `MAX_SESSIONS` (padrão `1000`)

Health check HTTP: `GET http://HOST:PORT+1/healthz` (porta de saúde é `PORT+1` no MVP atual).

## Protocolo

Cliente conecta por TCP e envia uma linha JSON:

```json
{ "op":"hello", "v":1, "role":"sender|receiver", "session":"<id>" }
```

Respostas (JSON line):
- `{ "op":"waiting", "role":"..." }`
- `{ "op":"paired", "role":"..." }`
- `{ "op":"error", "code":"...", "message":"..." }`

Após `paired`, a conexão vira um **pipe binário opaco** bidirecional. O FastSend roda seu handshake/frames normais por cima desse stream.

## Segurança / limites

- Use TLS/túnel em produção; o MVP atual não cifra o transporte do relay (o payload FastSend já é cifrado, mas metadados de sessão/fluxo ficam expostos sem TLS).
- Sessão aleatória de alta entropia; TTL curto; 2 peers por sessão.
- Sem logs de payload. Antiabuso básico: limite de sessões, TTL, role única por sessão.
- Próximos endurecimentos: TLS/WSS, prova HMAC derivada do convite, rate limit por IP, quota/bandwidth.
