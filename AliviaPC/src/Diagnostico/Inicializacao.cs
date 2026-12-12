// EasyT.I - AliviaPC - itens de inicialização: Run/RunOnce, pasta Inicializar, Winlogon e serviços automáticos
using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using EasyTI.AliviaPC.Interop;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Inicializacao
    {
        public const string PastaBackupAtalhos = "AliviaPC_Backup";

        static readonly string[] SubchavesRun = {
            "Software\\Microsoft\\Windows\\CurrentVersion\\Run",
            "Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
            "Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer\\Run",
            "Software\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\Run",
            "Software\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
            "Software\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer\\Run"
        };

        public static List<ItemInicializacao> Coletar(InfoSistema sis)
        {
            List<ItemInicializacao> l = new List<ItemInicializacao>();
            List<PerfilUsuario> perfis = Registro.Perfis();

            // ---- Registro: HKLM e cada usuário logado (HKU\<SID>) ----
            foreach (string sub in SubchavesRun) LerRun(l, "HKLM", sub, "HKLM\\" + sub);
            foreach (PerfilUsuario p in perfis)
                foreach (string sub in SubchavesRun)
                    LerRun(l, "HKU", p.Sid + "\\" + sub, "HKCU [" + p.Nome + "]\\" + sub);

            // ---- Winlogon (só diagnóstico) ----
            LerWinlogon(l, "HKLM", "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon", "HKLM", true);
            foreach (PerfilUsuario p in perfis)
                LerWinlogon(l, "HKU", p.Sid + "\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon", "HKCU [" + p.Nome + "]", false);

            // ---- Pastas Inicializar ----
            List<string> pastas = new List<string>();
            AdicionarPasta(pastas, Nativo.PastaEspecial(Nativo.CSIDL_COMMON_STARTUP));
            AdicionarPasta(pastas, Nativo.PastaEspecial(Nativo.CSIDL_STARTUP));
            foreach (PerfilUsuario p in perfis)
                AdicionarPasta(pastas, Registro.LerTexto(Registry.Users, p.Sid + "\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Shell Folders", "Startup"));
            foreach (string pasta in pastas) LerPasta(l, pasta);

            // ---- Serviços automáticos ----
            LerServicos(l);

            // ---- Tarefas agendadas ----
            l.AddRange(Tarefas.Coletar(sis));

            foreach (ItemInicializacao i in l)
            {
                if (!string.IsNullOrEmpty(i.Alvo))
                {
                    i.Arquivo = Arquivos.Obter(i.Alvo);
                    i.AlvoExiste = i.Arquivo != null && i.Arquivo.Existe;
                    if (i.Carga == null)
                    {
                        string carga = Comandos.Carga(i.Alvo, i.Comando);
                        if (carga != null) i.Carga = Arquivos.Obter(carga);
                    }
                }
            }
            Log.Info("Inicialização: " + l.Count + " item(ns).");
            return l;
        }

        static void LerRun(List<ItemInicializacao> l, string raiz, string sub, string local)
        {
            try
            {
                using (RegistryKey k = Registro.Raiz(raiz).OpenSubKey(sub, false))
                {
                    if (k == null) return;
                    foreach (string nome in k.GetValueNames())
                    {
                        object v = k.GetValue(nome, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        string cmd = v as string;
                        if (cmd == null) { string[] a = v as string[]; if (a != null) cmd = string.Join(" ", a); }
                        if (string.IsNullOrEmpty(cmd)) continue;
                        ItemInicializacao i = new ItemInicializacao();
                        i.Tipo = TipoInicializacao.Registro;
                        i.RaizRegistro = raiz; i.Subchave = sub; i.NomeValor = nome;
                        i.Chave = "REG|" + raiz + "\\" + sub + "|" + nome;
                        i.Nome = nome.Length == 0 ? "(Padrão)" : nome;
                        i.Local = local;
                        i.Comando = cmd;
                        i.Alvo = Comandos.Executavel(cmd);
                        i.Estado = sub.IndexOf("RunOnce", StringComparison.OrdinalIgnoreCase) >= 0 ? "Uma vez" : "Ativo";
                        l.Add(i);
                    }
                }
            }
            catch (Exception ex) { Log.Detalhe("Falha ao ler " + local + ": " + ex.Message); }
        }

        static void LerWinlogon(List<ItemInicializacao> l, string raiz, string sub, string local, bool maquina)
        {
            foreach (string valor in new string[] { "Shell", "Userinit" })
            {
                string v = Registro.LerTexto(Registro.Raiz(raiz), sub, valor);
                if (string.IsNullOrEmpty(v)) continue;
                string[] partes = valor == "Userinit" ? v.Split(',') : new string[] { v };
                foreach (string bruta in partes)
                {
                    string parte = bruta.Trim();
                    if (parte.Length == 0) continue;
                    ItemInicializacao i = new ItemInicializacao();
                    i.Tipo = TipoInicializacao.Winlogon;
                    i.RaizRegistro = raiz; i.Subchave = sub; i.NomeValor = valor;
                    i.Chave = "WINLOGON|" + raiz + "\\" + sub + "|" + valor + "|" + parte;
                    i.Nome = valor;
                    i.Local = local + "\\...\\Winlogon";
                    i.Comando = v;
                    i.Alvo = Comandos.Executavel(parte);
                    bool padrao = valor == "Shell"
                        ? Util.Iguais(parte, "explorer.exe") || Util.Iguais(i.Alvo, Path.Combine(Util.Windir, "explorer.exe"))
                        : Util.Iguais(Util.NomeArquivo(i.Alvo), "userinit.exe") && Util.DentroDe(i.Alvo, Util.Windir);
                    i.Estado = padrao ? "Padrão" : "ALTERADO";
                    i.Detalhe = "Winlogon é só diagnóstico: correção pelo AntiSynaptics.";
                    l.Add(i);
                }
            }
        }

        static void AdicionarPasta(List<string> pastas, string p)
        {
            if (string.IsNullOrEmpty(p)) return;
            p = (Util.Expandir(p) ?? p).TrimEnd('\\');
            foreach (string x in pastas) if (Util.Iguais(x, p)) return;
            if (Directory.Exists(p)) pastas.Add(p);
        }

        static void LerPasta(List<ItemInicializacao> l, string pasta)
        {
            try
            {
                foreach (string f in Directory.GetFiles(pasta))
                {
                    if (Util.Iguais(Path.GetFileName(f), "desktop.ini")) continue;
                    ItemInicializacao i = new ItemInicializacao();
                    i.Tipo = TipoInicializacao.Pasta;
                    i.Chave = "PASTA|" + f;
                    i.Nome = Path.GetFileName(f);
                    i.Local = pasta;
                    i.ArquivoAtalho = f;
                    i.Estado = "Ativo";
                    if (Util.Iguais(Path.GetExtension(f), ".lnk"))
                    {
                        string alvo, args;
                        if (ResolverAtalho(f, out alvo, out args) && alvo.Length > 0)
                        {
                            i.Alvo = alvo;
                            i.Comando = "\"" + alvo + "\"" + (args.Length > 0 ? " " + args : "");
                        }
                        else { i.Alvo = f; i.Comando = f; i.Detalhe = "Atalho não resolvido."; }
                    }
                    else { i.Alvo = f; i.Comando = f; }
                    l.Add(i);
                }
            }
            catch (Exception ex) { Log.Detalhe("Falha ao ler a pasta " + pasta + ": " + ex.Message); }
        }

        static object shell;

        /// <summary>Lê o destino de um .lnk via WScript.Shell (ligação tardia, sem referência COM).</summary>
        public static bool ResolverAtalho(string lnk, out string alvo, out string args)
        {
            alvo = ""; args = "";
            object atalho = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return false;
                if (shell == null) shell = Activator.CreateInstance(t);
                atalho = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                Type ta = atalho.GetType();
                alvo = Convert.ToString(ta.InvokeMember("TargetPath", BindingFlags.GetProperty, null, atalho, null)) ?? "";
                args = Convert.ToString(ta.InvokeMember("Arguments", BindingFlags.GetProperty, null, atalho, null)) ?? "";
                return true;
            }
            catch (Exception ex) { Log.Detalhe("Atalho " + lnk + ": " + ex.Message); return false; }
            finally { if (atalho != null) try { Marshal.ReleaseComObject(atalho); } catch { } }
        }

        static void LerServicos(List<ItemInicializacao> l)
        {
            List<ManagementBaseObject> lista;
            try
            {
                lista = Wmi.Consultar("root\\cimv2", "SELECT Name, DisplayName, PathName, State, StartMode FROM Win32_Service WHERE StartMode='Auto'", 30);
            }
            catch (WmiException)
            {
                Log.Aviso("WMI indisponível para serviços: lendo do registro (estado de execução desconhecido).");
                LerServicosRegistro(l);
                return;
            }
            foreach (ManagementBaseObject o in lista)
                l.Add(NovoServico(Wmi.Texto(o, "Name"), Wmi.Texto(o, "DisplayName"), Wmi.Texto(o, "PathName"), Wmi.Texto(o, "State")));
        }

        static void LerServicosRegistro(List<ItemInicializacao> l)
        {
            try
            {
                using (RegistryKey svcs = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services", false))
                    foreach (string n in svcs.GetSubKeyNames())
                        try
                        {
                            using (RegistryKey k = svcs.OpenSubKey(n, false))
                            {
                                if (k == null) continue;
                                int start = Convert.ToInt32(k.GetValue("Start", -1));
                                int tipo = Convert.ToInt32(k.GetValue("Type", 0));
                                if (start != 2 || (tipo & 0x30) == 0) continue;   // automático + processo Win32
                                string disp = Convert.ToString(k.GetValue("DisplayName", n));
                                string img = Convert.ToString(k.GetValue("ImagePath", "", RegistryValueOptions.DoNotExpandEnvironmentNames));
                                l.Add(NovoServico(n, disp, img, "Desconhecido"));
                            }
                        }
                        catch { }
            }
            catch (Exception ex) { Log.Erro("Falha ao ler serviços do registro: " + ex.Message); }
        }

        static ItemInicializacao NovoServico(string nome, string exibicao, string caminho, string estado)
        {
            ItemInicializacao i = new ItemInicializacao();
            i.Tipo = TipoInicializacao.Servico;
            i.Chave = "SVC|" + nome;
            i.Nome = nome;
            i.Local = exibicao;
            i.Comando = caminho;
            i.Alvo = Comandos.Executavel(caminho);
            i.ModoInicio = "Auto";
            i.EstadoServico = estado;
            string sub = "SYSTEM\\CurrentControlSet\\Services\\" + nome;
            object atrasado = Registro.LerValor(Registry.LocalMachine, sub, "DelayedAutostart");
            try { i.InicioAtrasado = atrasado != null && Convert.ToInt32(atrasado) == 1; } catch { }
            i.Estado = (estado == "Running" ? "Em execução" : estado == "Stopped" ? "Parado" : estado) +
                       ", automático" + (i.InicioAtrasado ? " (atrasado)" : "");
            // Serviço dentro do svchost: o que importa é a DLL (o Nitol usa exatamente isso)
            if (Util.Iguais(Util.NomeArquivo(i.Alvo), "svchost.exe"))
            {
                string dll = Registro.LerTexto(Registry.LocalMachine, sub + "\\Parameters", "ServiceDll");
                if (dll.Length == 0) dll = Registro.LerTexto(Registry.LocalMachine, sub, "ServiceDll");
                if (dll.Length > 0)
                {
                    string d = Util.Expandir(dll) ?? dll;
                    i.Carga = Arquivos.Obter(d);
                    i.Detalhe = "ServiceDll: " + d;
                }
            }
            return i;
        }
    }
}
