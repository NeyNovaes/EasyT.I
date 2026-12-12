// EasyT.I - AliviaPC - modelos de dados do diagnóstico
using System;
using System.Collections.Generic;

namespace EasyTI.AliviaPC.Nucleo
{
    public delegate void ProgressoHandler(int percentual, string etapa);

    public enum EstadoAssinatura { NaoVerificada, Valida, SemAssinatura, Invalida, NaoVerificavel, ArquivoInexistente }
    public enum Nivel { Baixo, Medio, Alto }
    public enum Gravidade { Info, Aviso, Critico }
    public enum TipoInicializacao { Registro, Pasta, Servico, Tarefa, Winlogon }

    /// <summary>Dados de um arquivo em disco (cache por caminho).</summary>
    public class InfoArquivo
    {
        public string Caminho = "";
        public bool Existe;
        public EstadoAssinatura Assinatura = EstadoAssinatura.NaoVerificada;
        public string CodigoAssinatura = "";   // código do WinVerifyTrust em hexadecimal
        public string Assinante = "";
        public bool PorCatalogo;
        public string Empresa = "", Descricao = "", Versao = "";
        public bool Oculto, Sistema;
        public long Tamanho = -1;
        /// <summary>SHA-256 em hexadecimal maiúsculo; calculado só quando o iocs.txt tem regras sha256:.</summary>
        public string Sha256;

        public string TextoAssinatura
        {
            get
            {
                switch (Assinatura)
                {
                    case EstadoAssinatura.Valida: return "Válida" + (PorCatalogo ? " (catálogo)" : "");
                    case EstadoAssinatura.SemAssinatura: return "Sem assinatura";
                    case EstadoAssinatura.Invalida: return "INVÁLIDA (" + CodigoAssinatura + ")";
                    case EstadoAssinatura.NaoVerificavel: return "Não verificável (" + CodigoAssinatura + ")";
                    case EstadoAssinatura.ArquivoInexistente: return "Arquivo inexistente";
                    default: return "Não verificada";
                }
            }
        }
    }

    /// <summary>Base de tudo que recebe pontuação.</summary>
    public class ItemAvaliado
    {
        public int Pontos;
        public Nivel Nivel = Nivel.Baixo;
        public List<string> Motivos = new List<string>();
        public bool Preservado;
        public string MotivoPreservado = "";
        /// <summary>Protegido = componente do Windows; nenhuma ação é permitida.</summary>
        public bool Protegido;
        public string MotivoProtegido = "";
        public InfoArquivo Arquivo;
        /// <summary>Arquivo realmente executado quando o alvo é rundll32/mshta/wscript etc.</summary>
        public InfoArquivo Carga;
        public bool IocBateu;

        public bool PodeAgir { get { return !Preservado && !Protegido; } }

        public string TextoNivel
        {
            get
            {
                if (Preservado) return "PRESERVADO";
                if (Protegido) return "Windows";
                return Nivel == Nivel.Alto ? "Alto" : Nivel == Nivel.Medio ? "Médio" : "Baixo";
            }
        }

        public string TextoMotivos { get { return string.Join("; ", Motivos.ToArray()); } }
    }

    public class ProcessoInfo : ItemAvaliado
    {
        public int Pid;
        public string Nome = "", Caminho = "", LinhaComando = "";
        public int PaiPid;
        public string PaiNome = "";
        public DateTime Inicio = DateTime.MinValue;
        public double CpuMedia, CpuMaxima, FracaoCpuAlta;
        public long RamBytes;
        public long IoBytesPeriodo;   // leitura + escrita durante a amostragem
        public List<string> ConexoesExternas = new List<string>();
        public int Conexoes;
        public List<string> ModulosIoc = new List<string>();
        public string Usuario = "";
    }

    public class ItemInicializacao : ItemAvaliado
    {
        /// <summary>Identificador estável (tipo + local + nome) usado para ligar ao desfazer.xml.</summary>
        public string Chave = "";
        public TipoInicializacao Tipo;
        public string Nome = "", Local = "", Comando = "", Alvo = "";
        public bool AlvoExiste;
        public string Estado = "";
        public bool Habilitado = true;
        public string Detalhe = "";

        // Registro
        public string RaizRegistro = "", Subchave = "", NomeValor = "";
        // Pasta Inicializar
        public string ArquivoAtalho = "";
        // Serviço
        public string ModoInicio = "", EstadoServico = "";
        public bool InicioAtrasado;
        // Tarefa
        public string ArquivoTarefa = "";

        public string TextoTipo
        {
            get
            {
                switch (Tipo)
                {
                    case TipoInicializacao.Registro: return "Registro";
                    case TipoInicializacao.Pasta: return "Pasta Inicializar";
                    case TipoInicializacao.Servico: return "Serviço";
                    case TipoInicializacao.Tarefa: return "Tarefa agendada";
                    default: return "Winlogon";
                }
            }
        }
    }

    public class ConexaoTcp
    {
        public int Pid;
        public string Processo = "";
        public string Local = "", Remoto = "";
        public int PortaLocal, PortaRemota;
        public string Estado = "";
        public bool Externa, Estabelecida;
        public string IocIp = "";
    }

    public class InfoDisco
    {
        public string Modelo = "", Tipo = "Desconhecido", Interface = "", Smart = "Não disponível";
        public long Tamanho;
        public bool SmartRuim;
        /// <summary>Número do disco (Win32_DiskDrive.Index = MSFT_PhysicalDisk.DeviceId).</summary>
        public int Indice = -1;
        /// <summary>PNPDeviceID: a InstanceName do SMART é esse texto + "_0".</summary>
        public string Pnp = "";
        /// <summary>Saúde informada pelo Windows 8+ (cobre NVMe): Saudável, Aviso, Ruim ou vazio.</summary>
        public string Saude = "";
        public bool SaudeRuim;

        /// <summary>SMART e, quando houver, a saúde do Windows (para tela e relatório).</summary>
        public string TextoSaude
        {
            get { return "SMART: " + Smart + (Saude.Length > 0 ? " | saúde (Windows): " + Saude : ""); }
        }
    }

    public class InfoUnidade
    {
        public string Letra = "", Rotulo = "", Formato = "";
        public long Total, Livre;
        public double PercentualLivre { get { return Total > 0 ? Livre * 100.0 / Total : 0; } }
    }

    public class InfoAntivirus
    {
        public string Nome = "", Estado = "", Caminho = "";
        public bool Ativo;
        public bool Atualizado = true;
    }

    public class Alerta
    {
        public Gravidade Gravidade;
        public string Texto;
        public Alerta(Gravidade g, string t) { Gravidade = g; Texto = t; }
    }

    public class Medicao
    {
        public DateTime Quando;
        public double CpuPercent = -1;
        public double RamUsadaPercent = -1;
        public long RamLivre;
        public string Texto
        {
            get { return "CPU " + (CpuPercent < 0 ? "?" : CpuPercent.ToString("0.0") + "%") + " | RAM em uso " + (RamUsadaPercent < 0 ? "?" : RamUsadaPercent.ToString("0.0") + "%") + " (livre " + Util.Bytes(RamLivre) + ")"; }
        }
    }

    public class InfoSistema
    {
        public string Computador = "", Usuario = "", Windows = "", Versao = "", ServicePack = "", Arquitetura = "";
        public int VersaoMaior, VersaoMenor;
        public string Cpu = "";
        public int Nucleos;
        public long RamTotal, RamLivre;
        public DateTime UltimoBoot = DateTime.MinValue;
        public TimeSpan Uptime;
        public long TamanhoTempUsuario = -1, TamanhoTempWindows = -1;
        public string PastaTempUsuario = "";
        public bool TempParcial;
        public List<string> ReinicioPendente = new List<string>();
        public List<InfoUnidade> Unidades = new List<InfoUnidade>();
        public string Clr = "";
        public bool EhXp { get { return VersaoMaior == 5; } }
    }

    public class ResultadoDiagnostico
    {
        public DateTime Inicio, Fim;
        public InfoSistema Sistema = new InfoSistema();
        public List<InfoDisco> Discos = new List<InfoDisco>();
        public List<InfoAntivirus> Antivirus = new List<InfoAntivirus>();
        public List<ProcessoInfo> Processos = new List<ProcessoInfo>();
        public List<ItemInicializacao> Inicializacao = new List<ItemInicializacao>();
        public List<ConexaoTcp> Conexoes = new List<ConexaoTcp>();
        public List<string> Proxy = new List<string>();
        public List<string> Dns = new List<string>();
        public List<string> DnsSuspeitos = new List<string>();
        public List<string> HostsNaoPadrao = new List<string>();
        public string ArquivoHosts = "";
        public List<string> IocsEmDisco = new List<string>();
        public List<string> Sequestros = new List<string>();
        public List<string> ExclusoesDefender = new List<string>();
        /// <summary>Exclusões que batem com "exclusao:" no preservar.txt (não geram alerta).</summary>
        public List<string> ExclusoesConhecidas = new List<string>();
        /// <summary>Cliente escolhido (lista clientes\&lt;nome&gt;.txt somada ao preservar.txt).</summary>
        public string Cliente = "";
        public List<Alerta> Alertas = new List<Alerta>();
        public Medicao Antes;
        public bool WmiFalhou;
    }
}
