// EasyT.I - AliviaPC - verificações de sequestro do sistema (só leitura; correção pelo AntiSynaptics)
using System;
using System.Collections.Generic;
using System.IO;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Sequestros
    {
        public static List<string> Verificar(List<string> exclusoes)
        {
            List<string> l = new List<string>();

            // Neshta: "exefile\shell\open\command" passa a chamar svchost.com antes de cada .exe
            foreach (string classe in new string[] { "exefile", "comfile", "batfile", "cmdfile", "piffile" })
            {
                string cmd = Registro.LerTexto(Registry.LocalMachine, "SOFTWARE\\Classes\\" + classe + "\\shell\\open\\command", "");
                string limpo = cmd.Replace(" ", "");
                if (cmd.Length > 0 && limpo != "\"%1\"%*")
                    l.Add("Associação de " + classe + " alterada: " + cmd + " (padrão: \"%1\" %*)");
            }
            foreach (PerfilUsuario p in Registro.Perfis())
            {
                string cmd = Registro.LerTexto(Registry.Users, p.Sid + "_Classes\\exefile\\shell\\open\\command", "");
                if (cmd.Length > 0) l.Add("Associação de .exe sobrescrita no perfil de " + p.Nome + ": " + cmd);
            }

            // Image File Execution Options: "Debugger" desvia a execução de um programa
            foreach (string baseIfeo in new string[] {
                "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Image File Execution Options",
                "SOFTWARE\\Wow6432Node\\Microsoft\\Windows NT\\CurrentVersion\\Image File Execution Options" })
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(baseIfeo, false))
                    {
                        if (k == null) continue;
                        foreach (string exe in k.GetSubKeyNames())
                        {
                            string dbg = Registro.LerTexto(Registry.LocalMachine, baseIfeo + "\\" + exe, "Debugger");
                            if (dbg.Length > 0) l.Add("IFEO: " + exe + " é desviado para \"" + dbg + "\"");
                        }
                    }
                }
                catch { }
            }

            // AppInit_DLLs: DLL carregada em todo programa com interface
            foreach (string sub in new string[] {
                "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Windows",
                "SOFTWARE\\Wow6432Node\\Microsoft\\Windows NT\\CurrentVersion\\Windows" })
            {
                string dlls = Registro.LerTexto(Registry.LocalMachine, sub, "AppInit_DLLs").Trim();
                if (dlls.Length > 0) l.Add("AppInit_DLLs preenchido (" + sub + "): " + dlls);
            }

            // Defender desligado por política (o Mofksys faz isso) e exclusões amplas
            const string pol = "SOFTWARE\\Policies\\Microsoft\\Windows Defender";
            if (Registro.LerTexto(Registry.LocalMachine, pol, "DisableAntiSpyware") == "1")
                l.Add("Windows Defender desligado por política (DisableAntiSpyware = 1)");
            if (Registro.LerTexto(Registry.LocalMachine, pol + "\\Real-Time Protection", "DisableRealtimeMonitoring") == "1")
                l.Add("Proteção em tempo real do Defender desligada por política");
            foreach (string tipo in new string[] { "Paths", "Processes", "Extensions" })
                foreach (string sub in new string[] { "SOFTWARE\\Microsoft\\Windows Defender\\Exclusions\\" + tipo, pol + "\\Exclusions\\" + tipo })
                {
                    try
                    {
                        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(sub, false))
                        {
                            if (k == null) continue;
                            foreach (string v in k.GetValueNames())
                                if (v.Length > 0 && !exclusoes.Contains(tipo + ": " + v)) exclusoes.Add(tipo + ": " + v);
                        }
                    }
                    catch { }   // no Win10+ a chave pode exigir SYSTEM
                }
            return l;
        }

        /// <summary>Caminhos fixos do iocs.txt que existem no disco agora (ex.: C:\Windows\svchost.com).</summary>
        public static List<string> IocsNoDisco(ListaPadroes iocs)
        {
            List<string> l = new List<string>();
            if (iocs == null) return l;
            foreach (string c in iocs.CaminhosVerificaveis())
            {
                try
                {
                    if (File.Exists(c)) l.Add("Arquivo: " + c);
                    else if (Directory.Exists(c)) l.Add("Pasta: " + c);
                }
                catch { }
            }
            // .com soltos na pasta do Windows (Neshta) e cópias "._cache_" na raiz dos perfis
            try { foreach (string f in Directory.GetFiles(Util.Windir, "*.com")) if (!l.Contains("Arquivo: " + f)) l.Add("Arquivo: " + f); } catch { }
            try
            {
                foreach (string t in new string[] { Path.GetTempPath(), Path.Combine(Util.Windir, "Temp") })
                {
                    foreach (string f in Directory.GetFiles(t, "hrl*.tmp")) l.Add("Arquivo: " + f);
                    foreach (string f in Directory.GetFiles(t, "~$cache1*")) l.Add("Arquivo: " + f);
                }
            }
            catch { }
            return l;
        }
    }
}
