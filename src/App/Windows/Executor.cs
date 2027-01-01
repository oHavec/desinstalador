using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Desinstalador.Core;
using global::Windows.Management.Deployment;

namespace Desinstalador.Windows;

public enum Estado { NaFila, Rodando, Removido, Pendente, Falhou, Pulado, Pronto }

public record Resultado(Estado Estado, string Texto, bool Reiniciar = false, bool PodeForcar = false);

/// <summary>Roda o desinstalador oficial de um programa e confere no Windows se ele saiu mesmo.</summary>
static class Executor
{
    public static async Task<Resultado> Desinstalar(Programa p, Classe classe, bool semJanelas, CancellationToken naoEsperar)
    {
        if (classe == Classe.NaoApagar) return new(Estado.Falhou, "Bloqueado: este item não deve ser apagado.");
        try { return p.Origem == Origem.Loja ? await Loja(p, naoEsperar) : await Comum(p, semJanelas, naoEsperar); }
        catch (OperationCanceledException) { return new(Estado.Pendente, "Você parou de esperar. O desinstalador pode continuar aberto."); }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return new(Estado.Pendente, "Cancelado no pedido de permissão."); }
        catch (Exception e) { return new(Estado.Falhou, e.Message.Trim()); }
    }

    static async Task<Resultado> Loja(Programa p, CancellationToken naoEsperar)
    {
        var r = await new PackageManager().RemovePackageAsync(p.Id[(p.Id.IndexOf('|') + 1)..]).AsTask(naoEsperar);
        return r.ExtendedErrorCode is { } erro ? new(Estado.Falhou, erro.Message.Trim()) : new(Estado.Removido, "Desinstalado.");
    }

    static async Task<Resultado> Comum(Programa p, bool semJanelas, CancellationToken naoEsperar)
    {
        if (!LeitorRegistro.AindaRegistrado(p.Id)) return new(Estado.Removido, "Já não estava instalado.");
        if (MontadorDeComando.Montar(p, semJanelas, Localizar) is not { } c)
            return new(Estado.Falhou, "O desinstalador dele não existe mais. Use a remoção forçada.", PodeForcar: true);

        var inicio = DateTime.UtcNow.AddSeconds(-1);
        using var processo = Process.Start(new ProcessStartInfo(c.Executavel, c.Argumentos)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(c.Executavel)!,
        });
        var familia = new HashSet<int>();
        if (processo is not null) familia.Add(processo.Id);

        // Muitos desinstaladores abrem uma cópia de si mesmos e fecham: acompanha também os processos filhos.
        DateTime? saiuDoRegistro = null, semProcessos = null;
        while (true)
        {
            await Task.Delay(500, naoEsperar);
            var vivos = await Task.Run(() => AtualizarFamilia(familia, inicio), naoEsperar);
            var agora = DateTime.UtcNow;
            if (LeitorRegistro.AindaRegistrado(p.Id)) saiuDoRegistro = null; else saiuDoRegistro ??= agora;
            if (vivos) semProcessos = null; else semProcessos ??= agora;

            if (saiuDoRegistro is { } s && (semProcessos is not null || agora - s > TimeSpan.FromSeconds(8))) break;
            if (semProcessos is { } v && agora - v > TimeSpan.FromSeconds(12)) break;
        }

        var codigo = processo is { HasExited: true } ? Codigo(processo) : 0;
        var reiniciar = codigo is 3010 or 1641;
        if (saiuDoRegistro is not null)
            return new(Estado.Removido, reiniciar ? "Desinstalado. Falta reiniciar o Windows." : "Desinstalado.", reiniciar);
        if (reiniciar) return new(Estado.Pendente, "Termina quando você reiniciar o Windows.", true);
        if (codigo is 1602 or 1223) return new(Estado.Pendente, "Cancelado no desinstalador.");
        return new(Estado.Pendente, c.Argumentos.Contains("://")
            ? "Termine na janela que abriu e depois clique em Atualizar lista."
            : "Continua instalado. A desinstalação foi cancelada ou não terminou" + (codigo != 0 ? $" (código {codigo})." : "."), PodeForcar: !c.Argumentos.Contains("://"));
    }

    static int Codigo(Process p) { try { return p.ExitCode; } catch (InvalidOperationException) { return 0; } }

    /// <summary>Aceita caminho completo, ferramentas do Windows e o winget. Nunca procura em pastas soltas.</summary>
    static string? Localizar(string nome)
    {
        nome = Environment.ExpandEnvironmentVariables(nome.Trim());
        if (Path.IsPathFullyQualified(nome)) return Path.GetExtension(nome) != "" && File.Exists(nome) ? nome : null;
        if (nome.IndexOfAny(['\\', '/', ':', ' ']) >= 0 || nome == "") return null;
        if (!nome.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) nome += ".exe";
        var pasta = nome.Equals("winget.exe", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps")
            : Environment.SystemDirectory;
        var caminho = Path.Combine(pasta, nome);
        return File.Exists(caminho) ? caminho : null;
    }

    /// <summary>Inclui os filhos novos no conjunto e diz se algum processo dele ainda está aberto.</summary>
    static bool AtualizarFamilia(HashSet<int> familia, DateTime inicio)
    {
        var foto = CreateToolhelp32Snapshot(2, 0);
        if (foto == -1) return false;
        var pares = new List<(int Id, int Pai)>();
        try
        {
            var e = new Entrada { Tamanho = Marshal.SizeOf<Entrada>() };
            for (var ok = Process32First(foto, ref e); ok; ok = Process32Next(foto, ref e)) pares.Add((e.Id, e.Pai));
        }
        finally { CloseHandle(foto); }

        for (var mudou = true; mudou;)
        {
            mudou = false;
            foreach (var (id, pai) in pares)
                if (familia.Contains(pai) && !familia.Contains(id) && NasceuDepois(id, inicio)) mudou = familia.Add(id);
        }
        return pares.Any(x => familia.Contains(x.Id) && NasceuDepois(x.Id, inicio));
    }

    // O Windows reaproveita números de processo; a hora de início evita seguir um processo alheio.
    static bool NasceuDepois(int id, DateTime inicio)
    {
        try { using var p = Process.GetProcessById(id); return p.StartTime.ToUniversalTime() >= inicio; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (Win32Exception) { return true; }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Entrada
    {
        public int Tamanho; public int Uso; public int Id; public nint Heap; public int Modulo; public int Threads;
        public int Pai; public int Prioridade; public int Opcoes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe;
    }
    [DllImport("kernel32.dll")] static extern nint CreateToolhelp32Snapshot(uint opcoes, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(nint h, ref Entrada e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(nint h, ref Entrada e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
}
