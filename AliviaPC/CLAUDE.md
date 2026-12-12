# AliviaPC (kit EasyT.I)

Diagnostica a máquina, pontua processos e itens de inicialização suspeitos e alivia de forma **reversível**. Não remove vírus (isso é do AntiSynaptics). Visão geral para pessoas: `README.md`; detalhes: `docs\`.

## Comandos

Todos em prompt de **administrador** (o .exe tem `requireAdministrator`):

```
compilar.cmd          compila bin\AliviaPC.exe e copia config.xml, listas (inclusive ..\Compartilhado\*.txt) e clientes\*.txt para bin\
assinar.cmd <pfx> [senha]   assinatura dupla SHA-1 + SHA-256 (signtool); opcional
testar.cmd            /diagnostico numa pasta temporária e confere relatórios e log (não altera nada)
teste_reversao.cmd    cria itens falsos, roda /aliviar e /desfazer, confere estado idêntico ao original
bin\AliviaPC.exe /diagnostico /sem-pausa /amostra:3     execução rápida para conferir mudanças
```

- Pelo Bash do Git, chame `cmd //c` com o **caminho absoluto** do `.cmd`, ou use PowerShell: `& cmd.exe /c "\"<caminho>\compilar.cmd\""`. Com caminho relativo, o cmd responde "não é reconhecido".
- Ao rodar o .exe pelo Bash, use `MSYS_NO_PATHCONV=1`, senão `/diagnostico` vira um caminho.
- A saída do console é cp850: no Bash, `| iconv -f cp850 -t utf-8`.
- Para testar no CLR 2 (Win7 cru/XP), copie o .exe para uma pasta com um `AliviaPC.exe.config` que tenha só `v2.0.50727`.

Depois de mexer em `src\Acoes\`, `src\Desfazer\` ou `src\Pontuacao\`, rode `teste_reversao.cmd`: ele precisa terminar com `PASSOU`.

## Regras obrigatórias (não negociáveis)

1. **Nunca apagar arquivos.** Não existe `File.Delete` no código; mantenha assim. Backups de registro (chave própria) podem ser removidos depois de restaurar.
2. **Nunca agir** sobre itens do `preservar.txt`, processos críticos no lugar certo ou componentes do Windows. A validação é por **caminho + assinatura**, nunca só pelo nome. A trava central é `Executor.MotivoBloqueio`: toda ação nova passa por ela.
3. **Registrar antes de executar:** `RegistroDesfazer.RegistrarAntes` → executar → `Concluir`. Toda ação nova precisa de um `Desfazer` e de cobertura no `teste_reversao.cmd`.
4. **O modo padrão é só diagnóstico.** `/aliviar` age só em Alto e só depois de `SelecionarAltos`.
5. **Log com data e hora** de tudo (`Log.Info/Aviso/Erro/Acao/Detalhe`). Ações sempre com `Log.Acao`.

## Restrições de linguagem (C# 3 / .NET 3.5, csc v3.5)

Proibido: `async/await`, `Task`, `dynamic`, argumentos opcionais ou nomeados, interpolação `$""`, `Tuple`, `RegistryKey.OpenBaseKey`, LINQ e métodos de extensão (System.Core não é referenciado), `Func<>`/`Action` (estão no System.Core no 3.5). Use `delegate` anônimo, `List<T>.Sort(Comparison<T>)`, `MethodInvoker`. Referências permitidas: System, System.Drawing, System.Windows.Forms, System.Management, System.Xml (+ P/Invoke).

## Armadilhas já resolvidas (não reintroduzir)

- **Assinatura por catálogo:** `WTD_CHOICE_CATALOG` devolve `TRUST_E_NOSIGNATURE` no Win11 (o formato da member tag muda). A solução em uso: achar o catálogo pelo hash e verificar a assinatura do **próprio .cat** (`WinTrust.VerificarCatalogo`).
- **Win7/XP e SHA-2:** na dúvida é `NaoVerificavel`, nunca `Invalida` (`Arquivos.Classificar`).
- **Verificação sempre offline:** `WTD_CACHE_ONLY_URL_RETRIEVAL` e `WTD_REVOKE_NONE`.
- **Curingas:** `*` não atravessa `\`; `**` atravessa; `*\` no início e `\*` no fim têm significado especial (`ListaPadroes.CuringaParaRegex`). O `/somente:` usa `Executor.CuringaLivre` (`*` atravessa).
- **XmlSerializer acrescenta a listas já preenchidas:** os padrões das listas do config ficam em `CompletarListas()`, nunca no inicializador do campo.
- **Scripts** (.bat/.vbs/.ps1) não entram nos critérios de assinatura (geravam ruído).
- **O teste de reversão usa `/dados:`** para não poluir o `desfazer.xml` real em `%ProgramData%\EasyTI\AliviaPC`.

## Listas (iocs / preservar)

- Três camadas: `..\Compartilhado\iocs-easyti.txt` e `preservar-easyti.txt` (kit), `iocs.txt`/`preservar.txt` (ferramenta, com `incluir:` dos do kit) e `clientes\<nome>.txt` (somada ao preservar com `/cliente:` ou pela caixa Cliente da janela). Camadas só somam regras.
- Indicador novo de vírus vai no `Compartilhado\iocs-easyti.txt`, não no `iocs.txt` do AliviaPC.
- Tipos de regra: caminho, nome, `servico:`, `tarefa:`, `valor:`, `comando:`, `ip:`, `assinante:`, `sha256:`, `exclusao:` e a diretiva `incluir:` (relativa ao arquivo, até 3 níveis). Tipo novo: `TipoRegra` + prefixo em `ListaPadroes.Interpretar` + uso no `Pontuador`.
- `sha256:` só faz o AliviaPC ler arquivos quando existe alguma regra desse tipo (`ListaPadroes.TemHash`), com limite de 100 MB.

## Manual ilustrado

`docs\manual\manual.html` (texto) + `docs\manual\img\` (telas) + `Manual-AliviaPC.pdf`. Regenerar com `ferramentas\manual\gerar-manual.cmd` depois de `compilar.cmd` sempre que a janela mudar. O gerador (`Ilustracoes.cs`) abre a janela real com **dados de exemplo** (oficina fictícia) e acessa campos privados do `FormPrincipal` por reflexão: renomear `btDiagnosticar`, `gProcessos`, `MostrarResultado` etc. quebra o gerador. As imagens nunca podem mostrar dados da máquina do desenvolvedor: o gerador troca a pasta temporária por `C:\EasyTI\AliviaPC` em todos os textos.

## Versão e ícone

Versão em `src\Properties\AssemblyInfo.cs` (`Program.Versao` lê de lá). Ícone em `assets\AliviaPC.ico`, gerado por `ferramentas\gerar-icone.ps1` em DIB para 16-48 px, porque o XP não lê ícones em PNG. Não troque por um .ico só com PNG.

## Mapa do código

```
src\Program.cs, Execucao.cs   entrada; Execucao = fluxo da linha de comando
src\Nucleo\                   Config (config.xml), Log, Caminhos, Argumentos, ListaPadroes (iocs/preservar), Clientes, Modelos, Util
src\Interop\                  Nativo (kernel32/ntdll/iphlpapi/shell32), WinTrust
src\Diagnostico\              Diagnosticador (orquestra + alertas), Sistema, Processos, Inicializacao, Tarefas, Rede, Sequestros, Arquivos (assinatura), Comandos, Registro, Wmi
src\Pontuacao\Pontuador.cs    critérios, preservação, proteção, classificação
src\Acoes\                    Executor (travas e lote) + uma classe por tipo de ação
src\Desfazer\                 RegistroDesfazer (desfazer.xml)
src\Relatorio\                Escritores (TXT/HTML IE8) + GeradorRelatorio (conteúdo único)
src\UI\                       FormPrincipal, Grade
```

- Textos novos de interface e relatório: português do Brasil.
- HTML do relatório: compatível com IE8 (sem JavaScript, CSS simples).
- Arquivos `.cmd`: só ASCII e CRLF.
