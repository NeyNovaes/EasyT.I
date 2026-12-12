@echo off
rem ====================================================================
rem  EasyT.I - AliviaPC - teste de seguranca da reversao
rem  Cria itens de inicializacao FALSOS apontando para um .exe inofensivo
rem  em %TEMP%, roda /aliviar e /desfazer (limitados ao teste com /somente)
rem  e confere se tudo voltou exatamente ao estado original.
rem  Itens criados: valor Run (HKCU, REG_SZ), valor Run (HKLM, REG_EXPAND_SZ),
rem  arquivo na pasta Inicializar, servico automatico, tarefa agendada e
rem  um processo em execucao (deve ser SUSPENSO e depois RETOMADO, nunca encerrado).
rem  Requer: prompt de ADMINISTRADOR, Windows Vista ou superior.
rem  Recomendado: rodar numa maquina de teste ou VM.
rem ====================================================================
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"

net session >nul 2>&1
if errorlevel 1 (
    echo [ERRO] Rode este teste em um prompt de ADMINISTRADOR.
    exit /b 3
)

set "EXE=%~dp0bin\AliviaPC.exe"
if not exist "%EXE%" (
    echo [ERRO] %EXE% nao existe. Rode compilar.cmd antes.
    exit /b 1
)

set "TAG=AliviaPC_Teste_%RANDOM%%RANDOM%"
set "FAKE=%TEMP%\%TAG%.exe"
set "PROC=%TEMP%\%TAG%_proc.exe"
set "SAIDA=%TEMP%\%TAG%_saida"
set "IOCS=%TEMP%\%TAG%_iocs.txt"
rem Historico separado: o teste nao mistura suas acoes com o desfazer.xml real da maquina
set "DADOS=%TEMP%\%TAG%_dados"
set "STARTUP=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup"
set "RUN=Software\Microsoft\Windows\CurrentVersion\Run"
set "SVC=HKLM\SYSTEM\CurrentControlSet\Services\%TAG%"
set FALHAS=0

echo Identificador do teste: %TAG%
echo.
echo [1/6] Criando os itens falsos...
rem .exe inofensivo: copia do find.exe com bytes a mais (hash diferente = fora do catalogo = sem assinatura)
echo AliviaPC teste %TAG%> "%TEMP%\%TAG%.txt"
copy /b "%WINDIR%\System32\find.exe" + "%TEMP%\%TAG%.txt" "%FAKE%" >nul
reg add "HKCU\%RUN%" /v "%TAG%" /t REG_SZ /d "\"%FAKE%\" /teste" /f >nul
reg add "HKLM\%RUN%" /v "%TAG%" /t REG_EXPAND_SZ /d "%%TEMP%%\%TAG%.exe /teste" /f >nul
echo rem AliviaPC teste> "%STARTUP%\%TAG%.cmd"
sc create "%TAG%" binPath= "\"%FAKE%\"" start= auto DisplayName= "%TAG%" >nul
schtasks /create /tn "%TAG%" /tr "\"%FAKE%\" /teste" /sc onlogon /f >nul 2>&1
rem Processo inofensivo em execucao: copia do ping.exe (fora do catalogo) pingando o proprio PC
copy /b "%WINDIR%\System32\PING.EXE" + "%TEMP%\%TAG%.txt" "%PROC%" >nul
start "" /min "%PROC%" -n 600 127.0.0.1
ping -n 3 127.0.0.1 >nul
rem Lista de indicadores do teste = inclui o iocs.txt real + o padrao do teste (para o item virar pontuacao Alta)
echo incluir:%~dp0bin\iocs.txt> "%IOCS%"
echo *\AliviaPC_Teste_* # item falso do teste de reversao>> "%IOCS%"

call :foto "%TEMP%\%TAG%_antes.txt"
echo       Estado original:
type "%TEMP%\%TAG%_antes.txt" | findstr /r /c:"%TAG%" /c:"Start" /c:"atalho" /c:"tarefa"

echo.
echo [2/6] Rodando /aliviar (somente itens do teste)...
"%EXE%" /aliviar /somente:*%TAG%* /iocs:"%IOCS%" /amostra:1 /sem-pausa /saida:"%SAIDA%" /dados:"%DADOS%" > "%TEMP%\%TAG%_aliviar.txt" 2>&1
set RC=%ERRORLEVEL%
findstr /c:"OK:" /c:"FALHA:" /c:"IGNORADO:" "%TEMP%\%TAG%_aliviar.txt"
if not "%RC%"=="0" call :falha "/aliviar terminou com codigo %RC%"

echo.
echo [3/6] Conferindo o estado depois de aliviar...
reg query "HKCU\%RUN%" /v "%TAG%" >nul 2>&1 && call :falha "valor Run do HKCU ainda existe"
reg query "HKLM\%RUN%" /v "%TAG%" >nul 2>&1 && call :falha "valor Run do HKLM ainda existe"
reg query "HKLM\SOFTWARE\EasyTI\AliviaPC\Backup" /s /f "%TAG%" /d >nul 2>&1 || call :falha "backup em HKLM\SOFTWARE\EasyTI\AliviaPC\Backup nao encontrado"
if exist "%STARTUP%\%TAG%.cmd" call :falha "arquivo da pasta Inicializar nao foi movido"
if not exist "%STARTUP%\AliviaPC_Backup\%TAG%.cmd" call :falha "arquivo nao esta em AliviaPC_Backup"
reg query "%SVC%" /v Start | findstr /c:"0x3" >nul || call :falha "servico nao ficou em Manual (Start=3)"
schtasks /query /tn "%TAG%" /xml 2>nul | findstr /i /c:"<Enabled>false" >nul || call :falha "tarefa nao foi desabilitada"
if not exist "%FAKE%" call :falha "o .exe alvo sumiu (o AliviaPC NUNCA pode apagar arquivos)"
call :processo "Suspended" || call :falha "o processo de teste nao foi suspenso (ou foi encerrado)"
if "%FALHAS%"=="0" echo       OK: itens desativados, processo suspenso, com backup, nenhum arquivo apagado.

echo.
echo [4/6] Rodando /desfazer (somente itens do teste)...
"%EXE%" /desfazer /somente:*%TAG%* /sem-pausa /saida:"%SAIDA%" /dados:"%DADOS%" > "%TEMP%\%TAG%_desfazer.txt" 2>&1
set RC=%ERRORLEVEL%
findstr /c:"DESFEITO:" /c:"FALHA:" /c:"Desfazer:" "%TEMP%\%TAG%_desfazer.txt"
if not "%RC%"=="0" call :falha "/desfazer terminou com codigo %RC%"

echo.
echo [5/6] Comparando com o estado original...
call :foto "%TEMP%\%TAG%_depois.txt"
fc "%TEMP%\%TAG%_antes.txt" "%TEMP%\%TAG%_depois.txt" >nul
if errorlevel 1 (
    call :falha "o estado final e diferente do original:"
    fc "%TEMP%\%TAG%_antes.txt" "%TEMP%\%TAG%_depois.txt"
) else (
    echo       OK: estado identico ao original.
)
reg query "HKLM\SOFTWARE\EasyTI\AliviaPC\Backup" /s /f "%TAG%" /d >nul 2>&1 && call :falha "backup do registro nao foi removido depois de restaurar"
if exist "%STARTUP%\AliviaPC_Backup\%TAG%.cmd" call :falha "copia ficou em AliviaPC_Backup"
if not exist "%FAKE%" call :falha "o .exe alvo sumiu"
call :processo "Running" || call :falha "o processo de teste nao foi retomado"

echo.
echo [6/6] Limpando os itens do teste...
taskkill /f /im "%TAG%_proc.exe" >nul 2>&1
ping -n 2 127.0.0.1 >nul
reg delete "HKCU\%RUN%" /v "%TAG%" /f >nul 2>&1
reg delete "HKLM\%RUN%" /v "%TAG%" /f >nul 2>&1
sc delete "%TAG%" >nul 2>&1
schtasks /delete /tn "%TAG%" /f >nul 2>&1
del /q "%STARTUP%\%TAG%.cmd" >nul 2>&1
del /q "%STARTUP%\AliviaPC_Backup\%TAG%.cmd" >nul 2>&1
rd "%STARTUP%\AliviaPC_Backup" >nul 2>&1
del /q "%FAKE%" "%PROC%" "%TEMP%\%TAG%.txt" "%IOCS%" >nul 2>&1
rd /s /q "%DADOS%" >nul 2>&1
echo       Logs do teste: %SAIDA%\logs  e  %TEMP%\%TAG%_*.txt

echo.
if "%FALHAS%"=="0" (
    echo ============ TESTE DE REVERSAO: PASSOU ============
    exit /b 0
)
echo ============ TESTE DE REVERSAO: FALHOU (%FALHAS% problema(s)) ============
exit /b 1

:foto
(
    reg query "HKCU\%RUN%" /v "%TAG%"
    reg query "HKLM\%RUN%" /v "%TAG%"
    reg query "%SVC%" /v Start
    reg query "%SVC%" /v ImagePath
    if exist "%STARTUP%\%TAG%.cmd" (echo atalho presente) else (echo atalho AUSENTE)
    schtasks /query /tn "%TAG%" /xml 2>nul | findstr /i /c:"<Enabled>false" >nul && echo tarefa DESABILITADA || echo tarefa habilitada
) > "%~1" 2>&1
exit /b 0

:processo
rem Confere o estado das threads do processo de teste (Suspended ou Running) pelo PowerShell.
rem Sem PowerShell (XP), confere so que o processo continua vivo.
where powershell >nul 2>&1
if errorlevel 1 (
    tasklist /fi "imagename eq %TAG%_proc.exe" | findstr /i "%TAG%" >nul
    exit /b !errorlevel!
)
powershell -NoProfile -Command "$p=Get-Process -Name '%TAG%_proc' -ErrorAction SilentlyContinue; if(-not $p){exit 2}; $s=@($p.Threads|Where-Object{$_.WaitReason -eq 'Suspended'}).Count; $t=$p.Threads.Count; if('%~1' -eq 'Suspended'){ if($s -eq $t){exit 0}else{exit 1} } else { if($s -eq 0){exit 0}else{exit 1} }"
exit /b %errorlevel%

:falha
set /a FALHAS+=1
echo       [FALHA] %~1
exit /b 0
