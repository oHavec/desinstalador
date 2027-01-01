using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Desinstalador.Core;

namespace Desinstalador.Windows;

public record Disco(char Letra, string Nome, TipoDisco Tipo, long Total, long Livre);

/// <summary>Lê os discos e chama o otimizador do próprio Windows (defrag.exe).</summary>
static class OtimizadorDeDisco
{
    public static List<Disco> Ler()
    {
        var tipos = Tipos();
        var discos = new List<Disco>();
        foreach (var d in DriveInfo.GetDrives())
            try
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady || d.DriveFormat is not ("NTFS" or "ReFS")) continue;
                discos.Add(new(d.Name[0], d.VolumeLabel == "" ? "Disco local" : d.VolumeLabel, tipos.GetValueOrDefault(d.Name[0]), d.TotalSize, d.TotalFreeSpace));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return discos;
    }

    static Dictionary<char, TipoDisco> Tipos()
    {
        var tipos = new Dictionary<char, TipoDisco>();
        try
        {
            const string escopo = @"\\.\root\Microsoft\Windows\Storage";
            var fisicos = new Dictionary<string, TipoDisco>();
            using var discos = new ManagementObjectSearcher(escopo, "SELECT DeviceId, MediaType FROM MSFT_PhysicalDisk");
            foreach (var o in discos.Get()) using (o) fisicos[$"{o["DeviceId"]}"] = Otimizacao.Tipo(Convert.ToInt32(o["MediaType"]));
            using var particoes = new ManagementObjectSearcher(escopo, "SELECT DiskNumber, DriveLetter FROM MSFT_Partition");
            foreach (var o in particoes.Get())
                using (o)
                    if (Convert.ToChar(o["DriveLetter"]) is var letra && char.IsLetter(letra))
                        tipos[char.ToUpperInvariant(letra)] = fisicos.GetValueOrDefault($"{o["DiskNumber"]}");
        }
        // Sem o tipo, o Windows escolhe a otimização certa.
        catch (Exception) { }
        return tipos;
    }

    /// <summary>Porcentagem de arquivos fragmentados e se o Windows recomenda desfragmentar. Só lê.</summary>
    public static (int Fragmentado, bool Recomenda)? Analisar(char letra)
    {
        try
        {
            using var busca = new ManagementObjectSearcher($"SELECT * FROM Win32_Volume WHERE DriveLetter = '{letra}:'");
            foreach (ManagementObject o in busca.Get())
                using (o)
                {
                    using var r = o.InvokeMethod("DefragAnalysis", null, null);
                    if (Convert.ToUInt32(r["ReturnValue"]) != 0) return null;
                    var analise = (ManagementBaseObject)r["DefragAnalysis"];
                    return (Convert.ToInt32(analise["FilePercentFragmentation"]), (bool)r["DefragRecommended"]);
                }
        }
        catch (Exception) { }
        return null;
    }

    /// <summary>Devolve null se deu certo, ou o motivo da falha.</summary>
    public static async Task<string?> Otimizar(Disco d, IProgress<int> progresso, CancellationToken parar)
    {
        if (!Environment.IsPrivilegedProcess) return "O app está sem permissão de administrador.";
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "defrag.exe"), Otimizacao.Argumentos(d.Letra, d.Tipo))
            {
                CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            })!;
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var console = Encoding.GetEncoding((int)GetOEMCP());
            var erros = p.StandardError.ReadToEndAsync(CancellationToken.None);
            using var parada = parar.Register(() => _ = Task.Run(() => Parar(p)));

            var saida = new MemoryStream();
            var bloco = new byte[4096];
            int n;
            while ((n = await p.StandardOutput.BaseStream.ReadAsync(bloco, CancellationToken.None)) > 0)
            {
                saida.Write(bloco, 0, n);
                if (Otimizacao.Progresso(Otimizacao.Texto(saida.ToArray(), console)) is { } v) progresso.Report(v);
            }
            await erros;
            await p.WaitForExitAsync(CancellationToken.None);
            if (parar.IsCancellationRequested) return "Você parou a otimização. O disco continua normal.";
            if (p.ExitCode == 0) return null;
            var motivo = Otimizacao.UltimaLinha(Otimizacao.Texto(saida.ToArray(), console));
            return $"O Windows não otimizou este disco (código {p.ExitCode}). {motivo}".Trim();
        }
        catch (Exception e) { return "Não consegui abrir o otimizador do Windows: " + e.Message; }
    }

    // Ctrl+C deixa o defrag encerrar direito. Se ele não responder, encerra o processo.
    static void Parar(Process p)
    {
        try
        {
            if (AttachConsole((uint)p.Id))
            {
                SetConsoleCtrlHandler(0, true);
                GenerateConsoleCtrlEvent(0, 0);
                p.WaitForExit(10000);
                FreeConsole();
                SetConsoleCtrlHandler(0, false);
            }
            if (!p.HasExited) p.Kill();
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    [DllImport("kernel32.dll")] static extern uint GetOEMCP();
    [DllImport("kernel32.dll")] static extern bool AttachConsole(uint processo);
    [DllImport("kernel32.dll")] static extern bool FreeConsole();
    [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(nint funcao, bool ignorar);
    [DllImport("kernel32.dll")] static extern bool GenerateConsoleCtrlEvent(uint evento, uint grupo);
}
