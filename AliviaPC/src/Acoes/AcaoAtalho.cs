// EasyT.I - AliviaPC - pasta Inicializar: move o arquivo para a subpasta AliviaPC_Backup (nunca apaga)
using System;
using System.IO;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Diagnostico;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Acoes
{
    public static class AcaoAtalho
    {
        public const string Tipo = "AtalhoInicializar";

        public static AcaoRegistrada Aplicar(ItemInicializacao i)
        {
            string origem = i.ArquivoAtalho;
            if (!File.Exists(origem)) throw new InvalidOperationException("o arquivo não existe mais");
            string pastaBackup = Path.Combine(Path.GetDirectoryName(origem), Inicializacao.PastaBackupAtalhos);
            string destino = Path.Combine(pastaBackup, Path.GetFileName(origem));
            for (int n = 2; File.Exists(destino); n++)
                destino = Path.Combine(pastaBackup, Path.GetFileNameWithoutExtension(origem) + " (" + n + ")" + Path.GetExtension(origem));

            AcaoRegistrada a = new AcaoRegistrada();
            a.Id = RegistroDesfazer.NovoId();
            a.Tipo = Tipo;
            a.Descricao = "Mover da pasta Inicializar: " + i.Nome;
            a.Alvo = i.Alvo;
            a.ChaveItem = i.Chave;
            a.Definir("Origem", origem);
            a.Definir("Destino", destino);
            RegistroDesfazer.RegistrarAntes(a);
            string erro = "";
            try
            {
                Directory.CreateDirectory(pastaBackup);
                File.Move(origem, destino);
            }
            catch (Exception ex) { erro = ex.Message; }
            RegistroDesfazer.Concluir(a, erro.Length == 0, erro);
            if (erro.Length == 0) Log.Acao("Movido da pasta Inicializar: " + origem + " -> " + destino);
            else Log.Erro("Falha ao mover " + origem + ": " + erro);
            return a;
        }

        public static void Desfazer(AcaoRegistrada a)
        {
            string origem = a.Obter("Origem"), destino = a.Obter("Destino");
            if (File.Exists(origem) && !File.Exists(destino)) { Log.Info("Já estava no lugar: " + origem); return; }   // ação pendente que não chegou a mover
            if (File.Exists(origem)) throw new InvalidOperationException("já existe outro arquivo em " + origem + "; não foi sobrescrito");
            if (!File.Exists(destino)) throw new InvalidOperationException("o backup " + destino + " não existe mais");
            File.Move(destino, origem);
            Log.Acao("Devolvido à pasta Inicializar: " + origem);
        }
    }
}
