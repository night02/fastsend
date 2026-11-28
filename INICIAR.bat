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
echo  [1] Criar convite (enviar arquivo)
echo  [2] Entrar com codigo (receber arquivo)
echo  [0] Sair
echo.
set "op="
set /p "op=Escolha: "
if "%op%"=="1" goto send
if "%op%"=="2" goto join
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
