# Histórico de versões do AliviaPC

## 1.1.1 (12/12/2026)

### Corrigido
- **SMART associado ao disco errado.** O resultado do SMART era ligado ao disco pelo nome do modelo, que o Windows corta; quando não batia, era ligado pela posição na lista e podia ir para outro disco, inclusive uma falha prevista. Agora a ligação é exata, pelo identificador do dispositivo (`PNPDeviceID`), e uma falha sem disco correspondente nunca some do relatório.

### Novo
- **Saúde do disco pelo Windows** (Windows 8 ou superior), ao lado do SMART. Cobre os SSDs **NVMe**, cujo driver da Microsoft não publica o SMART. "AVISO" ou "RUIM" geram alerta crítico.
- Barramento do disco (SATA, NVMe, USB, RAID) no resumo e no relatório.

## 1.1.0 (11/12/2026)

Primeira versão pública.

- Diagnóstico (somente leitura), pontuação de suspeitos e alívio reversível (suspender processos, desativar itens de inicialização com backup, serviços para Manual, desabilitar tarefas), com desfazer total ou por item.
- Relatórios TXT e HTML, janela WinForms e linha de comando.
- Listas em camadas: kit (`Compartilhado\`), ferramenta e cliente (`clientes\<nome>.txt`); regras `sha256:`, `exclusao:` e `incluir:`.
- Ícone, versão no executável, `assinar.cmd` (assinatura dupla SHA-1 + SHA-256) e manual ilustrado.
