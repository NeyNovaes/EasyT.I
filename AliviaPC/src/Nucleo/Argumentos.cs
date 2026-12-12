// EasyT.I - AliviaPC - argumentos de linha de comando
using System;
using System.Collections.Generic;

namespace EasyTI.AliviaPC.Nucleo
{
    public class Argumentos
    {
        public bool Diagnostico, Aliviar, Desfazer, Relatorio, SemPausa, Ajuda;
        public string Saida, Somente, Iocs, Preservar, IdDesfazer, Dados, Cliente;
        public int Amostra = -1;
        public List<string> Erros = new List<string>();

        public bool ModoConsole
        {
            get { return Diagnostico || Aliviar || Desfazer || Relatorio || Ajuda || Erros.Count > 0; }
        }

        public static Argumentos Ler(string[] args)
        {
            Argumentos a = new Argumentos();
            foreach (string bruto in args)
            {
                string s = bruto.Trim();
                if (s.Length == 0) continue;
                if (s.StartsWith("-")) s = "/" + s.TrimStart('-');
                string chave = s, valor = null;
                int dp = s.IndexOf(':');
                if (dp > 0) { chave = s.Substring(0, dp); valor = s.Substring(dp + 1).Trim('"'); }
                switch (chave.ToLowerInvariant())
                {
                    case "/diagnostico": case "/diagnóstico": a.Diagnostico = true; break;
                    case "/aliviar": a.Aliviar = true; break;
                    case "/desfazer": a.Desfazer = true; a.IdDesfazer = valor; break;
                    case "/relatorio": case "/relatório": a.Relatorio = true; break;
                    case "/sem-pausa": a.SemPausa = true; break;
                    case "/saida": case "/saída": a.Saida = valor; break;
                    case "/somente": a.Somente = valor; break;
                    case "/iocs": a.Iocs = valor; break;
                    case "/preservar": a.Preservar = valor; break;
                    case "/dados": a.Dados = valor; break;
                    case "/cliente":
                        a.Cliente = Clientes.NomeValido(valor);
                        if (a.Cliente == null) a.Erros.Add("/cliente precisa de um nome (ex.: /cliente:\"Auto Center Silva\").");
                        break;
                    case "/amostra":
                        int n;
                        if (int.TryParse(valor, out n) && n >= 1 && n <= 600) a.Amostra = n;
                        else a.Erros.Add("Valor inválido em /amostra (use 1 a 600 segundos).");
                        break;
                    case "/?": case "/ajuda": case "/help": case "/h": a.Ajuda = true; break;
                    default: a.Erros.Add("Opção desconhecida: " + bruto); break;
                }
            }
            if ((a.Saida != null && a.Saida.Length == 0) || (a.Somente != null && a.Somente.Length == 0))
                a.Erros.Add("/saida e /somente precisam de um valor (ex.: /saida:C:\\Atendimento).");
            return a;
        }

        public static string TextoAjuda()
        {
            return
@"EasyT.I - AliviaPC: diagnóstico e alívio REVERSÍVEL de máquinas lentas.
Não remove vírus (isso é papel do AntiSynaptics) e nunca apaga arquivos.

Sem argumentos abre a janela. Opções de linha de comando:
  /diagnostico        Diagnostica (somente leitura) e gera os relatórios.
  /aliviar            Diagnostica e aplica as ações SÓ nos itens de pontuação Alta
                      que não estejam preservados (processos são suspensos, nunca encerrados).
  /desfazer           Desfaz todas as ações registradas no desfazer.xml.
  /desfazer:<id>      Desfaz só a ação com esse identificador.
  /relatorio          Gera os relatórios TXT e HTML (diagnostica antes, se preciso).
  /saida:<pasta>      Pasta para logs\ e relatorios\ (padrão: pasta do executável).
  /amostra:<seg>      Duração da amostragem de processos (padrão: config.xml).
  /somente:<padrão>   Limita /aliviar e /desfazer a itens cujo caminho, nome ou comando
                      bate com o padrão (curingas * e ?). Usado no teste de reversão.
  /iocs:<arquivo>     Usa outra lista de indicadores no lugar de iocs.txt.
  /cliente:<nome>     Soma a lista clientes\<nome>.txt ao preservar.txt (softwares do cliente).
  /preservar:<arq>    Usa outra lista de preservação no lugar de preservar.txt.
  /dados:<pasta>      Pasta do desfazer.xml (padrão: %ProgramData%\EasyTI\AliviaPC).
                      Usado pelo teste de reversão para não misturar o histórico.
  /sem-pausa          Não espera uma tecla no fim (para scripts).

Códigos de saída: 0 = ok, 1 = erro, 2 = argumentos inválidos, 3 = sem administrador.
Exemplo de atendimento:  AliviaPC.exe /diagnostico /saida:C:\Atendimento";
        }
    }
}
