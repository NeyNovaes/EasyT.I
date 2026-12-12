// EasyT.I - AliviaPC - consultas WMI com tempo limite e sem travar (WMI quebrado é comum em máquina infectada)
using System;
using System.Collections.Generic;
using System.Management;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Wmi
    {
        public static int Falhas;

        public static List<ManagementBaseObject> Consultar(string escopo, string consulta, int segundos)
        {
            List<ManagementBaseObject> l = new List<ManagementBaseObject>();
            try
            {
                ManagementScope sc = new ManagementScope(escopo);
                sc.Options.Timeout = TimeSpan.FromSeconds(segundos);
                EnumerationOptions op = new EnumerationOptions();
                op.Timeout = TimeSpan.FromSeconds(segundos);
                op.ReturnImmediately = true;
                op.Rewindable = false;
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(sc, new ObjectQuery(consulta), op))
                using (ManagementObjectCollection col = s.Get())
                    foreach (ManagementBaseObject o in col) l.Add(o);
            }
            catch (Exception ex)
            {
                Falhas++;
                Log.Detalhe("WMI " + escopo + " [" + consulta + "]: " + Util.MensagemCompleta(ex));
                throw new WmiException(ex.Message, ex);
            }
            return l;
        }

        /// <summary>Igual a Consultar, mas devolve lista vazia em caso de erro.</summary>
        public static List<ManagementBaseObject> Tentar(string escopo, string consulta, int segundos)
        {
            try { return Consultar(escopo, consulta, segundos); }
            catch (WmiException) { return new List<ManagementBaseObject>(); }
        }

        public static string Texto(ManagementBaseObject o, string prop)
        {
            try { object v = o[prop]; return v == null ? "" : Convert.ToString(v).Trim(); }
            catch { return ""; }
        }

        public static long Numero(ManagementBaseObject o, string prop)
        {
            try { object v = o[prop]; return v == null ? 0 : Convert.ToInt64(v); }
            catch { return 0; }
        }

        public static DateTime Data(ManagementBaseObject o, string prop)
        {
            try
            {
                string s = Texto(o, prop);
                return string.IsNullOrEmpty(s) ? DateTime.MinValue : ManagementDateTimeConverter.ToDateTime(s);
            }
            catch { return DateTime.MinValue; }
        }
    }

    public class WmiException : Exception
    {
        public WmiException(string m, Exception inner) : base(m, inner) { }
    }
}
