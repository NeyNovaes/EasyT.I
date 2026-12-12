// EasyT.I - AliviaPC - configuração (config.xml via XmlSerializer)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace EasyTI.AliviaPC.Nucleo
{
    /// <summary>Pesos de cada critério de suspeita. Todos editáveis no config.xml.</summary>
    public class Pesos
    {
        public int SemAssinatura = 30;
        public int AssinaturaInvalida = 40;
        public int AssinaturaNaoVerificavel = 10;
        public int LocalSuspeito = 25;
        public int NomeDeSistemaForaDoLugar = 50;
        public int Ioc = 60;
        public int ConexaoExternaSemAssinatura = 25;
        public int SemEmpresaDescricao = 10;
        public int OcultoOuSistemaForaDoWindows = 15;
        public int CpuAltaConstante = 20;
        public int ScriptViaHospedeiro = 15;
        /// <summary>Só informativo: por padrão não soma pontos.</summary>
        public int AlvoInexistente = 0;
    }

    /// <summary>Nome de processo do Windows e as pastas onde ele pode estar.</summary>
    public class ProcessoSistema
    {
        [XmlAttribute] public string Nome;
        /// <summary>Crítico = nunca suspender/encerrar quando estiver no local correto.</summary>
        [XmlAttribute] public bool Critico;
        [XmlElement("Local")] public List<string> Locais = new List<string>();

        public ProcessoSistema() { }
        public ProcessoSistema(string nome, bool critico, params string[] locais)
        {
            Nome = nome; Critico = critico; Locais.AddRange(locais);
        }
    }

    [XmlRoot("AliviaPC")]
    public class Configuracao
    {
        // ---- Amostragem de processos ----
        public int SegundosAmostragem = 15;
        public int IntervaloAmostraMs = 1000;

        // ---- Classificação ----
        public int LimiteMedio = 30;
        public int LimiteAlto = 60;
        /// <summary>Uso de CPU (% do total da máquina) considerado alto.</summary>
        public double CpuAltaPercent = 20;
        /// <summary>Fração das amostras acima do limite para considerar "constante".</summary>
        public double FracaoAmostrasCpuAlta = 0.8;
        /// <summary>Não somar "local suspeito" quando a assinatura é válida (Teams, OneDrive...).</summary>
        public bool IgnorarLocalSeAssinaturaValida = true;

        // ---- Alertas ----
        public int AlertaRamTotalMinimaMB = 2048;
        public int AlertaRamLivrePercent = 15;
        public int AlertaDiscoLivrePercent = 10;
        public int AlertaDiscoLivreMB = 2048;
        public int AlertaTempMB = 1024;
        public int AlertaUptimeDias = 15;

        public Pesos Pesos = new Pesos();

        /// <summary>Pastas onde executável é suspeito. Aceita %VARIAVEIS% e curingas (*, ?).</summary>
        [XmlArrayItem("Pasta")] public List<string> PastasSuspeitas = new List<string>();
        [XmlArrayItem("Processo")] public List<ProcessoSistema> ProcessosSistema = new List<ProcessoSistema>();
        /// <summary>Executáveis que rodam scripts/DLLs de terceiros (a carga útil é avaliada).</summary>
        [XmlArrayItem("Nome")] public List<string> Hospedeiros = new List<string>();
        /// <summary>Servidores DNS públicos conhecidos (não geram alerta).</summary>
        [XmlArrayItem("Ip")] public List<string> DnsConhecidos = new List<string>();

        public static Configuracao Atual = Padrao();

        public static Configuracao Padrao()
        {
            Configuracao c = new Configuracao();
            c.CompletarListas();
            return c;
        }

        /// <summary>Listas vazias recebem os valores padrão (o XmlSerializer acrescentaria em vez de trocar).</summary>
        void CompletarListas()
        {
            if (Pesos == null) Pesos = new Pesos();
            if (PastasSuspeitas.Count == 0)
                PastasSuspeitas.AddRange(new string[] {
                    "%APPDATA%", "%LOCALAPPDATA%", "%TEMP%", "%WINDIR%\\Temp", "%PROGRAMDATA%",
                    "%SYSTEMDRIVE%\\Users\\*\\AppData", "%SYSTEMDRIVE%\\Users\\Public",
                    "%SYSTEMDRIVE%\\Documents and Settings\\*\\Application Data",
                    "%SYSTEMDRIVE%\\Documents and Settings\\*\\Dados de aplicativos",
                    "%SYSTEMDRIVE%\\Documents and Settings\\*\\Local Settings",
                    "%SYSTEMDRIVE%\\Documents and Settings\\*\\Configurações locais",
                    "%SYSTEMDRIVE%\\Documents and Settings\\All Users",
                    "%WINDIR%\\Resources", "%WINDIR%\\System",
                    "<RAIZ>" });
            if (ProcessosSistema.Count == 0)
            {
                string s32 = "%WINDIR%\\System32", wow = "%WINDIR%\\SysWOW64", win = "%WINDIR%";
                ProcessosSistema.Add(new ProcessoSistema("smss.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("csrss.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("wininit.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("winlogon.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("services.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("lsass.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("lsm.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("svchost.exe", true, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("dwm.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("explorer.exe", true, win, wow));
                ProcessosSistema.Add(new ProcessoSistema("fontdrvhost.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("sihost.exe", true, s32));
                ProcessosSistema.Add(new ProcessoSistema("spoolsv.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("taskhost.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("taskhostw.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("taskhostex.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("conhost.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("ctfmon.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("userinit.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("dllhost.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("rundll32.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("regsvr32.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("wscript.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("cscript.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("mshta.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("cmd.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("taskmgr.exe", false, s32, wow));
                ProcessosSistema.Add(new ProcessoSistema("audiodg.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("wuauclt.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("searchindexer.exe", false, s32));
                ProcessosSistema.Add(new ProcessoSistema("runtimebroker.exe", false, s32));
            }
            if (Hospedeiros.Count == 0)
                Hospedeiros.AddRange(new string[] {
                    "rundll32.exe", "regsvr32.exe", "mshta.exe", "wscript.exe", "cscript.exe",
                    "powershell.exe", "cmd.exe", "msiexec.exe" });
            if (DnsConhecidos.Count == 0)
                DnsConhecidos.AddRange(new string[] {
                    "8.8.8.8", "8.8.4.4", "1.1.1.1", "1.0.0.1", "208.67.222.222", "208.67.220.220",
                    "9.9.9.9", "149.112.112.112", "4.2.2.2", "4.2.2.1", "200.221.11.100", "200.221.11.101" });
        }

        public static Configuracao Carregar(string arquivo)
        {
            if (File.Exists(arquivo))
            {
                try
                {
                    XmlSerializer xs = new XmlSerializer(typeof(Configuracao));
                    using (FileStream fs = File.OpenRead(arquivo))
                    {
                        Configuracao c = (Configuracao)xs.Deserialize(fs);
                        c.CompletarListas();
                        Log.Info("Configuração lida de " + arquivo);
                        return c;
                    }
                }
                catch (Exception ex)
                {
                    Log.Aviso("config.xml inválido (" + Util.MensagemCompleta(ex) + "). Usando valores padrão.");
                    return Padrao();
                }
            }
            Configuracao p = Padrao();
            try { p.Salvar(arquivo); Log.Info("config.xml não existia: criado com os valores padrão."); }
            catch (Exception ex) { Log.Aviso("Não foi possível criar config.xml: " + ex.Message); }
            return p;
        }

        public void Salvar(string arquivo)
        {
            XmlSerializer xs = new XmlSerializer(typeof(Configuracao));
            XmlWriterSettings st = new XmlWriterSettings();
            st.Indent = true;
            st.Encoding = new UTF8Encoding(true);
            using (XmlWriter w = XmlWriter.Create(arquivo, st))
                xs.Serialize(w, this);
        }
    }
}
