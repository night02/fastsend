# FastSend

Transferência **1:1**, rápida e criptografada, feita do zero em **Node.js puro** (sem `npm install`). Windows, Linux e macOS.

> ⚠️ Use **somente** com arquivos seus ou que você tenha licença para compartilhar.

## Versão .exe (recomendada)

Tem um app Windows **self-contained** em:

```text
D:\sistema\Users\night\Documents\Projeto Padrão\fastsend\FastSend.exe
```

Não precisa de Node, npm nem .NET instalado. Dê duplo clique e use a janela. A interface foi **refeita do zero**: barra superior própria, navegação lateral com ícones e numeração, cards com linha de acento verde-sinal, tipografia técnica, grid sutil e diálogos no mesmo tema.

- **Criar convite** → escolha a **pasta** (ou arquivo) → clique em *Criar convite*. O código é gerado e copiado automaticamente.
- **Entrar com código** → cole o `FS-...`, escolha a pasta de destino → *Baixar agora*.
- **Perfil local** → defina nickname e cor do avatar. Fica salvo só neste PC, em `%AppData%\FastSend`.
- **Amigos** → gere um convite `FSF-...` com QR, adicione amigos pelo código e envie arquivos só depois que eles aceitarem o pedido de conexão.

O painel escuro mostra barra de progresso com gradiente, velocidade, ETA e conexões. O download usa **o seu upload** porque o host é quem está com o arquivo.

## GitHub, build e atualização automática

Repositório: **https://github.com/night02/fastsend**

- Ao dar push de uma tag `v*` (ex.: `v0.1.0`), o workflow `.github/workflows/release.yml` instala .NET 10, compila o `.exe` self-contained e anexa `FastSend.exe` na Release.
- Ao abrir o app, ele consulta `https://api.github.com/repos/night02/fastsend/releases/latest`. Se houver versão maior, **baixa e instala sozinho**: um atualizador destacado espera o app fechar, substitui o executável e relança.
- Se uma transferência estiver ativa, a instalação espera terminar para não interromper o envio.
- O `.exe` não fica versionado no git (passa de 100 MB); ele é distribuído pela Release.
- Release atual: **https://github.com/night02/fastsend/releases/latest**

### Validação feita

```text
FastSend.exe --selftest   → OK: pasta enviada, recebida e verificada byte a byte.
Release v0.1.2            → workflow concluído, FastSend.exe anexado.
Auto-install              → cópia v0.1.1 baixou v0.1.2, substituiu o exe e relançou sozinha.
Release v0.2.0            → workflow concluído, perfil local, amigos, QR e autorização de conexão.
Auto-install              → cópia v0.1.2 baixou v0.2.0, substituiu o exe e relançou sozinha.
Release v0.2.1            → interface 100% escura: combo, spinner, checkbox e diálogos próprios.
Auto-install              → cópia v0.2.0 baixou v0.2.1, substituiu o exe e relançou sozinha.
Release v0.2.2            → interface refeita: novo shell, navegação, cards, tipografia e paleta.
Auto-install              → cópia v0.2.1 baixou v0.2.2, substituiu o exe e relançou sozinha.
```

### Perfil de conexão

O app já vem com perfis que ajustam chunk e conexões automaticamente:

| Perfil | Chunk | Conexões | Estimativa para 209 GB |
|---|---:|---:|---|
| LAN / Gigabit | 64 MB | 16 | ~28 min |
| **500 Mbps (padrão)** | **32 MB** | **12** | **~56 min** |
| Internet instável | 8 MB | 4 | ~4h40 |

O seu upload de **500 Mbps** é o gargalo real; o perfil padrão já está ajustado para ele. O valor do chunk vai dentro do código `FS-...`, então quem recebe não precisa configurar nada.

## Amigos, QR e autorização de conexão

O app tem uma camada social **local**, sem conta e sem servidor:

1. Em **Perfil local**, escolha seu nickname e a cor do avatar. O ID é gerado no PC e salvo em `%AppData%\FastSend\profile.json`.
2. Em **Amigos**, clique em **Gerar meu convite + QR**. O app cria um código `FSF-...` com seu ID, nickname, avatar, endpoints e um token temporário válido por **7 dias**.
3. Mostre o QR ou mande o código. A outra pessoa cola em **Adicionar amigo** e você vê uma janela com **Aceitar / Recusar** (expira em 90 s).
4. Depois de aceito, o segredo da amizade fica salvo nos dois PCs. Para enviar arquivos, clique em **Enviar arquivos**: o amigo recebe outra janela com o nome do arquivo, escolhe onde salvar e só então autoriza.
5. A autorização vale por **15 minutos**. O código `FS-...` do arquivo é enviado automaticamente e o download começa no PC do amigo, usando o seu upload.

Nada é lido ou enviado antes do aceite. O canal de controle usa a porta `7781` e criptografia AES‑128‑GCM com chave derivada por HKDF‑SHA256. Para PCs fora da mesma rede, use Tailscale/WireGuard antes de gerar o convite, para o IP `100.x.y.z` entrar no código.

```text
FastSend.exe --friend-selftest → OK: amizade, autorização e convite de arquivo funcionaram.
```

Para gerar de novo o .exe depois de alterar o código:

```bat
dotnet publish FastSend.App/FastSend.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:Version=0.2.2 -o dist
```

## Novidade: convite por código

Quem tem o arquivo gera um código tipo:

```text
FS-8K2M-1AB7-QX9F-...
```

Manda esse código para a outra pessoa (WhatsApp, Discord, etc.). Ela roda:

```bat
node fastsend.js join "FS-8K2M-1AB7-QX9F-..." "C:\Downloads\meu_video.mp4"
```

O código já carrega:

- endereços IP da sua máquina (rede local e/ou Tailscale)
- porta TCP
- chave secreta de 16 bytes (AES‑128‑GCM)
- tamanho do chunk
- checksum contra digitação errada

A pessoa **não precisa saber seu IP nem abrir link**. O app tenta cada endereço do código até um responder.

## O que ele faz

- Envia uma **pasta inteira** como fluxo virtual (sem criar .tar no disco)
- 8 conexões TCP paralelas por padrão (configurável)
- AES‑128‑GCM por chunk, chave derivada com HKDF‑SHA256
- Retoma após queda de rede (`.part.fastsend-state.json`)
- SHA‑256 do arquivo inteiro conferido no fim
- Painel local em `http://127.0.0.1:7788` / `7789`
- Sem dependências externas

## Como usar

### 1. Quem tem o arquivo

```bat
cd "D:\sistema\Users\night\Documents\Projeto Padrão\fastsend"
node fastsend.js send "D:\Filmes\meu_video.mp4"
```

Saída:

```text
=== FastSend: convite criado ===
Endereços que entrei no convite:
  [Ethernet] 192.168.1.10:7777
  [Tailscale] 100.x.y.z:7777

CÓDIGO PARA MANDAR AO OUTRO PC:

  FS-8K2M-1AB7-QX9F-...
```

Painel: `http://127.0.0.1:7788`. Deixe a janela aberta e libere a porta `7777` no firewall.

Opções:

```bat
node fastsend.js send "arquivo.bin" --port 7777 --chunk-size 16 --ui-port 7788
```

### 2. Quem recebe

```bat
node fastsend.js join "FS-8K2M-..." "C:\Downloads\meu_video.mp4" --workers 8
```

Painel: `http://127.0.0.1:7789`.

Opções:

```bat
--workers 8     conexões paralelas
--force         sobrescreve se o destino existir
--ui-port 7789  porta do painel
```

### Windows fácil

Duplo clique em **`INICIAR.bat`**:

```text
[1] Criar convite (enviar arquivo)
[2] Entrar com código (receber arquivo)
```

## E se eu quiser conectar no PC da outra pessoa?

É o mesmo fluxo, só invertido: **quem tem o arquivo roda `send` e gera o código**. Se o arquivo está nela, ela gera o código e você roda `join`. Se está em você, você gera e ela roda `join`.

## Fora da mesma rede

O código inclui os IPs locais. Para amigos na internet:

1. Instale **Tailscale** nos dois PCs
2. Entre na mesma tailnet
3. Gere o convite **depois** disso

O IP `100.x.y.z` entra no código e o join conecta direto, sem abrir porta no roteador.

## Números realistas

209 GB = ~1672 Gb:

| Link | Tempo ideal |
|---:|---:|
| 1 Gbps | ~28 min |
| 500 Mbps | ~56 min |
| 100 Mbps | ~4h40 |
| 50 Mbps | ~9h20 |

O gargalo é a banda, não o código.

## Testes

```bat
node test/local-test.mjs
node test\cli-test.mjs
node test\check-code.mjs
FastSend.exe --selftest
FastSend.exe --friend-selftest
```

O `--selftest` do exe envia/recebe uma pasta real e grava o resultado em `selftest.txt`. O `--friend-selftest` valida convite `FSF-...`, aceite de amizade, pedido de conexão e entrega do convite de arquivo. Os testes Node validam o protocolo e a compatibilidade dos códigos `FS-...`.

## Estrutura

```text
fastsend/
  fastsend.js        CLI (send / join / recv legado)
  INICIAR.bat        menu Windows
  lib/code.js        código FS-... (Base32 + checksum)
  lib/protocol.js    framing, HKDF, AES-GCM
  lib/sender.js      servidor de chunks
  lib/receiver.js    tenta os IPs do convite, retoma, verifica
  lib/ui.js          painel HTML local
  FastSend.App/      app Windows (WinForms, self-contained)
    MainForm.cs      UI Nexus: Enviar, Receber, Amigos, Perfil, Atualizações
    FriendService.cs canal de controle, amizade e autorização
    FriendCode.cs    convite FSF-... com token
    ProfileStore.cs  perfil/contatos locais em %AppData%
    QrForm.cs        QR do convite
    Transfer.cs      envio/recebimento em paralelo
  test/
```
