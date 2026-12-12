// EasyT.I - AliviaPC - informações de arquivos: assinatura, empresa, atributos (com cache)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using EasyTI.AliviaPC.Interop;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.Diagnostico
{
    public static class Arquivos
    {
        static readonly Dictionary<string, InfoArquivo> cache = new Dictionary<string, InfoArquivo>(StringComparer.OrdinalIgnoreCase);
        static readonly object trava = new object();

        /// <summary>Windows anterior ao 8: sem SHA-2 confiável (Win7 sem KB3033929, XP).</summary>
        public static readonly bool SistemaAntigo = Environment.OSVersion.Version < new Version(6, 2);

        public static void LimparCache() { lock (trava) cache.Clear(); }

        public const long LimiteHashBytes = 100L * 1024 * 1024;

        /// <summary>SHA-256 do arquivo (com cache). Vazio se não existir, for grande demais ou não puder ser lido.</summary>
        public static string Sha256(InfoArquivo a)
        {
            if (a == null || !a.Existe) return "";
            if (a.Sha256 != null) return a.Sha256;
            string h = "";
            try
            {
                if (a.Tamanho <= LimiteHashBytes)
                    using (FileStream fs = new FileStream(a.Caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (SHA256Managed sha = new SHA256Managed())
                        h = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
            }
            catch (Exception ex) { Log.Detalhe("SHA-256 de " + a.Caminho + ": " + ex.Message); }
            a.Sha256 = h;
            return h;
        }

        public static InfoArquivo Obter(string caminho)
        {
            if (string.IsNullOrEmpty(caminho)) return null;
            lock (trava)
            {
                InfoArquivo c;
                if (cache.TryGetValue(caminho, out c)) return c;
            }
            InfoArquivo i = Analisar(caminho);
            lock (trava) cache[caminho] = i;
            return i;
        }

        static InfoArquivo Analisar(string caminho)
        {
            InfoArquivo i = new InfoArquivo();
            i.Caminho = caminho;
            try
            {
                FileInfo fi = new FileInfo(caminho);
                i.Existe = fi.Exists;
                if (!i.Existe) { i.Assinatura = EstadoAssinatura.ArquivoInexistente; return i; }
                i.Tamanho = fi.Length;
                i.Oculto = (fi.Attributes & FileAttributes.Hidden) != 0;
                i.Sistema = (fi.Attributes & FileAttributes.System) != 0;
            }
            catch (Exception ex)
            {
                Log.Detalhe("Falha ao ler atributos de " + caminho + ": " + ex.Message);
                i.Existe = Util.ArquivoExiste(caminho);
            }
            try
            {
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(caminho);
                i.Empresa = (v.CompanyName ?? "").Trim();
                i.Descricao = (v.FileDescription ?? "").Trim();
                i.Versao = (v.FileVersion ?? "").Trim();
            }
            catch { }
            VerificarAssinatura(i);
            return i;
        }

        static void VerificarAssinatura(InfoArquivo i)
        {
            uint cod;
            try
            {
                cod = WinTrust.VerificarEmbutida(i.Caminho);
                if (EhSemAssinatura(cod))
                {
                    uint codCat;
                    try
                    {
                        if (WinTrust.VerificarCatalogo(i.Caminho, out codCat))
                        {
                            cod = codCat;
                            i.PorCatalogo = true;
                        }
                    }
                    catch (Exception ex) { Log.Detalhe("Catálogo indisponível para " + i.Caminho + ": " + ex.Message); }
                }
            }
            catch (Exception ex)
            {
                Log.Detalhe("WinVerifyTrust falhou em " + i.Caminho + ": " + ex.Message);
                i.Assinatura = EstadoAssinatura.NaoVerificavel;
                i.CodigoAssinatura = "erro";
                return;
            }
            i.CodigoAssinatura = "0x" + cod.ToString("X8");
            i.Assinatura = Classificar(cod);
            // Apps da Microsoft Store: a assinatura fica no pacote (AppxSignature.p7x), não no .exe
            if (i.Assinatura == EstadoAssinatura.SemAssinatura && i.Caminho.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) > 0)
            {
                string raiz = i.Caminho.Substring(0, i.Caminho.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) + 13);
                string resto = i.Caminho.Substring(raiz.Length);
                int barra = resto.IndexOf('\\');
                if (barra > 0 && File.Exists(Path.Combine(raiz + resto.Substring(0, barra), "AppxSignature.p7x")))
                {
                    i.Assinatura = EstadoAssinatura.NaoVerificavel;
                    i.CodigoAssinatura = "pacote da Store";
                }
            }
            if (i.PorCatalogo && i.Assinatura == EstadoAssinatura.Valida) i.Assinante = "Catálogo do Windows";
            else if (!i.PorCatalogo && i.Assinatura != EstadoAssinatura.SemAssinatura)
            {
                try
                {
                    X509Certificate c = X509Certificate.CreateFromSignedFile(i.Caminho);
                    Match m = Regex.Match(c.Subject, "CN=(\"[^\"]+\"|[^,]+)");
                    i.Assinante = m.Success ? m.Groups[1].Value.Trim('"') : c.Subject;
                }
                catch { }
            }
        }

        static bool EhSemAssinatura(uint c)
        {
            return c == WinTrust.TRUST_E_NOSIGNATURE || c == WinTrust.TRUST_E_SUBJECT_FORM_UNKNOWN || c == WinTrust.TRUST_E_PROVIDER_UNKNOWN;
        }

        /// <summary>
        /// Regra de segurança: na dúvida é "Não verificável", nunca "Inválida".
        /// No Win7 sem atualização e no XP, assinaturas SHA-2 falham por limitação do sistema.
        /// </summary>
        public static EstadoAssinatura Classificar(uint c)
        {
            switch (c)
            {
                case 0: return EstadoAssinatura.Valida;
                case 0x800B0100: case 0x800B0003: case 0x800B0001:   // sem assinatura / formato sem suporte
                    return EstadoAssinatura.SemAssinatura;
                case 0x800B0111:   // TRUST_E_EXPLICIT_DISTRUST: certificado bloqueado
                case 0x800B010C:   // CERT_E_REVOKED
                    return EstadoAssinatura.Invalida;
                case 0x80096010:   // TRUST_E_BAD_DIGEST: arquivo alterado depois de assinado
                case 0x80096004:   // TRUST_E_CERT_SIGNATURE
                case 0x800B0004:   // TRUST_E_SUBJECT_NOT_TRUSTED
                    return SistemaAntigo ? EstadoAssinatura.NaoVerificavel : EstadoAssinatura.Invalida;
                default:           // raiz desconhecida, cadeia, expirado, NTE_BAD_ALGID (SHA-2), etc.
                    return EstadoAssinatura.NaoVerificavel;
            }
        }
    }
}
