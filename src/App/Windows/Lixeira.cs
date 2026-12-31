using System.IO;
using System.Runtime.InteropServices;
using Desinstalador.Core;

namespace Desinstalador.Windows;

/// <summary>Manda pastas e arquivos para a Lixeira do Windows.</summary>
static class Lixeira
{
    /// <summary>Devolve null se o item saiu do lugar, ou o motivo da falha.</summary>
    public static Task<string?> Enviar(string caminho, RegrasDoMapa regras, nint janela)
    {
        if (regras.Avaliar(caminho) is { Classe: Classe.NaoApagar } v) return Task.FromResult<string?>("Bloqueado. " + v.Motivo);
        var fim = new TaskCompletionSource<string?>();
        // As janelas do Windows exigem uma thread STA.
        var t = new Thread(() =>
        {
            try { fim.SetResult(Enviar(caminho, janela)); }
            catch (Exception e) { fim.SetResult(e.Message); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        return fim.Task;
    }

    static string? Enviar(string caminho, nint janela)
    {
        if (!Path.Exists(caminho)) return null;
        var op = new Operacao
        {
            Janela = janela,
            Funcao = 3, // FO_DELETE
            De = caminho + "\0\0",
            // ALLOWUNDO (Lixeira) + NOCONFIRMATION + NOCONFIRMMKDIR + NO_CONNECTED_ELEMENTS.
            // WANTNUKEWARNING faz o Windows perguntar quando algo não cabe na Lixeira e seria apagado de vez.
            Opcoes = 0x40 | 0x10 | 0x200 | 0x2000 | 0x4000,
        };
        var codigo = SHFileOperation(ref op);
        if (!Path.Exists(caminho)) return null;
        return op.Cancelada || codigo == 1223 ? "Cancelado. Parte do conteúdo pode já estar na Lixeira."
            : codigo is 5 or 0x78 ? "O Windows não deu permissão."
            : codigo == 32 ? "Está em uso por um programa aberto."
            : $"O Windows não conseguiu mover para a Lixeira (código {codigo}). Pode estar em uso.";
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Operacao
    {
        public nint Janela;
        public uint Funcao;
        [MarshalAs(UnmanagedType.LPWStr)] public string De;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Para;
        public ushort Opcoes;
        [MarshalAs(UnmanagedType.Bool)] public bool Cancelada;
        public nint Nomes;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Titulo;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
    static extern int SHFileOperation(ref Operacao op);
}
