// EasyT.I - AliviaPC - tarefa agendada: schtasks /change /disable (só o código de saída é usado, a saída muda com o idioma)
using System;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Acoes
{
    public static class AcaoTarefa
    {
        public const string Tipo = "Tarefa";

        public static AcaoRegistrada Aplicar(ItemInicializacao i)
        {
            if (Environment.OSVersion.Version.Major < 6) throw new InvalidOperationException("desabilitar tarefa não é suportado no Windows XP");
            if (!i.Habilitado) throw new InvalidOperationException("a tarefa já está desabilitada");
            AcaoRegistrada a = new AcaoRegistrada();
            a.Id = RegistroDesfazer.NovoId();
            a.Tipo = Tipo;
            a.Descricao = "Desabilitar tarefa agendada: " + i.Nome;
            a.Alvo = i.Alvo;
            a.ChaveItem = i.Chave;
            a.Definir("Nome", i.Nome);
            a.Definir("HabilitadaOriginal", "true");
            RegistroDesfazer.RegistrarAntes(a);
            string saida;
            int c = Util.Executar("schtasks.exe", "/change /tn \"" + i.Nome + "\" /disable", 30000, out saida);
            string erro = c == 0 ? "" : "schtasks = " + c + " (" + Util.Cortar(saida, 150) + ")";
            RegistroDesfazer.Concluir(a, c == 0, erro);
            if (c == 0) Log.Acao("Tarefa desabilitada: " + i.Nome);
            else Log.Erro("Falha ao desabilitar a tarefa " + i.Nome + ": " + erro);
            return a;
        }

        public static void Desfazer(AcaoRegistrada a)
        {
            if (a.Obter("HabilitadaOriginal") != "true") return;
            string saida;
            int c = Util.Executar("schtasks.exe", "/change /tn \"" + a.Obter("Nome") + "\" /enable", 30000, out saida);
            if (c != 0) throw new InvalidOperationException("schtasks = " + c + " (" + Util.Cortar(saida, 150) + ")");
            Log.Acao("Tarefa habilitada de novo: " + a.Obter("Nome"));
        }
    }
}
