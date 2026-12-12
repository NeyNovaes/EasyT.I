# Pendência: AntiSynaptics passar a ler o `iocs-easyti.txt`

| | |
|---|---|
| **Estado** | Pendente (registrado em 11/12/2026) |
| **Issue** | [NeyNovaes/Antivirus-AntiSynaptics#8](https://github.com/NeyNovaes/Antivirus-AntiSynaptics/issues/8) |
| **Repositório** | github.com/NeyNovaes/Antivirus-AntiSynaptics (analisado no commit `af6c712`) |
| **Objetivo** | O `Compartilhado\iocs-easyti.txt` vira a **fonte única** de indicadores do kit: uma ameaça nova é cadastrada uma vez e vale para o AliviaPC e para o AntiSynaptics. |
| **Já feito no kit** | Lista criada e alinhada com o AntiSynaptics; o AliviaPC 1.1.0 já lê a lista (`incluir:`). |

## Por que não é só "copiar a lista"

No AliviaPC, um indicador **soma pontos** e, no máximo, leva a uma suspensão reversível. No AntiSynaptics, um indicador pode levar à **quarentena ou remoção**. Uma linha genérica do arquivo (`*\lpk.dll`, `*.hta` em pasta de usuário, `%WINDIR%\*.com`) é ótima para destacar, mas perigosa como gatilho de remoção.

**Regra da adaptação: a lista detecta; quem remove continua sendo o motor.**

| Tipo de regra no `iocs-easyti.txt` | No AntiSynaptics |
|---|---|
| `sha256:` | Pode remover direto: hash exato é prova suficiente |
| Caminho fixo, sem curinga (`%WINDIR%\svchost.com`) | Pode remover, **se** o motor (`Motor.AnalisarArquivo`) confirmar, ou se o arquivo estiver num local que o AntiSynaptics já trata como do vírus |
| Caminho/nome com curinga, `comando:`, `tarefa:`, `valor:`, `servico:` | Só **DETECTADO** no relatório. Remove apenas se o motor confirmar a família, ou se a assinatura for inválida/ausente **e** o local for suspeito (regra atual do `Classificar`) |
| `ip:` | Bloqueio no firewall (fase 6 de agentes remotos), como já é feito com o servidor do InfraSync |
| Linhas com `\| exceto:` | Respeitar as exceções sempre |

Assim nenhuma detecção existente se perde, e nenhuma linha genérica nova vira apagamento automático.

## Onde os indicadores estão hoje no AntiSynaptics

| Arquivo | O que tem fixo no código |
|---|---|
| `src\AntiSynaptics\Classificacao.cs` | `PastasSynaptics`, `~$cache1`, `Windows\Resources`, `Windows\System` (`LocalSuspeito`) |
| `src\AntiSynaptics\Program.cs` (l. ~38) | `PastasSynaptics` (ProgramData, System32, SysWOW64) |
| `src\AntiSynaptics\Fases\3-Componentes.cs` | `~$cache1*` e `hrl*.tmp` em Temp, `*.com` na pasta do Windows, `directx.sys`, `tmp5023.tmp`, pasta `3582-490` |
| `src\AntiSynaptics\Fases\4-Arquivos.cs` | `NomeDeVirus` (`synaptics.exe`, `~$cache1`, `tjprojmain.exe`, `icsys.icn.exe`), `._cache_`, `.hta` |
| `src\AntiSynaptics\Fases\0-Contencao.cs` | `Windows\Resources` (Mofksys) |
| `src\AntiSynaptics\Motor\Sistema\AgentesRemotos.cs` | InfraSync: pasta, regex do executável/instalador/tarefa/comando, SHA-256, IP |
| `src\AntiSynaptics\Motor\Familias\*.cs` | Assinaturas de bytes das famílias (**não** entram na lista: continuam no motor) |

## Passos sugeridos

1. **Trazer o leitor de listas.** Copiar `AliviaPC\src\Nucleo\ListaPadroes.cs` (e o `Util.Expandir`/`Util.LerTexto` de que ele depende) para `src\AntiSynaptics\Motor\Sistema\ListaIocs.cs`, trocando o namespace. O código é C# 3 e compila sem mudança no .NET 4. Manter o mesmo formato (curingas `*`/`**`, `incluir:`, `exceto:`) para as duas ferramentas entenderem o arquivo igual.
2. **Carregar a lista na inicialização:** `iocs-easyti.txt` ao lado do `.exe`. Se o arquivo não existir, registrar aviso no log e usar só os indicadores embutidos (fallback): o AntiSynaptics nunca pode ficar cego por falta de um `.txt`.
3. **Substituir os indicadores fixos, um de cada vez**, mantendo os atuais como fallback até a lista cobrir todos:
   - `LocalSuspeito`/`PastasSynaptics`: regras de caminho da lista;
   - `NomeDeVirus`: regras de nome;
   - `AgentesRemotos`: regras `tarefa:`, `comando:`, `ip:`, `sha256:` (o `AgenteRemoto` continua existindo para a lógica de desinstalação e firewall, mas os padrões vêm da lista);
   - varredura da fase 4: checar `sha256:` só para executáveis até 100 MB.
4. **Relatório:** mostrar a linha da lista que bateu (o texto depois de ` #`), como o AliviaPC já faz.
5. **Compilação:** o `compilar.cmd` do AntiSynaptics copia `..\EasyT.I\Compartilhado\iocs-easyti.txt` (ou o caminho que for combinado) para a pasta de saída. Outra opção: embutir o arquivo como recurso (`/resource:`) e usar a cópia externa só se existir. Assim o `.exe` sozinho continua funcionando.
6. **Testes** (nas amostras do repositório, pasta `amostras\`):
   - toda detecção que existe hoje continua detectada **com e sem** o `iocs-easyti.txt`;
   - uma linha genérica nova (ex.: `*\teste_generico.exe`) só gera DETECTADO, nunca remoção;
   - um `sha256:` novo de um arquivo de teste leva à quarentena;
   - `exceto:` impede a detecção.
7. **Depois de estável:** remover do código os indicadores que passaram para a lista e atualizar o `ARQUITETURA.md` do AntiSynaptics.

## Pontos para decidir

- **Onde fica a lista no repositório do AntiSynaptics:** hoje o kit está fora do repositório dele. Opções: (a) copiar o `iocs-easyti.txt` para o repositório e sincronizar manualmente; (b) mover o kit EasyT.I inteiro para um repositório só, com o AntiSynaptics como subpasta; (c) submódulo git.
- **Versão da lista:** pôr uma linha `# versao: AAAA-MM-DD` no topo e as duas ferramentas registrarem no log qual versão leram.
