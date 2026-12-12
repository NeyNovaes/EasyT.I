// EasyT.I - AliviaPC - fluxo da linha de comando
using System;
using System.Collections.Generic;
using EasyTI.AliviaPC.Acoes;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Diagnostico;
using EasyTI.AliviaPC.Nucleo;
using EasyTI.AliviaPC.Pontuacao;
using EasyTI.AliviaPC.Relatorio;

namespace EasyTI.AliviaPC
{
    static class Execucao
    {
        public static int Linha(Argumentos a)
        {
            DateTime inicioSessao = DateTime.Now;
            int codigo = 0;
            // /desfazer sozinho não precisa de diagnóstico
            if (a.Desfazer)
            {
                codigo = Desfazer(a);
                if (!a.Diagnostico && !a.Aliviar && !a.Relatorio) return codigo;
            }
            ListaPadroes iocs = ListaPadroes.Carregar(Caminhos.ArquivoIocs);
            ListaPadroes preservar;
            try { preservar = Clientes.CarregarPreservar(a.Cliente); }
            catch (System.IO.FileNotFoundException ex)
            {
                Log.Erro(ex.Message);
                List<string> cs = Clientes.Listar();
                Console.WriteLine("Clientes cadastrados em " + Clientes.Pasta + ": " + (cs.Count == 0 ? "nenhum" : string.Join(", ", cs.ToArray())));
                return 2;
            }
            int ultimo = -10;
            ResultadoDiagnostico r = Diagnosticador.Executar(iocs, delegate(int pct, string etapa)
            {
                if (pct >= ultimo + 10 || pct == 100) { Console.WriteLine("  [" + pct.ToString().PadLeft(3) + "%] " + etapa); ultimo = pct; }
            });
            r.Cliente = a.Cliente ?? "";
            if (r.Cliente.Length > 0) Log.Info("Cliente: " + r.Cliente);
            new Pontuador(Configuracao.Atual, iocs, preservar).Avaliar(r);
            Diagnosticador.GerarAlertas(r);
            ImprimirResumo(r);
            ImprimirSuspeitos(r);

            Medicao depois = null;
            if (a.Aliviar)
            {
                List<ItemAvaliado> sel = Executor.SelecionarAltos(r, a.Somente);
                Console.WriteLine();
                Console.WriteLine("---- Aliviar: " + sel.Count + " item(ns) de pontuação Alta" + (a.Somente != null ? " (filtro " + a.Somente + ")" : "") + " ----");
                ResultadoLote lote = Executor.Aplicar(sel, r.Antes);
                foreach (string m in lote.Mensagens) Console.WriteLine("  " + m);
                if (lote.Falhas > 0) codigo = 1;
                if (lote.Ok > 0)
                {
                    Log.Info("Medindo CPU e RAM depois das ações...");
                    System.Threading.Thread.Sleep(3000);
                    depois = Sistema.Medir(3000);
                    Medicao antes = RegistroDesfazer.Dados.MedicaoAntes ?? r.Antes;
                    Log.Info("Antes:  " + antes.Texto);
                    Log.Info("Depois: " + depois.Texto);
                }
            }

            try
            {
                string txt;
                string html = GeradorRelatorio.Gerar(r, depois, inicioSessao, out txt);
                Console.WriteLine();
                Console.WriteLine("Relatório: " + html);
                Console.WriteLine("           " + txt);
            }
            catch (Exception ex) { Log.Erro("Falha ao gerar o relatório: " + Util.MensagemCompleta(ex)); codigo = 1; }
            return codigo;
        }

        static int Desfazer(Argumentos a)
        {
            if (!string.IsNullOrEmpty(a.IdDesfazer))
            {
                AcaoRegistrada ac = RegistroDesfazer.PorId(a.IdDesfazer);
                if (ac == null) { Log.Erro("Ação não encontrada no desfazer.xml: " + a.IdDesfazer); return 1; }
                try { Executor.DesfazerUma(ac, true); Console.WriteLine("Desfeito: " + ac.Descricao); return 0; }
                catch (Exception ex) { Console.WriteLine("Falha: " + ex.Message); return 1; }
            }
            ResultadoLote r = Executor.DesfazerTodas(a.Somente);
            foreach (string m in r.Mensagens) Console.WriteLine("  " + m);
            Console.WriteLine("Desfazer: " + r.Resumo);
            return r.Falhas > 0 ? 1 : 0;
        }

        static void ImprimirSuspeitos(ResultadoDiagnostico r)
        {
            Console.WriteLine();
            Console.WriteLine("---- Suspeitos (Médio e Alto) ----");
            int n = 0;
            List<ItemAvaliado> todos = new List<ItemAvaliado>();
            foreach (ProcessoInfo p in r.Processos) todos.Add(p);
            foreach (ItemInicializacao i in r.Inicializacao) todos.Add(i);
            todos.Sort(Pontuador.Comparar);
            foreach (ItemAvaliado it in todos)
            {
                if (it.Nivel == Nivel.Baixo && !it.IocBateu) continue;
                ProcessoInfo p = it as ProcessoInfo;
                ItemInicializacao i = it as ItemInicializacao;
                string titulo = p != null ? "Processo " + p.Nome + " (PID " + p.Pid + ")" : i.TextoTipo + ": " + i.Nome;
                Console.WriteLine("[" + it.TextoNivel + " " + it.Pontos + "] " + titulo);
                Console.WriteLine("      " + (p != null ? p.Caminho : i.Comando));
                Console.WriteLine("      " + it.TextoMotivos + (it.Preservado ? " | " + it.MotivoPreservado : "") + (it.Protegido ? " | protegido: " + it.MotivoProtegido : ""));
                n++;
            }
            if (n == 0) Console.WriteLine("Nenhum.");
        }

        static void ImprimirResumo(ResultadoDiagnostico r)
        {
            InfoSistema s = r.Sistema;
            Console.WriteLine();
            Console.WriteLine("---- Máquina ----");
            Console.WriteLine(s.Computador + " | " + s.Windows + " " + s.ServicePack + " | " + s.Arquitetura);
            Console.WriteLine("CPU: " + s.Cpu + " (" + s.Nucleos + " núcleos) | RAM: " + Util.Bytes(s.RamLivre) + " livre de " + Util.Bytes(s.RamTotal));
            Console.WriteLine("Ligada há " + Util.Duracao(s.Uptime) + " | " + r.Antes.Texto);
            foreach (InfoUnidade u in s.Unidades) Console.WriteLine("Unidade " + u.Letra + " " + Util.Bytes(u.Livre) + " livre de " + Util.Bytes(u.Total));
            foreach (InfoDisco d in r.Discos) Console.WriteLine("Disco " + d.Modelo + " | " + d.Tipo + (d.Interface.Length > 0 ? " " + d.Interface : "") + " | " + d.TextoSaude);
            foreach (InfoAntivirus av in r.Antivirus) Console.WriteLine("Antivírus: " + av.Nome + " (" + av.Estado + ")");
            Console.WriteLine();
            Console.WriteLine("---- Alertas ----");
            if (r.Alertas.Count == 0) Console.WriteLine("Nenhum.");
            foreach (Alerta al in r.Alertas) Console.WriteLine("[" + al.Gravidade.ToString().ToUpperInvariant() + "] " + al.Texto);

            Console.WriteLine();
            Console.WriteLine("---- Processos (maior CPU) ----");
            List<ProcessoInfo> ps = new List<ProcessoInfo>(r.Processos);
            ps.Sort(delegate(ProcessoInfo x, ProcessoInfo y) { return y.CpuMedia.CompareTo(x.CpuMedia); });
            for (int i = 0; i < Math.Min(10, ps.Count); i++)
            {
                ProcessoInfo p = ps[i];
                Console.WriteLine(p.CpuMedia.ToString("0.0").PadLeft(5) + "%  " + Util.Bytes(p.RamBytes).PadLeft(9) + "  " + p.Nome + " (" + p.Pid + ") " +
                                  (p.Arquivo != null ? p.Arquivo.TextoAssinatura : "caminho indisponível"));
            }
            Console.WriteLine();
            Console.WriteLine("Itens de inicialização: " + r.Inicializacao.Count + " | Conexões TCP: " + r.Conexoes.Count);
        }
    }
}
