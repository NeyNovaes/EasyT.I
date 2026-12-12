// EasyT.I - AliviaPC - leitura segura do registro e perfis de usuário carregados (HKEY_USERS)
using System;
using System.Collections.Generic;
using System.Security.Principal;
using EasyTI.AliviaPC.Nucleo;
using Microsoft.Win32;

namespace EasyTI.AliviaPC.Diagnostico
{
    public class PerfilUsuario
    {
        public string Sid = "", Nome = "";
        public RegistryKey Raiz;   // HKU\<SID>
    }

    public static class Registro
    {
        public static object LerValor(RegistryKey raiz, string sub, string valor)
        {
            try
            {
                using (RegistryKey k = raiz.OpenSubKey(sub, false))
                    return k == null ? null : k.GetValue(valor, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            }
            catch { return null; }
        }

        public static string LerTexto(RegistryKey raiz, string sub, string valor)
        {
            object o = LerValor(raiz, sub, valor);
            if (o == null) return "";
            string[] arr = o as string[];
            if (arr != null) return string.Join(" ", arr);
            return Convert.ToString(o);
        }

        public static bool ChaveExiste(RegistryKey raiz, string sub)
        {
            try { using (RegistryKey k = raiz.OpenSubKey(sub, false)) return k != null; }
            catch { return false; }
        }

        /// <summary>Raiz pelo nome curto usado no desfazer.xml ("HKLM" ou "HKU").</summary>
        public static RegistryKey Raiz(string nome)
        {
            switch ((nome ?? "").ToUpperInvariant())
            {
                case "HKLM": return Registry.LocalMachine;
                case "HKU": return Registry.Users;
                case "HKCU": return Registry.CurrentUser;
                default: throw new ArgumentException("Raiz de registro desconhecida: " + nome);
            }
        }

        /// <summary>Perfis carregados agora (usuários logados), não só o administrador que elevou o programa.</summary>
        public static List<PerfilUsuario> Perfis()
        {
            List<PerfilUsuario> l = new List<PerfilUsuario>();
            try
            {
                foreach (string sid in Registry.Users.GetSubKeyNames())
                {
                    if (!sid.StartsWith("S-1-5-21-") || sid.EndsWith("_Classes")) continue;
                    PerfilUsuario p = new PerfilUsuario();
                    p.Sid = sid;
                    try { p.Nome = new SecurityIdentifier(sid).Translate(typeof(NTAccount)).ToString(); }
                    catch { p.Nome = sid; }
                    l.Add(p);
                }
            }
            catch (Exception ex) { Log.Aviso("Não foi possível listar HKEY_USERS: " + ex.Message); }
            return l;
        }
    }
}
