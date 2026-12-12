// EasyT.I - AliviaPC - fase 1: diagnóstico completo (somente leitura)
using System;
using System.Collections.Generic;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Diagnosticador
    {
        public static ResultadoDiagnostico Executar(ListaPadroes iocs, ProgressoHandler progresso)
        {
            Configuracao cfg = Configuracao.Atual;
            ResultadoDiagnostico r = new ResultadoDiagnostico();
            r.Inicio = DateTime.Now;
            Wmi.Falhas = 0;
            Arquivos.LimparCache();
            Log.Info("=== Diagnóstico (somente leitura) ===");

            Avisar(progresso, 1, "Lendo dados do sistema...");
            r.Sistema = Sistema.Coletar();
            Log.Info("Sistema: " + r.Sistema.Windows + " " + r.Sistema.ServicePack + " " + r.Sistema.Arquitetura + " | " + r.Sistema.Cpu);

            Avisar(progresso, 6, "Discos e SMART...");
            r.Discos = Sistema.Discos();
            Avisar(progresso, 10, "Antivírus instalados...");
            r.Antivirus = Sistema.Antivirus(r.Sistema.EhXp);

            // A amostragem vem antes das tarefas pesadas, para não medir a própria ferramenta
            Medicao antes;
            r.Processos = Processos.Coletar(cfg, iocs, progresso, 12, 70, out antes);
            r.Antes = antes;
            Log.Info("Desempenho durante a amostragem: " + antes.Texto);

            Avisar(progresso, 72, "Itens de inicialização, serviços e tarefas...");
            r.Inicializacao = Inicializacao.Coletar(r.Sistema);

            Avisar(progresso, 88, "Conexões de rede, proxy, DNS e hosts...");
            r.Conexoes = Rede.Conexoes(iocs);
            LigarConexoes(r);
            r.Proxy = Rede.Proxy();
            r.Dns = Rede.Dns(r.DnsSuspeitos);
            string hosts;
            r.HostsNaoPadrao = Rede.Hosts(out hosts);
            r.ArquivoHosts = hosts;

            Avisar(progresso, 94, "Verificações de sequestro e indicadores no disco...");
            r.Sequestros = Sequestros.Verificar(r.ExclusoesDefender);
            r.IocsEmDisco = Sequestros.IocsNoDisco(iocs);
            r.WmiFalhou = Wmi.Falhas > 0;

            r.Fim = DateTime.Now;
            Avisar(progresso, 100, "Diagnóstico concluído.");
            Log.Info("Diagnóstico concluído em " + Util.Duracao(r.Fim - r.Inicio) + ".");
            return r;
        }

        static void Avisar(ProgressoHandler p, int pct, string t)
        {
            Log.Detalhe(t);
            if (p != null) p(pct, t);
        }

        static void LigarConexoes(ResultadoDiagnostico r)
        {
            Dictionary<int, ProcessoInfo> porPid = new Dictionary<int, ProcessoInfo>();
            foreach (ProcessoInfo p in r.Processos) porPid[p.Pid] = p;
            foreach (ConexaoTcp c in r.Conexoes)
            {
                ProcessoInfo p;
                if (!porPid.TryGetValue(c.Pid, out p)) { c.Processo = c.Pid == 4 ? "System" : "?"; continue; }
                c.Processo = p.Nome;
                p.Conexoes++;
                if (c.Estabelecida && c.Externa)
                {
                    string d = c.Remoto + ":" + c.PortaRemota;
                    if (!p.ConexoesExternas.Contains(d)) p.ConexoesExternas.Add(d);
                }
            }
        }

        /// <summary>Alertas gerais da máquina (chamado depois da pontuação).</summary>
        public static void GerarAlertas(ResultadoDiagnostico r)
        {
            Configuracao cfg = Configuracao.Atual;
            List<Alerta> a = r.Alertas;
            a.Clear();
            InfoSistema s = r.Sistema;

            foreach (InfoDisco d in r.Discos)
            {
                if (d.SmartRuim) a.Add(new Alerta(Gravidade.Critico, "SMART prevê FALHA no disco " + d.Modelo + ": faça backup antes de qualquer coisa."));
                else if (d.SaudeRuim) a.Add(new Alerta(Gravidade.Critico, "O Windows indica saúde " + d.Saude + " no disco " + d.Modelo + ": faça backup antes de qualquer coisa."));
            }

            long mb = s.RamTotal / (1024 * 1024);
            if (s.RamTotal > 0 && mb < cfg.AlertaRamTotalMinimaMB)
                a.Add(new Alerta(Gravidade.Aviso, "Pouca memória RAM instalada: " + Util.Bytes(s.RamTotal) + "."));
            if (s.RamTotal > 0 && s.RamLivre * 100.0 / s.RamTotal < cfg.AlertaRamLivrePercent)
                a.Add(new Alerta(Gravidade.Aviso, "RAM quase toda em uso: livre " + Util.Bytes(s.RamLivre) + " de " + Util.Bytes(s.RamTotal) + "."));

            foreach (InfoUnidade u in s.Unidades)
                if (u.PercentualLivre < cfg.AlertaDiscoLivrePercent || u.Livre < cfg.AlertaDiscoLivreMB * 1024L * 1024L)
                    a.Add(new Alerta(Gravidade.Aviso, "Unidade " + u.Letra + " quase cheia: livre " + Util.Bytes(u.Livre) + " (" + u.PercentualLivre.ToString("0") + "%)."));

            long temp = Math.Max(0, s.TamanhoTempUsuario) + Math.Max(0, s.TamanhoTempWindows);
            if (temp > cfg.AlertaTempMB * 1024L * 1024L)
                a.Add(new Alerta(Gravidade.Info, "Pastas temporárias somam " + (s.TempParcial ? "mais de " : "") + Util.Bytes(temp) + " (limpeza não é feita pelo AliviaPC)."));

            if (s.Uptime.TotalDays >= cfg.AlertaUptimeDias)
                a.Add(new Alerta(Gravidade.Info, "Máquina ligada há " + Util.Duracao(s.Uptime) + " sem reiniciar."));
            if (s.ReinicioPendente.Count > 0)
                a.Add(new Alerta(Gravidade.Aviso, "Reinicialização pendente: " + string.Join("; ", s.ReinicioPendente.ToArray()) + "."));

            int ativos = 0;
            List<string> nomes = new List<string>();
            foreach (InfoAntivirus av in r.Antivirus) if (av.Ativo) { ativos++; nomes.Add(av.Nome); }
            if (ativos > 1)
                a.Add(new Alerta(Gravidade.Aviso, "Mais de um antivírus ativo (" + string.Join(", ", nomes.ToArray()) + "): deixa a máquina lenta e instável."));
            else if (r.Antivirus.Count > 1)
                a.Add(new Alerta(Gravidade.Info, r.Antivirus.Count + " antivírus registrados (só " + ativos + " ativo)."));
            if (ativos == 0 && r.Antivirus.Count > 0)
                a.Add(new Alerta(Gravidade.Aviso, "Nenhum antivírus ativo."));
            foreach (InfoAntivirus av in r.Antivirus)
                if (av.Ativo && !av.Atualizado) a.Add(new Alerta(Gravidade.Aviso, "Antivírus " + av.Nome + " com definições desatualizadas."));

            foreach (string p in r.Proxy) a.Add(new Alerta(Gravidade.Aviso, "Proxy configurado: " + p));
            foreach (string d in r.DnsSuspeitos) a.Add(new Alerta(Gravidade.Aviso, "Servidor DNS público não conhecido: " + d + " (pode ter sido alterado)."));
            if (r.HostsNaoPadrao.Count > 0) a.Add(new Alerta(Gravidade.Aviso, "Arquivo hosts com " + r.HostsNaoPadrao.Count + " entrada(s) além de localhost."));
            foreach (string q in r.Sequestros) a.Add(new Alerta(Gravidade.Critico, q));
            List<string> desconhecidas = new List<string>();
            foreach (string e in r.ExclusoesDefender) if (!r.ExclusoesConhecidas.Contains(e)) desconhecidas.Add(e);
            if (desconhecidas.Count > 0)
            {
                bool raiz = false;
                foreach (string e in desconhecidas)
                {
                    string v = e.Substring(e.IndexOf(": ") + 2).TrimEnd('\\');
                    if (v.Length <= 2 || Util.Iguais(v, Util.Windir) || Util.Iguais(v, Util.PastaDe(Util.Windir) + "Users")) raiz = true;
                }
                a.Add(new Alerta(raiz ? Gravidade.Critico : Gravidade.Aviso, "Windows Defender tem " + desconhecidas.Count +
                    " exclusão(ões) não reconhecida(s)" + (raiz ? ", incluindo unidade ou pasta do sistema inteira" : "") +
                    (r.ExclusoesConhecidas.Count > 0 ? " (+" + r.ExclusoesConhecidas.Count + " conhecida(s) no preservar.txt)" : "") +
                    ": confira a lista no relatório."));
            }
            foreach (string i in r.IocsEmDisco) a.Add(new Alerta(Gravidade.Critico, "Indicador de vírus no disco: " + i + " -> rode o AntiSynaptics."));
            foreach (ConexaoTcp c in r.Conexoes)
                if (c.IocIp.Length > 0) a.Add(new Alerta(Gravidade.Critico, "Conexão com servidor conhecido de vírus: " + c.Remoto + ":" + c.PortaRemota + " (" + c.Processo + ", PID " + c.Pid + ")."));
            foreach (ItemInicializacao i in r.Inicializacao)
                if (i.Tipo == TipoInicializacao.Winlogon && i.Estado == "ALTERADO")
                    a.Add(new Alerta(Gravidade.Critico, "Winlogon " + i.Nome + " alterado em " + i.Local + ": " + i.Comando));

            int altos = 0;
            foreach (ProcessoInfo p in r.Processos) if (p.Nivel == Nivel.Alto && !p.Preservado && !p.Protegido) altos++;
            foreach (ItemInicializacao i in r.Inicializacao) if (i.Nivel == Nivel.Alto && !i.Preservado && !i.Protegido) altos++;
            if (altos > 0) a.Add(new Alerta(Gravidade.Critico, altos + " item(ns) com suspeita ALTA: veja as abas Suspeitos e Inicialização."));

            if (r.WmiFalhou) a.Add(new Alerta(Gravidade.Info, "Algumas consultas WMI falharam (veja o log); o diagnóstico usou alternativas quando possível."));
            a.Sort(delegate(Alerta x, Alerta y) { return ((int)y.Gravidade).CompareTo((int)x.Gravidade); });
        }
    }
}
