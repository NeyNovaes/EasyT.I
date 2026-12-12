@echo off
rem ============================================================
rem  EasyT.I - AliviaPC - assinatura digital do executavel
rem
rem  Uso:  assinar.cmd <certificado.pfx> [senha]
rem
rem  Assina bin\AliviaPC.exe com DUAS assinaturas:
rem    1) SHA-1   - lida pelo XP e pelo Windows 7 sem atualizacoes
rem    2) SHA-256 - anexada (/as), lida pelo Windows 7 atualizado ao 11
rem  Usa carimbo de tempo (timestamp) se houver internet; sem ele a
rem  assinatura deixa de valer quando o certificado vencer.
rem
rem  Requer o signtool.exe (Windows SDK). Rode depois do compilar.cmd.
rem  Um certificado autoassinado NAO evita alertas de antivirus: use um
rem  certificado de assinatura de codigo emitido por uma autoridade.
rem ============================================================
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"

if "%~1"=="" (
    echo Uso: assinar.cmd ^<certificado.pfx^> [senha]
    exit /b 2
)
if not exist "%~1" (
    echo [ERRO] Certificado nao encontrado: %~1
    exit /b 1
)
if not exist "bin\AliviaPC.exe" (
    echo [ERRO] bin\AliviaPC.exe nao existe. Rode compilar.cmd antes.
    exit /b 1
)

set "PFX=%~1"
set "SENHA="
if not "%~2"=="" set "SENHA=/p "%~2""

rem Procura o signtool: PATH e as pastas do Windows SDK
set "SIGNTOOL="
for %%s in (signtool.exe) do if not "%%~$PATH:s"=="" set "SIGNTOOL=%%~$PATH:s"
if not defined SIGNTOOL (
    for /d %%d in ("%ProgramFiles(x86)%\Windows Kits\10\bin\10.*") do (
        if exist "%%d\x64\signtool.exe" set "SIGNTOOL=%%d\x64\signtool.exe"
    )
)
if not defined SIGNTOOL if exist "%ProgramFiles(x86)%\Windows Kits\8.1\bin\x64\signtool.exe" set "SIGNTOOL=%ProgramFiles(x86)%\Windows Kits\8.1\bin\x64\signtool.exe"
if not defined SIGNTOOL (
    echo [ERRO] signtool.exe nao encontrado. Instale o Windows SDK ^(so o componente
    echo        "Windows SDK Signing Tools for Desktop Apps"^) ou coloque o signtool no PATH.
    exit /b 1
)
echo Usando: %SIGNTOOL%

echo [1/2] Assinatura SHA-1 ^(XP / Windows 7 sem atualizacoes^)...
"%SIGNTOOL%" sign /q /f "%PFX%" %SENHA% /fd sha1 /t http://timestamp.digicert.com bin\AliviaPC.exe
if errorlevel 1 (
    echo       Falhou com carimbo de tempo ^(sem internet?^). Tentando sem timestamp...
    "%SIGNTOOL%" sign /q /f "%PFX%" %SENHA% /fd sha1 bin\AliviaPC.exe || goto :falha
)

echo [2/2] Assinatura SHA-256 anexada ^(Windows 7 atualizado ao 11^)...
"%SIGNTOOL%" sign /q /as /f "%PFX%" %SENHA% /fd sha256 /tr http://timestamp.digicert.com /td sha256 bin\AliviaPC.exe
if errorlevel 1 (
    echo       Falhou com carimbo de tempo. Tentando anexar sem timestamp...
    "%SIGNTOOL%" sign /q /as /f "%PFX%" %SENHA% /fd sha256 bin\AliviaPC.exe || goto :falha
)

"%SIGNTOOL%" verify /pa /all bin\AliviaPC.exe >nul 2>&1
if errorlevel 1 echo [AVISO] O Windows desta maquina nao confia na raiz do certificado ^(normal para autoassinado^).

rem O hash muda depois de assinar: atualiza o hash publicado
certutil -hashfile bin\AliviaPC.exe SHA256 > bin\AliviaPC.exe.sha256.txt 2>nul
echo [OK] bin\AliviaPC.exe assinado.
exit /b 0

:falha
echo [ERRO] A assinatura falhou. Confira o certificado e a senha.
exit /b 1
