@echo off
rem ============================================================
rem  EasyT.I - AliviaPC - gera o manual ilustrado
rem   1) compila o gerador de ilustracoes (usa o bin\AliviaPC.exe)
rem   2) abre a janela real com DADOS DE EXEMPLO e captura as abas
rem   3) fotografa o relatorio HTML de exemplo (Edge sem janela)
rem   4) gera docs\manual\Manual-AliviaPC.pdf a partir do manual.html
rem  Rode depois do compilar.cmd, num prompt de ADMINISTRADOR.
rem ============================================================
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0..\.."

set "CSC=%WINDIR%\Microsoft.NET\Framework\v3.5\csc.exe"
set "EDGE=%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe"
if not exist "%EDGE%" set "EDGE=%ProgramFiles%\Microsoft\Edge\Application\msedge.exe"
set "TMPM=%TEMP%\AliviaPC_manual"
set "IMG=%CD%\docs\manual\img"

if not exist "bin\AliviaPC.exe" (
    echo [ERRO] Rode compilar.cmd antes.
    exit /b 1
)
if exist "%TMPM%" rd /s /q "%TMPM%"
mkdir "%TMPM%"
copy /y bin\AliviaPC.exe "%TMPM%\" >nul
copy /y bin\AliviaPC.exe.config "%TMPM%\Ilustracoes.exe.config" >nul

echo [1/4] Compilando o gerador de ilustracoes...
"%CSC%" /nologo /target:winexe /platform:anycpu /codepage:65001 /out:"%TMPM%\Ilustracoes.exe" ^
    /r:"%TMPM%\AliviaPC.exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    ferramentas\manual\Ilustracoes.cs
if errorlevel 1 exit /b 1

echo [2/4] Capturando a janela com dados de exemplo...
start "" /wait "%TMPM%\Ilustracoes.exe" "%CD%\bin" "%IMG%" "%TMPM%"
if not exist "%IMG%\08-relatorio.png" (
    echo [ERRO] As ilustracoes nao foram geradas. Veja %TMPM%\logs.
    exit /b 1
)

if not exist "%EDGE%" (
    echo [AVISO] Microsoft Edge nao encontrado: pulei a foto do relatorio HTML e o PDF.
    exit /b 0
)
echo [3/4] Fotografando o relatorio HTML de exemplo...
set /p HTML=<"%TMPM%\relatorio_html.txt"
"%EDGE%" --headless=new --user-data-dir="%TMPM%\edge1" --disable-gpu --hide-scrollbars --window-size=1150,1500 --screenshot="%IMG%\10-relatorio-html.png" "%HTML%" >nul 2>&1

echo [4/4] Gerando o PDF do manual...
rem O Edge so imprime o arquivo local como URL: barras normais e espacos como %%20
set "URL=%CD%\docs\manual\manual.html"
set "URL=file:///!URL:\=/!"
set "URL=!URL: =%%20!"
"%EDGE%" --headless=new --user-data-dir="%TMPM%\edge2" --disable-gpu --no-pdf-header-footer --print-to-pdf="%CD%\docs\manual\Manual-AliviaPC.pdf" "!URL!" >nul 2>&1
if not exist "%CD%\docs\manual\Manual-AliviaPC.pdf" echo [AVISO] O PDF nao foi gerado.

echo [OK] Manual em docs\manual\ (manual.html e Manual-AliviaPC.pdf)
exit /b 0
