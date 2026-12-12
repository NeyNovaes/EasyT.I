# EasyT.I - listas compartilhadas do kit

| Arquivo | Conteúdo |
|---|---|
| `iocs-easyti.txt` | Indicadores de vírus do kit: Synaptics/XRed, Neshta, Mofksys, Nitol, lpk.dll, phishing .hta, InfraSync (inclusive hashes SHA-256) |
| `preservar-easyti.txt` | O que nunca pode ser derrubado em nenhum cliente: AnyDesk, chaves HASP/Sentinel, conversores USB-serial (FTDI, Prolific, CH340) |

As ferramentas do kit leem esses arquivos com a diretiva `incluir:` (o AliviaPC faz isso no `iocs.txt` e no `preservar.txt`), e o `compilar.cmd` de cada ferramenta os copia para o `bin\` dela.

- **Ameaça nova:** inclua aqui, não na lista de uma ferramenta.
- **Formato:** veja `AliviaPC\docs\referencia.md` (seção "Formato de iocs.txt e preservar.txt").
- **AntiSynaptics:** ainda tem os indicadores no próprio código. A adaptação para ler o `iocs-easyti.txt` está registrada, com plano e cuidados, em [ADAPTACAO-ANTISYNAPTICS.md](ADAPTACAO-ANTISYNAPTICS.md).
