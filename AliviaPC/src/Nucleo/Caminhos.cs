// EasyT.I - AliviaPC - pastas e arquivos usados pela ferramenta
using System;
using System.IO;
using System.Reflection;

namespace EasyTI.AliviaPC.Nucleo
{
    public static class Caminhos
    {
        public const string ChaveRegistro = "SOFTWARE\\EasyTI\\AliviaPC";
        public const string ChaveBackup = ChaveRegistro + "\\Backup";
        public const string TituloJanela = "EasyT.I - AliviaPC";

        /// <summary>Pasta do executável (onde ficam config.xml, iocs.txt e preservar.txt).</summary>
        public static readonly string PastaExe = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        /// <summary>Pasta de saída de logs e relatórios (padrão: pasta do executável; /saida: muda).</summary>
        public static string PastaSaida = PastaExe;

        /// <summary>Pasta fixa da máquina para o desfazer.xml: continua valendo mesmo se o .exe mudar de lugar.</summary>
        public static string PastaDados = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "EasyTI\\AliviaPC");

        public static string ArquivoConfig { get { return Path.Combine(PastaExe, "config.xml"); } }
        public static string ArquivoIocs = Path.Combine(PastaExe, "iocs.txt");
        public static string ArquivoPreservar = Path.Combine(PastaExe, "preservar.txt");
        public static string ArquivoDesfazer { get { return Path.Combine(PastaDados, "desfazer.xml"); } }
        public static string PastaLogs { get { return Path.Combine(PastaSaida, "logs"); } }
        public static string PastaRelatorios { get { return Path.Combine(PastaSaida, "relatorios"); } }

        /// <summary>Garante que a pasta de saída aceita gravação; se não (pendrive protegido, CD), usa a pasta de dados.</summary>
        public static void ValidarSaida()
        {
            if (PodeGravar(PastaSaida)) return;
            string antiga = PastaSaida;
            PastaSaida = PastaDados;
            Directory.CreateDirectory(PastaSaida);
            Console.Error.WriteLine("Sem permissão de gravação em " + antiga + "; usando " + PastaSaida);
        }

        static bool PodeGravar(string pasta)
        {
            try
            {
                // Grava um marcador fixo dentro de logs\ (sobrescrito a cada uso; a ferramenta nunca apaga arquivos).
                string logs = Path.Combine(pasta, "logs");
                Directory.CreateDirectory(logs);
                File.WriteAllText(Path.Combine(logs, "gravavel.txt"), DateTime.Now.ToString("s"));
                return true;
            }
            catch { return false; }
        }
    }
}
