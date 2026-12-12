// EasyT.I - AliviaPC - fase 3: aplicar e desfazer ações, com as travas de segurança
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Interop;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Acoes
{
    public class ResultadoLote
    {
        public int Ok, Falhas, Ignorados;
        public List<string> Mensagens = new List<string>();
        public string Resumo { get { return Ok + " ok, " + Falhas + " falha(s), " + Ignorados + " ignorado(s)"; } }
    }

    public static class Executor
    {
        /// <summary>Trava geral: preservados, componentes do Windows e itens sem caminho validado nunca são tocados.</summary>
        public static string MotivoBloqueio(ItemAvaliado it)
        {
            if (it.Preservado) return "PRESERVADO (" + it.MotivoPreservado + ")";
            if (it.Protegido) return "protegido: " + it.MotivoProtegido;
            if (IntPtr.Size == 4 && Nativo.SistemaDe64Bits)
                return "o AliviaPC está rodando em 32 bits num Windows de 64 bits; ações desativadas por segurança";
            ProcessoInfo p = it as ProcessoInfo;
            if (p != null && (string.IsNullOrEmpty(p.Caminho) || p.Arquivo == null))
                return "caminho não validado";
            ItemInicializacao i = it as ItemInicializacao;
            if (i != null)
            {
                if (i.Tipo == TipoInicializacao.Winlogon) return "Winlogon é só diagnóstico";
                if (i.Tipo == TipoInicializacao.Tarefa && Environment.OSVersion.Version.Major < 6) return "tarefa do XP: só diagnóstico";
                if (i.Tipo == TipoInicializacao.Tarefa && !i.Habilitado) return "tarefa já desabilitada";
                if (RegistroDesfazer.AtivaParaItem(i.Chave) != null) return "já foi desativado pelo AliviaPC";
            }
            if (p != null && RegistroDesfazer.AtivaParaItem("PROC|" + p.Pid + "|" + p.Inicio.Ticks) != null) return "já está suspenso";
            return null;
        }

        public static AcaoRegistrada Suspender(ProcessoInfo p)
        {
            string b = MotivoBloqueio(p);
            if (b != null) throw new InvalidOperationException(b);
            return AcaoProcesso.Suspender(p);
        }

        /// <summary>Só pela janela, depois de duas confirmações.</summary>
        public static AcaoRegistrada Encerrar(ProcessoInfo p)
        {
            string b = MotivoBloqueio(p);
            if (b != null && b != "já está suspenso") throw new InvalidOperationException(b);
            return AcaoProcesso.Encerrar(p);
        }

        public static AcaoRegistrada Desativar(ItemInicializacao i)
        {
            string b = MotivoBloqueio(i);
            if (b != null) throw new InvalidOperationException(b);
            switch (i.Tipo)
            {
                case TipoInicializacao.Registro: return AcaoRegistro.Aplicar(i);
                case TipoInicializacao.Pasta: return AcaoAtalho.Aplicar(i);
                case TipoInicializacao.Servico: return AcaoServico.Aplicar(i);
                case TipoInicializacao.Tarefa: return AcaoTarefa.Aplicar(i);
                default: throw new InvalidOperationException("tipo sem ação");
            }
        }

        /// <summary>Aplica uma lista de itens (processos são suspensos; inicialização é desativada).</summary>
        public static ResultadoLote Aplicar(List<ItemAvaliado> itens, Medicao antes)
        {
            ResultadoLote r = new ResultadoLote();
            if (itens.Count == 0) return r;
            RegistroDesfazer.GuardarMedicaoAntes(antes);
            Log.Info("=== Aplicando " + itens.Count + " ação(ões) ===");
            foreach (ItemAvaliado it in itens)
            {
                string nome = Nome(it);
                try
                {
                    AcaoRegistrada a;
                    ProcessoInfo p = it as ProcessoInfo;
                    if (p != null) a = Suspender(p);
                    else a = Desativar((ItemInicializacao)it);
                    if (a.Estado == EstadoAcao.Aplicada) { r.Ok++; r.Mensagens.Add("OK: " + a.Descricao); }
                    else { r.Falhas++; r.Mensagens.Add("FALHA: " + a.Descricao + " - " + a.Erro); }
                }
                catch (Exception ex)
                {
                    r.Ignorados++;
                    r.Mensagens.Add("IGNORADO: " + nome + " - " + ex.Message);
                    Log.Aviso("Ignorado: " + nome + " - " + ex.Message);
                }
            }
            Log.Info("Ações: " + r.Resumo + ".");
            return r;
        }

        /// <summary>Seleção do /aliviar: só Alto, não preservado, não protegido (e o filtro /somente, se houver).</summary>
        public static List<ItemAvaliado> SelecionarAltos(ResultadoDiagnostico d, string somente)
        {
            Regex filtro = string.IsNullOrEmpty(somente) ? null : CuringaLivre(somente);
            List<ItemAvaliado> l = new List<ItemAvaliado>();
            foreach (ProcessoInfo p in d.Processos)
                if (p.Nivel == Nivel.Alto && MotivoBloqueio(p) == null && (filtro == null || Bate(filtro, p.Caminho, p.Nome, p.LinhaComando))) l.Add(p);
            foreach (ItemInicializacao i in d.Inicializacao)
                if (i.Nivel == Nivel.Alto && MotivoBloqueio(i) == null && (filtro == null || Bate(filtro, i.Alvo, i.Nome, i.Comando, i.ArquivoAtalho))) l.Add(i);
            return l;
        }

        public static void DesfazerUma(AcaoRegistrada a, bool explicito)
        {
            if (a.Estado == EstadoAcao.Desfeita) throw new InvalidOperationException("já foi desfeita");
            if (a.Estado == EstadoAcao.Falhou) throw new InvalidOperationException("a ação tinha falhado; nada a desfazer");
            Log.Info("Desfazendo " + a.Id + ": " + a.Descricao);
            try
            {
                switch (a.Tipo)
                {
                    case AcaoProcesso.TipoSuspender:
                    case AcaoProcesso.TipoEncerrar: AcaoProcesso.Desfazer(a, explicito); break;
                    case AcaoRegistro.Tipo: AcaoRegistro.Desfazer(a); break;
                    case AcaoAtalho.Tipo: AcaoAtalho.Desfazer(a); break;
                    case AcaoServico.Tipo: AcaoServico.Desfazer(a); break;
                    case AcaoTarefa.Tipo: AcaoTarefa.Desfazer(a); break;
                    default: throw new InvalidOperationException("tipo desconhecido: " + a.Tipo);
                }
                RegistroDesfazer.ConcluirDesfazer(a, true, "");
            }
            catch (Exception ex)
            {
                RegistroDesfazer.ConcluirDesfazer(a, false, ex.Message);
                Log.Erro("Falha ao desfazer " + a.Id + ": " + ex.Message);
                throw;
            }
        }

        /// <summary>Desfaz todas as ações ativas (da mais nova para a mais antiga), opcionalmente filtradas.</summary>
        public static ResultadoLote DesfazerTodas(string somente)
        {
            Regex filtro = string.IsNullOrEmpty(somente) ? null : CuringaLivre(somente);
            ResultadoLote r = new ResultadoLote();
            List<AcaoRegistrada> ativas = RegistroDesfazer.AtivasReversiveis();
            Log.Info("=== Desfazer: " + ativas.Count + " ação(ões) ativa(s)" + (filtro != null ? ", filtro " + somente : "") + " ===");
            foreach (AcaoRegistrada a in ativas)
            {
                if (filtro != null && !Bate(filtro, a.Alvo, a.Descricao, a.ChaveItem)) { r.Ignorados++; continue; }
                try { DesfazerUma(a, false); r.Ok++; r.Mensagens.Add("DESFEITO: " + a.Descricao); }
                catch (Exception ex) { r.Falhas++; r.Mensagens.Add("FALHA: " + a.Descricao + " - " + ex.Message); }
            }
            foreach (AcaoRegistrada a in RegistroDesfazer.Dados.Acoes)
                if (!a.Reversivel && a.Estado == EstadoAcao.Aplicada && (filtro == null || Bate(filtro, a.Alvo, a.Descricao, a.ChaveItem)))
                    r.Mensagens.Add("NÃO DESFEITO (encerramento): " + a.Descricao + " - reabra pelo item na aba Ações, se quiser.");
            Log.Info("Desfazer: " + r.Resumo + ".");
            return r;
        }

        /// <summary>Curinga simples para /somente: * atravessa pastas.</summary>
        public static Regex CuringaLivre(string p)
        {
            return new Regex("^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
        }

        static bool Bate(Regex r, params string[] valores)
        {
            foreach (string v in valores) if (!string.IsNullOrEmpty(v) && r.IsMatch(v)) return true;
            return false;
        }

        public static string Nome(ItemAvaliado it)
        {
            ProcessoInfo p = it as ProcessoInfo;
            if (p != null) return p.Nome + " (PID " + p.Pid + ")";
            ItemInicializacao i = (ItemInicializacao)it;
            return i.TextoTipo + " " + i.Nome;
        }
    }
}
