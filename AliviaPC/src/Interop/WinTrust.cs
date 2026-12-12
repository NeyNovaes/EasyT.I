// EasyT.I - AliviaPC - P/Invoke: WinVerifyTrust (assinatura embutida e por catálogo), sem acesso à rede
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace EasyTI.AliviaPC.Interop
{
    public static class WinTrust
    {
        static Guid AcaoGenericaV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        const uint WTD_UI_NONE = 2;
        const uint WTD_REVOKE_NONE = 0;
        const uint WTD_CHOICE_FILE = 1;
        const uint WTD_STATEACTION_IGNORE = 0;
        const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x1000;   // nunca baixa nada (máquinas offline)

        public const uint TRUST_E_NOSIGNATURE = 0x800B0100;
        public const uint TRUST_E_SUBJECT_FORM_UNKNOWN = 0x800B0003;
        public const uint TRUST_E_PROVIDER_UNKNOWN = 0x800B0001;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        // Sem o campo pSignatureSettings (Win8+): a estrutura menor vale em todas as versões, do XP ao 11.
        [StructLayout(LayoutKind.Sequential)]
        struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pUnion;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct CATALOG_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string wszCatalogFile;
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
        static extern uint WinVerifyTrust(IntPtr hwnd, ref Guid acao, IntPtr dados);

        [DllImport("wintrust.dll", SetLastError = true)]
        static extern bool CryptCATAdminAcquireContext(out IntPtr hCatAdmin, IntPtr subsistema, uint flags);
        [DllImport("wintrust.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptCATAdminAcquireContext2(out IntPtr hCatAdmin, IntPtr subsistema, string algoritmo, IntPtr politica, uint flags);
        [DllImport("wintrust.dll", SetLastError = true)]
        static extern bool CryptCATAdminCalcHashFromFileHandle(IntPtr hFile, ref uint cbHash, byte[] hash, uint flags);
        [DllImport("wintrust.dll", SetLastError = true)]
        static extern bool CryptCATAdminCalcHashFromFileHandle2(IntPtr hCatAdmin, IntPtr hFile, ref uint cbHash, byte[] hash, uint flags);
        [DllImport("wintrust.dll", SetLastError = true)]
        static extern IntPtr CryptCATAdminEnumCatalogFromHash(IntPtr hCatAdmin, byte[] hash, uint cbHash, uint flags, IntPtr anterior);
        [DllImport("wintrust.dll", SetLastError = true)]
        static extern bool CryptCATCatalogInfoFromContext(IntPtr hCatInfo, ref CATALOG_INFO info, uint flags);
        [DllImport("wintrust.dll", SetLastError = true)]
        static extern bool CryptCATAdminReleaseCatalogContext(IntPtr hCatAdmin, IntPtr hCatInfo, uint flags);
        [DllImport("wintrust.dll", SetLastError = true)]
        static extern bool CryptCATAdminReleaseContext(IntPtr hCatAdmin, uint flags);

        /// <summary>Verifica a assinatura embutida no arquivo. Devolve o código do WinVerifyTrust (0 = válida).</summary>
        public static uint VerificarEmbutida(string caminho)
        {
            WINTRUST_FILE_INFO fi = new WINTRUST_FILE_INFO();
            fi.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO));
            fi.pcwszFilePath = caminho;
            IntPtr pFi = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
            try
            {
                Marshal.StructureToPtr(fi, pFi, false);
                return Chamar(WTD_CHOICE_FILE, pFi);
            }
            finally
            {
                Marshal.DestroyStructure(pFi, typeof(WINTRUST_FILE_INFO));
                Marshal.FreeHGlobal(pFi);
            }
        }

        static uint Chamar(uint escolha, IntPtr uniao)
        {
            WINTRUST_DATA d = new WINTRUST_DATA();
            d.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA));
            d.dwUIChoice = WTD_UI_NONE;
            d.fdwRevocationChecks = WTD_REVOKE_NONE;
            d.dwUnionChoice = escolha;
            d.pUnion = uniao;
            d.dwStateAction = WTD_STATEACTION_IGNORE;
            d.dwProvFlags = WTD_CACHE_ONLY_URL_RETRIEVAL;
            IntPtr pD = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_DATA)));
            try
            {
                Marshal.StructureToPtr(d, pD, false);
                Guid g = AcaoGenericaV2;
                return WinVerifyTrust(new IntPtr(-1), ref g, pD);
            }
            finally { Marshal.FreeHGlobal(pD); }
        }

        /// <summary>Procura o arquivo nos catálogos do Windows (arquivos do sistema não têm assinatura embutida)
        /// e verifica a assinatura do catálogo encontrado.
        /// Tenta SHA-256 (Win8+) e depois SHA-1. Devolve true e o código se achou o catálogo.</summary>
        public static bool VerificarCatalogo(string caminho, out uint codigo)
        {
            codigo = TRUST_E_NOSIGNATURE;
            // Um handle novo por tentativa: o cálculo do hash deixa a posição do arquivo no fim.
            foreach (bool sha256 in new bool[] { true, false })
                using (FileStream fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    if (TentarCatalogo(caminho, fs.SafeFileHandle.DangerousGetHandle(), sha256, out codigo)) return true;
            return false;
        }

        static bool TentarCatalogo(string caminho, IntPtr hArq, bool sha256, out uint codigo)
        {
            codigo = TRUST_E_NOSIGNATURE;
            IntPtr adm = IntPtr.Zero, cat = IntPtr.Zero;
            try
            {
                bool ok;
                if (sha256)
                {
                    try { ok = CryptCATAdminAcquireContext2(out adm, IntPtr.Zero, "SHA256", IntPtr.Zero, 0); }
                    catch (EntryPointNotFoundException) { return false; }   // XP/Vista/7: só SHA-1
                }
                else ok = CryptCATAdminAcquireContext(out adm, IntPtr.Zero, 0);
                if (!ok) return false;

                uint tam = 0;
                if (sha256) CryptCATAdminCalcHashFromFileHandle2(adm, hArq, ref tam, null, 0);
                else CryptCATAdminCalcHashFromFileHandle(hArq, ref tam, null, 0);
                if (tam == 0 || tam > 256) return false;
                byte[] hash = new byte[tam];
                ok = sha256 ? CryptCATAdminCalcHashFromFileHandle2(adm, hArq, ref tam, hash, 0)
                            : CryptCATAdminCalcHashFromFileHandle(hArq, ref tam, hash, 0);
                if (!ok) return false;

                cat = CryptCATAdminEnumCatalogFromHash(adm, hash, tam, 0, IntPtr.Zero);
                if (cat == IntPtr.Zero) return false;
                CATALOG_INFO ci = new CATALOG_INFO();
                ci.cbStruct = (uint)Marshal.SizeOf(typeof(CATALOG_INFO));
                if (!CryptCATCatalogInfoFromContext(cat, ref ci, 0)) return false;

                // O hash do arquivo está num catálogo do sistema: a confiança vem da assinatura do próprio .cat.
                // (Mais robusto que WTD_CHOICE_CATALOG, cuja "member tag" muda de formato entre versões do Windows.)
                codigo = VerificarEmbutida(ci.wszCatalogFile);
                return true;
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
            finally
            {
                if (cat != IntPtr.Zero) CryptCATAdminReleaseCatalogContext(adm, cat, 0);
                if (adm != IntPtr.Zero) CryptCATAdminReleaseContext(adm, 0);
            }
        }
    }
}
