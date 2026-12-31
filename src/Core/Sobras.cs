namespace Desinstalador.Core;

public enum TipoSobra { Servico, Tarefa, ValorRegistro, ChaveRegistro, Atalho, Pasta }

/// <param name="Local">Caminho da pasta ou arquivo, chave do registro ou nome da tarefa.</param>
/// <param name="Valor">Nome do valor, só para <see cref="TipoSobra.ValorRegistro"/>.</param>
/// <param name="Certa">A ligação com o programa é clara. Só estas já vêm marcadas.</param>
public record Sobra(TipoSobra Tipo, string Local, string Motivo, bool Certa, string? Valor = null);

public enum Ligacao { Nenhuma, Duvidosa, Certa }

/// <summary>Decide se um nome ou caminho pertence a um programa já desinstalado. Na dúvida, não marca.</summary>
public class AvaliadorDeSobras
{
    static readonly HashSet<string> Genericos =
    [
        "app", "apps", "application", "applications", "bin", "cache", "client", "common", "commonfiles", "config", "data", "desktop",
        "driver", "drivers", "game", "games", "jogos", "install", "installer", "launcher", "player", "programs", "programas", "server", "service",
        "setup", "software", "studio", "support", "system", "temp", "tools", "uninstall", "update", "updater", "user", "users", "x64", "x86",
    ];

    // Pertencem ao Windows ou são compartilhados por muitos programas.
    static readonly string[] Protegidos =
    [
        "microsoft", "windows", "packages", "package cache", "temp", "programs", "common files", "classes", "policies", "clients", "wow6432node",
        "registeredapplications", "odbc", "openssh", "ssh", "history", "temporary internet files", "application data", "connecteddevicesplatform",
        "comms", "crashdumps", "d3dscache", "softwaredistribution", "usoshared", "usoprivate", "regid", "modifiablewindowsapps", "internet explorer",
        "startup", "inicializar", "accessories", "accessibility", "administrative tools", "system tools", "dotnet", "desinstalador", "publishers",
    ];

    readonly IReadOnlyCollection<Programa> _outros;
    readonly HashSet<string> _apelidos = [];
    readonly string _nome, _fabricante;

    /// <summary>Pasta em que o programa estava, e se ela é claramente só dele.</summary>
    public string? Pasta { get; }
    public bool PastaCerta { get; }

    /// <param name="instalados">Programas que continuam no computador. Nada que seja deles é proposto.</param>
    public AvaliadorDeSobras(Programa removido, IEnumerable<Programa> instalados)
    {
        _outros = instalados.Where(p => p.Id != removido.Id).ToList();
        _nome = UltimoUso.ChaveDoNome(removido.Nome);
        _fabricante = UltimoUso.ChaveDoNome(removido.Fabricante ?? "");
        if (_nome.Length > 0) _apelidos.Add(_nome);

        Pasta = Pastas.SoSeExclusiva(removido.Pasta);
        if (Pasta is null) return;
        if (UsadaPorOutro(Pasta)) { Pasta = null; return; }
        var partes = Pasta.Split('\\')[1..];
        PastaCerta = partes[^Math.Min(2, partes.Length)..].Any(LembraONome);
        if (PastaCerta && LembraONome(partes[^1])) _apelidos.Add(UltimoUso.ChaveDoNome(partes[^1]));
    }

    bool LembraONome(string parte)
    {
        var c = UltimoUso.ChaveDoNome(parte);
        if (c.Length < 3 || _nome.Length < 3 || Genericos.Contains(c)) return false;
        return c.Contains(_nome) || (_nome.Contains(c) && !_fabricante.Contains(c));
    }

    public static bool Protegido(string nome) =>
        Protegidos.Any(p => nome.Equals(p, StringComparison.OrdinalIgnoreCase)
            || (p is "microsoft" or "windows" or "regid" && nome.StartsWith(p, StringComparison.OrdinalIgnoreCase)));

    /// <summary>A pasta é de outro programa, está dentro da dele ou contém a dele.</summary>
    public bool UsadaPorOutro(string caminho) => _outros.Any(o => o.Pasta is { } p &&
        (p.Equals(caminho, StringComparison.OrdinalIgnoreCase) || Pastas.Contem(caminho, p) || Pastas.Contem(p, caminho)));

    public bool EhDoFabricante(string nome)
    {
        var c = UltimoUso.ChaveDoNome(nome);
        return c.Length >= 3 && !Protegido(nome) && !Genericos.Contains(c) && _fabricante.StartsWith(c);
    }

    /// <summary>Avalia o nome de uma pasta ou chave.</summary>
    /// <param name="dentroDoFabricante">Está dentro da pasta ou chave do fabricante, onde um nome parcial já basta.</param>
    public Ligacao Nome(string nome, bool dentroDoFabricante = false)
    {
        var c = UltimoUso.ChaveDoNome(nome);
        if (c.Length < 3 || Protegido(nome) || Genericos.Contains(c)) return Ligacao.Nenhuma;
        var nomesDosOutros = _outros.Select(o => UltimoUso.ChaveDoNome(o.Nome)).ToList();
        if (nomesDosOutros.Contains(c)) return Ligacao.Nenhuma;

        if (_apelidos.Contains(c)) return c.Length >= 4 || dentroDoFabricante ? Ligacao.Certa : Ligacao.Duvidosa;
        if (dentroDoFabricante && _nome.Contains(c))
            return nomesDosOutros.Any(o => o.Contains(c)) ? Ligacao.Duvidosa : Ligacao.Certa;
        if (_apelidos.Any(a => a.Length >= 5 && c.StartsWith(a))) return Ligacao.Duvidosa;
        if (!dentroDoFabricante && EhDoFabricante(nome)
            && !_outros.Any(o => UltimoUso.ChaveDoNome(o.Fabricante ?? "").StartsWith(c) || UltimoUso.ChaveDoNome(o.Nome).StartsWith(c)))
            return Ligacao.Duvidosa;
        return Ligacao.Nenhuma;
    }

    /// <summary>Avalia um comando ou atalho pelo arquivo que ele abre.</summary>
    public Ligacao Alvo(string? arquivo) =>
        Pasta is null || Pastas.Normalizar(arquivo) is not { } a || a.Split('\\').Contains("..") || !Pastas.Contem(Pasta, a) ? Ligacao.Nenhuma
        : PastaCerta ? Ligacao.Certa : Ligacao.Duvidosa;

    /// <summary>É a entrada que faz o programa aparecer na lista de instalados.</summary>
    public static bool EhRegistroDeInstalacao(Sobra s) =>
        s.Tipo == TipoSobra.ChaveRegistro && s.Local.Contains(@"\Microsoft\Windows\CurrentVersion\Uninstall\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Caminho no registro da entrada de um programa comum, a partir do Id lido na lista.</summary>
    public static Sobra RegistroDeInstalacao(string id)
    {
        var i = id.IndexOf('|');
        var raiz = id[..i] switch { "HKLM64" => @"HKLM\SOFTWARE", "HKLM32" => @"HKLM\SOFTWARE\WOW6432Node", _ => @"HKCU\Software" };
        return new(TipoSobra.ChaveRegistro, $@"{raiz}\Microsoft\Windows\CurrentVersion\Uninstall\{id[(i + 1)..]}", "Faz o programa aparecer na lista. Sai por último.", true);
    }

    /// <summary>Tira repetições e itens que já estão dentro de outro da lista.</summary>
    public static List<Sobra> Enxugar(IEnumerable<Sobra> sobras)
    {
        var lista = sobras.GroupBy(s => (s.Tipo, s.Local.ToLowerInvariant(), s.Valor?.ToLowerInvariant()))
            .Select(g => g.OrderByDescending(s => s.Certa).First()).ToList();
        return lista.Where(s => !lista.Any(o => o != s && o.Certa == s.Certa && o.Tipo is TipoSobra.Pasta or TipoSobra.ChaveRegistro
                && (o.Tipo == s.Tipo || (o.Tipo == TipoSobra.Pasta && s.Tipo == TipoSobra.Atalho)) && Pastas.Contem(o.Local, s.Local)))
            .OrderByDescending(s => s.Certa).ThenBy(s => s.Tipo).ThenBy(s => s.Local, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Última trava antes de mexer: recusa raízes, pastas do Windows e chaves compartilhadas, venham de onde vierem.</summary>
    public static bool PodeRemover(Sobra s)
    {
        var partes = s.Local.Split('\\');
        if (partes.Any(p => p is "" or "." or "..") && s.Tipo != TipoSobra.Tarefa) return false;
        switch (s.Tipo)
        {
            case TipoSobra.Pasta:
                return Pastas.SoSeExclusiva(s.Local) is not null && !Protegido(partes[^1]);
            case TipoSobra.Atalho:
                return s.Local.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && Pastas.Normalizar(s.Local) is not null;
            case TipoSobra.ChaveRegistro:
                var raiz = partes.Length > 2 && partes[2].Equals("WOW6432Node", StringComparison.OrdinalIgnoreCase) ? 3 : 2;
                if (partes[0] is not ("HKCU" or "HKLM") || partes.Length <= raiz || !partes[1].Equals("Software", StringComparison.OrdinalIgnoreCase)) return false;
                if (s.Local.Contains(@"\CurrentVersion\App Paths\", StringComparison.OrdinalIgnoreCase)) return partes.Length == raiz + 5;
                if (EhRegistroDeInstalacao(s)) return partes.Length == raiz + 5;
                return !Protegido(partes[raiz]) && !Protegido(partes[^1]);
            case TipoSobra.ValorRegistro:
                return !string.IsNullOrEmpty(s.Valor) && partes[^1].ToLowerInvariant() is "run" or "runonce";
            case TipoSobra.Servico:
                return partes.Length == 5 && s.Local.StartsWith(@"HKLM\SYSTEM\CurrentControlSet\Services\", StringComparison.OrdinalIgnoreCase);
            default:
                return s.Local.Length > 1 && s.Local[0] == '\\' && !s.Local.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase);
        }
    }
}
