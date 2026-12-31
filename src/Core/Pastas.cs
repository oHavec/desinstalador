namespace Desinstalador.Core;

/// <summary>Regras de caminhos do Windows. Não usa System.IO.Path para poder ser testado em qualquer sistema.</summary>
public static class Pastas
{
    static readonly string[] NomesCompartilhados =
    [
        "program files", "program files (x86)", "programdata", "users", "windows", "common files",
        "appdata", "local", "roaming", "locallow", "programs", "package cache", "temp",
        "installshield installation information", "windowsapps", "desktop", "downloads", "documents",
    ];

    public static string? Normalizar(string? caminho)
    {
        if (string.IsNullOrWhiteSpace(caminho)) return null;
        var c = caminho.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
        return c.Length >= 2 && c[1] == ':' && char.IsLetter(c[0]) ? c : null;
    }

    /// <summary>
    /// Devolve a pasta só quando ela pertence a um programa. Raiz do disco, Windows, Program Files,
    /// perfil do usuário e afins devolvem null: tratá-las como "do programa" seria perigoso na limpeza.
    /// </summary>
    public static string? SoSeExclusiva(string? caminho)
    {
        var c = Normalizar(caminho);
        if (c is null) return null;
        var partes = c.Split('\\');
        if (partes.Length < 2 || partes.Any(p => p is "." or ".." or "")) return null;
        var ultima = partes[^1].ToLowerInvariant();
        if (NomesCompartilhados.Contains(ultima)) return null;
        var segunda = partes[1].ToLowerInvariant();
        if (segunda is "windows" or "$recycle.bin" or "system volume information") return null;
        if (segunda == "users" && partes.Length <= 3) return null;
        if (partes.Any(p => p.Equals("Package Cache", StringComparison.OrdinalIgnoreCase)
                         || p.Equals("InstallShield Installation Information", StringComparison.OrdinalIgnoreCase))) return null;
        return c;
    }

    public static string? PastaDoArquivo(string? arquivo)
    {
        var c = Normalizar(arquivo);
        if (c is null) return null;
        var i = c.LastIndexOf('\\');
        return i <= 2 ? null : c[..i];
    }

    public static string NomeDoArquivo(string caminho) => caminho[(caminho.LastIndexOf('\\') + 1)..];

    public static bool Contem(string pasta, string caminho) =>
        caminho.StartsWith(pasta.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Extrai o executável de uma linha de comando, com ou sem aspas.</summary>
    public static string? ExecutavelDoComando(string? comando)
    {
        if (string.IsNullOrWhiteSpace(comando)) return null;
        var c = comando.Trim();
        if (c[0] == '"')
        {
            var fim = c.IndexOf('"', 1);
            return fim > 1 ? Normalizar(c[1..fim]) : null;
        }
        var exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? Normalizar(c[..(exe + 4)]) : null;
    }

    /// <summary>Separa "C:\x\app.exe,0" em arquivo e índice do ícone.</summary>
    public static (string? Arquivo, int Indice) SepararIcone(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return (null, 0);
        var v = valor.Trim();
        var virgula = v.LastIndexOf(',');
        if (virgula > 2 && int.TryParse(v[(virgula + 1)..].Trim(), out var indice))
            return (Normalizar(v[..virgula]), indice);
        return (Normalizar(v), 0);
    }

    public static string? DescobrirPasta(string? local, string? icone, string? comando) =>
        SoSeExclusiva(local)
        ?? SoSeExclusiva(PastaDoArquivo(SepararIcone(icone).Arquivo))
        ?? SoSeExclusiva(PastaDoArquivo(ExecutavelDoComando(comando)));
}
