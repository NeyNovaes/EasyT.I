// EasyT.I - AliviaPC - fase 4: relatório (resumo, alertas, suspeitos, ações e antes/depois)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Nucleo;
using EasyTI.AliviaPC.Pontuacao;

namespace EasyTI.AliviaPC.Relatorio
{
    public static class GeradorRelatorio
    {
        /// <summary>Gera TXT e HTML em relatorios\. Devolve o caminho do HTML.</summary>
        public static string Gerar(ResultadoDiagnostico r, Medicao depois, DateTime inicioSessao, out string arquivoTxt)
        {
            Directory.CreateDirectory(Caminhos.PastaRelatorios);
            string nome = "AliviaPC_" + (r.Cliente.Length > 0 ? Limpar(r.Cliente) + "_" : "") + Limpar(r.Sistema.Computador) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            arquivoTxt = Path.Combine(Caminhos.PastaRelatorios, nome + ".txt");
            string html = Path.Combine(Caminhos.PastaRelatorios, nome + ".html");
            EscritorTxt t = new EscritorTxt();
            EscritorHtml h = new EscritorHtml();
            Montar(t, r, depois, inicioSessao);
            Montar(h, r, depois, inicioSessao);
            File.WriteAllText(arquivoTxt, t.Texto, new UTF8Encoding(true));
            File.WriteAllText(html, h.Texto, new UTF8Encoding(true));
            Log.Info("Relatórios gravados: " + arquivoTxt + " e " + html);
            return html;
        }

        static string Limpar(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s ?? "") sb.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
            return sb.Length > 0 ? sb.ToString() : "PC";
        }

        static string TextoAssinatura(InfoArquivo a)
        {
            if (a == null) return "";
            return a.TextoAssinatura + (a.Assinante.Length > 0 ? " - " + a.Assinante : "");
        }

        static KeyValuePair<string, string> P(string k, string v) { return new KeyValuePair<string, string>(k, v ?? ""); }

        static void Montar(Escritor e, ResultadoDiagnostico r, Medicao depois, DateTime inicioSessao)
        {
            InfoSistema s = r.Sistema;
            e.Inicio(Caminhos.TituloJanela + " - Relatório de atendimento",
                     s.Computador + " | " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + " | diagnóstico em " + Util.Duracao(r.Fim - r.Inicio) + " | versão " + Program.Versao);

            // ---- Resumo da máquina ----
            e.Secao("Resumo da máquina");
            List<KeyValuePair<string, string>> pares = new List<KeyValuePair<string, string>>();
            if (r.Cliente.Length > 0) pares.Add(P("Cliente", r.Cliente + " (lista clientes\\" + r.Cliente + ".txt)"));
            pares.Add(P("Computador / usuário", s.Computador + " / " + s.Usuario));
            pares.Add(P("Windows", (s.Windows + " " + s.ServicePack).Trim() + " | " + s.Arquitetura + " | versão " + s.Versao));
            pares.Add(P("Processador", s.Cpu + " (" + s.Nucleos + " núcleos lógicos)"));
            pares.Add(P("Memória RAM", Util.Bytes(s.RamTotal) + " total, " + Util.Bytes(s.RamLivre) + " livre"));
            pares.Add(P("Ligada há", Util.Duracao(s.Uptime) + (s.UltimoBoot != DateTime.MinValue ? " (desde " + s.UltimoBoot.ToString("dd/MM/yyyy HH:mm") + ")" : "")));
            pares.Add(P("Reinicialização pendente", s.ReinicioPendente.Count == 0 ? "não" : string.Join("; ", s.ReinicioPendente.ToArray())));
            foreach (InfoUnidade u in s.Unidades)
                pares.Add(P("Unidade " + u.Letra.TrimEnd(':'), Util.Bytes(u.Livre) + " livre de " + Util.Bytes(u.Total) + " (" + u.PercentualLivre.ToString("0") + "% livre, " + u.Formato + ")"));
            foreach (InfoDisco d in r.Discos)
                pares.Add(P("Disco " + d.Modelo, d.Tipo + (d.Interface.Length > 0 ? " " + d.Interface : "") + (d.Tamanho > 0 ? ", " + Util.Bytes(d.Tamanho) : "") + " | " + d.TextoSaude));
            pares.Add(P("Temp do usuário", (s.TamanhoTempUsuario < 0 ? "?" : Util.Bytes(s.TamanhoTempUsuario)) + " - " + s.PastaTempUsuario));
            pares.Add(P("Temp do Windows", s.TamanhoTempWindows < 0 ? "?" : Util.Bytes(s.TamanhoTempWindows) + (s.TempParcial ? " (contagem parcial)" : "")));
            if (r.Antivirus.Count == 0) pares.Add(P("Antivírus", "nenhum registrado na Central de Segurança"));
            foreach (InfoAntivirus av in r.Antivirus) pares.Add(P("Antivírus", av.Nome + " (" + av.Estado + ")"));
            pares.Add(P("Desempenho no diagnóstico", r.Antes != null ? r.Antes.Texto : "?"));
            e.Pares(pares);

            // ---- Alertas ----
            e.Secao("Alertas (" + r.Alertas.Count + ")");
            if (r.Alertas.Count == 0) e.Paragrafo("Nenhum alerta.", "nota");
            else
            {
                List<string[]> la = new List<string[]>(); List<string> ca = new List<string>();
                foreach (Alerta a in r.Alertas)
                {
                    la.Add(new string[] { a.Gravidade == Gravidade.Critico ? "CRÍTICO" : a.Gravidade == Gravidade.Aviso ? "Aviso" : "Info", a.Texto });
                    ca.Add(a.Gravidade == Gravidade.Critico ? "critico" : a.Gravidade == Gravidade.Aviso ? "aviso" : "info");
                }
                e.Tabela(new string[] { "Gravidade", "Alerta" }, la, ca);
            }

            // ---- Suspeitos ----
            List<ItemAvaliado> todos = new List<ItemAvaliado>();
            foreach (ProcessoInfo p in r.Processos) todos.Add(p);
            foreach (ItemInicializacao i in r.Inicializacao) todos.Add(i);
            todos.Sort(Pontuador.Comparar);
            List<string[]> ls = new List<string[]>(); List<string> cs = new List<string>();
            int ocultos = 0;
            foreach (ItemAvaliado it in todos)
            {
                bool relevante = it.Nivel != Nivel.Baixo || it.IocBateu;
                if (!relevante) { ocultos++; continue; }
                if (it.Protegido && !it.IocBateu) { ocultos++; continue; }
                ProcessoInfo p = it as ProcessoInfo;
                ItemInicializacao i = it as ItemInicializacao;
                string nivel = it.TextoNivel + " " + it.Pontos + (it.Preservado ? " (ignorada)" : "");
                string tipo = p != null ? "Processo" : i.TextoTipo;
                string nome = p != null ? p.Nome + " (PID " + p.Pid + ")" : i.Nome;
                string onde = p != null ? p.Caminho : i.Comando + (string.IsNullOrEmpty(i.Local) ? "" : "  [" + i.Local + "]");
                string ass = TextoAssinatura(it.Arquivo);
                if (it.Carga != null) ass += (ass.Length > 0 ? " | " : "") + "carga: " + TextoAssinatura(it.Carga);
                string obs = it.Preservado ? it.MotivoPreservado : it.Protegido ? "protegido: " + it.MotivoProtegido : "";
                if (i != null && i.Detalhe.Length > 0) obs = (obs.Length > 0 ? obs + " | " : "") + i.Detalhe;
                if (p != null) obs = (obs.Length > 0 ? obs + " | " : "") + "CPU média " + p.CpuMedia.ToString("0.0") + "%, RAM " + Util.Bytes(p.RamBytes) + (p.PaiNome.Length > 0 ? ", pai " + p.PaiNome + " (" + p.PaiPid + ")" : "");
                ls.Add(new string[] { nivel, tipo, nome, onde, ass, it.TextoMotivos, obs });
                cs.Add(it.Preservado ? "preservado" : it.Nivel == Nivel.Alto ? "alto" : it.Nivel == Nivel.Medio ? "medio" : "baixo");
            }
            e.Secao("Suspeitos por pontuação (" + ls.Count + ")");
            e.Tabela(new string[] { "Pontuação", "Tipo", "Nome", "Caminho / comando", "Assinatura", "Motivos", "Observações" }, ls, cs);
            e.Paragrafo(ocultos + " item(ns) de pontuação baixa ou componentes do Windows não listados (veja a janela do AliviaPC). " +
                        "Limites: Médio a partir de " + Configuracao.Atual.LimiteMedio + ", Alto a partir de " + Configuracao.Atual.LimiteAlto + " pontos.", "nota");

            // ---- Maior consumo ----
            e.Secao("Processos que mais consomem");
            List<ProcessoInfo> ps = new List<ProcessoInfo>(r.Processos);
            ps.Sort(delegate(ProcessoInfo x, ProcessoInfo y) { return y.CpuMedia.CompareTo(x.CpuMedia); });
            List<string[]> lc = new List<string[]>();
            for (int k = 0; k < Math.Min(10, ps.Count); k++)
                lc.Add(new string[] { ps[k].CpuMedia.ToString("0.0") + "%", ps[k].Nome + " (" + ps[k].Pid + ")", Util.Bytes(ps[k].RamBytes), ps[k].Caminho });
            e.Paragrafo("Por CPU (média na amostragem de " + Configuracao.Atual.SegundosAmostragem + " s):", null);
            e.Tabela(new string[] { "CPU", "Processo", "RAM", "Caminho" }, lc, null);
            ps.Sort(delegate(ProcessoInfo x, ProcessoInfo y) { return y.RamBytes.CompareTo(x.RamBytes); });
            List<string[]> lr = new List<string[]>();
            for (int k = 0; k < Math.Min(10, ps.Count); k++)
                lr.Add(new string[] { Util.Bytes(ps[k].RamBytes), ps[k].Nome + " (" + ps[k].Pid + ")", ps[k].CpuMedia.ToString("0.0") + "%", ps[k].Caminho });
            e.Paragrafo("Por memória (working set):", null);
            e.Tabela(new string[] { "RAM", "Processo", "CPU", "Caminho" }, lr, null);
            ps.Sort(delegate(ProcessoInfo x, ProcessoInfo y) { return y.IoBytesPeriodo.CompareTo(x.IoBytesPeriodo); });
            List<string[]> li = new List<string[]>();
            for (int k = 0; k < Math.Min(5, ps.Count); k++)
                if (ps[k].IoBytesPeriodo > 0) li.Add(new string[] { Util.Bytes(ps[k].IoBytesPeriodo), ps[k].Nome + " (" + ps[k].Pid + ")", Util.Bytes(ps[k].RamBytes), ps[k].Caminho });
            e.Paragrafo("Por disco (leitura + escrita durante a amostragem):", null);
            e.Tabela(new string[] { "I/O", "Processo", "RAM", "Caminho" }, li, null);

            // ---- Rede ----
            e.Secao("Rede");
            List<string[]> ln = new List<string[]>(); List<string> cn = new List<string>();
            foreach (ConexaoTcp c in r.Conexoes)
                if (c.Estabelecida && c.Externa)
                {
                    ln.Add(new string[] { c.Processo + " (" + c.Pid + ")", c.Remoto + ":" + c.PortaRemota, c.Local + ":" + c.PortaLocal, c.IocIp });
                    cn.Add(c.IocIp.Length > 0 ? "critico" : null);
                }
            e.Paragrafo("Conexões TCP externas estabelecidas (" + ln.Count + "):", null);
            e.Tabela(new string[] { "Processo", "Remoto", "Local", "Indicador" }, ln, cn);
            e.Paragrafo("Proxy:", null); e.Lista(r.Proxy, "aviso");
            e.Paragrafo("Servidores DNS:", null); e.Lista(r.Dns, null);
            e.Paragrafo("Arquivo hosts (" + r.ArquivoHosts + "), entradas além de localhost:", null); e.Lista(r.HostsNaoPadrao, "aviso");

            // ---- Sequestros e indicadores ----
            e.Secao("Sequestros do sistema e indicadores no disco");
            e.Paragrafo("Verificações de sequestro (associação de .exe, IFEO, AppInit, Defender):", null); e.Lista(r.Sequestros, "critico");
            e.Paragrafo("Indicadores do iocs.txt presentes no disco:", null); e.Lista(r.IocsEmDisco, "critico");
            List<string> excl = new List<string>();
            foreach (string x in r.ExclusoesDefender) excl.Add(x + (r.ExclusoesConhecidas.Contains(x) ? "  [conhecida: preservar.txt]" : ""));
            e.Paragrafo("Exclusões do Windows Defender:", null); e.Lista(excl, "aviso");

            // ---- Ações ----
            e.Secao("Ações do AliviaPC");
            List<string[]> lacao = new List<string[]>(); List<string> cacao = new List<string>();
            foreach (AcaoRegistrada a in RegistroDesfazer.Dados.Acoes)
            {
                DateTime criada;
                bool daSessao = DateTime.TryParse(a.Criada, out criada) && criada >= inicioSessao.AddSeconds(-1);
                if (!daSessao && a.Estado != EstadoAcao.Aplicada && a.Estado != EstadoAcao.FalhaAoDesfazer) continue;
                lacao.Add(new string[] { a.Id, a.Criada, a.Descricao, a.TextoEstado + (a.Erro.Length > 0 ? " - " + a.Erro : ""), a.Alvo });
                cacao.Add(a.Estado == EstadoAcao.Falhou || a.Estado == EstadoAcao.FalhaAoDesfazer ? "critico" : a.Estado == EstadoAcao.Aplicada ? "aviso" : null);
            }
            e.Tabela(new string[] { "Id", "Data", "Ação", "Estado", "Alvo" }, lacao, cacao);
            e.Paragrafo("Para desfazer: AliviaPC.exe /desfazer (tudo) ou /desfazer:<Id> (um item). Histórico em " + Caminhos.ArquivoDesfazer + ".", "nota");

            // ---- Antes / depois ----
            Medicao antes = RegistroDesfazer.Dados.MedicaoAntes ?? r.Antes;
            e.Secao("Antes e depois");
            List<KeyValuePair<string, string>> ad = new List<KeyValuePair<string, string>>();
            ad.Add(P("Antes" + (antes != null ? " (" + antes.Quando.ToString("dd/MM HH:mm") + ")" : ""), antes != null ? antes.Texto : "?"));
            ad.Add(P("Depois", depois != null ? depois.Texto + " (" + depois.Quando.ToString("dd/MM HH:mm") + ")" : "sem ações nesta execução"));
            if (antes != null && depois != null && antes.CpuPercent >= 0 && depois.CpuPercent >= 0)
                ad.Add(P("Diferença", "CPU " + (depois.CpuPercent - antes.CpuPercent).ToString("+0.0;-0.0;0") + " pontos | RAM em uso " +
                         (depois.RamUsadaPercent - antes.RamUsadaPercent).ToString("+0.0;-0.0;0") + " pontos"));
            e.Pares(ad);

            string rodape = "AliviaPC não remove vírus e nunca apaga arquivos: toda ação é reversível.";
            if (r.IocsEmDisco.Count > 0 || r.Sequestros.Count > 0) rodape += " Há indicadores de vírus: o próximo passo é rodar o AntiSynaptics.";
            e.Fim(rodape + " Log: " + Log.Caminho);
        }
    }
}
