// EasyT.I - AliviaPC - item Run/RunOnce: copia o valor para HKLM\SOFTWARE\EasyTI\AliviaPC\Backup\<id> e só então remove o original
using System;
using System.Text;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Diagnostico;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Acoes
{
    public static class AcaoRegistro
    {
        public const string Tipo = "ValorRegistro";

        public static AcaoRegistrada Aplicar(ItemInicializacao i)
        {
            RegistryKey raiz = Registro.Raiz(i.RaizRegistro);
            object valor;
            RegistryValueKind tipo;
            using (RegistryKey k = raiz.OpenSubKey(i.Subchave, false))
            {
                if (k == null) throw new InvalidOperationException("a chave não existe mais");
                valor = k.GetValue(i.NomeValor, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (valor == null) throw new InvalidOperationException("o valor não existe mais");
                tipo = k.GetValueKind(i.NomeValor);
            }

            AcaoRegistrada a = new AcaoRegistrada();
            a.Id = RegistroDesfazer.NovoId();
            a.Tipo = Tipo;
            a.Descricao = "Remover da inicialização: " + i.Nome + " (" + i.Local + ")";
            a.Alvo = i.Alvo;
            a.ChaveItem = i.Chave;
            a.Definir("Raiz", i.RaizRegistro);
            a.Definir("Subchave", i.Subchave);
            a.Definir("NomeValor", i.NomeValor);
            a.Definir("TipoValor", tipo.ToString());
            a.Definir("Dados", Codificar(valor, tipo));
            a.Definir("Backup", "HKLM\\" + Caminhos.ChaveBackup + "\\" + a.Id);
            RegistroDesfazer.RegistrarAntes(a);

            string erro = "";
            try
            {
                // 1) backup no registro
                using (RegistryKey b = Registry.LocalMachine.CreateSubKey(Caminhos.ChaveBackup + "\\" + a.Id))
                {
                    b.SetValue("Raiz", i.RaizRegistro);
                    b.SetValue("Subchave", i.Subchave);
                    b.SetValue("NomeValor", i.NomeValor);
                    b.SetValue("TipoValor", tipo.ToString());
                    b.SetValue("Valor", valor, tipo);
                    b.SetValue("Data", RegistroDesfazer.Agora());
                }
                // 2) só então remove o original
                using (RegistryKey k = raiz.OpenSubKey(i.Subchave, true))
                    k.DeleteValue(i.NomeValor, false);
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                // O original continua lá: o backup não serve para nada e sairia órfão
                if (Registro.LerValor(raiz, i.Subchave, i.NomeValor) != null)
                    try { Registry.LocalMachine.DeleteSubKeyTree(Caminhos.ChaveBackup + "\\" + a.Id); } catch { }
            }
            RegistroDesfazer.Concluir(a, erro.Length == 0, erro);
            if (erro.Length == 0) Log.Acao("Removido da inicialização (com backup " + a.Id + "): " + i.Local + " -> " + i.Nome + " = " + i.Comando);
            else Log.Erro("Falha ao remover " + i.Nome + ": " + erro);
            return a;
        }

        public static void Desfazer(AcaoRegistrada a)
        {
            RegistryKey raiz = Registro.Raiz(a.Obter("Raiz"));
            string sub = a.Obter("Subchave"), nome = a.Obter("NomeValor");
            RegistryValueKind tipo = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), a.Obter("TipoValor"));
            object valor = Decodificar(a.Obter("Dados"), tipo);

            using (RegistryKey k = raiz.CreateSubKey(sub))
            {
                object atual = k.GetValue(nome, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (atual != null && Codificar(atual, k.GetValueKind(nome)) != a.Obter("Dados"))
                    throw new InvalidOperationException("o valor \"" + nome + "\" foi recriado com outro conteúdo; não foi sobrescrito");
                if (atual == null) k.SetValue(nome, valor, tipo);
            }
            // Backup só sai depois que o original voltou
            try { Registry.LocalMachine.DeleteSubKeyTree(Caminhos.ChaveBackup + "\\" + a.Id); }
            catch (ArgumentException) { }   // backup já não existia
            Log.Acao("Restaurado: " + a.Obter("Raiz") + "\\" + sub + " -> " + nome);
        }

        /// <summary>Texto que guarda o valor sem perda, em qualquer tipo de registro.</summary>
        public static string Codificar(object v, RegistryValueKind t)
        {
            switch (t)
            {
                case RegistryValueKind.String:
                case RegistryValueKind.ExpandString:
                    return Convert.ToBase64String(Encoding.Unicode.GetBytes((string)v));
                case RegistryValueKind.MultiString:
                    return Convert.ToBase64String(Encoding.Unicode.GetBytes(string.Join("\0", (string[])v)));
                case RegistryValueKind.DWord:
                    return unchecked((uint)(int)v).ToString();
                case RegistryValueKind.QWord:
                    return unchecked((ulong)(long)v).ToString();
                default:
                    byte[] b = v as byte[];
                    return b != null ? Convert.ToBase64String(b) : Convert.ToBase64String(Encoding.Unicode.GetBytes(Convert.ToString(v)));
            }
        }

        public static object Decodificar(string s, RegistryValueKind t)
        {
            switch (t)
            {
                case RegistryValueKind.String:
                case RegistryValueKind.ExpandString:
                    return Encoding.Unicode.GetString(Convert.FromBase64String(s));
                case RegistryValueKind.MultiString:
                    return Encoding.Unicode.GetString(Convert.FromBase64String(s)).Split('\0');
                case RegistryValueKind.DWord:
                    return unchecked((int)uint.Parse(s));
                case RegistryValueKind.QWord:
                    return unchecked((long)ulong.Parse(s));
                default:
                    return Convert.FromBase64String(s);
            }
        }
    }
}
