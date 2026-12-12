// EasyT.I - AliviaPC - leitura de iocs.txt / preservar.txt e comparação com curingas
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace EasyTI.AliviaPC.Nucleo
{
    public enum TipoRegra { Caminho, Nome, Servico, Tarefa, Comando, Ip, Valor, Assinante, Sha256, Exclusao }

    /// <summary>Uma linha de iocs.txt ou preservar.txt.</summary>
    public class Regra
    {
        public TipoRegra Tipo;
        public string Texto;        // padrão como foi escrito (já expandido)
        public string Original;     // linha do arquivo
        public string Comentario;   // texto depois de "#" na mesma linha
        public string Origem = "";  // arquivo de onde a regra veio (pode ser um incluído)
        public Regex Padrao;
        /// <summary>Mesmo padrão, mas procurado em qualquer posição de uma linha de comando.</summary>
        public Regex PadraoDentro;
        public List<Regex> Excecoes = new List<Regex>();

        public bool Bate(string valor) { return Bate(valor, valor); }

        /// <summary>O padrão é testado em <paramref name="valor"/>; as exceções, em <paramref name="caminhoCompleto"/>
        /// (permite "nome.exe | exceto: C:\Pasta\nome.exe").</summary>
        public bool Bate(string valor, string caminhoCompleto)
        {
            if (string.IsNullOrEmpty(valor)) return false;
            if (!Padrao.IsMatch(valor)) return false;
            string c = string.IsNullOrEmpty(caminhoCompleto) ? valor : caminhoCompleto;
            foreach (Regex e in Excecoes) if (e.IsMatch(c)) return false;
            return true;
        }

        public string Descricao
        {
            get { return string.IsNullOrEmpty(Comentario) ? Original : Original + " (" + Comentario + ")"; }
        }
    }

    /// <summary>
    /// Formato (uma regra por linha; "#" inicia comentário):
    ///   Curingas: ? = um caractere; * = qualquer texto dentro de UMA pasta; ** = qualquer texto, atravessando pastas.
    ///   "*\" no início = em qualquer pasta; "\*" no fim = tudo dentro da pasta (inclusive subpastas).
    ///   C:\ProgramData\Synaptics\*          caminho completo (tem "\")
    ///   synaptics.exe                       só o nome do arquivo (sem "\")
    ///   servico:hasplms   tarefa:\Nome*   comando:*-connect-daemon*   ip:142.93.132.27
    ///   valor:Synaptics*  (nome do valor no registro)   assinante:AnyDesk Software GmbH
    ///   *\lpk.dll | exceto: %WINDIR%\System32\lpk.dll; %WINDIR%\SysWOW64\lpk.dll
    ///   sha256:8F85F571...   (hash do arquivo)    exclusao:D:\Jogos*   (exclusão do Defender conhecida)
    ///   incluir:..\Compartilhado\iocs-easyti.txt   (lê outro arquivo; caminho relativo ao arquivo atual)
    /// </summary>
    public class ListaPadroes
    {
        public readonly List<Regra> Regras = new List<Regra>();
        public string Arquivo;

        /// <summary>Há regras de hash? (só então os arquivos são lidos para calcular o SHA-256)</summary>
        public bool TemHash
        {
            get { foreach (Regra r in Regras) if (r.Tipo == TipoRegra.Sha256) return true; return false; }
        }

        public static ListaPadroes Carregar(string arquivo)
        {
            ListaPadroes l = new ListaPadroes();
            l.Arquivo = arquivo;
            l.Ler(arquivo, 0, true);
            Log.Info(Path.GetFileName(arquivo) + ": " + l.Regras.Count + " regra(s).");
            return l;
        }

        /// <summary>Acrescenta as regras de outro arquivo (ex.: lista do cliente sobre o preservar.txt).</summary>
        public void Acrescentar(string arquivo)
        {
            int antes = Regras.Count;
            Ler(arquivo, 0, true);
            Log.Info(Path.GetFileName(arquivo) + ": +" + (Regras.Count - antes) + " regra(s).");
        }

        void Ler(string arquivo, int nivel, bool avisarSeFaltar)
        {
            if (!File.Exists(arquivo))
            {
                if (avisarSeFaltar) Log.Aviso("Arquivo não encontrado: " + arquivo + " (nenhuma regra lida dele).");
                return;
            }
            string[] linhas = Util.LerTexto(arquivo).Replace("\r\n", "\n").Split('\n');
            int n = 0;
            foreach (string bruta in linhas)
            {
                n++;
                string linha = bruta.Trim();
                if (linha.Length == 0 || linha.StartsWith("#") || linha.StartsWith(";")) continue;
                string comentario = "";
                int h = linha.IndexOf(" #");
                if (h > 0) { comentario = linha.Substring(h + 2).Trim(); linha = linha.Substring(0, h).Trim(); }
                if (linha.StartsWith("incluir:", StringComparison.OrdinalIgnoreCase))
                {
                    string inc = Util.Expandir(linha.Substring(8).Trim()) ?? "";
                    if (!Path.IsPathRooted(inc)) inc = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(arquivo)), inc);
                    if (nivel >= 3) Log.Aviso(Path.GetFileName(arquivo) + " linha " + n + ": inclusões demais em cadeia; ignorado " + inc);
                    else { Log.Detalhe("Incluindo " + inc); Ler(inc, nivel + 1, true); }
                    continue;
                }
                try
                {
                    Regra r = Interpretar(linha);
                    if (r == null) { Log.Detalhe(Path.GetFileName(arquivo) + " linha " + n + " ignorada (variável sem valor nesta máquina): " + linha); continue; }
                    r.Comentario = comentario;
                    r.Origem = Path.GetFileName(arquivo);
                    Regras.Add(r);
                }
                catch (Exception ex)
                {
                    Log.Aviso(Path.GetFileName(arquivo) + " linha " + n + " inválida (" + ex.Message + "): " + linha);
                }
            }
        }

        static Regra Interpretar(string linha)
        {
            Regra r = new Regra();
            r.Original = linha;
            string principal = linha, excecoes = null;
            int barra = linha.IndexOf('|');
            if (barra >= 0)
            {
                principal = linha.Substring(0, barra).Trim();
                excecoes = linha.Substring(barra + 1).Trim();
                if (excecoes.StartsWith("exceto:", StringComparison.OrdinalIgnoreCase)) excecoes = excecoes.Substring(7);
            }

            string[] prefixos = { "servico:", "tarefa:", "comando:", "ip:", "valor:", "assinante:", "nome:", "caminho:", "sha256:", "exclusao:", "exclusão:" };
            TipoRegra[] tipos = { TipoRegra.Servico, TipoRegra.Tarefa, TipoRegra.Comando, TipoRegra.Ip, TipoRegra.Valor, TipoRegra.Assinante, TipoRegra.Nome, TipoRegra.Caminho, TipoRegra.Sha256, TipoRegra.Exclusao, TipoRegra.Exclusao };
            bool comPrefixo = false;
            for (int i = 0; i < prefixos.Length; i++)
                if (principal.StartsWith(prefixos[i], StringComparison.OrdinalIgnoreCase))
                {
                    r.Tipo = tipos[i];
                    principal = principal.Substring(prefixos[i].Length).Trim();
                    comPrefixo = true;
                    break;
                }
            if (!comPrefixo) r.Tipo = principal.IndexOf('\\') >= 0 ? TipoRegra.Caminho : TipoRegra.Nome;

            if (r.Tipo == TipoRegra.Sha256)
            {
                principal = principal.Replace(" ", "").ToUpperInvariant();
                if (!Regex.IsMatch(principal, "^[0-9A-F]{64}$")) throw new FormatException("sha256 precisa de 64 dígitos hexadecimais");
            }
            if (r.Tipo == TipoRegra.Caminho || r.Tipo == TipoRegra.Comando || r.Tipo == TipoRegra.Exclusao)
            {
                principal = Util.Expandir(principal);
                if (principal == null) return null;
            }
            r.Texto = principal;
            r.Padrao = Curinga(principal);
            if (r.Tipo == TipoRegra.Caminho && !principal.StartsWith("*"))
                r.PadraoDentro = new Regex(CuringaParaRegex(principal, "[^\"]*", "[^\"\\\\]*", "[^\"\\\\]"),
                                           RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!string.IsNullOrEmpty(excecoes))
                foreach (string e in excecoes.Split(';'))
                {
                    string ex = Util.Expandir(e.Trim());
                    if (!string.IsNullOrEmpty(ex)) r.Excecoes.Add(Curinga(ex));
                }
            return r;
        }

        /// <summary>Converte curinga em Regex ancorada (veja o formato no topo da classe).</summary>
        public static Regex Curinga(string padrao)
        {
            return new Regex("^" + CuringaParaRegex(padrao, ".*", "[^\\\\]*", "[^\\\\]") + "$",
                             RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
        }

        static string CuringaParaRegex(string padrao, string duplo, string simples, string um)
        {
            string p = padrao;
            if (p.StartsWith("*\\")) p = "*" + p;                 // "*\x" -> "**\x"
            if (p.EndsWith("\\*") && !p.EndsWith("**")) p = p + "*"; // "x\*" -> "x\**"
            string e = Regex.Escape(p);                             // * vira \*  e ? vira \?
            e = e.Replace("\\*\\*", "\u0001").Replace("\\*", "\u0002").Replace("\\?", "\u0003");
            return e.Replace("\u0001", duplo).Replace("\u0002", simples).Replace("\u0003", um);
        }

        /// <summary>Primeira regra que bate com um arquivo (por caminho completo ou nome).</summary>
        public Regra BateArquivo(string caminho)
        {
            if (string.IsNullOrEmpty(caminho)) return null;
            string nome = Util.NomeArquivo(caminho);
            foreach (Regra r in Regras)
            {
                if (r.Tipo == TipoRegra.Caminho && r.Bate(caminho)) return r;
                if (r.Tipo == TipoRegra.Nome && r.Bate(nome, caminho)) return r;
            }
            return null;
        }

        /// <summary>Regra de caminho procurada dentro de um texto livre (linha de comando).</summary>
        public Regra BateComando(string comando)
        {
            if (string.IsNullOrEmpty(comando)) return null;
            foreach (Regra r in Regras)
            {
                if (r.Tipo == TipoRegra.Comando && r.Bate(comando)) return r;
                if (r.PadraoDentro != null && r.PadraoDentro.IsMatch(comando))
                {
                    bool excecao = false;
                    foreach (Regex e in r.Excecoes) if (e.IsMatch(comando)) excecao = true;
                    if (!excecao) return r;
                }
            }
            return null;
        }

        public Regra Bate(TipoRegra tipo, string valor)
        {
            if (string.IsNullOrEmpty(valor)) return null;
            foreach (Regra r in Regras)
                if (r.Tipo == tipo && r.Bate(valor)) return r;
            return null;
        }

        /// <summary>Caminhos fixos (sem curinga) ou pastas "X\*" para checar se existem no disco.</summary>
        public List<string> CaminhosVerificaveis()
        {
            List<string> l = new List<string>();
            foreach (Regra r in Regras)
            {
                if (r.Tipo != TipoRegra.Caminho) continue;
                string t = r.Texto;
                if (t.EndsWith("\\*")) t = t.Substring(0, t.Length - 2);
                if (t.IndexOf('*') >= 0 || t.IndexOf('?') >= 0) continue;
                l.Add(t);
            }
            return l;
        }
    }
}
