@echo off
rem ============================================================
rem  EasyT.I - AliviaPC - teste rapido: roda /diagnostico /sem-pausa
rem  numa pasta de saida temporaria e confere se os relatorios
rem  TXT e HTML e o log foram gerados. Nao altera nada na maquina.
rem  Requer prompt de ADMINISTRADOR.
rem ============================================================
setlocal EnableExtensions
cd /d "%~dp0"

net session >nul 2>&1
if errorlevel 1 (
    echo [ERRO] Rode este teste em um prompt de ADMINISTRADOR.
    exit /b 3
)
if not exist "bin\AliviaPC.exe" (
    echo [ERRO] bin\AliviaPC.exe nao existe. Rode compilar.cmd antes.
    exit /b 1
)

set "SAIDA=%TEMP%\AliviaPC_testar_%RANDOM%%RANDOM%"
echo Rodando o diagnostico (saida em %SAIDA%)...
"bin\AliviaPC.exe" /diagnostico /sem-pausa /amostra:5 /saida:"%SAIDA%"
set RC=%ERRORLEVEL%
echo.

set FALHAS=0
if not "%RC%"=="0" (echo [FALHA] codigo de saida %RC% & set /a FALHAS+=1)
dir /b "%SAIDA%\relatorios\*.html" >nul 2>&1 || (echo [FALHA] relatorio HTML nao gerado & set /a FALHAS+=1)
dir /b "%SAIDA%\relatorios\*.txt" >nul 2>&1 || (echo [FALHA] relatorio TXT nao gerado & set /a FALHAS+=1)
dir /b "%SAIDA%\logs\AliviaPC_*.log" >nul 2>&1 || (echo [FALHA] log nao gerado & set /a FALHAS+=1)
findstr /c:"Resumo da m" "%SAIDA%\relatorios\*.html" >nul 2>&1 || (echo [FALHA] HTML sem a secao de resumo & set /a FALHAS+=1)

if "%FALHAS%"=="0" (
    echo ============ TESTE: PASSOU ============
    echo Relatorios em %SAIDA%\relatorios
    exit /b 0
)
echo ============ TESTE: FALHOU (%FALHAS%) ============
exit /b 1
