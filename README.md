# EasyT.I

Kit de ferramentas para **suporte técnico remoto** a máquinas Windows, pensado para oficinas com softwares de alinhamento automotivo, equipamentos laser e 3D. São máquinas que muitas vezes rodam Windows 7 sem atualizações (ou até XP), chegam lentas e costumam estar infectadas (Synaptics/XRed, Neshta, Mofksys, Nitol, agentes de acesso remoto usados em fraude bancária).

## Ferramentas

| Ferramenta | O que faz | Onde |
|---|---|---|
| **AliviaPC** | Diagnostica a máquina, pontua processos e itens de inicialização suspeitos e alivia de forma **reversível** (suspende, desativa com backup), antes da limpeza. Nunca apaga arquivos. | [`AliviaPC/`](AliviaPC/README.md) · [manual ilustrado (PDF)](AliviaPC/docs/manual/Manual-AliviaPC.pdf) |
| **AntiSynaptics** | Remove os vírus (Synaptics, Neshta, Mofksys, Nitol, RATs) e restaura os arquivos infectados. | [repositório próprio](https://github.com/NeyNovaes/Antivirus-AntiSynaptics) |

Fluxo de atendimento: **AliviaPC** (diagnóstico, alívio e relatório) e depois **AntiSynaptics** (remoção).

## Listas compartilhadas

A pasta [`Compartilhado/`](Compartilhado/LEIA-ME.md) guarda as listas usadas por todas as ferramentas do kit:

- `iocs-easyti.txt`: indicadores de vírus (caminhos, nomes, comandos, IPs, hashes SHA-256);
- `preservar-easyti.txt`: o que nunca pode ser derrubado (AnyDesk, chaves HASP/Sentinel, conversores USB-serial).

## Compatibilidade

As ferramentas do kit são escritas em C# 3 / .NET Framework 3.5, compiladas com o `csc.exe` que vem no próprio Windows (sem Visual Studio, sem NuGet), e o mesmo executável roda do **Windows XP ao Windows 11**. Tudo funciona offline.

## Compilar

Cada ferramenta tem o seu `compilar.cmd`. Para o AliviaPC:

```
cd AliviaPC
compilar.cmd
```

O resultado fica em `AliviaPC\bin\`. Detalhes, testes e documentação em [`AliviaPC/README.md`](AliviaPC/README.md).

## Aviso

As ferramentas pedem privilégio de administrador e alteram processos, serviços e a inicialização do Windows. O AliviaPC registra tudo e permite desfazer, mas use com critério e teste antes numa máquina de laboratório.
