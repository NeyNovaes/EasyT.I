// EasyT.I - AliviaPC - fase 2: pontuação de suspeita, preservação e proteção de componentes do Windows
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Pontuacao
{
    public class Pontuador
    {
        readonly Configuracao cfg;
        readonly ListaPadroes iocs, preservar;
        readonly List<KeyValuePair<string, Regex>> pastasSuspeitas = new List<KeyValuePair<string, Regex>>();
        readonly bool raizSuspeita;
        readonly Dictionary<string, ProcessoSistema> sistema = new Dictionary<string, ProcessoSistema>(StringComparer.OrdinalIgnoreCase);
        readonly int meuPid = Process.GetCurrentProcess().Id;
        readonly bool iocsComHash;

        static readonly string[] ExtensoesScript = { ".vbs", ".vbe", ".js", ".jse", ".wsf", ".hta", ".ps1", ".bat", ".cmd" };

        public Pontuador(Configuracao cfg, ListaPadroes iocs, ListaPadroes preservar)
        {
            this.cfg = cfg;
            this.iocs = iocs ?? new ListaPadroes();
            this.preservar = preservar ?? new ListaPadroes();
            foreach (string p in cfg.PastasSuspeitas)
            {
                if (p == "<RAIZ>") { raizSuspeita = true; continue; }
                string e = Util.Expandir(p);
                if (string.IsNullOrEmpty(e)) continue;
                pastasSuspeitas.Add(new KeyValuePair<string, Regex>(e, ListaPadroes.Curinga(e.TrimEnd('\\') + "\\*")));
            }
            foreach (ProcessoSistema ps in cfg.ProcessosSistema) sistema[ps.Nome] = ps;
            iocsComHash = this.iocs.TemHash;
        }

        public void Avaliar(ResultadoDiagnostico r)
        {
            // Exclusões do Defender cadastradas como conhecidas no preservar.txt ("exclusao:")
            r.ExclusoesConhecidas.Clear();
            foreach (string e in r.ExclusoesDefender)
            {
                string valor = e.Substring(e.IndexOf(": ") + 2);
                if (preservar.Bate(TipoRegra.Exclusao, valor) != null || preservar.Bate(TipoRegra.Exclusao, valor.TrimEnd('\\')) != null)
                    r.ExclusoesConhecidas.Add(e);
            }

            Dictionary<int, List<ConexaoTcp>> conexoes = new Dictionary<int, List<ConexaoTcp>>();
            foreach (ConexaoTcp c in r.Conexoes)
            {
                List<ConexaoTcp> l;
                if (!conexoes.TryGetValue(c.Pid, out l)) { l = new List<ConexaoTcp>(); conexoes[c.Pid] = l; }
                l.Add(c);
            }
            foreach (ProcessoInfo p in r.Processos)
            {
                List<ConexaoTcp> l;
                AvaliarProcesso(p, conexoes.TryGetValue(p.Pid, out l) ? l : new List<ConexaoTcp>());
            }
            foreach (ItemInicializacao i in r.Inicializacao) AvaliarItem(i);

            r.Processos.Sort(Comparar);
            r.Inicializacao.Sort(Comparar);
            int a = 0, m = 0;
            foreach (ProcessoInfo p in r.Processos) if (p.PodeAgir) { if (p.Nivel == Nivel.Alto) a++; else if (p.Nivel == Nivel.Medio) m++; }
            foreach (ItemInicializacao i in r.Inicializacao) if (i.PodeAgir) { if (i.Nivel == Nivel.Alto) a++; else if (i.Nivel == Nivel.Medio) m++; }
            Log.Info("Pontuação: " + a + " item(ns) Alto e " + m + " Médio (sem contar preservados e componentes do Windows).");
        }

        /// <summary>Ordem: maior pontuação primeiro; preservados e protegidos no fim.</summary>
        public static int Comparar(ItemAvaliado x, ItemAvaliado y)
        {
            int px = x.PodeAgir ? x.Pontos : -1, py = y.PodeAgir ? y.Pontos : -1;
            return py.CompareTo(px);
        }

        // ------------------------------------------------------------------ processos

        void AvaliarProcesso(ProcessoInfo p, List<ConexaoTcp> conexoes)
        {
            p.Pontos = 0; p.Motivos.Clear();
            if (p.Pid == meuPid) { Proteger(p, "a própria ferramenta"); Classificar(p); return; }
            if (string.IsNullOrEmpty(p.Caminho))
            {
                Proteger(p, p.Pid == 4 || p.Nome == "System" || p.Nome == "Registry" || p.Nome == "Memory Compression" || p.Nome == "Secure System"
                    ? "processo do núcleo do Windows" : "caminho indisponível: não dá para validar caminho e assinatura");
                Classificar(p);
                return;
            }

            AvaliarArquivo(p, p.Arquivo, "");
            if (p.Carga != null) AvaliarCarga(p);

            if (!p.IocBateu)
            {
                Regra r = iocs.BateComando(p.LinhaComando);
                if (r != null) Somar(p, cfg.Pesos.Ioc, "indicador na linha de comando: " + r.Descricao, true);
            }
            if (p.ModulosIoc.Count > 0)
                Somar(p, p.IocBateu ? 0 : cfg.Pesos.Ioc, "DLL suspeita carregada: " + string.Join(", ", p.ModulosIoc.ToArray()), true);

            foreach (ConexaoTcp c in conexoes)
                if (c.IocIp.Length > 0) { Somar(p, p.IocBateu ? 0 : cfg.Pesos.Ioc, "conexão com servidor de vírus " + c.Remoto + ":" + c.PortaRemota, true); break; }

            if (p.ConexoesExternas.Count > 0 && (p.Arquivo == null || p.Arquivo.Assinatura != EstadoAssinatura.Valida))
                Somar(p, cfg.Pesos.ConexaoExternaSemAssinatura, "conexão externa estabelecida sem assinatura válida: " +
                      Util.Cortar(string.Join(", ", p.ConexoesExternas.ToArray()), 120), false);

            if (p.CpuMedia >= cfg.CpuAltaPercent && p.FracaoCpuAlta >= cfg.FracaoAmostrasCpuAlta)
                Somar(p, cfg.Pesos.CpuAltaConstante, "CPU alta e constante (média " + p.CpuMedia.ToString("0.0") + "%): possível minerador", false);

            // Proteção: processo crítico no lugar certo nunca é tocado, com qualquer assinatura
            ProcessoSistema ps;
            if (sistema.TryGetValue(p.Nome, out ps) && ps.Critico && NoLugarCerto(p.Caminho, ps))
                Proteger(p, "processo crítico do Windows");
            else if (ComponenteDoWindows(p.Arquivo, p.Carga))
                Proteger(p, "componente do Windows com assinatura válida");

            VerificarPreservar(p, p.Arquivo, p.Carga, null, null);
            Classificar(p);
        }

        // ------------------------------------------------------------------ inicialização

        void AvaliarItem(ItemInicializacao i)
        {
            i.Pontos = 0; i.Motivos.Clear();
            if (i.Tipo == TipoInicializacao.Winlogon && i.Estado == "ALTERADO")
                Somar(i, cfg.Pesos.Ioc, "Winlogon " + i.Nome + " diferente do padrão", true);

            AvaliarArquivo(i, i.Arquivo, "");
            if (i.Carga != null) AvaliarCarga(i);

            if (!i.IocBateu)
            {
                Regra r = iocs.BateComando(i.Comando);
                if (r == null && i.Tipo == TipoInicializacao.Registro) r = iocs.Bate(TipoRegra.Valor, i.NomeValor);
                if (r == null && i.Tipo == TipoInicializacao.Tarefa) r = iocs.Bate(TipoRegra.Tarefa, i.Nome);
                if (r == null && i.Tipo == TipoInicializacao.Servico) r = iocs.Bate(TipoRegra.Servico, i.Nome);
                if (r != null) Somar(i, cfg.Pesos.Ioc, "indicador: " + r.Descricao, true);
            }

            if (i.Tipo == TipoInicializacao.Winlogon) Proteger(i, "Winlogon: só diagnóstico (correção pelo AntiSynaptics)");
            else if (ComponenteDoWindows(i.Arquivo, i.Carga)) Proteger(i, "componente do Windows com assinatura válida");
            else if (i.Tipo == TipoInicializacao.Servico && Microsoft(i.Carga ?? i.Arquivo)) Proteger(i, "serviço assinado pela Microsoft");
            else if (i.Tipo == TipoInicializacao.Tarefa && string.IsNullOrEmpty(i.Alvo) && i.Nome.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase))
                Proteger(i, "tarefa COM do Windows (sem arquivo para avaliar)");

            string valor = i.Tipo == TipoInicializacao.Registro ? i.NomeValor : null;
            VerificarPreservar(i, i.Arquivo, i.Carga, i.Tipo, i.Tipo == TipoInicializacao.Registro ? valor : i.Nome);
            Classificar(i);
        }

        // ------------------------------------------------------------------ critérios comuns

        void AvaliarArquivo(ItemAvaliado it, InfoArquivo a, string prefixo)
        {
            if (a == null) return;
            if (!a.Existe)
            {
                Somar(it, cfg.Pesos.AlvoInexistente, prefixo + "arquivo não existe (só informativo)", false);
                Regra ri = iocs.BateArquivo(a.Caminho);
                if (ri != null) Somar(it, cfg.Pesos.Ioc, prefixo + "indicador: " + ri.Descricao, true);
                return;
            }
            bool script = Array.IndexOf(ExtensoesScript, Path.GetExtension(a.Caminho).ToLowerInvariant()) >= 0;
            if (script && it is ItemInicializacao && prefixo.Length == 0)
                Somar(it, cfg.Pesos.ScriptViaHospedeiro, "a inicialização executa um script", false);
            // Script não tem assinatura digital na prática: só executáveis entram nos critérios de assinatura
            if (EhExecutavel(a.Caminho))
            switch (a.Assinatura)
            {
                case EstadoAssinatura.SemAssinatura: Somar(it, cfg.Pesos.SemAssinatura, prefixo + "sem assinatura digital", false); break;
                case EstadoAssinatura.Invalida: Somar(it, cfg.Pesos.AssinaturaInvalida, prefixo + "assinatura INVÁLIDA (" + a.CodigoAssinatura + ")", false); break;
                case EstadoAssinatura.NaoVerificavel: Somar(it, cfg.Pesos.AssinaturaNaoVerificavel, prefixo + "assinatura não verificável neste Windows (" + a.CodigoAssinatura + ")", false); break;
            }
            string pasta = PastaSuspeita(a.Caminho);
            if (pasta != null && !(cfg.IgnorarLocalSeAssinaturaValida && a.Assinatura == EstadoAssinatura.Valida))
                Somar(it, cfg.Pesos.LocalSuspeito, prefixo + "executa de pasta suspeita (" + pasta + ")", false);

            string nomeSis = NomeDeSistemaForaDoLugar(a.Caminho);
            if (nomeSis != null) Somar(it, cfg.Pesos.NomeDeSistemaForaDoLugar, prefixo + nomeSis, false);

            Regra r = iocs.BateArquivo(a.Caminho);
            if (r != null) Somar(it, cfg.Pesos.Ioc, prefixo + "indicador: " + r.Descricao, true);
            else if (iocsComHash)
            {
                Regra rh = iocs.Bate(TipoRegra.Sha256, Diagnostico.Arquivos.Sha256(a));
                if (rh != null) Somar(it, cfg.Pesos.Ioc, prefixo + "hash conhecido de vírus: " + rh.Descricao, true);
            }

            if (a.Empresa.Length == 0 && a.Descricao.Length == 0 && EhExecutavel(a.Caminho))
                Somar(it, cfg.Pesos.SemEmpresaDescricao, prefixo + "sem empresa e sem descrição", false);

            if ((a.Oculto || a.Sistema) && !Util.DentroDe(a.Caminho, Util.Windir))
                Somar(it, cfg.Pesos.OcultoOuSistemaForaDoWindows, prefixo + "arquivo " + (a.Oculto ? "oculto" : "de sistema") + " fora do Windows", false);
        }

        void AvaliarCarga(ItemAvaliado it)
        {
            InfoArquivo c = it.Carga;
            AvaliarArquivo(it, c, "carga (" + Util.NomeArquivo(c.Caminho) + "): ");
            string ext = Path.GetExtension(c.Caminho).ToLowerInvariant();
            bool script = Array.IndexOf(ExtensoesScript, ext) >= 0;
            // Hospedeiro (wscript, mshta, rundll32...) na inicialização ou rodando algo de pasta suspeita
            if (it is ItemInicializacao || PastaSuspeita(c.Caminho) != null)
                Somar(it, cfg.Pesos.ScriptViaHospedeiro, (script ? "script" : "arquivo") + " executado por hospedeiro do Windows: " + c.Caminho, false);
        }

        static bool EhExecutavel(string c)
        {
            string e = Path.GetExtension(c ?? "").ToLowerInvariant();
            return e == ".exe" || e == ".dll" || e == ".scr" || e == ".com" || e == ".sys" || e == ".cpl" || e == ".ocx";
        }

        string PastaSuspeita(string caminho)
        {
            if (string.IsNullOrEmpty(caminho)) return null;
            foreach (KeyValuePair<string, Regex> kv in pastasSuspeitas)
                if (kv.Value.IsMatch(caminho)) return kv.Key;
            if (raizSuspeita)
            {
                string d = Util.PastaDe(caminho);
                if (d.Length == 3 && d[1] == ':') return "raiz da unidade " + d;
            }
            return null;
        }

        static bool NoLugarCerto(string caminho, ProcessoSistema ps)
        {
            string pasta = Util.PastaDe(caminho);
            foreach (string l in ps.Locais)
            {
                string e = Util.Expandir(l);
                if (e != null && Util.Iguais(pasta.TrimEnd('\\'), e.TrimEnd('\\'))) return true;
            }
            return false;
        }

        /// <summary>Nome de processo do sistema fora da pasta certa, ou nome quase igual (svch0st.exe, lsas.exe).</summary>
        string NomeDeSistemaForaDoLugar(string caminho)
        {
            string nome = Util.NomeArquivo(caminho);
            ProcessoSistema ps;
            if (sistema.TryGetValue(nome, out ps))
                return NoLugarCerto(caminho, ps) ? null : "nome de processo do Windows (" + nome + ") fora do local correto";
            if (nome.Length < 7 || Util.DentroDe(caminho, Util.Windir)) return null;
            foreach (ProcessoSistema s in cfg.ProcessosSistema)
                if (s.Critico && Distancia(nome.ToLowerInvariant(), s.Nome.ToLowerInvariant()) == 1)
                    return "nome imita processo do Windows (" + nome + " ~ " + s.Nome + ")";
            return null;
        }

        static int Distancia(string a, string b)
        {
            if (Math.Abs(a.Length - b.Length) > 1) return 2;
            int[,] d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }

        /// <summary>Arquivo do Windows com assinatura válida. Se for um hospedeiro rodando outra coisa, vale a carga.</summary>
        static bool ComponenteDoWindows(InfoArquivo a, InfoArquivo carga)
        {
            if (a == null || !a.Existe || a.Assinatura != EstadoAssinatura.Valida || !Util.DentroDe(a.Caminho, Util.Windir)) return false;
            if (carga == null) return true;
            return carga.Existe && carga.Assinatura == EstadoAssinatura.Valida && Util.DentroDe(carga.Caminho, Util.Windir);
        }

        static bool Microsoft(InfoArquivo a)
        {
            return a != null && a.Assinatura == EstadoAssinatura.Valida &&
                   (a.PorCatalogo || a.Assinante.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        void VerificarPreservar(ItemAvaliado it, InfoArquivo a, InfoArquivo carga, object tipo, string nome)
        {
            Regra r = null;
            if (a != null) r = preservar.BateArquivo(a.Caminho);
            if (r == null && carga != null) r = preservar.BateArquivo(carga.Caminho);
            if (r == null && a != null && a.Assinatura == EstadoAssinatura.Valida && !a.PorCatalogo)
                r = preservar.Bate(TipoRegra.Assinante, a.Assinante);
            if (r == null && tipo != null && nome != null)
            {
                TipoInicializacao t = (TipoInicializacao)tipo;
                if (t == TipoInicializacao.Servico) r = preservar.Bate(TipoRegra.Servico, nome);
                else if (t == TipoInicializacao.Tarefa) r = preservar.Bate(TipoRegra.Tarefa, nome);
                else if (t == TipoInicializacao.Registro) r = preservar.Bate(TipoRegra.Valor, nome);
            }
            ItemInicializacao ii = it as ItemInicializacao;
            if (r == null && ii != null) r = preservar.BateComando(ii.Comando);
            ProcessoInfo pi = it as ProcessoInfo;
            if (r == null && pi != null) r = preservar.BateComando(pi.LinhaComando);
            if (r != null)
            {
                it.Preservado = true;
                it.MotivoPreservado = "preservar.txt: " + r.Descricao;
            }
        }

        static void Proteger(ItemAvaliado it, string motivo)
        {
            it.Protegido = true;
            it.MotivoProtegido = motivo;
        }

        static void Somar(ItemAvaliado it, int pontos, string motivo, bool ioc)
        {
            it.Pontos += pontos;
            it.Motivos.Add(motivo + (pontos > 0 ? " (+" + pontos + ")" : ""));
            if (ioc) it.IocBateu = true;
        }

        void Classificar(ItemAvaliado it)
        {
            it.Nivel = it.Pontos >= cfg.LimiteAlto ? Nivel.Alto : it.Pontos >= cfg.LimiteMedio ? Nivel.Medio : Nivel.Baixo;
        }
    }
}
