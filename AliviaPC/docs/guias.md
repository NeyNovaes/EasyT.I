# Guias práticos do AliviaPC

Receitas curtas para problemas específicos. A sintaxe completa de cada arquivo está em [referencia.md](referencia.md).

- [Preservar um software de alinhamento](#preservar-um-software-de-alinhamento)
- [Criar a lista de um cliente](#criar-a-lista-de-um-cliente)
- [Silenciar uma exclusão do Defender conhecida](#silenciar-uma-exclusão-do-defender-conhecida)
- [Incluir um indicador de vírus novo](#incluir-um-indicador-de-vírus-novo)
- [Desfazer uma ação específica](#desfazer-uma-ação-específica)
- [Aliviar pela linha de comando num atendimento rápido](#aliviar-pela-linha-de-comando-num-atendimento-rápido)
- [Ajustar a sensibilidade da pontuação](#ajustar-a-sensibilidade-da-pontuação)
- [Usar no Windows XP](#usar-no-windows-xp)
- [Testar a reversão depois de mudar o código](#testar-a-reversão-depois-de-mudar-o-código)
- [Assinar o executável](#assinar-o-executável)
- [Lançar uma versão nova](#lançar-uma-versão-nova)
- [Recuperar quando o desfazer.xml se perdeu](#recuperar-quando-o-desfazerxml-se-perdeu)

---

## Preservar um software de alinhamento

**Quando:** um software do cliente aparece como suspeito, em geral por não ter assinatura digital.

1. Na aba **Suspeitos** ou **Inicialização**, selecione o item e clique em **Copiar linha**. Você recebe o caminho, o assinante e o comando.
2. Clique em **Abrir preservar.txt** (aba Diagnóstico).
3. Na seção `Softwares de alinhamento, laser e 3D`, acrescente uma linha. Prefira o **caminho da pasta**:

   ```
   %PROGRAMFILES(X86)%\Fabricante\Alinhador\*      # Alinhador 3D do Fabricante
   ```

   Se o software tiver assinatura válida, o assinante é ainda mais seguro:

   ```
   assinante:Fabricante Ltda*
   ```

   Serviço ou tarefa do equipamento:

   ```
   servico:NomeDoServico
   tarefa:\Fabricante*
   ```

4. Salve e clique em **Diagnosticar** de novo. O item aparece em verde, como **PRESERVADO**.
5. Para valer em todos os atendimentos, faça a mesma alteração no `preservar.txt` da **raiz do projeto** (o `compilar.cmd` copia esse arquivo para `bin\`).

Se o software é só de um cliente, use a lista do cliente (próximo guia) em vez do `preservar.txt`.

Evite preservar só pelo nome do `.exe`: um vírus pode usar o mesmo nome em outra pasta.

## Criar a lista de um cliente

**Quando:** o cliente tem softwares próprios (alinhador de um fabricante, sistema da oficina) que você não quer preservar em todos os clientes.

1. Na caixa **Cliente** (barra de cima), digite o nome do cliente, por exemplo `Auto Center Silva`.
2. Clique em **Lista do cliente...**. O AliviaPC cria `clientes\Auto Center Silva.txt` a partir do `clientes\_modelo.txt` e o abre no Bloco de Notas.
3. Inclua as regras do cliente (mesmo formato do `preservar.txt`) e salve.
4. Clique em **Diagnosticar**. O resumo mostra `Cliente: Auto Center Silva`, e o relatório leva o nome do cliente.

Nos próximos atendimentos, é só escolher o cliente na lista. Pela linha de comando:

```
AliviaPC.exe /aliviar /cliente:"Auto Center Silva"
```

As listas criadas no campo ficam em `bin\clientes\` da cópia que você levou. Para guardá-las no projeto, copie-as para `AliviaPC\clientes\`: o `compilar.cmd` passa a levá-las para todo `bin\` novo.

## Silenciar uma exclusão do Defender conhecida

**Quando:** o alerta "Windows Defender tem N exclusão(ões) não reconhecida(s)" aparece por causa de uma exclusão legítima (por exemplo, o software do equipamento pede para excluir a pasta dele).

1. Veja a lista de exclusões no relatório (seção "Sequestros do sistema e indicadores no disco").
2. No `preservar.txt` (ou na lista do cliente), acrescente:

   ```
   exclusao:C:\Alinhador3D*            # o fabricante pede essa exclusão
   ```

3. Diagnostique de novo. A exclusão aparece como `[conhecida: preservar.txt]` no relatório e não conta mais no alerta.

Nunca marque como conhecida uma exclusão de unidade inteira (`C:\`, `D:\`) ou da pasta do Windows: é exatamente o que os vírus fazem.

## Incluir um indicador de vírus novo

**Quando:** você encontrou uma ameaça nova e quer que o AliviaPC a destaque nos próximos atendimentos.

1. Abra o `Compartilhado\iocs-easyti.txt` do kit (vale para todas as ferramentas). Use o `AliviaPC\iocs.txt` só para indicadores que não fazem sentido fora do AliviaPC.
2. Acrescente uma linha com um comentário depois de ` #`. O comentário vira o motivo no relatório:

   ```
   %PROGRAMDATA%\NomeDaPasta\*          # pasta do RAT X (visto em 12/2026)
   nome-do-agente.exe                   # executável do RAT X
   tarefa:*NomeDaTarefa*                # tarefa criada pelo RAT X
   comando:**--parametro-tipico**       # parâmetro do RAT X
   ip:203.0.113.10                      # servidor de comando do RAT X
   sha256:<64 dígitos hexadecimais>     # hash do executável do RAT X
   ```

   O hash pega o arquivo mesmo renomeado ou em outra pasta. Para calcular: `certutil -hashfile arquivo.exe SHA256` (ou `Get-FileHash` no PowerShell).

3. Rode `compilar.cmd` (ou copie o `iocs.txt` para `bin\`).

Todo item que bate com uma linha ganha 60 pontos (peso `Ioc`), o que já o deixa em **Alto**. Caminhos sem curinga (ou pastas terminadas em `\*`) também são procurados no disco e aparecem como alerta crítico se existirem.

Mantenha o `iocs-easyti.txt` alinhado com o AntiSynaptics.

## Desfazer uma ação específica

Pela janela:

1. Abra a aba **Ações**.
2. Marque a ação (só as ativas podem ser marcadas).
3. Clique em **Desfazer selecionados**.

Pela linha de comando, use o identificador da coluna **Id**:

```
AliviaPC.exe /desfazer:20261211-231529-003
```

Para desfazer tudo de um programa só, filtre pelo caminho ou nome:

```
AliviaPC.exe /desfazer /somente:*Fabricante*
```

Um processo **encerrado** (não suspenso) não é reaberto pelo "Desfazer tudo". Desfazer o item específico reabre o programa, mas como administrador.

## Aliviar pela linha de comando num atendimento rápido

```
AliviaPC.exe /aliviar /saida:C:\Atendimento
```

O `/aliviar` aplica as ações **somente** nos itens de pontuação **Alta** que não estão preservados nem protegidos. Processos são suspensos, nunca encerrados. No fim, ele mede CPU e RAM e gera o relatório.

Se você rodar a partir de um prompt sem administrador, o UAC abre uma janela nova, que espera uma tecla no fim. Em scripts, acrescente `/sem-pausa`.

Antes de rodar `/aliviar` num cliente novo, rode um `/diagnostico` e confira se os softwares dele estão preservados.

## Ajustar a sensibilidade da pontuação

1. Abra o `config.xml`.
2. Ajuste os limites ou os pesos:

   ```xml
   <LimiteMedio>30</LimiteMedio>
   <LimiteAlto>60</LimiteAlto>
   <Pesos>
     <SemAssinatura>30</SemAssinatura>
     ...
   ```

3. Clique em **Diagnosticar** de novo (o `config.xml` é lido ao abrir o programa; feche e abra se mudou com ele aberto).

Exemplos:

- Muitos softwares legítimos sem assinatura entrando como Médio: baixe `SemAssinatura` para 20.
- Quer que um item só fique Alto com indicador de vírus: suba `LimiteAlto` para 90.

Se o `config.xml` ficar inválido, o AliviaPC avisa no log e usa os valores padrão. Para recriar o arquivo, apague-o: o programa grava um novo com os padrões.

## Usar no Windows XP

1. Confirme que o .NET Framework 3.5 está instalado (ele inclui o 2.0 SP2).
2. Leve a pasta `bin\` inteira. O `AliviaPC.exe.config` faz o .exe rodar no CLR 2.
3. Use normalmente. Diferenças no XP:
   - tarefas agendadas `.job` são listadas, mas não desabilitadas;
   - a Central de Segurança informa menos detalhes do antivírus;
   - HD/SSD só é detectado pelo nome do modelo;
   - não existe UAC: entre com uma conta de administrador.

## Testar a reversão depois de mudar o código

Em um prompt de **administrador**, de preferência numa máquina de teste ou VM:

```
compilar.cmd
teste_reversao.cmd
```

O teste cria itens falsos com um identificador único (`AliviaPC_Teste_<número>`): dois valores Run (HKCU `REG_SZ` e HKLM `REG_EXPAND_SZ`), um arquivo na pasta Inicializar, um serviço automático, uma tarefa agendada e um processo em execução. Todos apontam para cópias inofensivas do `find.exe` e do `ping.exe` em `%TEMP%`.

Depois o teste roda `/aliviar` e `/desfazer` limitados a esses itens (`/somente`) e com histórico separado (`/dados`). Ele confere:

- que cada item foi desativado, com backup, e o processo ficou suspenso;
- que nenhum arquivo foi apagado;
- que o estado final é **idêntico** ao original;
- que o processo foi retomado.

No fim, ele remove os itens falsos. O resultado é `PASSOU` (código 0) ou `FALHOU` (código 1).

## Assinar o executável

**Quando:** antivírus dos clientes bloqueiam ou alertam sobre o `AliviaPC.exe` (um programa sem assinatura que suspende processos chama atenção).

1. Obtenha um certificado de **assinatura de código** (code signing) de uma autoridade certificadora, em `.pfx`. Um certificado autoassinado assina, mas não evita os alertas.
2. Instale o `signtool.exe` (Windows SDK, componente "Signing Tools for Desktop Apps").
3. Compile e assine:

   ```
   compilar.cmd
   assinar.cmd C:\Certificados\easyti.pfx minhaSenha
   ```

O script faz duas assinaturas: SHA-1 (o XP e o Windows 7 sem atualizações só entendem essa) e SHA-256, anexada. Com internet, usa carimbo de tempo: a assinatura continua válida depois que o certificado vencer. Sem internet, assina sem carimbo e avisa. No fim, ele atualiza o `bin\AliviaPC.exe.sha256.txt`.

No log de cada execução, o AliviaPC registra o estado da própria assinatura.

## Lançar uma versão nova

1. Mude a versão em `src\Properties\AssemblyInfo.cs` (`AssemblyVersion` e `AssemblyFileVersion`, as duas iguais).
2. `compilar.cmd`, depois `testar.cmd` e `teste_reversao.cmd` (prompt de administrador).
3. Se tiver certificado, `assinar.cmd`.
4. Guarde o `bin\AliviaPC.exe.sha256.txt` junto com a versão. No cliente, `certutil -hashfile AliviaPC.exe SHA256` confirma que a cópia é a mesma.

Para mudar o ícone, edite e rode `ferramentas\gerar-icone.ps1`. Ele gera o `.ico` em formato que o XP também lê.

## Recuperar quando o desfazer.xml se perdeu

O `desfazer.xml` fica em `%ProgramData%\EasyTI\AliviaPC\` (com uma cópia `desfazer.xml.bak`). Se os dois se perderem:

- **Valores Run/RunOnce:** cada um continua em `HKLM\SOFTWARE\EasyTI\AliviaPC\Backup\<id>`, com os valores `Raiz`, `Subchave`, `NomeValor`, `TipoValor` e `Valor`. Recrie o valor original com esses dados (`regedit`).
- **Atalhos:** estão em `AliviaPC_Backup`, dentro da pasta Inicializar de onde saíram. Mova de volta.
- **Serviços:** estão em Manual. Volte para Automático em `services.msc`.
- **Tarefas:** estão desabilitadas. Habilite no Agendador de Tarefas.
- **Processos suspensos:** reinicie a máquina.

Enquanto o `desfazer.xml` estiver ilegível, o AliviaPC se recusa a aplicar novas ações.
