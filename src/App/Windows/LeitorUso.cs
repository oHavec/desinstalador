using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Desinstalador.Core;
using Microsoft.Win32;

namespace Desinstalador.Windows;

/// <summary>Reúne os sinais de uso que o Windows guarda. Só leitura, nada sai do computador.</summary>
static partial class LeitorUso
{
    public static List<Evidencia> Ler(out bool atividadeLida)
    {
        var lista = new List<Evidencia>();
        LerUserAssist(lista);
        atividadeLida = LerBam(lista);
        LerProcessos(lista);
        return lista;
    }

    static void LerUserAssist(List<Evidencia> lista)
    {
        using var raiz = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist");
        if (raiz is null) return;
        var cache = new Dictionary<Guid, string?>();
        foreach (var guid in raiz.GetSubKeyNames())
        {
            using var k = raiz.OpenSubKey(guid + @"\Count");
            if (k is null) continue;
            foreach (var valor in k.GetValueNames())
                if (UltimoUso.DataUserAssist(k.GetValue(valor) as byte[]) is { } quando)
                    lista.Add(new(UltimoUso.ResolverPastaConhecida(UltimoUso.Rot13(valor), Conhecida), quando, FonteUso.AbertoPeloUsuario));
        }

        string? Conhecida(Guid g)
        {
            if (!cache.TryGetValue(g, out var pasta))
            {
                pasta = SHGetKnownFolderPath(g, 0, 0, out var ptr) == 0 ? Marshal.PtrToStringUni(ptr) : null;
                Marshal.FreeCoTaskMem(ptr);
                cache[g] = pasta;
            }
            return pasta;
        }
    }

    static bool LerBam(List<Evidencia> lista)
    {
        try
        {
            using var usuario = WindowsIdentity.GetCurrent();
            using var k = Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Services\bam\State\UserSettings\{usuario.User}");
            if (k is null) return false;
            var discos = Discos();
            foreach (var valor in k.GetValueNames())
            {
                if (UltimoUso.DataBam(k.GetValue(valor) as byte[]) is not { } quando) continue;
                var chave = valor;
                foreach (var (dispositivo, letra) in discos)
                    if (valor.StartsWith(dispositivo + "\\", StringComparison.OrdinalIgnoreCase))
                    { chave = letra + valor[dispositivo.Length..]; break; }
                lista.Add(new(chave, quando, FonteUso.Atividade));
            }
            return true;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return false;
        }
    }

    static void LerProcessos(List<Evidencia> lista)
    {
        var agora = DateTime.UtcNow;
        var buffer = new char[1024];
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                var h = OpenProcess(0x1000 /* consulta limitada */, false, p.Id);
                if (h == 0) continue;
                try
                {
                    var n = buffer.Length;
                    if (QueryFullProcessImageName(h, 0, buffer, ref n))
                        lista.Add(new(new string(buffer, 0, n), agora, FonteUso.EmExecucao));
                }
                finally { CloseHandle(h); }
            }
    }

    static List<(string Dispositivo, string Letra)> Discos()
    {
        var r = new List<(string, string)>();
        foreach (var d in Environment.GetLogicalDrives())
        {
            var letra = d.TrimEnd('\\');
            var sb = new StringBuilder(260);
            if (QueryDosDevice(letra, sb, sb.Capacity) > 0) r.Add((sb.ToString(), letra));
        }
        return r;
    }

    [DllImport("shell32.dll")]
    static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, nint token, out nint caminho);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern int QueryDosDevice(string nome, StringBuilder destino, int max);
    [DllImport("kernel32.dll")]
    static extern nint OpenProcess(uint acesso, bool herdar, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    static extern bool QueryFullProcessImageName(nint h, int flags, [Out] char[] nome, ref int tamanho);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(nint h);
}
