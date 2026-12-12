// EasyT.I - AliviaPC - suspender/retomar processo (NtSuspendProcess) e encerrar (só com dupla confirmação na janela)
using System;
using System.Diagnostics;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Diagnostico;
using EasyTI.AliviaPC.Interop;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Acoes
{
    public static class AcaoProcesso
    {
        public const string TipoSuspender = "SuspenderProcesso";
        public const string TipoEncerrar = "EncerrarProcesso";

        /// <summary>Confere se o PID ainda é o mesmo processo (mesmo início e mesmo caminho): PIDs são reaproveitados.</summary>
        static bool MesmoProcesso(int pid, long inicioTicks, string caminho, out string motivo)
        {
            motivo = "";
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    long t = 0;
                    try { t = p.StartTime.Ticks; } catch { }
                    if (inicioTicks != 0 && t != 0 && t != inicioTicks) { motivo = "o PID " + pid + " agora é outro processo"; return false; }
                }
            }
            catch (ArgumentException) { motivo = "o processo " + pid + " não existe mais"; return false; }
            string atual = Comandos.Normalizar(Nativo.CaminhoDoProcesso(pid) ?? "");
            if (atual.Length > 0 && !Util.Iguais(atual, caminho)) { motivo = "o PID " + pid + " agora aponta para " + atual; return false; }
            return true;
        }

        public static AcaoRegistrada Suspender(ProcessoInfo p)
        {
            AcaoRegistrada a = Nova(p, TipoSuspender, "Suspender " + p.Nome + " (PID " + p.Pid + ")");
            string motivo;
            if (!MesmoProcesso(p.Pid, p.Inicio.Ticks, p.Caminho, out motivo)) throw new InvalidOperationException(motivo);
            RegistroDesfazer.RegistrarAntes(a);
            int st = Chamar(p.Pid, true);
            bool ok = st == 0;
            RegistroDesfazer.Concluir(a, ok, ok ? "" : "NtSuspendProcess = 0x" + st.ToString("X8"));
            if (ok) Log.Acao("Processo suspenso: " + p.Nome + " (PID " + p.Pid + ") " + p.Caminho);
            else Log.Erro("Falha ao suspender " + p.Nome + ": " + a.Erro);
            return a;
        }

        public static AcaoRegistrada Encerrar(ProcessoInfo p)
        {
            AcaoRegistrada a = Nova(p, TipoEncerrar, "Encerrar " + p.Nome + " (PID " + p.Pid + ")");
            a.Reversivel = false;   // "Desfazer tudo" não reabre; só o desfazer individual, explícito
            string motivo;
            if (!MesmoProcesso(p.Pid, p.Inicio.Ticks, p.Caminho, out motivo)) throw new InvalidOperationException(motivo);
            RegistroDesfazer.RegistrarAntes(a);
            string erro = "";
            try
            {
                using (Process pr = Process.GetProcessById(p.Pid))
                {
                    pr.Kill();
                    pr.WaitForExit(5000);
                }
            }
            catch (Exception ex) { erro = ex.Message; }
            RegistroDesfazer.Concluir(a, erro.Length == 0, erro);
            if (erro.Length == 0) Log.Acao("Processo ENCERRADO: " + p.Nome + " (PID " + p.Pid + "). Para reabrir: " + p.LinhaComando);
            else Log.Erro("Falha ao encerrar " + p.Nome + ": " + erro);
            return a;
        }

        static AcaoRegistrada Nova(ProcessoInfo p, string tipo, string desc)
        {
            AcaoRegistrada a = new AcaoRegistrada();
            a.Id = RegistroDesfazer.NovoId();
            a.Tipo = tipo;
            a.Descricao = desc;
            a.Alvo = p.Caminho;
            a.ChaveItem = "PROC|" + p.Pid + "|" + p.Inicio.Ticks;
            a.Definir("Pid", p.Pid.ToString());
            a.Definir("Inicio", p.Inicio.Ticks.ToString());
            a.Definir("Nome", p.Nome);
            a.Definir("Caminho", p.Caminho);
            a.Definir("LinhaComando", p.LinhaComando);
            return a;
        }

        public static void Desfazer(AcaoRegistrada a, bool explicito)
        {
            int pid = int.Parse(a.Obter("Pid"));
            long ini = 0;
            long.TryParse(a.Obter("Inicio"), out ini);
            if (a.Tipo == TipoEncerrar)
            {
                if (!explicito) throw new InvalidOperationException("encerramento não é desfeito em lote; reabra pelo item específico");
                string cmd = a.Obter("LinhaComando");
                string exe = a.Obter("Caminho");
                string args = "";
                if (cmd.Length > 0)
                {
                    int pos = cmd.IndexOf(Util.NomeArquivo(exe), StringComparison.OrdinalIgnoreCase);
                    if (pos >= 0) args = cmd.Substring(pos + Util.NomeArquivo(exe).Length).TrimStart('"').Trim();
                }
                Process.Start(new ProcessStartInfo(exe, args));
                Log.Acao("Processo reaberto (como administrador): " + exe + " " + args);
                return;
            }
            string motivo;
            if (!MesmoProcesso(pid, ini, a.Obter("Caminho"), out motivo))
            {
                Log.Info("Nada a retomar: " + motivo + ".");
                return;   // processo já acabou: estado original (não suspenso) não existe mais
            }
            int st = Chamar(pid, false);
            if (st != 0) throw new InvalidOperationException("NtResumeProcess = 0x" + st.ToString("X8"));
            Log.Acao("Processo retomado: " + a.Obter("Nome") + " (PID " + pid + ")");
        }

        static int Chamar(int pid, bool suspender)
        {
            IntPtr h = Nativo.OpenProcess(Nativo.PROCESS_SUSPEND_RESUME, false, pid);
            if (h == IntPtr.Zero) return System.Runtime.InteropServices.Marshal.GetLastWin32Error() | unchecked((int)0x80070000);
            try { return suspender ? Nativo.NtSuspendProcess(h) : Nativo.NtResumeProcess(h); }
            finally { Nativo.CloseHandle(h); }
        }
    }
}
