// EasyT.I - AliviaPC - amostragem de processos (CPU, memória, I/O) e dados de cada processo
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Threading;
using EasyTI.AliviaPC.Interop;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Processos
    {
        class Amostra
        {
            public string Nome = "";
            public long CpuInicial = -1, CpuAnterior = -1;    // em unidades de 100 ns
            public DateTime TempoInicial, TempoAnterior;
            public long IoInicial = -1, IoFinal = -1;
            public long Ram;
            public DateTime Inicio = DateTime.MinValue;
            public List<double> Cpu = new List<double>();
            public bool Vivo;
        }

        class DadosWmi
        {
            public string Caminho = "", Comando = "";
            public int Pai;
        }

        /// <summary>Amostra todos os processos por N segundos e devolve os dados de cada um.</summary>
        public static List<ProcessoInfo> Coletar(Configuracao cfg, ListaPadroes iocs, ProgressoHandler progresso, int pIni, int pFim, out Medicao medicao)
        {
            Dictionary<string, Amostra> amostras = new Dictionary<string, Amostra>();
            Dictionary<int, bool> semTotalProcessorTime = new Dictionary<int, bool>();
            int intervalo = Math.Max(250, cfg.IntervaloAmostraMs);
            int rodadas = Math.Max(2, (cfg.SegundosAmostragem * 1000) / intervalo + 1);
            int nucleos = Math.Max(1, Environment.ProcessorCount);

            long si1, sk1, su1, si2 = 0, sk2 = 0, su2 = 0;
            bool temSistema = Nativo.GetSystemTimes(out si1, out sk1, out su1);

            for (int r = 0; r < rodadas; r++)
            {
                DateTime agora = DateTime.Now;
                foreach (Amostra a in amostras.Values) a.Vivo = false;
                Process[] lista;
                try { lista = Process.GetProcesses(); }
                catch (Exception ex) { Log.Erro("Falha ao listar processos: " + ex.Message); break; }
                foreach (Process p in lista)
                {
                    try
                    {
                        int pid = p.Id;
                        if (pid == 0) continue;   // ocioso do sistema
                        DateTime inicio = DateTime.MinValue;
                        try { inicio = p.StartTime; } catch { }
                        string chave = pid + "|" + inicio.Ticks;
                        Amostra a;
                        if (!amostras.TryGetValue(chave, out a))
                        {
                            a = new Amostra();
                            a.Nome = p.ProcessName;
                            a.Inicio = inicio;
                            amostras[chave] = a;
                        }
                        a.Vivo = true;
                        try { a.Ram = p.WorkingSet64; } catch { }

                        long cpu = TempoCpu(p, pid, semTotalProcessorTime);
                        long io = BytesIo(pid);
                        if (cpu >= 0)
                        {
                            if (a.CpuInicial < 0) { a.CpuInicial = cpu; a.TempoInicial = agora; }
                            else
                            {
                                double dt = (agora - a.TempoAnterior).TotalMilliseconds * 10000.0;   // 100 ns
                                if (dt > 0) a.Cpu.Add(Math.Max(0, (cpu - a.CpuAnterior) * 100.0 / (dt * nucleos)));
                            }
                            a.CpuAnterior = cpu; a.TempoAnterior = agora;
                        }
                        if (io >= 0) { if (a.IoInicial < 0) a.IoInicial = io; a.IoFinal = io; }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
                if (progresso != null)
                    progresso(pIni + (pFim - pIni) * (r + 1) / rodadas, "Amostrando processos (" + ((r * intervalo) / 1000) + "/" + cfg.SegundosAmostragem + " s)...");
                if (r < rodadas - 1) Thread.Sleep(intervalo);
            }
            medicao = new Medicao();
            medicao.Quando = DateTime.Now;
            if (temSistema && Nativo.GetSystemTimes(out si2, out sk2, out su2))
                medicao.CpuPercent = Sistema.CpuEntre(si1, sk1, su1, si2, sk2, su2);
            Sistema.PreencherRam(medicao);

            // Dados que só o WMI dá de uma vez: caminho, linha de comando, pai
            Dictionary<int, DadosWmi> wmi = new Dictionary<int, DadosWmi>();
            try
            {
                foreach (ManagementBaseObject o in Wmi.Consultar("root\\cimv2", "SELECT ProcessId, ParentProcessId, ExecutablePath, CommandLine FROM Win32_Process", 30))
                {
                    DadosWmi d = new DadosWmi();
                    d.Caminho = Wmi.Texto(o, "ExecutablePath");
                    d.Comando = Wmi.Texto(o, "CommandLine");
                    d.Pai = (int)Wmi.Numero(o, "ParentProcessId");
                    wmi[(int)Wmi.Numero(o, "ProcessId")] = d;
                }
            }
            catch (WmiException ex) { Log.Aviso("WMI indisponível para processos (" + ex.Message + "): caminhos pela API, sem linha de comando."); }

            List<ProcessoInfo> res = new List<ProcessoInfo>();
            Dictionary<int, string> nomes = new Dictionary<int, string>();
            foreach (KeyValuePair<string, Amostra> kv in amostras)
                if (kv.Value.Vivo) nomes[int.Parse(kv.Key.Split('|')[0])] = kv.Value.Nome;

            int meuPid = Process.GetCurrentProcess().Id;
            foreach (KeyValuePair<string, Amostra> kv in amostras)
            {
                Amostra a = kv.Value;
                if (!a.Vivo) continue;
                ProcessoInfo pi = new ProcessoInfo();
                pi.Pid = int.Parse(kv.Key.Split('|')[0]);
                pi.Nome = a.Nome + (a.Nome.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "" : ".exe");
                if (pi.Pid == 4 || a.Nome == "System" || a.Nome == "Idle" || a.Nome == "Registry" || a.Nome == "Memory Compression" || a.Nome == "Secure System")
                    pi.Nome = a.Nome;
                pi.Inicio = a.Inicio;
                pi.RamBytes = a.Ram;
                if (a.IoInicial >= 0) pi.IoBytesPeriodo = a.IoFinal - a.IoInicial;
                if (a.Cpu.Count > 0)
                {
                    double soma = 0, max = 0; int altas = 0;
                    foreach (double c in a.Cpu) { soma += c; if (c > max) max = c; if (c >= cfg.CpuAltaPercent) altas++; }
                    pi.CpuMedia = soma / a.Cpu.Count;
                    pi.CpuMaxima = max;
                    pi.FracaoCpuAlta = altas / (double)a.Cpu.Count;
                }
                DadosWmi d;
                if (wmi.TryGetValue(pi.Pid, out d))
                {
                    pi.Caminho = Comandos.Normalizar(d.Caminho); pi.LinhaComando = d.Comando; pi.PaiPid = d.Pai;
                    string pn;
                    if (nomes.TryGetValue(d.Pai, out pn)) pi.PaiNome = pn;
                    else if (d.Pai > 0) pi.PaiNome = "(encerrado)";
                }
                if (string.IsNullOrEmpty(pi.Caminho)) pi.Caminho = Nativo.CaminhoDoProcesso(pi.Pid) ?? "";
                if (!string.IsNullOrEmpty(pi.Caminho))
                {
                    pi.Arquivo = Arquivos.Obter(pi.Caminho);
                    string carga = Comandos.Carga(pi.Caminho, pi.LinhaComando);
                    if (carga != null) pi.Carga = Arquivos.Obter(carga);
                }
                if (pi.Pid != meuPid) VerificarModulos(pi, iocs);
                res.Add(pi);
            }
            Log.Info("Processos: " + res.Count + " amostrados por " + cfg.SegundosAmostragem + " s.");
            return res;
        }

        static long TempoCpu(Process p, int pid, Dictionary<int, bool> semTpt)
        {
            if (!semTpt.ContainsKey(pid))
            {
                try { return p.TotalProcessorTime.Ticks; }
                catch { semTpt[pid] = true; }
            }
            // Alternativa para processos protegidos: GetProcessTimes com acesso limitado
            IntPtr h = Nativo.AbrirParaConsulta(pid);
            if (h == IntPtr.Zero) return -1;
            try
            {
                long c, s, k, u;
                return Nativo.GetProcessTimes(h, out c, out s, out k, out u) ? k + u : -1;
            }
            finally { Nativo.CloseHandle(h); }
        }

        static long BytesIo(int pid)
        {
            IntPtr h = Nativo.AbrirParaConsulta(pid);
            if (h == IntPtr.Zero) return -1;
            try
            {
                Nativo.IO_COUNTERS io;
                return Nativo.GetProcessIoCounters(h, out io) ? (long)(io.ReadTransferCount + io.WriteTransferCount) : -1;
            }
            finally { Nativo.CloseHandle(h); }
        }

        /// <summary>DLLs carregadas que batem com o iocs.txt (ex.: lpk.dll fora do System32).</summary>
        static void VerificarModulos(ProcessoInfo pi, ListaPadroes iocs)
        {
            if (iocs == null || iocs.Regras.Count == 0) return;
            try
            {
                using (Process p = Process.GetProcessById(pi.Pid))
                    foreach (ProcessModule m in p.Modules)
                    {
                        string f = m.FileName;
                        if (Util.Iguais(f, pi.Caminho)) continue;
                        Regra r = iocs.BateArquivo(f);
                        if (r != null) pi.ModulosIoc.Add(f + " [" + r.Descricao + "]");
                    }
            }
            catch { }   // processos protegidos ou de outra arquitetura
        }
    }
}
