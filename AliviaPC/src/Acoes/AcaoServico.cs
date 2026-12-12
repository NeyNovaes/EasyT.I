// EasyT.I - AliviaPC - serviço: muda para Manual (nunca Desativado) e para; guarda o modo e o estado originais
using System;
using System.Management;
using System.Threading;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Diagnostico;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Acoes
{
    public static class AcaoServico
    {
        public const string Tipo = "Servico";

        public static AcaoRegistrada Aplicar(ItemInicializacao i)
        {
            string modo, estado;
            LerEstado(i.Nome, out modo, out estado);
            if (!Util.Iguais(modo, "Auto")) throw new InvalidOperationException("o serviço não está mais em Automático (" + modo + ")");
            string sub = "SYSTEM\\CurrentControlSet\\Services\\" + i.Nome;
            object atrasado = Registro.LerValor(Registry.LocalMachine, sub, "DelayedAutostart");

            AcaoRegistrada a = new AcaoRegistrada();
            a.Id = RegistroDesfazer.NovoId();
            a.Tipo = Tipo;
            a.Descricao = "Serviço para Manual e parado: " + i.Nome + " (" + i.Local + ")";
            a.Alvo = i.Alvo;
            a.ChaveItem = i.Chave;
            a.Definir("Nome", i.Nome);
            a.Definir("ModoOriginal", "Automatic");
            a.Definir("DelayedAutostart", atrasado == null ? "" : Convert.ToString(atrasado));
            a.Definir("EstadoOriginal", estado);
            RegistroDesfazer.RegistrarAntes(a);

            string erro = "";
            try
            {
                MudarModo(i.Nome, "Manual", "demand");
                if (Util.Iguais(estado, "Running"))
                {
                    string aviso = Parar(i.Nome);
                    if (aviso.Length > 0) Log.Aviso("Serviço " + i.Nome + " ficou em Manual, mas não parou: " + aviso + " (vai parar no próximo reinício).");
                }
            }
            catch (Exception ex) { erro = ex.Message; }
            RegistroDesfazer.Concluir(a, erro.Length == 0, erro);
            if (erro.Length == 0) Log.Acao("Serviço " + i.Nome + " -> Manual" + (Util.Iguais(estado, "Running") ? " e parado" : "") + " (era Automático, " + estado + ").");
            else Log.Erro("Falha no serviço " + i.Nome + ": " + erro);
            return a;
        }

        public static void Desfazer(AcaoRegistrada a)
        {
            string nome = a.Obter("Nome");
            MudarModo(nome, "Automatic", "auto");
            string atrasado = a.Obter("DelayedAutostart");
            if (atrasado.Length > 0)
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\" + nome, true))
                    if (k != null) k.SetValue("DelayedAutostart", int.Parse(atrasado), RegistryValueKind.DWord);
            if (Util.Iguais(a.Obter("EstadoOriginal"), "Running"))
            {
                string modo, estado;
                LerEstado(nome, out modo, out estado);
                if (!Util.Iguais(estado, "Running"))
                {
                    uint r = Metodo(nome, "StartService");
                    if (r != 0 && r != 10) Log.Aviso("Serviço " + nome + " voltou para Automático, mas não iniciou agora (código " + r + "); inicia no próximo boot.");
                }
            }
            Log.Acao("Serviço " + nome + " restaurado para Automático" + (atrasado == "1" ? " (atrasado)" : "") + ".");
        }

        static void LerEstado(string nome, out string modo, out string estado)
        {
            modo = ""; estado = "";
            try
            {
                foreach (ManagementBaseObject o in Wmi.Consultar("root\\cimv2", "SELECT StartMode, State FROM Win32_Service WHERE Name='" + nome.Replace("'", "\\'") + "'", 20))
                { modo = Wmi.Texto(o, "StartMode"); estado = Wmi.Texto(o, "State"); }
            }
            catch (WmiException)
            {
                int start = Convert.ToInt32(Registro.LerValor(Registry.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\" + nome, "Start") ?? -1);
                modo = start == 2 ? "Auto" : start == 3 ? "Manual" : start == 4 ? "Disabled" : start.ToString();
                estado = "Desconhecido";
            }
            if (modo.Length == 0) throw new InvalidOperationException("serviço " + nome + " não encontrado");
        }

        static uint Metodo(string nome, string metodo, params object[] args)
        {
            using (ManagementObject s = new ManagementObject("Win32_Service.Name='" + nome.Replace("'", "\\'") + "'"))
                return Convert.ToUInt32(s.InvokeMethod(metodo, args));
        }

        /// <summary>WMI primeiro; se o WMI estiver quebrado, sc.exe (só o código de saída importa, não o texto).</summary>
        static void MudarModo(string nome, string modoWmi, string modoSc)
        {
            try
            {
                uint r = Metodo(nome, "ChangeStartMode", modoWmi);
                if (r == 0) return;
                Log.Detalhe("ChangeStartMode(" + modoWmi + ") = " + r + "; tentando sc.exe");
            }
            catch (Exception ex) { Log.Detalhe("WMI ChangeStartMode falhou: " + ex.Message + "; tentando sc.exe"); }
            string saida;
            int c = Util.Executar("sc.exe", "config \"" + nome + "\" start= " + modoSc, 30000, out saida);
            if (c != 0) throw new InvalidOperationException("não foi possível mudar o tipo de inicialização (sc.exe = " + c + ")");
        }

        static string Parar(string nome)
        {
            uint r;
            try { r = Metodo(nome, "StopService"); }
            catch (Exception ex)
            {
                string saida;
                int c = Util.Executar("sc.exe", "stop \"" + nome + "\"", 30000, out saida);
                return c == 0 || c == 1062 ? "" : "sc stop = " + c + " (" + ex.Message + ")";
            }
            switch (r)
            {
                case 0:
                    for (int t = 0; t < 20; t++)
                    {
                        string m, e;
                        LerEstado(nome, out m, out e);
                        if (Util.Iguais(e, "Stopped")) return "";
                        Thread.Sleep(500);
                    }
                    return "";   // continua parando em segundo plano
                case 3: return "há serviços dependentes em execução";
                case 5: return "o serviço não aceita o comando de parar";
                case 6: return "";   // já estava parado
                default: return "StopService = " + r;
            }
        }
    }
}
