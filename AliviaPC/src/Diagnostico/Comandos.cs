// EasyT.I - AliviaPC - interpretação de linhas de comando (Run, serviços, tarefas, processos)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Comandos
    {
        static readonly Regex ReExtensao = new Regex(
            @"^(.+?\.(exe|com|scr|pif|bat|cmd|vbs|vbe|js|jse|wsf|hta|ps1|lnk|dll|cpl|msi))(?=\s|,|""|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Caminho do executável de uma linha de comando (expande variáveis e procura no PATH).</summary>
        public static string Executavel(string comando)
        {
            if (string.IsNullOrEmpty(comando)) return "";
            string c = (Util.Expandir(comando.Trim()) ?? Environment.ExpandEnvironmentVariables(comando.Trim())).Trim();
            if (c.StartsWith("\\??\\")) c = c.Substring(4);
            if (c.StartsWith("\\SystemRoot\\", StringComparison.OrdinalIgnoreCase)) c = Util.Windir + c.Substring(11);
            if (c.StartsWith("system32\\", StringComparison.OrdinalIgnoreCase)) c = Path.Combine(Util.Windir, c);
            string exe;
            if (c.StartsWith("\""))
            {
                int f = c.IndexOf('"', 1);
                exe = f > 1 ? c.Substring(1, f - 1) : c.Trim('"');
            }
            else
            {
                Match m = ReExtensao.Match(c);
                if (m.Success) exe = m.Groups[1].Value;
                else
                {
                    int esp = c.IndexOfAny(new char[] { ' ', '\t' });
                    exe = esp > 0 ? c.Substring(0, esp) : c;
                }
            }
            return Normalizar(Resolver(exe.Trim()));
        }

        /// <summary>Resolve "..\" e "\.\" (ex.: C:\Program Files\Git\bin\..\usr\bin\bash.exe).</summary>
        public static string Normalizar(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || caminho.IndexOf("\\.") < 0) return caminho;
            try { return Path.GetFullPath(caminho); } catch { return caminho; }
        }

        /// <summary>Completa caminhos relativos ("rundll32.exe", "explorer") com System32, Windows e PATH.</summary>
        public static string Resolver(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return "";
            try
            {
                if (Path.IsPathRooted(exe)) return exe;
                List<string> nomes = new List<string>();
                nomes.Add(exe);
                if (Path.GetExtension(exe).Length == 0) nomes.Add(exe + ".exe");
                List<string> pastas = new List<string>();
                pastas.Add(Util.System32);
                pastas.Add(Util.Windir);
                string path = Environment.GetEnvironmentVariable("PATH") ?? "";
                foreach (string p in path.Split(';')) if (p.Trim().Length > 0) pastas.Add(p.Trim());
                foreach (string pasta in pastas)
                    foreach (string n in nomes)
                    {
                        try
                        {
                            string t = Path.Combine(pasta, n);
                            if (File.Exists(t)) return t;
                        }
                        catch { }
                    }
                return Path.Combine(Util.System32, nomes[nomes.Count - 1]);
            }
            catch { return exe; }
        }

        /// <summary>Quando o executável é um hospedeiro (rundll32, mshta, wscript...), devolve o arquivo que ele roda.</summary>
        public static string Carga(string executavel, string comando)
        {
            if (string.IsNullOrEmpty(executavel) || string.IsNullOrEmpty(comando)) return null;
            string nome = Util.NomeArquivo(executavel);
            bool hospedeiro = false;
            foreach (string h in Configuracao.Atual.Hospedeiros) if (Util.Iguais(h, nome)) hospedeiro = true;
            if (!hospedeiro) return null;

            string c = Util.Expandir(comando) ?? comando;
            // Tira o próprio executável do começo da linha
            int ini = c.IndexOf(nome, StringComparison.OrdinalIgnoreCase);
            if (ini >= 0) c = c.Substring(ini + nome.Length).TrimStart('"', ' ');
            // Procura o primeiro caminho absoluto de arquivo nos argumentos
            Match m = Regex.Match(c, @"(""(?<p>[A-Za-z]:\\[^""]+)""|(?<p>[A-Za-z]:\\[^\s,""]+)|(?<p>\\\\[^\s,""]+))", RegexOptions.CultureInvariant);
            while (m.Success)
            {
                string p = m.Groups["p"].Value.TrimEnd(',', ';', '\\', '"');
                int virg = p.IndexOf(',');
                if (virg > 0) p = p.Substring(0, virg);   // rundll32 arquivo.dll,Entrada
                if (!Util.Iguais(Util.NomeArquivo(p), nome) && Util.NomeArquivo(p).Length > 0) return Normalizar(p);
                m = m.NextMatch();
            }
            return null;
        }
    }
}
