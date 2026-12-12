// EasyT.I - AliviaPC - P/Invoke: kernel32, ntdll, iphlpapi, shell32
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace EasyTI.AliviaPC.Interop
{
    public static class Nativo
    {
        public const uint PROCESS_TERMINATE = 0x0001;
        public const uint PROCESS_VM_READ = 0x0010;
        public const uint PROCESS_QUERY_INFORMATION = 0x0400;
        public const uint PROCESS_SUSPEND_RESUME = 0x0800;
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [StructLayout(LayoutKind.Sequential)]
        public struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile;
            public ulong ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint acesso, bool herdar, int pid);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetProcessIoCounters(IntPtr h, out IO_COUNTERS io);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetProcessTimes(IntPtr h, out long criacao, out long saida, out long kernel, out long usuario);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetSystemTimes(out long ocioso, out long kernel, out long usuario);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool IsWow64Process(IntPtr h, out bool wow64);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder nome, ref int tamanho);
        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("ntdll.dll")]
        public static extern int NtSuspendProcess(IntPtr h);
        [DllImport("ntdll.dll")]
        public static extern int NtResumeProcess(IntPtr h);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        public static extern uint GetExtendedTcpTable(IntPtr tabela, ref int tamanho, bool ordenar, int familia, int classe, uint reservado);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHGetFolderPath(IntPtr hwnd, int csidl, IntPtr token, uint flags, StringBuilder caminho);

        public const int CSIDL_STARTUP = 0x0007;
        public const int CSIDL_COMMON_STARTUP = 0x0018;

        public static bool VistaOuSuperior { get { return Environment.OSVersion.Version.Major >= 6; } }

        /// <summary>Abre o processo só para consulta (acesso limitado no Vista+, que funciona até em processos protegidos).</summary>
        public static IntPtr AbrirParaConsulta(int pid)
        {
            uint acesso = VistaOuSuperior ? PROCESS_QUERY_LIMITED_INFORMATION : PROCESS_QUERY_INFORMATION;
            return OpenProcess(acesso, false, pid);
        }

        public static string CaminhoDoProcesso(int pid)
        {
            if (!VistaOuSuperior) return null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int n = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : null;
            }
            catch (EntryPointNotFoundException) { return null; }
            finally { CloseHandle(h); }
        }

        public static string PastaEspecial(int csidl)
        {
            StringBuilder sb = new StringBuilder(260);
            try { return SHGetFolderPath(IntPtr.Zero, csidl, IntPtr.Zero, 0, sb) == 0 ? sb.ToString() : null; }
            catch { return null; }
        }

        public static bool SistemaDe64Bits
        {
            get
            {
                if (IntPtr.Size == 8) return true;
                try { bool w; return IsWow64Process(GetCurrentProcess(), out w) && w; }
                catch { return false; }
            }
        }

        public static bool Memoria(out ulong total, out ulong livre, out uint carga)
        {
            MEMORYSTATUSEX m = new MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            total = 0; livre = 0; carga = 0;
            if (!GlobalMemoryStatusEx(ref m)) return false;
            total = m.ullTotalPhys; livre = m.ullAvailPhys; carga = m.dwMemoryLoad;
            return true;
        }
    }
}
