// EasyT.I - AliviaPC - ponto de entrada (linha de comando ou janela)
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC
{
    static class Program
    {
        /// <summary>Versão do AssemblyInfo.cs (3 primeiros números).</summary>
        public static readonly string Versao = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

        [DllImport("kernel32.dll")] static extern bool FreeConsole();
        [DllImport("kernel32.dll")] static extern uint GetConsoleProcessList(uint[] lista, uint qtd);

        [STAThread]
        static int Main(string[] args)
        {
            Argumentos a = Argumentos.Ler(args);
            int codigo;
            if (!a.ModoConsole)
            {
                EsconderConsoleSeForSoMeu();
                codigo = ModoJanela();
            }
            else
            {
                codigo = ModoConsole(a);
                if (!a.SemPausa)
                {
                    Console.WriteLine();
                    Console.Write("Pressione uma tecla para sair...");
                    try { Console.ReadKey(true); } catch { }
                }
            }
            Log.Encerrar();
            return codigo;
        }

        /// <summary>Aberto com duplo clique: o console é só nosso e pode ser fechado.</summary>
        static void EsconderConsoleSeForSoMeu()
        {
            try
            {
                uint[] l = new uint[4];
                if (GetConsoleProcessList(l, 4) <= 1) FreeConsole();
            }
            catch { }
        }

        public static bool EhAdministrador()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        /// <summary>Configuração comum aos dois modos: saída, log, config.xml.</summary>
        public static void Preparar(Argumentos a)
        {
            if (a != null && !string.IsNullOrEmpty(a.Saida)) Caminhos.PastaSaida = Path.GetFullPath(a.Saida);
            if (a != null && !string.IsNullOrEmpty(a.Iocs)) Caminhos.ArquivoIocs = Path.GetFullPath(a.Iocs);
            if (a != null && !string.IsNullOrEmpty(a.Preservar)) Caminhos.ArquivoPreservar = Path.GetFullPath(a.Preservar);
            if (a != null && !string.IsNullOrEmpty(a.Dados)) Caminhos.PastaDados = Path.GetFullPath(a.Dados);
            Caminhos.ValidarSaida();
            Log.Iniciar(Caminhos.PastaLogs);
            Log.Info(Caminhos.TituloJanela + " " + Versao + " - iniciado em " + Environment.MachineName +
                     " (CLR " + Environment.Version + ", " + (IntPtr.Size * 8) + " bits)");
            Log.Detalhe("Linha de comando: " + Environment.CommandLine);
            Log.Detalhe("Pasta de saída: " + Caminhos.PastaSaida + " | desfazer.xml: " + Caminhos.ArquivoDesfazer);
            Configuracao.Atual = Configuracao.Carregar(Caminhos.ArquivoConfig);
            try
            {
                InfoArquivo eu = Diagnostico.Arquivos.Obter(System.Reflection.Assembly.GetExecutingAssembly().Location);
                Log.Info("Assinatura do AliviaPC.exe: " + eu.TextoAssinatura + (eu.Assinante.Length > 0 ? " - " + eu.Assinante : ""));
            }
            catch (Exception ex) { Log.Detalhe("Não foi possível verificar a própria assinatura: " + ex.Message); }
            if (a != null && a.Amostra > 0) Configuracao.Atual.SegundosAmostragem = a.Amostra;
        }

        static int ModoConsole(Argumentos a)
        {
            Console.WriteLine(Caminhos.TituloJanela + " " + Versao);
            Console.WriteLine(new string('=', 60));
            if (a.Ajuda || a.Erros.Count > 0)
            {
                foreach (string e in a.Erros) Console.WriteLine("[ERRO] " + e);
                if (a.Erros.Count > 0) Console.WriteLine();
                Console.WriteLine(Argumentos.TextoAjuda());
                return a.Erros.Count > 0 ? 2 : 0;
            }
            Log.Console_ = true;
            try
            {
                Preparar(a);
                if (!EhAdministrador())
                {
                    Log.Erro("É preciso executar como administrador.");
                    return 3;
                }
                return Execucao.Linha(a);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha inesperada: " + ex);
                return 1;
            }
        }

        static int ModoJanela()
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Preparar(null);
                Application.Run(new UI.FormPrincipal());
                return 0;
            }
            catch (Exception ex)
            {
                Log.Erro("Falha inesperada: " + ex);
                MessageBox.Show("Falha inesperada:\r\n" + ex.Message, Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
