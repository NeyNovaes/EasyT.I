# Explicação: por que o AliviaPC funciona assim

Este documento explica as decisões de projeto. Para usar a ferramenta, veja o [tutorial](tutorial-primeiro-atendimento.md); para os detalhes, a [referência](referencia.md).

## O papel do AliviaPC no atendimento

Máquinas de clientes com software de alinhamento costumam chegar lentas e infectadas ao mesmo tempo. Remover vírus numa máquina que mal responde é arriscado: a varredura demora, e o técnico não sabe o que é do cliente e o que é ameaça.

O AliviaPC entra **antes** da limpeza:

1. mostra o estado da máquina (hardware, disco, antivírus, rede);
2. aponta o que é suspeito, com o motivo de cada ponto;
3. tira peso da máquina **sem destruir nada**;
4. deixa um relatório para o atendimento.

A remoção fica com o AntiSynaptics. Separar as duas coisas mantém o AliviaPC seguro para rodar em qualquer máquina: no pior caso, tudo se desfaz.

## Listas em camadas: kit, ferramenta e cliente

As listas de indicadores e de preservação têm três níveis:

1. **Kit** (`EasyT.I\Compartilhado\`): o que vale para qualquer ferramenta e qualquer cliente. Os indicadores do Synaptics, Neshta, Mofksys e InfraSync, e as preservações do AnyDesk, das chaves HASP e dos conversores USB-serial. Uma ameaça nova entra uma vez só, sem precisar lembrar de cada lista.
2. **Ferramenta** (`AliviaPC\iocs.txt`, `preservar.txt`): o que é específico do AliviaPC ou comum a todos os seus clientes. Esses arquivos incluem os do kit com `incluir:`.
3. **Cliente** (`clientes\<nome>.txt`): o software de cada oficina. Assim o alinhador de um fabricante não fica preservado na máquina de outro cliente, onde um executável com o mesmo caminho seria suspeito.

As camadas só **somam** regras: um cliente não consegue "despreservar" o AnyDesk do kit.

## Por que indicador por hash

Caminho e nome pegam o vírus onde ele costuma ficar. O hash pega o **arquivo**, mesmo renomeado ou copiado para outra pasta: o instalador do InfraSync, por exemplo, chega com nomes diferentes. O custo é ler o arquivo inteiro, por isso o AliviaPC só calcula hashes quando há regras `sha256:` e só para arquivos de até 100 MB. O resultado fica em cache por diagnóstico.

## Por que a assinatura do AliviaPC é dupla

Um executável sem assinatura que suspende processos e mexe na inicialização parece um vírus para muitos antivírus. Assinar resolve, mas o XP e o Windows 7 sem atualizações não entendem SHA-256, e o Windows 10/11 desconfia de SHA-1. A assinatura dupla (SHA-1 + SHA-256 anexada) atende os dois mundos com o mesmo arquivo.

## Por que tudo é reversível

Em suporte remoto, o técnico não vê a bancada do cliente. Um driver de chave HASP, um serviço de comunicação com o equipamento ou um atualizador do software de alinhamento podem parecer suspeitos e ser essenciais. Se o AliviaPC desativar algo assim, o cliente precisa voltar ao normal em segundos, não depois de uma reinstalação.

Por isso:

- **Processos são suspensos, não encerrados.** Um processo suspenso continua na memória, com os arquivos abertos e o estado intacto; retomar é instantâneo. Encerrar existe, mas exige duas confirmações e não entra no "Desfazer tudo".
- **Nada é apagado.** Valores de registro são copiados antes de serem removidos. Atalhos são movidos. Serviços vão para Manual, não Desativado: um programa que depende deles ainda consegue iniciá-los.
- **A ação é registrada antes de ser executada.** Se a máquina travar no meio, o `desfazer.xml` já sabe o que estava sendo feito: a ação fica como `Pendente` e entra no "Desfazer tudo".
- **O histórico fica num lugar fixo** (`%ProgramData%\EasyTI\AliviaPC`), não na pasta do .exe. Se o técnico copiar o AliviaPC para outra pasta no próximo atendimento, o desfazer continua funcionando.
- **O backup do registro tem duas cópias:** no `desfazer.xml` (em Base64, sem perda de tipo) e em `HKLM\SOFTWARE\EasyTI\AliviaPC\Backup`. Basta uma delas para restaurar à mão.

## Por que validar por caminho e assinatura, nunca só pelo nome

Os vírus que aparecem nesses atendimentos se escondem com nomes do Windows:

- o Mofksys instala `explorer.exe` e `svchost.exe` falsos em `C:\Windows\Resources`;
- o Neshta cria `C:\Windows\svchost.com`;
- o Synaptics/XRed se apresenta como "Synaptics Pointing Device Driver".

Uma regra do tipo "nunca mexer no svchost.exe" protegeria o vírus. O AliviaPC protege o `svchost.exe` **que está em System32**. Com o mesmo nome em outra pasta, o processo ganha 50 pontos em vez de proteção.

O mesmo raciocínio vale para os componentes do Windows. Um arquivo só é tratado como "do Windows" se estiver em `%WINDIR%` **e** tiver assinatura válida. Quando o processo é um hospedeiro (`rundll32`, `mshta`, `wscript`...), quem conta é a **carga**, o arquivo que ele roda. Um `rundll32.exe` legítimo rodando uma DLL do AppData não é protegido.

## Como a pontuação funciona

Cada critério soma pontos; os pesos ficam no `config.xml`. Nenhum critério isolado (exceto indicador de vírus) leva um item a **Alto**. Assim, um software legítimo sem assinatura, que é comum em software de equipamento, fica em **Médio** e não é pré-marcado.

Exemplos com os pesos padrão:

| Situação | Pontos | Nível |
|---|---|---|
| Software de alinhamento em Program Files, sem assinatura, sem empresa | 30 + 10 = 40 | Médio |
| Executável sem assinatura rodando do AppData | 30 + 25 = 55 | Médio |
| ... e com conexão estabelecida com a internet | 55 + 25 = 80 | **Alto** |
| `svchost.exe` fora de System32, sem assinatura | 50 + 30 = 80 | **Alto** |
| Qualquer coisa em `C:\ProgramData\Synaptics\` | 60 + ... | **Alto** |
| Teams/OneDrive no AppData, com assinatura válida | 0 | Baixo |

O último exemplo mostra por que `IgnorarLocalSeAssinaturaValida` vem ligado: muito software legítimo moderno se instala no AppData.

Itens **PRESERVADOS** continuam com a pontuação calculada, para o técnico ver, mas ela é ignorada. O relatório mostra "PRESERVADO 40 (ignorada)".

## Assinatura digital em Windows antigos

O `WinVerifyTrust` do Windows 7 sem a atualização KB3033929, e o do XP, não entendem assinaturas SHA-2, que hoje são quase todas. Nessas máquinas, um programa legítimo e bem assinado falharia na verificação.

Se o AliviaPC tratasse essa falha como "assinatura inválida" (40 pontos), metade dos programas do cliente apareceria como suspeita. A regra é: **na dúvida, "Não verificável"** (10 pontos). Só contam como inválida as falhas que provam adulteração:

- certificado revogado ou explicitamente bloqueado: sempre;
- arquivo alterado depois de assinado: só no Windows 8 ou superior, onde não há a limitação do SHA-2.

A verificação também é **sempre offline**: as máquinas dos clientes muitas vezes não têm internet, e uma consulta de revogação travaria o diagnóstico. Sem rede, um certificado cuja raiz ainda não foi baixada pelo Windows também aparece como "Não verificável".

Arquivos do Windows normalmente não têm assinatura embutida: ela fica num **catálogo** (`.cat`). O AliviaPC procura o hash do arquivo nos catálogos do sistema (SHA-256 no Windows 8+, SHA-1 nos anteriores). Se achar, verifica a assinatura do próprio catálogo. Por isso esses arquivos aparecem como "Válida (catálogo)".

## Por que não usar a saída do schtasks

A saída do `schtasks /query` muda com o idioma do Windows (os nomes das colunas e dos estados são traduzidos) e com a versão. Para **ler** as tarefas, o AliviaPC abre os arquivos diretamente: XML em `System32\Tasks` no Vista ou superior, `.job` binário em `Windows\Tasks` no XP. Para **desabilitar e reabilitar**, usa `schtasks /change` e confere só o código de saída, que não depende do idioma.

## Por que a amostragem de processos

Um retrato instantâneo da CPU engana: qualquer programa pode estar num pico naquele segundo. O AliviaPC mede cada processo várias vezes ao longo de 15 segundos e calcula:

- **CPU média:** quanto o processo pesa de verdade;
- **fração das amostras acima do limite:** um minerador fica alto **o tempo todo**; um programa legítimo tem picos.

Só "alto e constante" ganha os pontos de possível minerador. A amostragem também dá o **antes**, que o relatório compara com o **depois** das ações.

A amostragem roda antes das partes pesadas do diagnóstico (verificação de assinaturas), para o AliviaPC não medir a si mesmo.

## Por que ler todos os usuários logados

O AliviaPC roda elevado. Se o técnico elevar com uma conta de administrador diferente da do cliente, o `HKEY_CURRENT_USER` passa a ser o do administrador, e os itens Run do cliente ficariam de fora. Por isso o AliviaPC lê `HKEY_USERS\<SID>` de **todos** os perfis carregados e mostra o nome do usuário em cada item.

## Por que o mesmo .exe roda do XP ao Windows 11

O alvo é o .NET Framework 3.5 (CLR 2), que vem no Windows 7 e pode ser instalado no XP. O `AliviaPC.exe.config` declara os dois runtimes:

```xml
<supportedRuntime version="v4.0"/>
<supportedRuntime version="v2.0.50727"/>
```

No Windows 10/11, que têm o .NET 4.x e às vezes não têm o 3.5, ele roda no CLR 4. No Windows 7 cru e no XP, roda no CLR 2. O código usa só recursos do C# 3 e do Framework 3.5, e o executável é compilado como AnyCPU. Num Windows de 64 bits ele roda em 64 bits e vê o registro e o System32 reais, sem redirecionamento.
