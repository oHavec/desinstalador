using System.Runtime.InteropServices;

namespace Desinstalador.Windows;

/// <summary>Detalhes do NTFS que o .NET não mostra.</summary>
static class LeitorDeArquivos
{
    /// <summary>Junção ou link simbólico. Pastas do OneDrive também são "reparse points", mas têm conteúdo próprio.</summary>
    public static bool EhLigacao(string pasta)
    {
        var h = FindFirstFile(Longo(pasta), out var d);
        if (h == -1) return true;
        FindClose(h);
        return d.Reservado0 is 0xA0000003 or 0xA000000C;
    }

    public static long? TamanhoNoDisco(string arquivo)
    {
        var baixo = GetCompressedFileSize(Longo(arquivo), out var alto);
        return baixo == uint.MaxValue && Marshal.GetLastPInvokeError() != 0 ? null : ((long)alto << 32) | baixo;
    }

    static string Longo(string c) => c.StartsWith(@"\\") ? c : @"\\?\" + c;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Dados
    {
        public uint Atributos;
        public uint C1, C2, A1, A2, G1, G2;
        public uint TamanhoAlto, TamanhoBaixo, Reservado0, Reservado1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Nome;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string NomeCurto;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindFirstFileW")]
    static extern nint FindFirstFile(string caminho, out Dados dados);
    [DllImport("kernel32.dll")] static extern bool FindClose(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetCompressedFileSizeW", SetLastError = true)]
    static extern uint GetCompressedFileSize(string caminho, out uint alto);
}
