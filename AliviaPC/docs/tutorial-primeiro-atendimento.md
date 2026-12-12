# Tutorial: seu primeiro atendimento com o AliviaPC

Neste tutorial você vai diagnosticar uma máquina, aliviar o que estiver pesando, gerar o relatório e desfazer tudo no final. Faça isso pela primeira vez numa máquina sua ou numa máquina virtual, não num cliente.

Tempo: uns 10 minutos.

## Antes de começar

Você precisa de:

- a pasta `AliviaPC\bin\` gerada pelo `compilar.cmd`;
- uma conta de administrador na máquina.

## 1. Abra o AliviaPC

1. Dê dois cliques em `bin\AliviaPC.exe`.
2. Aceite o pedido de administrador (UAC).

A janela **EasyT.I - AliviaPC** abre na aba **Diagnóstico**. A barra de status diz que nada vai ser alterado até você clicar em "Aplicar selecionados".

## 2. Faça o diagnóstico

1. Deixe a **Amostragem** em 15 segundos.
2. Clique em **Diagnosticar**.

A barra de progresso avança enquanto o AliviaPC mede CPU, memória e disco de cada processo. Ele lê também a inicialização, os serviços, as tarefas e a rede. Em uma máquina comum, isso leva de 20 a 60 segundos.

Quando terminar, a aba **Diagnóstico** mostra:

- em cima, o resumo: Windows, CPU, RAM, discos, SMART, antivírus e o uso de CPU e RAM durante a amostragem;
- embaixo, os **alertas**, com os críticos em vermelho e os avisos em amarelo.

## 3. Veja os suspeitos

1. Abra a aba **Suspeitos**.

Os processos estão ordenados pela pontuação. Repare nas cores:

- **vermelho**: pontuação Alta. A caixa já vem marcada;
- **amarelo**: pontuação Média;
- **verde**: PRESERVADO pelo `preservar.txt`. A caixa fica travada;
- **cinza**: componente do Windows ou item protegido. A caixa fica travada.

2. Passe o mouse sobre uma caixa travada: a dica explica por que não dá para marcar.
3. Leia a coluna **Motivos** de um item: ela diz de onde veio cada ponto, por exemplo `sem assinatura digital (+30)`.
4. Clique no título da coluna **CPU %** para ordenar pelos processos mais pesados.

## 4. Veja a inicialização

1. Abra a aba **Inicialização**.

Aparecem os itens que iniciam com o Windows e não são do próprio Windows: valores Run/RunOnce, atalhos da pasta Inicializar, serviços automáticos e tarefas agendadas.

2. Marque **um** item que você sabe que não faz falta (um atualizador, por exemplo).

## 5. Aplique

1. Clique em **Aplicar selecionados**.
2. Leia a confirmação: ela lista o que vai ser feito e lembra que tudo pode ser desfeito.
3. Clique em **Sim**.

O rodapé mostra cada ação. Depois, o AliviaPC mede CPU e RAM de novo, e a barra de status mostra o "depois".

4. Abra a aba **Ações**. O item que você aplicou aparece como **Aplicada**, com um identificador do tipo `20261211-231529-001`.

## 6. Gere o relatório

1. Clique em **Gerar relatório**.

A aba **Relatório** mostra a versão em texto.

2. Clique em **Abrir relatório HTML**. O relatório tem o resumo, os alertas, os suspeitos, as ações e o antes/depois de CPU e RAM.

Os arquivos ficam em `bin\relatorios\`.

## 7. Desfaça

1. Clique em **Desfazer tudo** e confirme.

Na aba **Ações**, o item passa para **Desfeita**. O valor de registro, atalho, serviço ou tarefa voltou exatamente como estava.

## O que você aprendeu

- O diagnóstico só lê a máquina.
- Itens de pontuação Alta vêm pré-marcados, e itens preservados ou do Windows não podem ser marcados.
- Toda ação aparece na aba Ações e pode ser desfeita.

Próximos passos:

- incluir os softwares dos seus clientes no `preservar.txt`: veja [guias.md](guias.md#preservar-um-software-de-alinhamento);
- entender a pontuação: veja [explicacao.md](explicacao.md#como-a-pontuação-funciona).
