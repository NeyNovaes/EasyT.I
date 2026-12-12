// EasyT.I - AliviaPC - tarefas agendadas lidas direto dos arquivos (não depende do idioma do schtasks)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Tarefas
    {
        const string Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        public static List<ItemInicializacao> Coletar(InfoSistema sis)
        {
            List<ItemInicializacao> l = new List<ItemInicializacao>();
            if (Environment.OSVersion.Version.Major >= 6)
            {
                string raiz = Path.Combine(Util.System32, "Tasks");
                if (Directory.Exists(raiz)) Varrer(l, raiz, raiz);
            }
            else
            {
                string pasta = Path.Combine(Util.Windir, "Tasks");
                try { foreach (string f in Directory.GetFiles(pasta, "*.job")) LerJob(l, f); }
                catch (Exception ex) { Log.Detalhe("Tarefas do XP: " + ex.Message); }
            }
            return l;
        }

        static void Varrer(List<ItemInicializacao> l, string raiz, string pasta)
        {
            try
            {
                foreach (string f in Directory.GetFiles(pasta)) LerXml(l, raiz, f);
                foreach (string d in Directory.GetDirectories(pasta)) Varrer(l, raiz, d);
            }
            catch (Exception ex) { Log.Detalhe("Tarefas em " + pasta + ": " + ex.Message); }
        }

        static void LerXml(List<ItemInicializacao> l, string raiz, string arquivo)
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.Load(arquivo);
                XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
                ns.AddNamespace("t", Ns);
                ItemInicializacao i = new ItemInicializacao();
                i.Tipo = TipoInicializacao.Tarefa;
                i.Nome = "\\" + arquivo.Substring(raiz.Length).TrimStart('\\');
                i.Chave = "TASK|" + i.Nome;
                i.ArquivoTarefa = arquivo;
                i.Local = "Agendador de Tarefas";
                XmlNode en = doc.SelectSingleNode("/t:Task/t:Settings/t:Enabled", ns);
                i.Habilitado = en == null || !Util.Iguais(en.InnerText.Trim(), "false");
                XmlNode oc = doc.SelectSingleNode("/t:Task/t:Settings/t:Hidden", ns);
                bool oculta = oc != null && Util.Iguais(oc.InnerText.Trim(), "true");

                StringBuilder cmd = new StringBuilder();
                foreach (XmlNode ex in doc.SelectNodes("/t:Task/t:Actions/t:Exec", ns))
                {
                    XmlNode c = ex.SelectSingleNode("t:Command", ns), a = ex.SelectSingleNode("t:Arguments", ns);
                    if (c == null) continue;
                    string linha = c.InnerText.Trim();
                    // <Command> normalmente é só o programa; com espaço no caminho precisa de aspas
                    if (!linha.StartsWith("\"") && linha.IndexOf(' ') > 0 && Util.ArquivoExiste(Util.Expandir(linha))) linha = "\"" + linha + "\"";
                    if (a != null && a.InnerText.Trim().Length > 0) linha += " " + a.InnerText.Trim();
                    if (cmd.Length == 0) i.Alvo = Comandos.Executavel(linha);
                    else cmd.Append(" | ");
                    cmd.Append(linha);
                }
                if (cmd.Length == 0)
                {
                    XmlNode clsid = doc.SelectSingleNode("/t:Task/t:Actions/t:ComHandler/t:ClassId", ns);
                    if (clsid != null)
                    {
                        string id = clsid.InnerText.Trim();
                        string dll = Registro.LerTexto(Registry.LocalMachine, "SOFTWARE\\Classes\\CLSID\\" + id + "\\InprocServer32", "");
                        if (dll.Length == 0) dll = Registro.LerTexto(Registry.LocalMachine, "SOFTWARE\\Classes\\Wow6432Node\\CLSID\\" + id + "\\InprocServer32", "");
                        if (dll.Length == 0) dll = Registro.LerTexto(Registry.ClassesRoot, "CLSID\\" + id + "\\InprocServer32", "");
                        cmd.Append("COM " + id);
                        if (dll.Length > 0) { i.Alvo = Comandos.Executavel(dll); cmd.Append(" -> " + dll); }
                    }
                    else cmd.Append("(sem ação de programa)");
                }
                i.Comando = cmd.ToString();

                List<string> gat = new List<string>();
                XmlNode trig = doc.SelectSingleNode("/t:Task/t:Triggers", ns);
                if (trig != null)
                    foreach (XmlNode t in trig.ChildNodes)
                        if (t.NodeType == XmlNodeType.Element && !gat.Contains(Gatilho(t.LocalName))) gat.Add(Gatilho(t.LocalName));
                XmlNode autor = doc.SelectSingleNode("/t:Task/t:RegistrationInfo/t:Author", ns);
                i.Detalhe = "Gatilhos: " + (gat.Count > 0 ? string.Join(", ", gat.ToArray()) : "nenhum") +
                            (oculta ? " | oculta" : "") + (autor != null ? " | autor: " + autor.InnerText.Trim() : "");
                i.Estado = i.Habilitado ? "Habilitada" : "Desabilitada";
                l.Add(i);
            }
            catch (Exception ex) { Log.Detalhe("Tarefa ilegível " + arquivo + ": " + ex.Message); }
        }

        static string Gatilho(string nome)
        {
            switch (nome)
            {
                case "LogonTrigger": return "ao fazer logon";
                case "BootTrigger": return "ao ligar";
                case "TimeTrigger": return "horário único";
                case "CalendarTrigger": return "agenda";
                case "IdleTrigger": return "ocioso";
                case "EventTrigger": return "evento";
                case "RegistrationTrigger": return "ao registrar";
                case "SessionStateChangeTrigger": return "sessão";
                default: return nome;
            }
        }

        /// <summary>Formato binário .job do XP: seção fixa de 0x44 bytes, depois nome do aplicativo e parâmetros (UTF-16).</summary>
        static void LerJob(List<ItemInicializacao> l, string arquivo)
        {
            try
            {
                byte[] b = File.ReadAllBytes(arquivo);
                if (b.Length < 0x48) return;
                uint flags = BitConverter.ToUInt32(b, 0x30);
                int pos = BitConverter.ToUInt16(b, 20);   // deslocamento do nome do aplicativo
                string app = LerTextoJob(b, ref pos);
                string par = LerTextoJob(b, ref pos);
                ItemInicializacao i = new ItemInicializacao();
                i.Tipo = TipoInicializacao.Tarefa;
                i.Nome = Path.GetFileNameWithoutExtension(arquivo);
                i.Chave = "TASK|" + i.Nome;
                i.ArquivoTarefa = arquivo;
                i.Local = "Tarefas agendadas (XP)";
                i.Habilitado = (flags & 0x4) == 0;   // TASK_FLAG_DISABLED
                i.Comando = (app.IndexOf(' ') > 0 ? "\"" + app + "\"" : app) + (par.Length > 0 ? " " + par : "");
                i.Alvo = Comandos.Executavel(i.Comando);
                i.Estado = i.Habilitado ? "Habilitada" : "Desabilitada";
                i.Detalhe = "Desabilitar tarefa não é suportado no XP (só diagnóstico).";
                l.Add(i);
            }
            catch (Exception ex) { Log.Detalhe("Tarefa .job ilegível " + arquivo + ": " + ex.Message); }
        }

        static string LerTextoJob(byte[] b, ref int pos)
        {
            if (pos + 2 > b.Length) return "";
            int n = BitConverter.ToUInt16(b, pos);   // caracteres, incluindo o nulo
            pos += 2;
            if (n == 0 || pos + n * 2 > b.Length) return "";
            string s = Encoding.Unicode.GetString(b, pos, (n - 1) * 2);
            pos += n * 2;
            return s;
        }
    }
}
