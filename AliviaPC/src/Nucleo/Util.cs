// EasyT.I - AliviaPC - utilitários gerais
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace EasyTI.AliviaPC.Nucleo
{
    public static class Util
    {
        public static readonly string Windir = Environment.GetEnvironmentVariable("WINDIR") ?? "C:\\Windows";
        public static readonly string System32 = Path.Combine(Windir, "System32");
        public static readonly string SysWow64 = Path.Combine(Windir, "SysWOW64");

        public static string MensagemCompleta(Exception ex)
        {
            StringBuilder sb = new StringBuilder();
            while (ex != null)
            {
                if (sb.Length > 0) sb.Append(" -> ");
                sb.Append(ex.Message);
                ex = ex.InnerException;
            }
            return sb.ToString();
        }

        /// <summary>Lê texto em UTF-8; se não for UTF-8 válido (Bloco de Notas do XP), usa a página de código ANSI.</summary>
        public static string LerTexto(string arquivo)
        {
            byte[] b = File.ReadAllBytes(arquivo);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            int ini = (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) ? 3 : 0;
            try { return new UTF8Encoding(false, true).GetString(b, ini, b.Length - ini); }
            catch (ArgumentException) { return Encoding.Default.GetString(b); }
        }

        static Dictionary<string, string> pastasEspeciais;

        static Dictionary<string, string> PastasEspeciais()
        {
            if (pastasEspeciais != null) return pastasEspeciais;
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            d["APPDATA"] = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            d["LOCALAPPDATA"] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            d["PROGRAMDATA"] = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            d["TEMP"] = Path.GetTempPath().TrimEnd('\\');
            d["TMP"] = d["TEMP"];
            d["WINDIR"] = Windir;
            d["SYSTEMROOT"] = Windir;
            d["SYSTEMDRIVE"] = Path.GetPathRoot(Windir).TrimEnd('\\');
            d["PROGRAMFILES"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (!string.IsNullOrEmpty(pf86)) d["PROGRAMFILES(X86)"] = pf86;
            string pw = Environment.GetEnvironmentVariable("ProgramW6432");
            if (!string.IsNullOrEmpty(pw)) d["PROGRAMW6432"] = pw;
            pastasEspeciais = d;
            return d;
        }

        /// <summary>Expande %VARIAVEIS%, incluindo as que não existem no XP (%LOCALAPPDATA%, %PROGRAMDATA%).
        /// Devolve null se sobrar variável sem valor.</summary>
        public static string Expandir(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            Dictionary<string, string> d = PastasEspeciais();
            string r = Regex.Replace(s, "%([^%]+)%", delegate(Match m)
            {
                string v;
                if (d.TryGetValue(m.Groups[1].Value, out v) && !string.IsNullOrEmpty(v)) return v;
                string e = Environment.GetEnvironmentVariable(m.Groups[1].Value);
                return string.IsNullOrEmpty(e) ? m.Value : e;
            });
            if (Regex.IsMatch(r, "%[A-Za-z_()0-9]+%")) return null;
            return r;
        }

        /// <summary>O caminho está dentro da pasta (ou é ela)?</summary>
        public static bool DentroDe(string caminho, string pasta)
        {
            if (string.IsNullOrEmpty(caminho) || string.IsNullOrEmpty(pasta)) return false;
            pasta = pasta.TrimEnd('\\');
            return caminho.Equals(pasta, StringComparison.OrdinalIgnoreCase) ||
                   caminho.StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase);
        }

        public static bool Iguais(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public static string NomeArquivo(string caminho)
        {
            if (string.IsNullOrEmpty(caminho)) return "";
            try { return Path.GetFileName(caminho); } catch { return caminho; }
        }

        public static string PastaDe(string caminho)
        {
            if (string.IsNullOrEmpty(caminho)) return "";
            try { return Path.GetDirectoryName(caminho) ?? ""; } catch { return ""; }
        }

        public static bool ArquivoExiste(string caminho)
        {
            if (string.IsNullOrEmpty(caminho)) return false;
            try { return File.Exists(caminho); } catch { return false; }
        }

        public static string Bytes(long b)
        {
            if (b < 0) return "?";
            if (b < 1024) return b + " B";
            double v = b / 1024.0;
            if (v < 1024) return v.ToString("0.0") + " KB";
            v /= 1024;
            if (v < 1024) return v.ToString("0.0") + " MB";
            v /= 1024;
            return v.ToString("0.00") + " GB";
        }

        public static string Duracao(TimeSpan t)
        {
            if (t.TotalDays >= 1) return ((int)t.TotalDays) + " d " + t.Hours + " h " + t.Minutes + " min";
            if (t.TotalHours >= 1) return t.Hours + " h " + t.Minutes + " min";
            return t.Minutes + " min " + t.Seconds + " s";
        }

        /// <summary>Tamanho total de uma pasta (ignora o que não puder ler). Limita o tempo gasto:
        /// <paramref name="parcial"/> indica que a contagem foi interrompida (o total é um mínimo).</summary>
        public static long TamanhoPasta(string pasta, int limiteSegundos, out bool parcial)
        {
            long total = 0;
            parcial = false;
            if (!Directory.Exists(pasta)) return -1;
            DateTime fim = DateTime.Now.AddSeconds(limiteSegundos);
            Stack<string> pilha = new Stack<string>();
            pilha.Push(pasta);
            while (pilha.Count > 0 && DateTime.Now < fim)
            {
                string d = pilha.Pop();
                try
                {
                    foreach (string f in Directory.GetFiles(d))
                        try { total += new FileInfo(f).Length; } catch { }
                    foreach (string s in Directory.GetDirectories(d))
                    {
                        try { if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                        pilha.Push(s);
                    }
                }
                catch { }
            }
            parcial = pilha.Count > 0;
            return total;
        }

        /// <summary>Executa um programa e devolve o código de saída (-1 em falha). Saída vai para o log.</summary>
        public static int Executar(string exe, string argumentos, int timeoutMs, out string saida)
        {
            saida = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, argumentos);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    string e = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } saida = "tempo esgotado"; return -1; }
                    saida = (o + " " + e).Trim();
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { saida = ex.Message; return -1; }
        }

        public static string Csv(string s)
        {
            if (s == null) return "";
            return s.Replace("\r", " ").Replace("\n", " ");
        }

        public static string Cortar(string s, int max)
        {
            if (s == null) return "";
            return s.Length <= max ? s : s.Substring(0, max - 3) + "...";
        }
    }
}
