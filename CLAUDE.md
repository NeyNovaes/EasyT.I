# Kit EasyT.I

Kit de ferramentas de suporte técnico remoto (via AnyDesk) para clientes com softwares de alinhamento automotivo, equipamentos laser e 3D. As máquinas costumam ser Windows 7 sem atualizações, algumas XP, e também 10/11, muitas vezes lentas e infectadas (Synaptics/XRed, Neshta, Mofksys, Nitol, RATs de fraude bancária).

Cada ferramenta fica numa subpasta própria (ex.: `AliviaPC\`), com seu próprio `CLAUDE.md`. A pasta `Compartilhado\` guarda as listas do kit (`iocs-easyti.txt`, `preservar-easyti.txt`), que as ferramentas incluem com `incluir:` e copiam para o `bin\` na compilação. Indicador novo de vírus vai lá, não na lista de uma ferramenta. Pendência registrada: o AntiSynaptics ainda não lê o `iocs-easyti.txt` (plano em `Compartilhado\ADAPTACAO-ANTISYNAPTICS.md`; no AntiSynaptics a lista detecta, quem remove continua sendo o motor). Ferramenta irmã, fora desta pasta: AntiSynaptics (github.com/NeyNovaes/Antivirus-AntiSynaptics), que faz a remoção de vírus.

## Convenções do kit

- Nome do kit: **"EasyT.I"** em textos e títulos de janela (`"EasyT.I - <Ferramenta>"`); **"EasyTI"** (sem ponto) em namespaces C# (`EasyTI.<Ferramenta>`), chaves de registro (`HKLM\SOFTWARE\EasyTI\<Ferramenta>\...`) e pastas de dados (`%ProgramData%\EasyTI\<Ferramenta>`).
- Interface, relatórios, logs e documentação em **português do Brasil**.
- Compatibilidade do XP ao Windows 11: C# 3 / .NET Framework 3.5 compilado com o `csc.exe` do Framework (sem Visual Studio, sem NuGet); `.exe.config` com `supportedRuntime` v4.0 e v2.0.50727; AnyCPU; manifesto `requireAdministrator`.
- Tudo funciona offline. Persistência em XML (XmlSerializer), nunca JSON.
- Arquivos `.cmd` em ASCII puro (sem acentos) e com fim de linha CRLF.
- Versão em `src\Properties\AssemblyInfo.cs`; ícone `.ico` com imagens DIB até 48 px (o XP não lê PNG em ícone).
- Documentação no modelo Diátaxis (tutorial, guias, referência, explicação) em `docs\` de cada ferramenta.
