# EasyT.I - AliviaPC

Ferramenta de suporte técnico para Windows (XP ao 11) que **diagnostica** a máquina, **pontua processos e itens de inicialização suspeitos** e **deixa a máquina leve de forma reversível**, antes das verificações de vírus.

> O AliviaPC **não remove vírus** e **nunca apaga arquivos**. A remoção é papel do [AntiSynaptics](https://github.com/NeyNovaes/Antivirus-AntiSynaptics). Toda ação do AliviaPC é registrada antes de ser executada e pode ser desfeita.

Faz parte do kit **EasyT.I**.

## O que ele faz

| Fase | O que acontece | Altera a máquina? |
|---|---|---|
| 1. Diagnóstico | Sistema, RAM, CPU, discos e SMART, antivírus, processos (amostragem de CPU, memória e disco), inicialização (Run/RunOnce, pasta Inicializar, Winlogon, serviços, tarefas), rede (conexões por processo, proxy, DNS, hosts), sequestros (associação de .exe, IFEO, AppInit, Defender) | Não |
| 2. Pontuação | Cada processo e item de inicialização ganha pontos por critérios de suspeita e é classificado como **Baixo**, **Médio** ou **Alto** | Não |
| 3. Alívio | Suspende processos; tira itens da inicialização (com backup); serviços para Manual; desabilita tarefas | Sim, de forma **reversível** |
| 4. Relatório | TXT e HTML em `relatorios\` (o HTML abre até no IE8) | Não |

O modo padrão é **só diagnóstico**. Nada é alterado sem confirmação explícita.

## Como compilar

Requisito: .NET Framework 3.5 (já vem no Windows 7; no 8/10/11 habilite uma vez):

```
DISM /Online /Enable-Feature /FeatureName:NetFx3 /All
```

Depois, na pasta `AliviaPC`:

```
compilar.cmd
```

O resultado fica em `bin\`:

```
bin\AliviaPC.exe              executável (AnyCPU, pede administrador, com ícone e versão)
bin\AliviaPC.exe.config       faz o mesmo .exe rodar no .NET 4.x e no .NET 3.5/CLR 2
bin\AliviaPC.exe.sha256.txt   hash publicado do .exe (para conferir a cópia levada ao cliente)
bin\config.xml                pesos e limites
bin\iocs.txt                  indicadores de vírus do AliviaPC (inclui o iocs-easyti.txt)
bin\iocs-easyti.txt           indicadores de vírus do kit inteiro
bin\preservar.txt             itens que nunca são tocados (inclui o preservar-easyti.txt)
bin\preservar-easyti.txt      AnyDesk, HASP/Sentinel, FTDI, Prolific, CH340
bin\clientes\                 listas de preservação por cliente
bin\Manual-AliviaPC.pdf       manual ilustrado
```

Leve a pasta `bin\` inteira para o cliente. **Edite os arquivos da raiz** (`config.xml`, `iocs.txt`, `preservar.txt`, `clientes\`) e os do kit em `..\Compartilhado\`: o `compilar.cmd` copia esses arquivos por cima dos de mesmo nome em `bin\`. Listas de clientes criadas em `bin\clientes\` nunca são apagadas pela compilação.

Para assinar o executável com um certificado de assinatura de código (recomendado para evitar alertas de antivírus nos clientes):

```
assinar.cmd C:\caminho\certificado.pfx senha
```

Ele faz a assinatura dupla: SHA-1 para o XP e o Windows 7 sem atualizações, e SHA-256 para o 7 atualizado em diante. Requer o `signtool.exe` do Windows SDK.

Testes (prompt de administrador):

```
testar.cmd            roda o diagnóstico e confere se o relatório foi gerado (não altera nada)
teste_reversao.cmd    cria itens falsos, alivia, desfaz e confere se voltou tudo ao original
```

## Como usar no atendimento

1. Copie a pasta `bin\` para o cliente pelo AnyDesk (por exemplo, para `C:\EasyTI\AliviaPC`).
2. Abra `AliviaPC.exe` (pede administrador) e clique em **Diagnosticar**.
3. Leia os **alertas** na aba Diagnóstico: SMART com falha, pouca RAM, disco cheio, mais de um antivírus, proxy/DNS/hosts alterados, indicadores de vírus.
4. Se o cliente já tem lista, escolha-o na caixa **Cliente** antes de diagnosticar. Se não tem, digite o nome e clique em **Lista do cliente...** para criá-la.
5. Confira as abas **Suspeitos** e **Inicialização**. Itens de pontuação **Alta** já vêm marcados. Desmarque o que for do cliente (software de alinhamento, laser, 3D) e inclua esses itens na lista do cliente.
6. Clique em **Aplicar selecionados**. Processos são **suspensos**, não encerrados.
7. Clique em **Gerar relatório** e guarde o HTML junto com o atendimento.
8. Se houver indicadores de vírus, rode o **AntiSynaptics** em seguida.
9. Se algo parar de funcionar: **Desfazer tudo**, ou na aba **Ações** desfaça só um item.

Pela linha de comando:

```
AliviaPC.exe /diagnostico                   diagnóstico + relatórios
AliviaPC.exe /aliviar                       diagnóstico + ações SÓ nos itens de pontuação Alta + relatórios
AliviaPC.exe /desfazer                      desfaz todas as ações ativas
AliviaPC.exe /desfazer:20261211-231529-003  desfaz uma ação
AliviaPC.exe /diagnostico /saida:C:\Atendimento /sem-pausa
AliviaPC.exe /aliviar /cliente:"Auto Center Silva"    usa também clientes\Auto Center Silva.txt
```

Todas as opções estão em [docs/referencia.md](docs/referencia.md).

## Como editar `preservar.txt` e `iocs.txt`

Os dois usam o mesmo formato: uma regra por linha, e `#` é comentário.

```
C:\Alinhador3D\*                         tudo dentro da pasta (inclusive subpastas)
%PROGRAMFILES(X86)%\Fabricante\*         variáveis funcionam também no XP
programa.exe                             só o nome do arquivo, em qualquer pasta
servico:hasplms                          nome interno do serviço
tarefa:\Fabricante*                      nome da tarefa agendada
valor:Fabricante*                        nome do valor em Run/RunOnce
assinante:Nome do Fabricante*            assinante do certificado (só com assinatura válida)
comando:**-connect-daemon**              linha de comando (só no iocs.txt faz sentido)
ip:142.93.132.27                         servidor remoto (só no iocs.txt)
sha256:8F85F571...                       hash SHA-256 do arquivo (só no iocs.txt)
exclusao:D:\Jogos*                       exclusão do Defender conhecida, sem alerta (só no preservar)
incluir:outro-arquivo.txt                lê outro arquivo (caminho relativo a este)
*\lpk.dll | exceto: %WINDIR%\System32\lpk.dll; %WINDIR%\SysWOW64\lpk.dll
```

Curingas: `?` vale um caractere, `*` vale qualquer texto **dentro de uma pasta** e `**` atravessa pastas. `*\` no começo quer dizer "em qualquer pasta"; `\*` no fim quer dizer "tudo dentro da pasta".

Onde colocar cada coisa:

| Arquivo | Conteúdo |
|---|---|
| `..\Compartilhado\iocs-easyti.txt` | Indicadores de vírus do kit inteiro (Synaptics, Neshta, Mofksys, Nitol, InfraSync...) |
| `iocs.txt` | Indicadores só do AliviaPC (normalmente vazio além do `incluir:`) |
| `..\Compartilhado\preservar-easyti.txt` | O que existe em quase todo cliente: AnyDesk, chaves HASP/Sentinel, conversores USB-serial |
| `preservar.txt` | Softwares comuns a todos os seus clientes |
| `clientes\<cliente>.txt` | Softwares de um cliente. Escolha o cliente na janela ou com `/cliente:` |

Item que bate com um indicador ganha o peso `Ioc` (60 pontos, o que já o deixa em Alto); o texto depois de ` #` aparece como motivo no relatório. Na preservação, na dúvida, preserve: errar para esse lado é seguro.

Os passos detalhados estão em [docs/guias.md](docs/guias.md).

## Limitações

- **Não remove vírus nem limpa arquivos infectados.** Arquivos infectados pelo Neshta continuam infectados: use o AntiSynaptics.
- **Winlogon, associação de `.exe`, IFEO, AppInit e exclusões do Defender** são só diagnóstico. O AliviaPC mostra, mas não corrige.
- **Processo suspenso volta a rodar se a máquina reiniciar** (a suspensão não persiste). Para o efeito durar, desative também o item de inicialização correspondente.
- **Windows XP:** tarefas agendadas `.job` são só listadas (o `schtasks` do XP não tem `/disable`). A Central de Segurança do XP informa menos detalhes do antivírus.
- **Assinatura digital no Windows 7 sem atualizações e no XP:** assinaturas SHA-2 aparecem como **"Não verificável"**, nunca como "Inválida", e por isso pesam pouco. A verificação é sempre offline: um certificado cuja raiz não está no Windows também aparece como "Não verificável".
- **Apps da Microsoft Store** (`WindowsApps`) aparecem como "Não verificável (pacote da Store)": a assinatura fica no pacote, não no `.exe`.
- **SMART** (classe `MSStorageDriver_FailurePredictStatus`) só existe para discos ATA/SATA cujo driver a publica. Em **NVMe** com o driver da Microsoft aparece "não informado pelo driver NVMe"; em RAID, USB e máquinas virtuais, "Não disponível". No Windows 8 ou superior, a **saúde do Windows** (`MSFT_PhysicalDisk.HealthStatus`) é mostrada ao lado e cobre também o NVMe; "AVISO" ou "RUIM" geram alerta crítico. No Windows 7 e no XP só há o SMART.
- **HD ou SSD** só é detectado com certeza no Windows 8 ou superior. No 7 e no XP, só pelo nome do modelo.
- **Indicador por hash** só vale para arquivos de até 100 MB. O hash só é calculado quando o `iocs.txt` tem alguma regra `sha256:`.
- **Componentes do Windows** com assinatura válida (e processos sem caminho legível) ficam protegidos: não dá para suspender nem desativar. É proposital.
- O `HKCU` lido é o de **todos os usuários logados** (`HKEY_USERS`), não só o do administrador. Perfis de usuários deslogados não são lidos.
- **Pastas temporárias:** a contagem de tamanho para depois de 5 s por pasta e aparece como "contagem parcial".

## Documentação

| Documento | Para quê |
|---|---|
| [docs/manual/Manual-AliviaPC.pdf](docs/manual/Manual-AliviaPC.pdf) ([HTML](docs/manual/manual.html)) | **Manual ilustrado** do atendimento, com as telas anotadas. Vai junto no `bin\` |
| [CHANGELOG.md](CHANGELOG.md) | O que mudou em cada versão |
| [docs/tutorial-primeiro-atendimento.md](docs/tutorial-primeiro-atendimento.md) | Primeiro uso, passo a passo |
| [docs/guias.md](docs/guias.md) | Receitas: preservar um software, incluir um indicador, desfazer, testar, XP |
| [docs/referencia.md](docs/referencia.md) | Linha de comando, config.xml, pesos, formatos, arquivos e chaves de registro |
| [docs/explicacao.md](docs/explicacao.md) | Por que funciona assim: segurança, pontuação, assinaturas, reversão |

## Estrutura do código

```
src\Program.cs, Execucao.cs   ponto de entrada (janela ou linha de comando)
src\Nucleo\                   configuração, log, caminhos, argumentos, listas com curinga, modelos
src\Interop\                  P/Invoke: kernel32, ntdll, iphlpapi, shell32, wintrust
src\Diagnostico\              fase 1 (somente leitura)
src\Pontuacao\                fase 2
src\Acoes\                    fase 3 (cada tipo de ação com seu desfazer)
src\Desfazer\                 desfazer.xml
src\Relatorio\                fase 4 (TXT e HTML)
src\UI\                       janela WinForms
src\Properties\AssemblyInfo.cs versão e dados do .exe (mude a versão aqui)
assets\                       ícone (gerado por ferramentas\gerar-icone.ps1; compatível com o XP)
clientes\_modelo.txt          modelo das listas de cliente
..\Compartilhado\             listas do kit EasyT.I (iocs-easyti.txt, preservar-easyti.txt)
```

C# 3 compilado com o `csc.exe` do .NET Framework 3.5, sem Visual Studio e sem NuGet.
