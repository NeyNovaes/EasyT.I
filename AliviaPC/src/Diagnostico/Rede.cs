// EasyT.I - AliviaPC - conexões TCP por processo, proxy, DNS e arquivo hosts
using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using EasyTI.AliviaPC.Interop;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Rede
    {
        const int AF_INET = 2, AF_INET6 = 23, TCP_TABLE_OWNER_PID_ALL = 5;

        static readonly string[] Estados = { "?", "Fechada", "Escutando", "SYN enviado", "SYN recebido", "Estabelecida",
            "FIN_WAIT1", "FIN_WAIT2", "CLOSE_WAIT", "Fechando", "LAST_ACK", "TIME_WAIT", "Removendo" };

        public static List<ConexaoTcp> Conexoes(ListaPadroes iocs)
        {
            List<ConexaoTcp> l = new List<ConexaoTcp>();
            Ler(l, AF_INET);
            Ler(l, AF_INET6);
            foreach (ConexaoTcp c in l)
            {
                Regra r = iocs != null ? iocs.Bate(TipoRegra.Ip, c.Remoto) : null;
                if (r != null) c.IocIp = r.Descricao;
            }
            return l;
        }

        static void Ler(List<ConexaoTcp> l, int familia)
        {
            int tam = 0;
            IntPtr buf = IntPtr.Zero;
            try
            {
                Nativo.GetExtendedTcpTable(IntPtr.Zero, ref tam, true, familia, TCP_TABLE_OWNER_PID_ALL, 0);
                for (int tentativa = 0; tentativa < 3; tentativa++)
                {
                    tam += 4096;
                    buf = Marshal.AllocHGlobal(tam);
                    uint r = Nativo.GetExtendedTcpTable(buf, ref tam, true, familia, TCP_TABLE_OWNER_PID_ALL, 0);
                    if (r == 0) break;
                    Marshal.FreeHGlobal(buf); buf = IntPtr.Zero;
                    if (r != 122) { Log.Detalhe("GetExtendedTcpTable(" + familia + ") = " + r); return; }   // 122 = buffer pequeno
                }
                if (buf == IntPtr.Zero) return;
                int n = Marshal.ReadInt32(buf);
                long p = buf.ToInt64() + 4;
                for (int i = 0; i < n; i++)
                {
                    ConexaoTcp c = new ConexaoTcp();
                    int estado;
                    if (familia == AF_INET)
                    {
                        IntPtr row = new IntPtr(p + i * 24L);
                        estado = Marshal.ReadInt32(row, 0);
                        c.Local = new IPAddress((long)(uint)Marshal.ReadInt32(row, 4)).ToString();
                        c.PortaLocal = Porta(Marshal.ReadInt32(row, 8));
                        c.Remoto = new IPAddress((long)(uint)Marshal.ReadInt32(row, 12)).ToString();
                        c.PortaRemota = Porta(Marshal.ReadInt32(row, 16));
                        c.Pid = Marshal.ReadInt32(row, 20);
                    }
                    else
                    {
                        IntPtr row = new IntPtr(p + i * 56L);
                        byte[] a = new byte[16];
                        Marshal.Copy(row, a, 0, 16);
                        c.Local = new IPAddress(a).ToString();
                        c.PortaLocal = Porta(Marshal.ReadInt32(row, 20));
                        Marshal.Copy(new IntPtr(row.ToInt64() + 24), a, 0, 16);
                        c.Remoto = new IPAddress(a).ToString();
                        c.PortaRemota = Porta(Marshal.ReadInt32(row, 44));
                        estado = Marshal.ReadInt32(row, 48);
                        c.Pid = Marshal.ReadInt32(row, 52);
                    }
                    c.Estado = estado >= 0 && estado < Estados.Length ? Estados[estado] : estado.ToString();
                    c.Estabelecida = estado == 5;
                    c.Externa = EnderecoExterno(c.Remoto);
                    l.Add(c);
                }
            }
            catch (Exception ex) { Log.Detalhe("Tabela TCP (" + familia + "): " + ex.Message); }
            finally { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); }
        }

        static int Porta(int v) { return ((v & 0xFF) << 8) | ((v >> 8) & 0xFF); }

        /// <summary>Endereço público na internet (não local, não rede privada).</summary>
        public static bool EnderecoExterno(string ip)
        {
            IPAddress a;
            if (string.IsNullOrEmpty(ip) || !IPAddress.TryParse(ip, out a)) return false;
            if (IPAddress.IsLoopback(a) || a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any) || a.Equals(IPAddress.IPv6None)) return false;
            byte[] b = a.GetAddressBytes();
            if (b.Length == 4)
            {
                if (b[0] == 10 || b[0] == 127 || b[0] == 0) return false;
                if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
                if (b[0] == 192 && b[1] == 168) return false;
                if (b[0] == 169 && b[1] == 254) return false;
                if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return false;   // CGNAT da operadora
                if (b[0] >= 224) return false;
                return true;
            }
            if (a.IsIPv6LinkLocal || a.IsIPv6SiteLocal || a.IsIPv6Multicast) return false;
            if ((b[0] & 0xFE) == 0xFC) return false;   // fc00::/7 (ULA)
            if (ip.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase))
                return EnderecoExterno(ip.Substring(7));
            return true;
        }

        public static List<string> Proxy()
        {
            List<string> l = new List<string>();
            const string sub = "Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings";
            foreach (PerfilUsuario p in Registro.Perfis())
            {
                string k = p.Sid + "\\" + sub;
                object en = Registro.LerValor(Registry.Users, k, "ProxyEnable");
                string srv = Registro.LerTexto(Registry.Users, k, "ProxyServer");
                string pac = Registro.LerTexto(Registry.Users, k, "AutoConfigURL");
                bool ligado = false;
                try { ligado = en != null && Convert.ToInt32(en) != 0; } catch { }
                if (ligado && srv.Length > 0) l.Add(p.Nome + ": proxy " + srv);
                if (pac.Length > 0) l.Add(p.Nome + ": script de configuração automática (PAC) " + pac);
            }
            string pol = Registro.LerTexto(Registry.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\CurrentVersion\\Internet Settings", "ProxySettingsPerUser");
            if (pol == "0") l.Add("Política de máquina força o mesmo proxy para todos os usuários");
            return l;
        }

        public static List<string> Dns(List<string> suspeitos)
        {
            List<string> l = new List<string>();
            foreach (ManagementBaseObject o in Wmi.Tentar("root\\cimv2", "SELECT Description, DNSServerSearchOrder, DHCPEnabled FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = TRUE", 20))
            {
                string[] srv = null;
                try { srv = o["DNSServerSearchOrder"] as string[]; } catch { }
                if (srv == null || srv.Length == 0) continue;
                bool dhcp = false;
                try { dhcp = Convert.ToBoolean(o["DHCPEnabled"]); } catch { }
                l.Add(Wmi.Texto(o, "Description") + ": " + string.Join(", ", srv) + (dhcp ? " (DHCP)" : " (fixo)"));
                foreach (string s in srv)
                {
                    if (!EnderecoExterno(s)) continue;
                    bool conhecido = false;
                    foreach (string k in Configuracao.Atual.DnsConhecidos) if (k == s) conhecido = true;
                    if (!conhecido && !suspeitos.Contains(s)) suspeitos.Add(s);
                }
            }
            return l;
        }

        /// <summary>Linhas do hosts além de localhost. O caminho do hosts também pode ter sido desviado no registro.</summary>
        public static List<string> Hosts(out string arquivo)
        {
            List<string> l = new List<string>();
            string pasta = Registro.LerTexto(Registry.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters", "DataBasePath");
            string padrao = Path.Combine(Util.System32, "drivers\\etc");
            pasta = string.IsNullOrEmpty(pasta) ? padrao : (Util.Expandir(pasta) ?? pasta);
            if (!Util.Iguais(pasta.TrimEnd('\\'), padrao))
                l.Add("ATENÇÃO: pasta do hosts desviada no registro para " + pasta);
            arquivo = Path.Combine(pasta, "hosts");
            try
            {
                if (!File.Exists(arquivo)) return l;
                foreach (string bruta in Util.LerTexto(arquivo).Replace("\r", "").Split('\n'))
                {
                    string s = bruta.Trim();
                    int h = s.IndexOf('#');
                    if (h >= 0) s = s.Substring(0, h).Trim();
                    if (s.Length == 0) continue;
                    string[] p = s.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length >= 2 && (p[0] == "127.0.0.1" || p[0] == "::1") && Util.Iguais(p[1], "localhost") && p.Length == 2) continue;
                    l.Add(s);
                }
            }
            catch (Exception ex) { l.Add("Não foi possível ler o hosts: " + ex.Message); }
            return l;
        }
    }
}
