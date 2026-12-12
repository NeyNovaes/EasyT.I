// EasyT.I - AliviaPC - escritores de relatório (TXT e HTML compatível com IE8: sem JavaScript, CSS básico)
using System;
using System.Collections.Generic;
using System.Text;

namespace EasyTI.AliviaPC.Relatorio
{
    /// <summary>O conteúdo é montado uma vez (Montador) e escrito nos dois formatos.</summary>
    public abstract class Escritor
    {
        protected readonly StringBuilder sb = new StringBuilder();
        public abstract void Inicio(string titulo, string subtitulo);
        public abstract void Secao(string titulo);
        public abstract void Paragrafo(string texto, string classe);
        public abstract void Lista(List<string> itens, string classe);
        public abstract void Pares(List<KeyValuePair<string, string>> pares);
        /// <summary>classes: "alto", "medio", "baixo", "preservado", "critico", "aviso", "info" (uma por linha; pode ser null).</summary>
        public abstract void Tabela(string[] cabecalho, List<string[]> linhas, List<string> classes);
        public abstract void Fim(string rodape);
        public string Texto { get { return sb.ToString(); } }
    }

    public class EscritorTxt : Escritor
    {
        public override void Inicio(string titulo, string subtitulo)
        {
            sb.AppendLine(new string('=', 78));
            sb.AppendLine(" " + titulo);
            sb.AppendLine(" " + subtitulo);
            sb.AppendLine(new string('=', 78));
        }

        public override void Secao(string titulo)
        {
            sb.AppendLine();
            sb.AppendLine(titulo.ToUpperInvariant());
            sb.AppendLine(new string('-', Math.Min(78, titulo.Length)));
        }

        public override void Paragrafo(string texto, string classe) { sb.AppendLine(texto); }

        public override void Lista(List<string> itens, string classe)
        {
            if (itens.Count == 0) { sb.AppendLine("  (nenhum)"); return; }
            foreach (string i in itens) sb.AppendLine("  - " + i);
        }

        public override void Pares(List<KeyValuePair<string, string>> pares)
        {
            int w = 0;
            foreach (KeyValuePair<string, string> p in pares) w = Math.Max(w, p.Key.Length);
            foreach (KeyValuePair<string, string> p in pares) sb.AppendLine("  " + (p.Key + ":").PadRight(w + 2) + p.Value);
        }

        /// <summary>No texto, tabelas largas viram blocos: as 3 primeiras colunas na linha de título, o resto embaixo.</summary>
        public override void Tabela(string[] cab, List<string[]> linhas, List<string> classes)
        {
            if (linhas.Count == 0) { sb.AppendLine("  (nenhum)"); return; }
            if (cab.Length <= 4)
            {
                int[] w = new int[cab.Length];
                for (int c = 0; c < cab.Length; c++) w[c] = cab[c].Length;
                foreach (string[] l in linhas) for (int c = 0; c < cab.Length; c++) w[c] = Math.Min(60, Math.Max(w[c], (l[c] ?? "").Length));
                StringBuilder h = new StringBuilder("  ");
                for (int c = 0; c < cab.Length; c++) h.Append(cab[c].PadRight(w[c] + 2));
                sb.AppendLine(h.ToString().TrimEnd());
                foreach (string[] l in linhas)
                {
                    StringBuilder x = new StringBuilder("  ");
                    for (int c = 0; c < cab.Length; c++)
                    {
                        string v = l[c] ?? "";
                        if (c < cab.Length - 1 && v.Length > w[c]) v = v.Substring(0, w[c] - 3) + "...";
                        x.Append(c < cab.Length - 1 ? v.PadRight(w[c] + 2) : v);
                    }
                    sb.AppendLine(x.ToString().TrimEnd());
                }
                return;
            }
            foreach (string[] l in linhas)
            {
                sb.AppendLine("  [" + l[0] + "] " + l[1] + " | " + l[2]);
                for (int c = 3; c < cab.Length; c++)
                    if (!string.IsNullOrEmpty(l[c])) sb.AppendLine("      " + cab[c] + ": " + l[c]);
            }
        }

        public override void Fim(string rodape)
        {
            sb.AppendLine();
            sb.AppendLine(new string('=', 78));
            sb.AppendLine(" " + rodape);
        }
    }

    public class EscritorHtml : Escritor
    {
        public static string H(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        public override void Inicio(string titulo, string subtitulo)
        {
            sb.Append("<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01//EN\" \"http://www.w3.org/TR/html4/strict.dtd\">\r\n");
            sb.Append("<html lang=\"pt-BR\"><head>\r\n<meta http-equiv=\"Content-Type\" content=\"text/html; charset=utf-8\">\r\n");
            sb.Append("<meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\">\r\n<title>" + H(titulo) + "</title>\r\n");
            sb.Append("<style type=\"text/css\">\r\n" +
                "body{font-family:Segoe UI,Tahoma,Arial,sans-serif;font-size:13px;color:#222;background:#f4f4f4;margin:0;padding:16px}\r\n" +
                ".pagina{background:#fff;border:1px solid #ccc;padding:16px 22px;max-width:1200px;margin:0 auto}\r\n" +
                "h1{font-size:20px;margin:0 0 4px 0;color:#0b4f7c}\r\n" +
                ".sub{color:#666;margin:0 0 12px 0}\r\n" +
                "h2{font-size:15px;color:#0b4f7c;border-bottom:2px solid #0b4f7c;padding-bottom:3px;margin:22px 0 8px 0}\r\n" +
                "table{border-collapse:collapse;width:100%;margin:4px 0}\r\n" +
                "th{background:#0b4f7c;color:#fff;text-align:left;padding:4px 6px;font-weight:normal}\r\n" +
                "td{border:1px solid #ddd;padding:3px 6px;vertical-align:top;word-wrap:break-word}\r\n" +
                "table.pares td.k{width:220px;background:#f0f4f8;font-weight:bold}\r\n" +
                "tr.alto td{background:#fde2e2} tr.medio td{background:#fff3cd} tr.preservado td{background:#e2f0e2;color:#555}\r\n" +
                "tr.critico td{background:#fde2e2} tr.aviso td{background:#fff3cd} tr.info td{background:#eef3fb}\r\n" +
                "li.critico{color:#a40000;font-weight:bold} li.aviso{color:#8a5a00} li.info{color:#335}\r\n" +
                "p.nota{color:#666;font-style:italic}\r\n" +
                ".rodape{color:#777;font-size:11px;margin-top:20px;border-top:1px solid #ddd;padding-top:6px}\r\n" +
                "</style>\r\n</head><body><div class=\"pagina\">\r\n");
            sb.Append("<h1>" + H(titulo) + "</h1><p class=\"sub\">" + H(subtitulo) + "</p>\r\n");
        }

        public override void Secao(string titulo) { sb.Append("<h2>" + H(titulo) + "</h2>\r\n"); }

        public override void Paragrafo(string texto, string classe)
        {
            sb.Append("<p" + (string.IsNullOrEmpty(classe) ? "" : " class=\"" + classe + "\"") + ">" + H(texto) + "</p>\r\n");
        }

        public override void Lista(List<string> itens, string classe)
        {
            if (itens.Count == 0) { sb.Append("<p class=\"nota\">(nenhum)</p>\r\n"); return; }
            sb.Append("<ul>\r\n");
            foreach (string i in itens) sb.Append("<li" + (string.IsNullOrEmpty(classe) ? "" : " class=\"" + classe + "\"") + ">" + H(i) + "</li>\r\n");
            sb.Append("</ul>\r\n");
        }

        public override void Pares(List<KeyValuePair<string, string>> pares)
        {
            sb.Append("<table class=\"pares\">\r\n");
            foreach (KeyValuePair<string, string> p in pares)
                sb.Append("<tr><td class=\"k\">" + H(p.Key) + "</td><td>" + H(p.Value) + "</td></tr>\r\n");
            sb.Append("</table>\r\n");
        }

        public override void Tabela(string[] cab, List<string[]> linhas, List<string> classes)
        {
            if (linhas.Count == 0) { sb.Append("<p class=\"nota\">(nenhum)</p>\r\n"); return; }
            sb.Append("<table>\r\n<tr>");
            foreach (string c in cab) sb.Append("<th>" + H(c) + "</th>");
            sb.Append("</tr>\r\n");
            for (int i = 0; i < linhas.Count; i++)
            {
                string cl = classes != null && i < classes.Count ? classes[i] : null;
                sb.Append("<tr" + (string.IsNullOrEmpty(cl) ? "" : " class=\"" + cl + "\"") + ">");
                foreach (string v in linhas[i]) sb.Append("<td>" + H(v) + "</td>");
                sb.Append("</tr>\r\n");
            }
            sb.Append("</table>\r\n");
        }

        public override void Fim(string rodape)
        {
            sb.Append("<div class=\"rodape\">" + H(rodape) + "</div>\r\n</div></body></html>\r\n");
        }
    }
}
