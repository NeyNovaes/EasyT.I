// EasyT.I - AliviaPC - log detalhado com data e hora (logs\AliviaPC_AAAAMMDD_HHMMSS.log)
using System;
using System.IO;
using System.Text;

namespace EasyTI.AliviaPC.Nucleo
{
    public delegate void LogHandler(string nivel, string texto);

    public static class Log
    {
        static readonly object trava = new object();
        static StreamWriter arquivo;
        public static string Caminho;
        /// <summary>Escrever também no console (modo linha de comando).</summary>
        public static bool Console_ = false;
        /// <summary>Avisos para a interface gráfica.</summary>
        public static event LogHandler Mensagem;

        public static void Iniciar(string pastaLogs)
        {
            lock (trava)
            {
                if (arquivo != null) return;
                try
                {
                    Directory.CreateDirectory(pastaLogs);
                    Caminho = Path.Combine(pastaLogs, "AliviaPC_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log");
                    arquivo = new StreamWriter(Caminho, true, new UTF8Encoding(true));
                    arquivo.AutoFlush = true;
                }
                catch (Exception ex)
                {
                    arquivo = null;
                    System.Console.Error.WriteLine("Não foi possível criar o log: " + ex.Message);
                }
            }
        }

        public static void Encerrar()
        {
            lock (trava)
            {
                if (arquivo != null) { try { arquivo.Close(); } catch { } arquivo = null; }
            }
        }

        public static void Info(string t) { Escrever("INFO", t); }
        public static void Aviso(string t) { Escrever("AVISO", t); }
        public static void Erro(string t) { Escrever("ERRO", t); }
        /// <summary>Ações que alteram a máquina.</summary>
        public static void Acao(string t) { Escrever("ACAO", t); }
        /// <summary>Detalhe só para o arquivo de log (não vai para a tela).</summary>
        public static void Detalhe(string t) { Escrever("DET", t); }

        static void Escrever(string nivel, string texto)
        {
            string linha = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + nivel.PadRight(5) + "] " + texto;
            lock (trava)
            {
                if (arquivo != null) { try { arquivo.WriteLine(linha); } catch { } }
                if (Console_ && nivel != "DET")
                {
                    ConsoleColor cor = System.Console.ForegroundColor;
                    try
                    {
                        if (nivel == "AVISO") System.Console.ForegroundColor = ConsoleColor.Yellow;
                        else if (nivel == "ERRO") System.Console.ForegroundColor = ConsoleColor.Red;
                        else if (nivel == "ACAO") System.Console.ForegroundColor = ConsoleColor.Cyan;
                        System.Console.WriteLine(texto);
                    }
                    catch { }
                    finally { try { System.Console.ForegroundColor = cor; } catch { } }
                }
            }
            LogHandler h = Mensagem;
            if (h != null && nivel != "DET") { try { h(nivel, texto); } catch { } }
        }
    }
}
