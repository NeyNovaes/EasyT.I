@echo off
rem ============================================================
rem  EasyT.I - AliviaPC - compilacao
rem  Usa somente o csc.exe do .NET Framework 3.5 (C# 3, CLR 2).
rem ============================================================
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework\v3.5\csc.exe"
if not exist "%CSC%" (
    echo [ERRO] Compilador do .NET Framework 3.5 nao encontrado:
    echo        %CSC%
    echo.
    echo Habilite o .NET 3.5 em um prompt de administrador com:
    echo     DISM /Online /Enable-Feature /FeatureName:NetFx3 /All
    exit /b 1
)

set "COMP=%~dp0..\Compartilhado"
if not exist "%COMP%\iocs-easyti.txt" (
    echo [ERRO] Lista compartilhada do kit nao encontrada: %COMP%\iocs-easyti.txt
    exit /b 1
)

if not exist bin mkdir bin

echo Compilando bin\AliviaPC.exe ...
"%CSC%" /nologo /target:exe /platform:anycpu /optimize+ /warn:4 /codepage:65001 ^
    /win32manifest:app.manifest /win32icon:assets\AliviaPC.ico ^
    /out:bin\AliviaPC.exe ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    /r:System.Management.dll /r:System.Xml.dll ^
    /recurse:src\*.cs
if errorlevel 1 (
    echo.
    echo [ERRO] A compilacao falhou. Veja as mensagens acima.
    exit /b 1
)

rem Arquivos que acompanham o executavel. Edite as copias da raiz (e de
rem ..\Compartilhado): os arquivos de mesmo nome em bin\ sao sobrescritos.
copy /y AliviaPC.exe.config bin\ >nul
if exist config.xml copy /y config.xml bin\ >nul
if exist iocs.txt copy /y iocs.txt bin\ >nul
if exist preservar.txt copy /y preservar.txt bin\ >nul
copy /y "%COMP%\iocs-easyti.txt" bin\ >nul
copy /y "%COMP%\preservar-easyti.txt" bin\ >nul
rem Listas de clientes: so copia (nunca apaga as que ja estao em bin\clientes)
if exist clientes xcopy /y /i /q clientes\*.txt bin\clientes\ >nul
rem Manual ilustrado (gerado por ferramentas\manual\gerar-manual.cmd)
if exist docs\manual\Manual-AliviaPC.pdf copy /y docs\manual\Manual-AliviaPC.pdf bin\ >nul

rem SHA-256 publicado do executavel (para conferir a copia levada ao cliente)
certutil -hashfile bin\AliviaPC.exe SHA256 > bin\AliviaPC.exe.sha256.txt 2>nul

echo [OK] bin\AliviaPC.exe gerado.
exit /b 0
