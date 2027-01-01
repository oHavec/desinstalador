namespace Desinstalador.Core;

/// <summary>Diz o que pode ser apagado a partir do mapa de pastas. Na dúvida, bloqueia ou pede cuidado.</summary>
public class RegrasDoMapa(IEnumerable<(string Pasta, string Nome)> programas, string? esteApp = null)
{
    static readonly HashSet<string> DoSistema = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "$Recycle.Bin", "System Volume Information", "Recovery", "Boot", "EFI", "PerfLogs", "Config.Msi", "MSOCache",
        "Documents and Settings", "$WinREAgent", "$SysReset", "$Windows.~BT", "$Windows.~WS", "$GetCurrent", "$WINDOWS.~Q", "OneDriveTemp",
        "pagefile.sys", "hiberfil.sys", "swapfile.sys", "bootmgr", "BOOTNXT", "bootTel.dat", "DumpStack.log", "DumpStack.log.tmp",
    };
    static readonly HashSet<string> Pessoais = new(StringComparer.OrdinalIgnoreCase)
        { "Desktop", "Downloads", "Documents", "Pictures", "Videos", "Music" };
    static readonly HashSet<string> DadosDoWindows = new(StringComparer.OrdinalIgnoreCase)
        { "Microsoft", "Packages", "Package Cache", "WindowsApps", "regid.1991-06.com.microsoft", "USOShared", "USOPrivate", "SoftwareDistribution", "ssh" };
    static readonly HashSet<string> OutrasDoPerfil = new(StringComparer.OrdinalIgnoreCase)
        { "Favorites", "Links", "Contacts", "Searches", "Saved Games", "3D Objects", "Application Data", "Local Settings", "IntelGraphicsProfiles" };

    readonly List<(string Pasta, string Nome)> _programas = programas.OrderByDescending(p => p.Pasta.Length).ToList();

    static Veredito Nao(string motivo) => new(Classe.NaoApagar, motivo);
    static Veredito Cuidado(string motivo) => new(Classe.Cuidado, motivo);

    public Veredito Avaliar(string caminho)
    {
        var c = Pastas.Normalizar(caminho);
        var p = c?.Split('\\') ?? [];
        if (p.Any(x => x is "." or ".." or "")) return Nao("Caminho não reconhecido.");
        if (p.Length == 0) return Nao("Só discos deste computador podem ser limpos por aqui.");
        if (p.Length == 1) return Nao("É o disco inteiro.");
        if (DoSistema.Contains(p[1])) return Nao("É do Windows.");
        if (p[1].Equals("Windows.old", StringComparison.OrdinalIgnoreCase))
            return Nao("É a versão anterior do Windows. Remova em Configurações, Armazenamento, Arquivos temporários.");
        if (esteApp is not null && (Igual(c!, esteApp) || Pastas.Contem(c!, esteApp))) return Nao("É este aplicativo, ou a pasta onde ele está.");

        foreach (var (pasta, nome) in _programas)
        {
            if (Igual(c!, pasta) || Pastas.Contem(pasta, c!)) return Nao($"É do programa {nome}. Desinstale pela lista de programas.");
            if (Pastas.Contem(c!, pasta)) return Nao($"Contém o programa {nome}, que está instalado.");
        }

        return p[1].ToLowerInvariant() switch
        {
            "program files" or "program files (x86)" => ArquivosDeProgramas(p),
            "programdata" => p.Length == 2 ? Nao("Guarda dados de todos os programas. Veja o que há dentro.") : Dados(p[2]),
            "users" => Usuario(p),
            _ => Cuidado("Confira o que há dentro antes de apagar."),
        };
    }

    static Veredito ArquivosDeProgramas(string[] p)
    {
        if (p.Length == 2) return Nao("É onde os programas ficam instalados. Veja o que há dentro.");
        var n = p[2].ToLowerInvariant();
        return n is "common files" or "modifiablewindowsapps" or "internet explorer" or "reference assemblies" or "dotnet" || n.StartsWith("windows") || n.StartsWith("microsoft")
            ? Nao("É do Windows ou da Microsoft.")
            : Cuidado("Não achei um programa instalado nesta pasta, mas pode haver um em uso.");
    }

    static Veredito Dados(string nome) => DadosDoWindows.Contains(nome)
        ? Nao("Guarda dados do Windows e dos aplicativos da Loja.")
        : Cuidado("Dados de um programa. Apagar pode zerar configurações, contas ou jogos salvos.");

    static Veredito Usuario(string[] p)
    {
        if (p.Length == 2) return Nao("Guarda as contas do computador.");
        if (p[2].ToLowerInvariant() is "default" or "default user" or "all users" or "defaultapppool") return Nao("É do Windows.");
        if (p.Length == 3) return Nao("É a pasta de uma conta do computador.");

        var pasta = p[3];
        if (pasta.StartsWith("ntuser", StringComparison.OrdinalIgnoreCase)) return Nao("São as configurações da conta no Windows.");
        if (pasta.Equals("AppData", StringComparison.OrdinalIgnoreCase)) return AppData(p);
        if (pasta.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
            return p.Length == 4 ? Nao("É a pasta do OneDrive. Veja o que há dentro.") : Cuidado("Está no OneDrive: apagar aqui também apaga da nuvem.");
        if (Pessoais.Contains(pasta) || (p[2].Equals("Public", StringComparison.OrdinalIgnoreCase) && pasta.StartsWith("Public ", StringComparison.OrdinalIgnoreCase)))
            return p.Length == 4 ? Nao("É uma pasta padrão do Windows. Veja o que há dentro.")
                : p[^1].Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ? Nao("É do Windows.")
                : new(Classe.PodeApagar, "Arquivo pessoal seu. Confira se ainda precisa dele.");
        if (OutrasDoPerfil.Contains(pasta) && p.Length == 4) return Nao("É uma pasta padrão do Windows. Veja o que há dentro.");
        return Cuidado("Confira o que há dentro antes de apagar.");
    }

    static Veredito AppData(string[] p)
    {
        if (p.Length <= 5) return Nao("Guarda dados de todos os programas. Veja o que há dentro.");
        var nome = p[5];
        if (nome.Equals("Temp", StringComparison.OrdinalIgnoreCase))
            return p.Length == 6 ? Nao("É a pasta de temporários. Marque o que há dentro.") : new(Classe.PodeApagar, "Temporário. Se estiver em uso, o Windows avisa.");
        if (nome.Equals("Programs", StringComparison.OrdinalIgnoreCase))
            return p.Length == 6 ? Nao("É onde alguns programas ficam instalados. Veja o que há dentro.") : Cuidado("Pode ser um programa instalado só para esta conta.");
        if (nome.Equals("Desinstalador", StringComparison.OrdinalIgnoreCase)) return Nao("São os backups deste aplicativo. Exclua em Limpar sobras, Backups.");
        return Dados(nome);
    }

    static bool Igual(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Tira da lista o que já está dentro de outra pasta marcada.</summary>
    public static List<No> SemRepetir(IReadOnlyCollection<No> marcados)
    {
        var todos = marcados.ToHashSet();
        return marcados.Where(n => { for (var p = n.Pai; p is not null; p = p.Pai) if (todos.Contains(p)) return false; return true; }).ToList();
    }
}
