# FastSend

Transferência **1:1**, rápida e criptografada, feita do zero. Windows com `.exe` self-contained; CLI Node para Windows, Linux e macOS.

> ⚠️ Use **somente** com arquivos seus ou que você tenha licença para compartilhar.

## Versão .exe (recomendada)

O app Windows é self-contained: não precisa de Node, npm nem .NET instalado.

```text
D:\sistema\Users\night\Documents\Projeto Padrão\fastsend\FastSend.exe
```

A interface é escura, com barra superior própria, navegação lateral, cards com acento verde-sinal e diálogos no mesmo tema. Cada seção tem cartões com título, meta e espaçamento consistentes; o progresso fica junto de Enviar/Receber e o histórico em Atualizações. Arraste um ou vários arquivos/pastas do Windows Explorer direto para o campo de origem (eles viajam juntos no mesmo convite); no destino, arraste a pasta onde salvar. Os botões de seleção continuam disponíveis. A sala mostra o tempo restante e pode ser revogada. Em **Receber**, o código fica no campo **CÓDIGO RECEBIDO · 6 CARACTERES (OU FS-...)**, no topo do card. A janela pode ser redimensionada (mínimo `1024x680`), usa DPI Por Monitor e minimization vai para a bandeja; **Sair** está no menu da bandeja. Na primeira execução após uma atualização, as novidades aparecem em **Atualizações**.

### O que o app faz

- **Enviar**: escolha uma pasta, um arquivo ou vários itens arrastados → *Criar convite e hospedar*. A **sala de 6 caracteres** é gerada e copiada; o `FS-...` completo continua disponível no botão *Copiar FS-...*. A sala expira em **30 minutos** e **Revogar** encerra o convite na hora; consultas anônimas têm limite de tentativas.
- **Receber**: cole a sala de 6 caracteres (ou `FS-...`), escolha o destino → *Baixar agora*. **Cancelar** interrompe o download e pergunta se o parcial deve ser mantido para retomar ou apagado.
- **Amigos**: pedido por **nick na mesma rede**, ou convite `FSF-...` com QR para fora dela; aceite/recusa antes de qualquer conexão, pedido de conexão com escolha de destino e autorização de 15 minutos. Presença automática, **apelido local** e **bloqueio** também ficam só neste PC.
- **Perfil local**: nickname, avatar e ID salvos apenas neste PC em `%AppData%\FastSend`, com criação/edição no estilo Discord.
- **Progresso**: barra com gradiente, velocidade suavizada (EMA), ETA, conexões, **arquivo atual com bytes concluídos**, **pausar/retomar/cancelar**, limite de velocidade em MB/s e status com transporte/latência.
- **Histórico**: últimas transferências em Atualizações e diálogo **Ver histórico** com os 30 registros, busca, **Abrir pasta** e **Limpar histórico**.
- **Rede**: detecta Tailscale, mostra status, aceita IP/DDNS público, tem botão **Testar conexão** e escolhe QUIC com fallback TCP; STUN é opcional e relay é configurável.
- **Segurança local**: segredos, tokens e convites são gravados com DPAPI do usuário atual; versões antigas em texto puro são migradas ao abrir.
- **Diagnóstico**: *Copiar diagnóstico* gera um resumo sem códigos, tokens, nomes de arquivos nem segredos.

O download usa **o seu upload** porque o host é quem está com o arquivo. Nada passa por servidor, conta ou nuvem.

## Conexão entre casas diferentes

O convite carrega os IPs da máquina que hospeda. Para PCs em casas/redes diferentes:

1. Instale **Tailscale** nos dois PCs e entre na mesma tailnet; gere o convite **depois** disso. O IP `100.x.y.z` entra primeiro no código.
2. Ou informe um **IP público / DDNS** no card de envio e faça port forwarding das portas `7777` (transferência) e `7781` (amizade) no roteador.
3. Use **Testar conexão** para validar o caminho da porta de controle. A porta de transferência abre somente quando o convite é criado.

O app não envia nada para servidores: a resolução de DDNS é apenas local, para colocar o IP no convite.

## GitHub, build e atualização automática

Repositório: **https://github.com/night02/fastsend**

- Push de tag `v*` (ex.: `v0.5.0`) dispara `.github/workflows/release.yml`: instala .NET 10, publica o exe self-contained compactado, roda os selftests, gera `FastSend.exe.sha256` e anexa ambos na Release.
- Ao abrir, o app consulta `https://api.github.com/repos/night02/fastsend/releases/latest`. Só instala se houver versão maior **e** o SHA-256 publicado conferir com o download.
- Um atualizador destacado espera o app fechar, substitui o executável e relança. Se houver transferência ativa, a instalação espera terminar.
- **Quem está na v0.3.0 ou v0.3.1 deve atualizar manualmente uma vez**: essas versões tinham um bug ao verificar o download com SHA-256. Baixe a v0.3.9 na Release e substitua o `FastSend.exe`. A correção do auto-install começou na v0.3.2 e continua nas versões atuais.
- O `.exe` não fica versionado (build atual ~52 MB); é distribuído pela Release.
- Release: **https://github.com/night02/fastsend/releases/latest**

### Validação feita

```text
dotnet build            → 0 avisos / 0 erros
--selftest              → transferência byte a byte + progresso por arquivo + migração DPAPI + sala de 6 caracteres + endpoints remotos + STUN sintético + retomada (exit code confiável)
--friend-selftest       → amizade, autorização, convite de arquivo e resolução da sala pelo amigo
test/check-code.mjs     → FS-... lido do C# e reconstruído idêntico
test/room-code-test.mjs → sala de 6 caracteres, normalização e armazenamento local
test/room-lan-test.mjs  → sala curta resolvida por LAN e transferência real CLI -> CLI
test/local-test.mjs     → envio/recebimento real Node <-> C#
test/cli-test.mjs       → CLI send/join
test/cli-parity-test.mjs→ perfil, FSF-, handshake FCTRL e amigos CLI <-> desktop
UI smoke                → 6 seções do redesign, diálogos, pausa, teste de rede e resize
Arrastar e soltar       → origem e destino aceitam WM_DROPFILES do Explorer (validação automatizada)
Campos                  → altura/fonte uniformes, rótulos e valores centralizados, seletor e spinners maiores
test/ui-*.ps1           → smoke, checagem de rótulos, dump, OCR e arraste no repositório
Sala segura             → expira em 30 min, revogação e limite de consultas
Cancelar                → interrompe envio/download e mantém ou apaga o parcial
Histórico completo      → 30 registros, busca, abrir pasta e limpar
CLI multi-arquivo       → vários arquivos/pastas em um convite, hash e offsets conferidos
Benchmark v0.4.0        → 1 GiB em ~8,3 s (~123 MB/s), hash SHA-256 conferido
Release v0.3.4          → workflow OK, checksum publicado, rótulos e valores centralizados, auto-install v0.3.3 -> v0.3.4 validado
Release v0.3.5          → workflow OK, checksum publicado, nick na LAN, sala curta na LAN e auto-install v0.3.4 -> v0.3.5 validados
Release v0.3.6          → workflow OK, checksum publicado, layout organizado por seção, histórico separado e auto-install v0.3.5 -> v0.3.6 validados
Release v0.3.7          → workflow OK, checksum publicado, arrastar e soltar na origem/destino e auto-install v0.3.6 -> v0.3.7 validados
Release v0.3.8          → workflow OK, checksum publicado, rótulo do código na tela de Receber e auto-install v0.3.7 -> v0.3.8 validados
Release v0.3.9          → workflow OK, checksum publicado, seis melhorias e auto-install v0.3.8 -> v0.3.9 validados
Release v0.4.1          → redesign premium da UI WinForms, configurações/diagnóstico reais, histórico filtrável e scripts UI atualizados
Release v0.4.2          → relay MVP (fallback opcional), convite FS- v2 compatível e wiring sender/receiver
Release v0.4.3          → ajuste visual das configurações (altura responsiva e textos do relay/STUN)
Redesign v0.5.0         → design system atualizado, avançado/diagnóstico expansível, métricas honestas e tooltips/empty states
relay/node --test       → pareamento e pipe de bytes opacos (1/1)
```

## Amigos, QR e autorização de conexão

1. Em **Perfil local**, defina nickname e cor do avatar. O ID é gerado no PC.
2. Na mesma rede, abra **Amigos**: o app anuncia seu nick por UDP broadcast na porta `7784`. A outra pessoa digita o nick em **PEDIDO POR NICK** e clica em **Adicionar**.
3. Para outra casa/Tailscale, clique em **Gerar meu convite + QR**. O código `FSF-...` leva ID, nickname, avatar, endpoints e um token válido por **7 dias**.
4. Quem recebe vê **Aceitar / Recusar** (expira em 90 s). Nada é lido ou enviado antes do aceite.
5. O pedido fica como **pendente** com expiração curta; **Reenviar pedido** tenta novamente. A presença é verificada automaticamente a cada 30 s (**Verificar status** força uma checagem).
6. **Renomear** define um apelido local; **Bloquear** recusa pedidos, conexões e convites daquele contato neste PC. Nada disso é enviado ao outro lado.
7. **Enviar arquivos** cria uma sala de 6 caracteres e pede autorização: o amigo escolhe onde salvar. A autorização vale **15 minutos**.
8. **Remover contato** também revoga o token/convite ligado àquele contato.

O canal de controle usa a porta `7781`, `FCTRL` + salt + `keyId`, AES‑128‑GCM com HKDF‑SHA256 `fastsend-v1`. A descoberta local (`7784`) e a resolução da sala curta também passam pelo canal criptografado entre amigos.

## CLI Node

Sem `npm install`:

```bat
node fastsend.js send "D:\Filmes\meu_video.mp4" --port 7777 --chunk-size 16
node fastsend.js send "D:\Fotos\a.jpg" "D:\Fotos\b.jpg" "D:\Outra pasta" --port 7777 --chunk-size 16
node fastsend.js join "A7K2M9" "C:\Downloads\meu_video.mp4" --workers 8 --force
node fastsend.js join "FS-8K2M-..." "C:\Downloads\meu_video.mp4" --workers 8 --force
```

Perfil e amigos no CLI (salvos em `%APPDATA%\FastSend\cli-profile.json`):

```bat
node fastsend.js profile
node fastsend.js profile nickname "Vini"
node fastsend.js profile avatar "#22D3EE"
node fastsend.js friend invite [--port 7781] [--public-host host/ip]
node fastsend.js friend serve [--port 7781] [--auto-accept]
node fastsend.js friend add "FSF-..."
node fastsend.js friend nearby
node fastsend.js friend add-nick "Vini"
node fastsend.js friend list [--json]
node fastsend.js friend invites
node fastsend.js friend ping "FSU-ABC12345"
node fastsend.js friend remove "FSU-ABC12345"
```

`friend serve` pede confirmação no terminal por padrão. `--auto-accept` só deve ser usado em terminal sem interação.

O menu Windows **`INICIAR.bat`** cobre envio, recebimento, perfil e todas as operações de amigo.

## Perfis de conexão

| Perfil | Chunk | Conexões | Estimativa para 209 GB |
|---|---:|---:|---|
| LAN / Gigabit | 64 MB | 16 | ~28 min |
| **500 Mbps (padrão)** | **32 MB** | **12** | **~56 min** |
| Internet instável | 8 MB | 4 | ~4h40 |

O valor do chunk vai dentro do código `FS-...`, então quem recebe não precisa configurar nada. O limite MB/s é aplicado no host e pode ser ajustado no card de envio. A sala de 6 caracteres aponta para esse convite completo, guardado em `%AppData%\FastSend\rooms.json` e anunciado na LAN; a chave AES nunca é derivada dos 6 caracteres.

## Protocolo

- Código `FS-...`: Base32 Crockford + checksum XOR `0xA5`; carrega IPs, porta, chave de 16 bytes e chunk.
- Sala: 6 caracteres Crockford, sem prefixo; `FSROOM1` por UDP `7784` ou `room_lookup` no canal `FCTRL`. O convite completo permanece com a chave de 16 bytes.
- Frame: AES‑128‑GCM por chunk, chave derivada por HKDF‑SHA256 `fastsend-v1`, AAD por chunk.
- Retoma após queda (`.part.fastsend-state.json`) e SHA‑256 do resultado conferido no fim.
- Painéis locais opcionais do CLI: `http://127.0.0.1:7788` / `7789`.

## Testes

```bat
node test/cli-parity-test.mjs
node test/local-test.mjs
node test/cli-test.mjs
node test/check-code.mjs
node test/room-code-test.mjs
node test/room-lan-test.mjs
npm run test:ui
npm run test:ui:check
npm run test:ui:drop
FastSend.exe --selftest
FastSend.exe --friend-selftest
```

O `--selftest` grava `selftest.txt`; o `--friend-selftest` grava `friend-selftest.txt` e valida o convite `FSF-...`. Os scripts `test/ui-*.ps1` validam as cinco seções, os rótulos, o arraste de arquivos, screenshots/OCR e o dump de acessibilidade; todos usam o `dist\FastSend.exe` relativo ao repositório.

Para gerar o executável:

```bat
dotnet publish FastSend.App/FastSend.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:Version=0.4.0 -o dist
```

## Estrutura

```text
fastsend/
  fastsend.js            CLI (send / join / profile / friend)
  INICIAR.bat            menu Windows
  lib/code.js            código FS-... (Base32 + checksum)
  lib/friend-code.js     código FSF-... idêntico ao C#
  lib/friend-protocol.js handshake FCTRL + CtrlMsg criptografado
  lib/room-code.js       sala curta de 6 caracteres (paridade C#)
  lib/room-store.js      sala -> convite FS-... completo
  lib/lan-discovery.js   anúncio de nick e de sala por UDP
  lib/profile-store.js   perfil/contatos/convites do CLI
  lib/protocol.js        framing, HKDF, AES-GCM
  lib/sender.js          servidor de chunks
  lib/receiver.js        tenta os IPs do convite, retoma, verifica
  lib/ui.js              painel HTML local
  FastSend.App/          app Windows (WinForms, self-contained)
    MainForm.cs          UI: Enviar, Receber, Amigos, Perfil, Atualizações
    FriendService.cs     canal de controle e autorização
    FriendCode.cs        convite FSF-... com token
    RoomCode.cs          sala curta de 6 caracteres
    RoomStore.cs         sala -> convite FS-... completo
    DiscoveryService.cs  descoberta local de nick e de sala
    ProfileStore.cs      perfil/contatos com DPAPI
    RemoteAccess.cs      Tailscale/DDNS e teste de conexão
    LocalSettings.cs     pendências, histórico, versão vista e limite de velocidade
    SecretVault.cs       proteção DPAPI e migração
    DiagnosticsService.cs relatório sem segredos
    Transfer.cs          envio/recebimento, limite, pausa/retomada/cancelar
    Archive.cs           origem única ou múltipla, sem .tar no disco
    HistoryForm.cs       histórico completo com busca e abrir pasta
    WhatsNew.cs          novidades exibidas após atualização
  test/
    ui-smoke.ps1 / ui-check.ps1 / ui-dump.ps1 / ocr-section.ps1 / drop-test.ps1
```
