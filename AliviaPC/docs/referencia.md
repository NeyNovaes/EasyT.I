# Referência do AliviaPC

## Linha de comando

```
AliviaPC.exe [opções]
```

Sem opções, abre a janela.

| Opção | Descrição |
|---|---|
| `/diagnostico` | Diagnostica (somente leitura) e gera os relatórios. |
| `/aliviar` | Diagnostica e aplica ações **só** nos itens de pontuação Alta que não estão preservados nem protegidos. Processos são suspensos. Mede CPU/RAM depois e gera os relatórios. |
| `/desfazer` | Desfaz todas as ações ativas do `desfazer.xml`, da mais nova para a mais antiga. Não reabre processos encerrados. |
| `/desfazer:<id>` | Desfaz uma ação. Se ela for um encerramento, reabre o programa. |
| `/relatorio` | Gera os relatórios (faz o diagnóstico antes). |
| `/saida:<pasta>` | Pasta de `logs\` e `relatorios\`. Padrão: pasta do executável. Se não for possível gravar lá, usa `%ProgramData%\EasyTI\AliviaPC`. |
| `/amostra:<seg>` | Duração da amostragem de processos (1 a 600). Padrão: `SegundosAmostragem` do `config.xml`. |
| `/somente:<padrão>` | Limita `/aliviar` e `/desfazer` a itens cujo caminho, nome ou comando bate com o padrão. Aqui, `*` atravessa pastas. Ex.: `/somente:*Fabricante*`. |
| `/cliente:<nome>` | Soma `clientes\<nome>.txt` ao `preservar.txt`. Cliente sem lista: sai com código 2 e lista os cadastrados. O nome do cliente vai para o relatório e para o nome do arquivo. |
| `/iocs:<arquivo>` | Usa outra lista de indicadores. |
| `/preservar:<arquivo>` | Usa outra lista de preservação. |
| `/dados:<pasta>` | Pasta do `desfazer.xml`. Padrão: `%ProgramData%\EasyTI\AliviaPC`. |
| `/sem-pausa` | Não espera uma tecla no fim. |
| `/?` | Ajuda. |

As opções podem ser combinadas: `/desfazer /diagnostico` desfaz e depois diagnostica.

### Códigos de saída

| Código | Significado |
|---|---|
| 0 | Sucesso |
| 1 | Erro, ou alguma ação/desfazer falhou |
| 2 | Argumentos inválidos, ou cliente sem lista |
| 3 | Sem privilégio de administrador |

## Arquivos

| Arquivo | Local | Conteúdo |
|---|---|---|
| `AliviaPC.exe` | `bin\` | Executável AnyCPU com manifesto `requireAdministrator` |
| `AliviaPC.exe.config` | `bin\` | `supportedRuntime` v4.0 e v2.0.50727 |
| `config.xml` | ao lado do .exe | Pesos e limites. Recriado com os padrões se não existir |
| `AliviaPC.exe.sha256.txt` | `bin\` | Hash SHA-256 do .exe (saída do `certutil`), atualizado pelo `compilar.cmd` e pelo `assinar.cmd` |
| `iocs.txt` | ao lado do .exe | Indicadores só do AliviaPC; inclui o `iocs-easyti.txt` |
| `iocs-easyti.txt` | ao lado do .exe (copiado de `..\Compartilhado\`) | Indicadores do kit EasyT.I |
| `preservar.txt` | ao lado do .exe | Itens que nunca são tocados; inclui o `preservar-easyti.txt` |
| `preservar-easyti.txt` | ao lado do .exe (copiado de `..\Compartilhado\`) | Preservações do kit (AnyDesk, HASP, USB-serial) |
| `clientes\<nome>.txt` | ao lado do .exe | Preservações de um cliente (mesmo formato do `preservar.txt`) |
| `clientes\_modelo.txt` | ao lado do .exe | Modelo usado ao criar a lista de um cliente (`<CLIENTE>` e `<DATA>` são substituídos) |
| `logs\AliviaPC_AAAAMMDD_HHMMSS.log` | pasta de saída | Log detalhado com data e hora (UTF-8) |
| `relatorios\AliviaPC_<PC>_AAAAMMDD_HHMMSS.txt` e `.html` | pasta de saída | Relatórios |
| `desfazer.xml` (+ `.bak`, `.novo`) | `%ProgramData%\EasyTI\AliviaPC` | Histórico de ações |

### Registro

| Chave | Uso |
|---|---|
| `HKLM\SOFTWARE\EasyTI\AliviaPC\Backup\<id>` | Cópia de cada valor Run/RunOnce removido: `Raiz`, `Subchave`, `NomeValor`, `TipoValor`, `Valor` (mesmo tipo do original), `Data`. Apagada quando a ação é desfeita. |

## config.xml

### Amostragem e classificação

| Campo | Padrão | Descrição |
|---|---|---|
| `SegundosAmostragem` | 15 | Duração da amostragem de processos |
| `IntervaloAmostraMs` | 1000 | Intervalo entre amostras (mínimo 250) |
| `LimiteMedio` | 30 | Pontos para Médio |
| `LimiteAlto` | 60 | Pontos para Alto |
| `CpuAltaPercent` | 20 | CPU (% da máquina inteira) considerada alta |
| `FracaoAmostrasCpuAlta` | 0.8 | Fração das amostras acima do limite para "constante" |
| `IgnorarLocalSeAssinaturaValida` | true | Não soma "pasta suspeita" para arquivos com assinatura válida (Teams, OneDrive...) |

### Alertas

| Campo | Padrão | Alerta quando |
|---|---|---|
| `AlertaRamTotalMinimaMB` | 2048 | RAM instalada menor que isso |
| `AlertaRamLivrePercent` | 15 | RAM livre abaixo dessa porcentagem |
| `AlertaDiscoLivrePercent` | 10 | Unidade com menos que essa porcentagem livre... |
| `AlertaDiscoLivreMB` | 2048 | ...ou menos que esses MB livres |
| `AlertaTempMB` | 1024 | Pastas temporárias somam mais que isso |
| `AlertaUptimeDias` | 15 | Máquina ligada há mais dias que isso |

Alertas fixos de disco (sem configuração): SMART com falha prevista (`MSStorageDriver_FailurePredictStatus.PredictFailure`, discos ATA/SATA) e, no Windows 8+, saúde `AVISO` ou `RUIM` em `MSFT_PhysicalDisk.HealthStatus` (cobre NVMe). O SMART é ligado ao disco pelo `PNPDeviceID`, e a saúde pelo número do disco (`DeviceId` = `Win32_DiskDrive.Index`).

### Pesos (`<Pesos>`)

| Peso | Padrão | Critério |
|---|---|---|
| `SemAssinatura` | 30 | Executável sem assinatura digital |
| `AssinaturaInvalida` | 40 | Assinatura inválida (revogada, bloqueada ou arquivo alterado; no Win7/XP só revogada ou bloqueada) |
| `AssinaturaNaoVerificavel` | 10 | O Windows não consegue verificar (SHA-2 no Win7 cru, raiz desconhecida offline, pacote da Store) |
| `LocalSuspeito` | 25 | Executa de pasta da lista `PastasSuspeitas` ou da raiz de uma unidade |
| `NomeDeSistemaForaDoLugar` | 50 | Nome de processo do Windows fora da pasta certa, ou nome imitando um (`svch0st.exe`) |
| `Ioc` | 60 | Bate com o `iocs.txt` (arquivo, DLL carregada, linha de comando, valor, tarefa, serviço ou IP) |
| `ConexaoExternaSemAssinatura` | 25 | Conexão TCP estabelecida com a internet e sem assinatura válida |
| `SemEmpresaDescricao` | 10 | Executável sem empresa e sem descrição |
| `OcultoOuSistemaForaDoWindows` | 15 | Arquivo oculto ou de sistema fora de `%WINDIR%` |
| `CpuAltaConstante` | 20 | CPU média acima do limite em quase todas as amostras (possível minerador) |
| `ScriptViaHospedeiro` | 15 | Inicialização que roda script, ou hospedeiro (rundll32, mshta, wscript...) rodando algo de pasta suspeita ou na inicialização |
| `AlvoInexistente` | 0 | Item de inicialização que aponta para arquivo inexistente (só informativo) |

### Listas

| Lista | Conteúdo |
|---|---|
| `PastasSuspeitas` | Pastas onde um executável é suspeito. Aceita `%VARIAVEIS%` e curingas; `<RAIZ>` = raiz de unidade |
| `ProcessosSistema` | Nome, se é crítico (`Critico="true"`) e pastas corretas de cada processo do Windows |
| `Hospedeiros` | Executáveis cujo argumento é avaliado como "carga" (rundll32, regsvr32, mshta, wscript, cscript, powershell, cmd, msiexec) |
| `DnsConhecidos` | Servidores DNS públicos que não geram alerta |

Uma lista vazia no arquivo é preenchida com os valores padrão.

## Formato de `iocs.txt` e `preservar.txt`

Uma regra por linha. `#` no começo da linha = comentário; ` #` no meio = comentário que vira descrição da regra.

| Forma | Tipo | Comparado com |
|---|---|---|
| `C:\pasta\arquivo.exe` (tem `\`) | caminho | caminho completo do arquivo; também procurado dentro de linhas de comando |
| `arquivo.exe` (sem `\`) | nome | nome do arquivo |
| `caminho:...` / `nome:...` | caminho / nome | força o tipo |
| `servico:nome` | serviço | nome interno do serviço |
| `tarefa:\Pasta\Nome` | tarefa | nome completo da tarefa (começa com `\`) |
| `valor:Nome` | valor | nome do valor em Run/RunOnce |
| `comando:padrão` | comando | linha de comando inteira |
| `ip:1.2.3.4` | IP | endereço remoto das conexões TCP |
| `sha256:<64 hex>` | hash | SHA-256 de processos, alvos de inicialização e cargas (arquivos até 100 MB) |
| `exclusao:padrão` | exclusão | exclusões do Defender (caminho, processo ou extensão). Só no `preservar.txt`: a exclusão vira "conhecida" e sai do alerta |
| `incluir:arquivo` | diretiva | lê outro arquivo no lugar da linha. Caminho relativo ao arquivo atual; até 3 níveis |
| `assinante:Nome` | assinante | assinante do certificado embutido (só com assinatura **válida**) |
| `regra \| exceto: p1; p2` | exceção | a regra não vale quando o caminho bate com `p1` ou `p2` |

### Curingas

| Curinga | Significado |
|---|---|
| `?` | um caractere (não atravessa `\`) |
| `*` | qualquer texto dentro de uma pasta |
| `**` | qualquer texto, atravessando pastas |
| `*\` no início | em qualquer pasta (vira `**\`) |
| `\*` no fim | tudo dentro da pasta, inclusive subpastas (vira `\**`) |

A comparação ignora maiúsculas e minúsculas. Exceção: no `/somente:` da linha de comando, `*` atravessa pastas.

### Variáveis

`%WINDIR%`, `%SYSTEMROOT%`, `%SYSTEMDRIVE%`, `%PROGRAMFILES%`, `%PROGRAMFILES(X86)%`, `%PROGRAMW6432%`, `%PROGRAMDATA%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%TEMP%` e qualquer variável de ambiente. `%PROGRAMDATA%` e `%LOCALAPPDATA%` funcionam no XP. Uma linha com variável que não existe na máquina (ex.: `%PROGRAMFILES(X86)%` no Windows de 32 bits) é ignorada.

## Scripts

| Script | Uso |
|---|---|
| `compilar.cmd` | Compila `bin\AliviaPC.exe` e copia configuração, listas (inclusive as de `..\Compartilhado\`) e `clientes\*.txt` para `bin\`. Grava o hash publicado |
| `assinar.cmd <pfx> [senha]` | Assina `bin\AliviaPC.exe` com SHA-1 e SHA-256 (anexada), com carimbo de tempo se houver internet. Requer `signtool.exe` |
| `testar.cmd` | `/diagnostico` numa pasta temporária; confere relatórios e log |
| `teste_reversao.cmd` | Teste de segurança da reversão (veja [guias.md](guias.md#testar-a-reversão-depois-de-mudar-o-código)) |
| `ferramentas\gerar-icone.ps1` | Gera `assets\AliviaPC.ico` (DIB para 16-48 px, PNG para 256 px) e a prévia PNG |

## Ações

| Tipo (`desfazer.xml`) | O que faz | Como desfaz |
|---|---|---|
| `SuspenderProcesso` | `NtSuspendProcess`, depois de conferir que o PID ainda é o mesmo processo (mesmo início e caminho) | `NtResumeProcess`; se o processo já acabou, não há o que retomar |
| `EncerrarProcesso` | Só pela janela, com 2 confirmações. Marcado como irreversível | Só individualmente: reabre o programa com a linha de comando original |
| `ValorRegistro` | Copia para `HKLM\SOFTWARE\EasyTI\AliviaPC\Backup\<id>` e então remove o valor | Recria com o mesmo tipo e dados. Se o valor já existir com outro conteúdo, não sobrescreve |
| `AtalhoInicializar` | Move para `AliviaPC_Backup\` dentro da mesma pasta Inicializar | Move de volta. Não sobrescreve um arquivo com o mesmo nome |
| `Servico` | Muda para Manual (nunca Desativado) e para | Volta para Automático, restaura `DelayedAutostart` e inicia se estava rodando |
| `Tarefa` | `schtasks /change /tn ... /disable` (Vista+) | `schtasks /change /tn ... /enable` |

### Estados

`Pendente` (registrada, ainda não concluída), `Aplicada`, `Falhou`, `Desfeita`, `FalhaAoDesfazer`. Ações `Pendente`, `Aplicada` e `FalhaAoDesfazer` entram no "Desfazer tudo".

### Itens bloqueados (nunca recebem ação)

- linha do `preservar.txt`;
- processo crítico do Windows no lugar certo (`smss`, `csrss`, `wininit`, `winlogon`, `services`, `lsass`, `lsm`, `svchost`, `dwm`, `explorer`, `fontdrvhost`, `sihost`);
- arquivo dentro de `%WINDIR%` com assinatura válida (inclusive a carga de um hospedeiro);
- serviço assinado pela Microsoft;
- processo sem caminho legível, o núcleo do Windows e o próprio AliviaPC;
- Winlogon (só diagnóstico) e tarefas do XP;
- AliviaPC rodando em 32 bits num Windows de 64 bits.
