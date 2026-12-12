// EasyT.I - AliviaPC - listas de preservação por cliente (clientes\<nome>.txt, somadas ao preservar.txt)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EasyTI.AliviaPC.Nucleo
{
    public static class Clientes
    {
        public const string Modelo = "_modelo.txt";

        public static string Pasta { get { return Path.Combine(Caminhos.PastaExe, "clientes"); } }

        /// <summary>Nomes dos clientes cadastrados (arquivos .txt que não começam com "_").</summary>
        public static List<string> Listar()
        {
            List<string> l = new List<string>();
            try
            {
                if (Directory.Exists(Pasta))
                    foreach (string f in Directory.GetFiles(Pasta, "*.txt"))
                    {
                        string n = Path.GetFileNameWithoutExtension(f);
                        if (!n.StartsWith("_")) l.Add(n);
                    }
            }
            catch (Exception ex) { Log.Aviso("Não foi possível listar os clientes: " + ex.Message); }
            l.Sort(StringComparer.CurrentCultureIgnoreCase);
            return l;
        }

        /// <summary>Nome seguro para arquivo (letras, números, espaço, "-", "_" e "."), ou null se vazio.</summary>
        public static string NomeValido(string nome)
        {
            if (nome == null) return null;
            StringBuilder sb = new StringBuilder();
            foreach (char c in nome.Trim())
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.') sb.Append(c);
            string s = sb.ToString().Trim('.', ' ');
            return s.Length == 0 || s.StartsWith("_") ? null : s;
        }

        public static string Arquivo(string nome) { return Path.Combine(Pasta, nome + ".txt"); }

        /// <summary>Cria a lista do cliente a partir do _modelo.txt (ou de um modelo mínimo). Não sobrescreve.</summary>
        public static string Criar(string nome)
        {
            string arq = Arquivo(nome);
            if (File.Exists(arq)) return arq;
            Directory.CreateDirectory(Pasta);
            string modelo = Path.Combine(Pasta, Modelo);
            string texto = File.Exists(modelo) ? Util.LerTexto(modelo)
                : "# EasyT.I - AliviaPC - itens PRESERVADOS do cliente\r\n# Mesmo formato do preservar.txt (uma regra por linha).\r\n";
            texto = texto.Replace("<CLIENTE>", nome).Replace("<DATA>", DateTime.Now.ToString("dd/MM/yyyy"));
            File.WriteAllText(arq, texto, new UTF8Encoding(true));
            Log.Info("Lista do cliente criada: " + arq);
            return arq;
        }

        /// <summary>preservar.txt + lista do cliente (se houver). Cliente inexistente gera exceção.</summary>
        public static ListaPadroes CarregarPreservar(string cliente)
        {
            ListaPadroes l = ListaPadroes.Carregar(Caminhos.ArquivoPreservar);
            if (!string.IsNullOrEmpty(cliente))
            {
                string arq = Arquivo(cliente);
                if (!File.Exists(arq)) throw new FileNotFoundException("Cliente \"" + cliente + "\" não cadastrado (" + arq + ").");
                l.Acrescentar(arq);
            }
            return l;
        }
    }
}
