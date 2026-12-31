using System.Text.RegularExpressions;

namespace Desinstalador.Core;

/// <param name="SemJanelas">O desinstalador não deve pedir nada ao usuário.</param>
public record Comando(string Executavel, string Argumentos, bool SemJanelas);

/// <summary>Transforma o texto do registro num comando seguro de rodar, ou devolve null se não der para confiar nele.</summary>
public static partial class MontadorDeComando
{
    [GeneratedRegex(@"\{[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\}", RegexOptions.IgnoreCase)]
    private static partial Regex CodigoMsi();

    /// <param name="localizar">Recebe um caminho completo ou só um nome e devolve o caminho completo se o arquivo existir.</param>
    public static Comando? Montar(Programa p, bool preferirSemJanelas, Func<string, string?> localizar)
    {
        if (preferirSemJanelas && Separar(p.ComandoSilencioso, localizar) is { } quieto)
            return Msi(quieto, true) ?? new(quieto.Exe, quieto.Args, true);
        if (Separar(p.ComandoDesinstalar ?? p.ComandoSilencioso, localizar) is not { } normal) return null;
        return EhMsi(normal.Exe) ? Msi(normal, preferirSemJanelas) : new(normal.Exe, normal.Args, false);
    }

    static bool EhMsi(string exe) => Pastas.NomeDoArquivo(exe).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase);

    // Muitos registros trazem "/I" (reparar/alterar) no lugar de "/X". Aqui sempre desinstala.
    static Comando? Msi((string Exe, string Args) c, bool semJanelas) =>
        EhMsi(c.Exe) && CodigoMsi().Match(c.Args) is { Success: true } m
            ? new(c.Exe, $"/x{m.Value} /norestart{(semJanelas ? " /qb" : "")}", semJanelas) : null;

    /// <summary>Separa executável e argumentos. Sem aspas, só aceita um caminho que exista de verdade.</summary>
    public static (string Exe, string Args)? Separar(string? comando, Func<string, string?> localizar)
    {
        var c = comando?.Trim();
        if (string.IsNullOrEmpty(c)) return null;
        if (c[0] == '"')
        {
            var fim = c.IndexOf('"', 1);
            return fim > 1 && localizar(c[1..fim]) is { } exe ? (exe, c[(fim + 1)..].Trim()) : null;
        }
        // "C:\Program Files\App\un.exe /S": testa cada espaço, do caminho mais curto ao mais longo.
        for (var i = c.IndexOf(' '); ; i = c.IndexOf(' ', i + 1))
        {
            var fim = i < 0 ? c.Length : i;
            if (localizar(c[..fim]) is { } exe) return (exe, c[fim..].Trim());
            if (i < 0) return null;
        }
    }
}
