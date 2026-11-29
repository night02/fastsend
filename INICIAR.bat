@echo off
chcp 65001 >nul
title FastSend
:menu
cls
echo ==========================================
echo   FastSend - convite por codigo 1:1
echo   (apenas arquivos seus/licenciados)
echo ==========================================
echo.
echo  [1] Criar sala de 6 caracteres (enviar arquivo)
echo  [2] Entrar na sala / codigo FS-... (receber)
echo  [3] Perfil local (ver / nickname / avatar)
echo  [4] Gerar convite de amizade (FSF-...)
echo  [5] Adicionar amigo por convite FSF-...
echo  [6] Servico de amizade (aceitar pedidos)
echo  [7] Listar amigos
echo  [8] Verificar amigo online
echo  [9] Remover amigo
echo [10] Pessoas por perto (nick na LAN)
echo [11] Adicionar amigo por nick
echo  [0] Sair
echo.
set "op="
set /p "op=Escolha: "
if "%op%"=="1" goto send
if "%op%"=="2" goto join
if "%op%"=="3" goto profile
if "%op%"=="4" goto friendinvite
if "%op%"=="5" goto friendadd
if "%op%"=="6" goto friendserve
if "%op%"=="7" goto friendlist
if "%op%"=="8" goto friendping
if "%op%"=="9" goto friendremove
if "%op%"=="10" goto friendnearby
if "%op%"=="11" goto friendaddnick
if "%op%"=="0" exit /b
goto menu

:send
set "f="
set "p="
set "c="
set /p "f=Caminho completo do arquivo: "
set /p "p=Porta (7777): "
set /p "c=Tamanho do chunk em MB (16): "
set "f=%f:"=%"
set "p=%p:"=%"
set "c=%c:"=%"
if "%p%"=="" set "p=7777"
if "%c%"=="" set "c=16"
cls
echo Abrindo painel no navegador...
timeout /t 1 >nul
start "" http://127.0.0.1:7788
node "%~dp0fastsend.js" send "%f%" --port %p% --chunk-size %c% --ui-port 7788
echo.
pause
goto menu

:join
set "k="
set "o="
set "w="
set /p "k=Cole o codigo (FS-...): "
set /p "o=Salvar como (caminho completo): "
set /p "w=Conexoes (8): "
set "k=%k:"=%"
set "o=%o:"=%"
set "w=%w:"=%"
if "%w%"=="" set "w=8"
cls
echo Abrindo painel no navegador...
timeout /t 1 >nul
start "" http://127.0.0.1:7789
node "%~dp0fastsend.js" join "%k%" "%o%" --workers %w% --ui-port 7789
echo.
pause
goto menu

:profile
cls
node "%~dp0fastsend.js" profile
echo.
echo  [1] Definir nickname   [2] Definir avatar   [0] Voltar
set "op="
set /p "op=Escolha: "
if "%op%"=="1" goto profilenick
if "%op%"=="2" goto profileavatar
goto menu

:profilenick
set "n="
set /p "n=Nickname: "
node "%~dp0fastsend.js" profile nickname "%n%"
pause
goto menu

:profileavatar
set "a="
set /p "a=Cor (#RRGGBB): "
node "%~dp0fastsend.js" profile avatar "%a%"
pause
goto menu

:friendinvite
cls
node "%~dp0fastsend.js" friend invite
echo.
echo Guarde o codigo FSF-... e mantenha a opcao 6 rodando no outro PC.
pause
goto menu

:friendadd
cls
set "k="
set /p "k=Cole o convite (FSF-...): "
node "%~dp0fastsend.js" friend add "%k%"
pause
goto menu

:friendserve
cls
echo Pedidos exigem confirmacao no terminal quando ha interacao.
echo Para aceitar sem prompt, feche este menu e rode:
echo   node fastsend.js friend serve --auto-accept
echo.
node "%~dp0fastsend.js" friend serve
pause
goto menu

:friendlist
cls
node "%~dp0fastsend.js" friend list
pause
goto menu

:friendping
cls
set "q="
set /p "q=ID, ID curto (FSU-...) ou nome: "
node "%~dp0fastsend.js" friend ping "%q%"
pause
goto menu

:friendremove
cls
set "q="
set /p "q=ID, ID curto (FSU-...) ou nome: "
node "%~dp0fastsend.js" friend remove "%q%"
pause
goto menu

:friendnearby
cls
echo Procurando nicks na mesma rede...
node "%~dp0fastsend.js" friend nearby
pause
goto menu

:friendaddnick
cls
set "q="
set /p "q=Nick da pessoa por perto: "
node "%~dp0fastsend.js" friend add-nick "%q%"
pause
goto menu
