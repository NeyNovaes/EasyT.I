// EasyT.I - AliviaPC - desfazer.xml: cada ação é gravada ANTES de ser executada
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Desfazer
{
    public enum EstadoAcao { Pendente, Aplicada, Falhou, Desfeita, FalhaAoDesfazer }

    public class Campo
    {
        [XmlAttribute] public string Nome;
        [XmlText] public string Valor;
        public Campo() { }
        public Campo(string n, string v) { Nome = n; Valor = v; }
    }

    public class AcaoRegistrada
    {
        [XmlAttribute] public string Id;
        /// <summary>SuspenderProcesso, EncerrarProcesso, ValorRegistro, AtalhoInicializar, Servico, Tarefa.</summary>
        [XmlAttribute] public string Tipo;
        public EstadoAcao Estado = EstadoAcao.Pendente;
        public string Descricao = "";
        public string Alvo = "";
        /// <summary>Chave do item de inicialização (liga a ação ao item do diagnóstico).</summary>
        public string ChaveItem = "";
        public bool Reversivel = true;
        public string Criada = "", Aplicada = "", Desfeita = "";
        public string Erro = "";
        [XmlArrayItem("Campo")] public List<Campo> Original = new List<Campo>();

        public string Obter(string nome)
        {
            foreach (Campo c in Original) if (c.Nome == nome) return c.Valor ?? "";
            return "";
        }

        public void Definir(string nome, string valor)
        {
            foreach (Campo c in Original) if (c.Nome == nome) { c.Valor = valor ?? ""; return; }
            Original.Add(new Campo(nome, valor ?? ""));
        }

        public string TextoEstado
        {
            get
            {
                switch (Estado)
                {
                    case EstadoAcao.Pendente: return "Pendente";
                    case EstadoAcao.Aplicada: return Reversivel ? "Aplicada" : "Aplicada (irreversível)";
                    case EstadoAcao.Falhou: return "Falhou";
                    case EstadoAcao.Desfeita: return "Desfeita";
                    default: return "Falha ao desfazer";
                }
            }
        }
    }

    [XmlRoot("Desfazer")]
    public class ArquivoDesfazer
    {
        [XmlAttribute] public string Versao = "1";
        public string Maquina = Environment.MachineName;
        /// <summary>CPU/RAM medidas antes da primeira ação ainda ativa (para o antes/depois do relatório).</summary>
        public Medicao MedicaoAntes;
        [XmlArrayItem("Acao")] public List<AcaoRegistrada> Acoes = new List<AcaoRegistrada>();
    }

    /// <summary>Acesso ao desfazer.xml (thread-safe). Grava uma cópia .bak antes de cada atualização.</summary>
    public static class RegistroDesfazer
    {
        static readonly object trava = new object();
        static ArquivoDesfazer dados;
        static int contador;

        public static ArquivoDesfazer Dados
        {
            get { lock (trava) { if (dados == null) dados = Ler(); return dados; } }
        }

        public static void Recarregar() { lock (trava) dados = Ler(); }

        static ArquivoDesfazer Ler()
        {
            string arq = Caminhos.ArquivoDesfazer;
            if (!File.Exists(arq)) return new ArquivoDesfazer();
            try
            {
                XmlSerializer xs = new XmlSerializer(typeof(ArquivoDesfazer));
                using (FileStream fs = File.OpenRead(arq))
                    return (ArquivoDesfazer)xs.Deserialize(fs);
            }
            catch (Exception ex)
            {
                // Nunca seguir sem o histórico: tenta a cópia de segurança
                Log.Erro("desfazer.xml ilegível (" + Util.MensagemCompleta(ex) + "). Tentando desfazer.xml.bak.");
                try
                {
                    XmlSerializer xs = new XmlSerializer(typeof(ArquivoDesfazer));
                    using (FileStream fs = File.OpenRead(arq + ".bak"))
                        return (ArquivoDesfazer)xs.Deserialize(fs);
                }
                catch
                {
                    throw new InvalidOperationException("desfazer.xml e desfazer.xml.bak ilegíveis em " + Caminhos.PastaDados +
                        ". Nenhuma ação será aplicada até que isso seja resolvido (os backups do registro continuam em HKLM\\" + Caminhos.ChaveBackup + ").");
                }
            }
        }

        public static void Salvar()
        {
            lock (trava)
            {
                if (dados == null) return;
                Directory.CreateDirectory(Caminhos.PastaDados);
                string arq = Caminhos.ArquivoDesfazer, novo = arq + ".novo";
                XmlSerializer xs = new XmlSerializer(typeof(ArquivoDesfazer));
                XmlWriterSettings st = new XmlWriterSettings();
                st.Indent = true;
                st.Encoding = new UTF8Encoding(true);
                using (XmlWriter w = XmlWriter.Create(novo, st)) xs.Serialize(w, dados);
                if (File.Exists(arq)) File.Copy(arq, arq + ".bak", true);
                File.Copy(novo, arq, true);
            }
        }

        public static string NovoId()
        {
            lock (trava)
            {
                contador++;
                return DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + contador.ToString("000");
            }
        }

        public static string Agora() { return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"); }

        /// <summary>Registra a ação como Pendente e grava o arquivo ANTES de mexer na máquina.</summary>
        public static void RegistrarAntes(AcaoRegistrada a)
        {
            lock (trava)
            {
                a.Criada = Agora();
                a.Estado = EstadoAcao.Pendente;
                Dados.Acoes.Add(a);
                Salvar();
            }
            Log.Detalhe("desfazer.xml: ação " + a.Id + " registrada (" + a.Tipo + ") antes de executar.");
        }

        public static void Concluir(AcaoRegistrada a, bool ok, string erro)
        {
            lock (trava)
            {
                a.Estado = ok ? EstadoAcao.Aplicada : EstadoAcao.Falhou;
                a.Aplicada = Agora();
                a.Erro = erro ?? "";
                Salvar();
            }
        }

        public static void ConcluirDesfazer(AcaoRegistrada a, bool ok, string erro)
        {
            lock (trava)
            {
                a.Estado = ok ? EstadoAcao.Desfeita : EstadoAcao.FalhaAoDesfazer;
                a.Desfeita = Agora();
                a.Erro = erro ?? "";
                if (ok && AtivasReversiveis().Count == 0) dados.MedicaoAntes = null;
                Salvar();
            }
        }

        /// <summary>Ações aplicadas (e as que falharam ao desfazer), da mais nova para a mais antiga.</summary>
        public static List<AcaoRegistrada> AtivasReversiveis()
        {
            List<AcaoRegistrada> l = new List<AcaoRegistrada>();
            lock (trava)
                foreach (AcaoRegistrada a in Dados.Acoes)
                    if (a.Reversivel && (a.Estado == EstadoAcao.Aplicada || a.Estado == EstadoAcao.FalhaAoDesfazer || a.Estado == EstadoAcao.Pendente))
                        l.Add(a);
            l.Reverse();
            return l;
        }

        public static AcaoRegistrada AtivaParaItem(string chave)
        {
            if (string.IsNullOrEmpty(chave)) return null;
            lock (trava)
                foreach (AcaoRegistrada a in Dados.Acoes)
                    if (a.ChaveItem == chave && a.Estado == EstadoAcao.Aplicada) return a;
            return null;
        }

        public static AcaoRegistrada PorId(string id)
        {
            lock (trava)
                foreach (AcaoRegistrada a in Dados.Acoes) if (a.Id == id) return a;
            return null;
        }

        public static void GuardarMedicaoAntes(Medicao m)
        {
            lock (trava)
            {
                if (m == null || Dados.MedicaoAntes != null) return;
                Dados.MedicaoAntes = m;
                Salvar();
            }
        }
    }
}
