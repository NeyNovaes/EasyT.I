// EasyT.I - AliviaPC - dados gerais do sistema, discos, antivírus e medição de desempenho
using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Threading;
using EasyTI.AliviaPC.Interop;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Sistema
    {
        public static InfoSistema Coletar()
        {
            InfoSistema s = new InfoSistema();
            s.Computador = Environment.MachineName;
            s.Usuario = Environment.UserDomainName + "\\" + Environment.UserName;
            s.Clr = Environment.Version.ToString();
            Version v = Environment.OSVersion.Version;
            s.VersaoMaior = v.Major; s.VersaoMenor = v.Minor;
            s.Versao = v.ToString();
            s.ServicePack = Environment.OSVersion.ServicePack;
            s.Arquitetura = Nativo.SistemaDe64Bits ? "64 bits" : "32 bits";
            s.Nucleos = Environment.ProcessorCount;

            foreach (ManagementBaseObject o in Wmi.Tentar("root\\cimv2", "SELECT Caption, Version, CSDVersion, LastBootUpTime FROM Win32_OperatingSystem", 20))
            {
                s.Windows = Wmi.Texto(o, "Caption");
                string csd = Wmi.Texto(o, "CSDVersion");
                if (csd.Length > 0) s.ServicePack = csd;
                s.UltimoBoot = Wmi.Data(o, "LastBootUpTime");
            }
            if (s.Windows.Length == 0)
                s.Windows = Registro.LerTexto(Registry.LocalMachine, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "ProductName");
            // Windows 11 continua com "10" no ProductName/versão: o número do build diferencia
            string build = Registro.LerTexto(Registry.LocalMachine, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "CurrentBuild");
            int nb;
            if (int.TryParse(build, out nb) && nb >= 22000 && s.Windows.IndexOf("Windows 10") >= 0)
                s.Windows = s.Windows.Replace("Windows 10", "Windows 11");
            if (build.Length > 0) s.Versao += " (build " + build + ")";

            foreach (ManagementBaseObject o in Wmi.Tentar("root\\cimv2", "SELECT Name FROM Win32_Processor", 20))
                if (s.Cpu.Length == 0) s.Cpu = Wmi.Texto(o, "Name");
            if (s.Cpu.Length == 0)
                s.Cpu = Registro.LerTexto(Registry.LocalMachine, "HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0", "ProcessorNameString").Trim();

            ulong total, livre; uint carga;
            if (Nativo.Memoria(out total, out livre, out carga)) { s.RamTotal = (long)total; s.RamLivre = (long)livre; }

            if (s.UltimoBoot != DateTime.MinValue) s.Uptime = DateTime.Now - s.UltimoBoot;
            else s.Uptime = TimeSpan.FromMilliseconds((uint)Environment.TickCount);   // volta a zero a cada 49 dias

            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    InfoUnidade u = new InfoUnidade();
                    u.Letra = d.Name.TrimEnd('\\');
                    u.Rotulo = d.VolumeLabel;
                    u.Formato = d.DriveFormat;
                    u.Total = d.TotalSize;
                    u.Livre = d.AvailableFreeSpace;
                    s.Unidades.Add(u);
                }
                catch (Exception ex) { Log.Detalhe("Unidade " + d.Name + ": " + ex.Message); }
            }

            s.PastaTempUsuario = Path.GetTempPath().TrimEnd('\\');
            bool p1, p2;
            s.TamanhoTempUsuario = Util.TamanhoPasta(s.PastaTempUsuario, 5, out p1);
            s.TamanhoTempWindows = Util.TamanhoPasta(Path.Combine(Util.Windir, "Temp"), 5, out p2);
            s.TempParcial = p1 || p2;

            if (Registro.ChaveExiste(Registry.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Component Based Servicing\\RebootPending"))
                s.ReinicioPendente.Add("atualização de componentes do Windows (CBS)");
            if (Registro.ChaveExiste(Registry.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\WindowsUpdate\\Auto Update\\RebootRequired"))
                s.ReinicioPendente.Add("Windows Update");
            object pfro = Registro.LerValor(Registry.LocalMachine, "SYSTEM\\CurrentControlSet\\Control\\Session Manager", "PendingFileRenameOperations");
            string[] ops = pfro as string[];
            if (ops != null && ops.Length > 0) s.ReinicioPendente.Add("arquivos para substituir no próximo boot (" + ops.Length / 2 + ")");
            return s;
        }

        public static List<InfoDisco> Discos()
        {
            List<InfoDisco> l = new List<InfoDisco>();
            foreach (ManagementBaseObject o in Wmi.Tentar("root\\cimv2", "SELECT Model, Size, InterfaceType, MediaType FROM Win32_DiskDrive", 20))
            {
                InfoDisco d = new InfoDisco();
                d.Modelo = Wmi.Texto(o, "Model");
                d.Tamanho = Wmi.Numero(o, "Size");
                d.Interface = Wmi.Texto(o, "InterfaceType");
                if (d.Modelo.IndexOf("SSD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    d.Modelo.IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0) d.Tipo = "SSD";
                if (Wmi.Texto(o, "MediaType").IndexOf("Removable", StringComparison.OrdinalIgnoreCase) >= 0) d.Tipo = "Removível";
                l.Add(d);
            }
            // Win8+: a API de armazenamento informa HD/SSD
            foreach (ManagementBaseObject o in Wmi.Tentar("root\\Microsoft\\Windows\\Storage", "SELECT FriendlyName, MediaType FROM MSFT_PhysicalDisk", 20))
            {
                string nome = Wmi.Texto(o, "FriendlyName");
                long mt = Wmi.Numero(o, "MediaType");
                string tipo = mt == 3 ? "HD" : mt == 4 ? "SSD" : mt == 5 ? "SCM" : null;
                if (tipo == null) continue;
                foreach (InfoDisco d in l)
                    if (nome.Length > 0 && (d.Modelo.IndexOf(nome, StringComparison.OrdinalIgnoreCase) >= 0 || nome.IndexOf(d.Modelo, StringComparison.OrdinalIgnoreCase) >= 0))
                        d.Tipo = tipo;
            }
            // SMART: nem todo controlador/driver informa (RAID, USB, máquinas virtuais)
            try
            {
                List<ManagementBaseObject> sm = Wmi.Consultar("root\\wmi", "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus", 20);
                int i = 0;
                foreach (ManagementBaseObject o in sm)
                {
                    bool ruim = false;
                    try { ruim = Convert.ToBoolean(o["PredictFailure"]); } catch { }
                    string inst = Wmi.Texto(o, "InstanceName");
                    InfoDisco alvo = null;
                    foreach (InfoDisco d in l)
                    {
                        string m = d.Modelo.Replace(" ", "_");
                        if (m.Length > 0 && inst.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0) { alvo = d; break; }
                    }
                    if (alvo == null && i < l.Count) alvo = l[i];
                    if (alvo == null) { alvo = new InfoDisco(); alvo.Modelo = inst; l.Add(alvo); }
                    alvo.Smart = ruim ? "FALHA PREVISTA" : "OK";
                    alvo.SmartRuim = ruim;
                    i++;
                }
                if (sm.Count == 0) foreach (InfoDisco d in l) d.Smart = "Não suportado";
            }
            catch (WmiException) { foreach (InfoDisco d in l) d.Smart = "Não suportado"; }
            return l;
        }

        public static List<InfoAntivirus> Antivirus(bool xp)
        {
            List<InfoAntivirus> l = new List<InfoAntivirus>();
            if (!xp)
            {
                foreach (ManagementBaseObject o in Wmi.Tentar("root\\SecurityCenter2", "SELECT displayName, productState, pathToSignedProductExe FROM AntiVirusProduct", 20))
                {
                    InfoAntivirus a = new InfoAntivirus();
                    a.Nome = Wmi.Texto(o, "displayName");
                    a.Caminho = Wmi.Texto(o, "pathToSignedProductExe");
                    long st = Wmi.Numero(o, "productState");
                    // productState: byte do meio = proteção (0x10/0x11 ligada); byte baixo = assinaturas (0x00 em dia, 0x10 desatualizadas)
                    long prot = (st >> 8) & 0xFF;
                    a.Ativo = prot == 0x10 || prot == 0x11;
                    a.Atualizado = (st & 0xFF) == 0;
                    a.Estado = (a.Ativo ? "ativo" : "desligado") + (a.Atualizado ? "" : ", definições desatualizadas") + " (0x" + st.ToString("X6") + ")";
                    l.Add(a);
                }
            }
            else
            {
                foreach (ManagementBaseObject o in Wmi.Tentar("root\\SecurityCenter", "SELECT displayName, onAccessScanningEnabled, productUptoDate FROM AntiVirusProduct", 20))
                {
                    InfoAntivirus a = new InfoAntivirus();
                    a.Nome = Wmi.Texto(o, "displayName");
                    try { a.Ativo = Convert.ToBoolean(o["onAccessScanningEnabled"]); } catch { }
                    try { a.Atualizado = Convert.ToBoolean(o["productUptoDate"]); } catch { }
                    a.Estado = (a.Ativo ? "ativo" : "desligado") + (a.Atualizado ? "" : ", definições desatualizadas");
                    l.Add(a);
                }
            }
            return l;
        }

        /// <summary>CPU total (GetSystemTimes) e RAM durante alguns segundos.</summary>
        public static Medicao Medir(int milissegundos)
        {
            Medicao m = new Medicao();
            m.Quando = DateTime.Now;
            long i1, k1, u1, i2, k2, u2;
            if (Nativo.GetSystemTimes(out i1, out k1, out u1))
            {
                Thread.Sleep(milissegundos);
                if (Nativo.GetSystemTimes(out i2, out k2, out u2))
                    m.CpuPercent = CpuEntre(i1, k1, u1, i2, k2, u2);
            }
            PreencherRam(m);
            return m;
        }

        public static double CpuEntre(long i1, long k1, long u1, long i2, long k2, long u2)
        {
            long ocioso = i2 - i1, total = (k2 - k1) + (u2 - u1);   // o tempo de kernel inclui o ocioso
            if (total <= 0) return -1;
            return Math.Max(0, Math.Min(100, (total - ocioso) * 100.0 / total));
        }

        public static void PreencherRam(Medicao m)
        {
            ulong total, livre; uint carga;
            if (Nativo.Memoria(out total, out livre, out carga) && total > 0)
            {
                m.RamLivre = (long)livre;
                m.RamUsadaPercent = (total - livre) * 100.0 / total;
            }
        }
    }
}
