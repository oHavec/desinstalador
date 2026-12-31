using System.Text.RegularExpressions;

namespace Desinstalador.Core;

/// <summary>Decide o que pode e o que não pode ser apagado. Na dúvida, escolhe a opção mais segura.</summary>
public static partial class Classificador
{
    const RegexOptions Op = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"driver (booster|easy|updater|support|genius|reviver|talent|max)|drivermax|drivereasy|snappy driver", Op)]
    private static partial Regex AtualizadorDeDriver();

    [GeneratedRegex(@"\bdrivers?\b|\bcontrolador(es)?\b|\bchipset\b|management engine|serial io|rapid storage|dynamic tuning|thermal framework|high definition audio|\bsynaptics\b|\bamd software\b|\bradeon software\b|\bgeforce graphics\b|touchpad|nvidia control panel|painel de controle da nvidia|graphics command center|graphics software", Op)]
    private static partial Regex Driver();

    [GeneratedRegex(@"realtek|synaptics|elan micro|alps electric|goodix|conexant|qualcomm atheros|mediatek", Op)]
    private static partial Regex FabricanteDeDriver();

    [GeneratedRegex(@"visual c\+\+ .*(redistributable|runtime)|visual c\+\+ \d{4}|\.net (core |framework )?.*(runtime|framework|host)|\.net framework|asp\.net core|windows desktop runtime|windows app runtime|windows app sdk|webview2|\bdirectx\b|vulkan run ?time|\bopenal\b|\bphysx\b|\bxna framework\b", Op)]
    private static partial Regex Biblioteca();

    [GeneratedRegex(@"^microsoft edge( update)?$|update health tools|pc health check|integridade do pc|^windows (security|defender)", Op)]
    private static partial Regex ParteDoWindows();

    [GeneratedRegex(@"antiv[ií]rus|\bavast\b|\bavg\b|\bavira\b|kaspersky|bitdefender|\bnorton\b|mcafee|\beset\b|malwarebytes|internet security|endpoint|firewall", Op)]
    private static partial Regex Seguranca();

    [GeneratedRegex(@"bitwarden|1password|lastpass|keepass|dashlane|authenticator|veracrypt", Op)]
    private static partial Regex Senhas();

    [GeneratedRegex(@"\bvpn\b|wireguard|warsaw|certificado|token admin|safenet|safesign", Op)]
    private static partial Regex Acesso();

    [GeneratedRegex(@"onedrive|dropbox|google drive|icloud|\bbackup\b|\bmega(sync)?\b", Op)]
    private static partial Regex Nuvem();

    [GeneratedRegex(@"^python\b|^node\.?js|^git($| )|\bjava\b|\bjdk\b|\bjre\b|windows sdk|software development kit|windows subsystem for linux|subsistema do windows para linux|^docker|android sdk|virtualbox|vmware|\bsql server\b|\bmysql\b|postgresql", Op)]
    private static partial Regex Ferramenta();

    [GeneratedRegex(@"^(amd|nvidia|intel(\(r\)|®)?)\s", Op)]
    private static partial Regex AcompanhaDriver();

    [GeneratedRegex(@"^(dell|hp|hewlett|lenovo|asus|acer|samsung electronics|micro-star|msi$|gigabyte|positivo|vaio|lg electronics)", Op)]
    private static partial Regex FabricanteDoPc();

    [GeneratedRegex(@"^(Microsoft\.WindowsStore|Microsoft\.StorePurchaseApp|Microsoft\.DesktopAppInstaller|Microsoft\.SecHealthUI|Microsoft\.Windows\.|MicrosoftWindows\.|Windows\.|Microsoft\.(VCLibs|NET\.Native|UI\.Xaml|WindowsAppRuntime|WinAppRuntime|Services\.Store))", Op)]
    private static partial Regex PacoteEssencial();

    [GeneratedRegex(@"(Extension|Extensions|LanguageExperiencePack.*|XboxIdentityProvider|GamingServices|WebpImage.*)_", Op)]
    private static partial Regex PacoteExtensao();

    // Aplicativos da Microsoft.Windows.* que são comuns e podem sair sem afetar o sistema.
    [GeneratedRegex(@"^Microsoft\.Windows\.(Photos|DevHome)_", Op)]
    private static partial Regex PacoteComumDoWindows();

    public static IReadOnlyDictionary<string, Veredito> ClassificarTodos(IReadOnlyCollection<Programa> programas)
    {
        var dependentes = programas
            .SelectMany(p => p.DependeDe.Select(d => (Familia: d, p.Nome)))
            .ToLookup(x => x.Familia, x => x.Nome, StringComparer.OrdinalIgnoreCase);

        var resultado = new Dictionary<string, Veredito>();
        foreach (var p in programas)
        {
            var usadoPor = p.FamiliaPacote is null ? [] : dependentes[p.FamiliaPacote].Distinct().ToList();
            var dentro = p.Pasta is null ? [] : programas
                .Where(o => o.Id != p.Id && !o.Oculto && o.Pasta is not null && Pastas.Contem(p.Pasta, o.Pasta))
                .Select(o => o.Nome).Distinct().ToList();
            resultado[p.Id] = Classificar(p, usadoPor, dentro);
        }
        return resultado;
    }

    public static Veredito Classificar(Programa p, IReadOnlyList<string> usadoPor, IReadOnlyList<string> instaladosDentro)
    {
        var nome = p.Nome;
        var fabricante = p.Fabricante ?? "";
        var microsoft = fabricante.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);

        // 1. Não apagar
        if (usadoPor.Count > 0) return Nao($"É usado por {Listar(usadoPor)}.");
        if (p.PacoteBase) return Nao("É uma biblioteca que outros aplicativos usam para funcionar.");
        if (p.PacoteDoSistema) return Nao("Faz parte do Windows.");
        if (p.FamiliaPacote is { } f && PacoteEssencial().IsMatch(f) && !PacoteComumDoWindows().IsMatch(f))
            return Nao("Faz parte do Windows ou da Microsoft Store.");
        if (p.RemocaoBloqueada) return Nao("O fabricante marcou este item como não removível.");
        if (Biblioteca().IsMatch(nome)) return Nao("É uma biblioteca que outros programas e jogos usam para abrir.");
        if (ParteDoWindows().IsMatch(nome) && (microsoft || fabricante == "")) return Nao("Faz parte do Windows.");
        if (!AtualizadorDeDriver().IsMatch(nome))
        {
            if (Driver().IsMatch(nome)) return Nao("É um driver: faz uma peça do computador funcionar.");
            if (FabricanteDeDriver().IsMatch(fabricante)) return Nao("Vem de um fabricante de drivers e pode controlar som, rede ou touchpad.");
        }

        // 2. Cuidado
        if (instaladosDentro.Count > 0) return Cuidado($"Apagar pode levar junto {Listar(instaladosDentro)}, que fica na mesma pasta.");
        if (Seguranca().IsMatch(nome)) return Cuidado("Protege o computador. Confira se outro antivírus está ativo antes de tirar.");
        if (Senhas().IsMatch(nome)) return Cuidado("Pode guardar senhas ou arquivos protegidos. Faça uma cópia antes.");
        if (Acesso().IsMatch(nome)) return Cuidado("Pode ser necessário para o banco, o trabalho ou o certificado digital.");
        if (Nuvem().IsMatch(nome)) return Cuidado("Sincroniza ou guarda arquivos. Confira se tudo já está salvo.");
        if (Ferramenta().IsMatch(nome)) return Cuidado("Outros programas ou projetos podem depender dele.");
        if (p.FamiliaPacote is { } e && PacoteExtensao().IsMatch(e)) return Cuidado("Dá suporte a formatos, idiomas ou jogos usados por outros aplicativos.");
        if (AcompanhaDriver().IsMatch(nome)) return Cuidado("Acompanha o driver do processador ou da placa de vídeo. Você pode perder algum recurso.");
        if (FabricanteDoPc().IsMatch(fabricante)) return Cuidado("Pode ser do fabricante do computador e controlar teclas, bateria ou atualizações.");
        if (p.Oculto) return Cuidado("O Windows esconde este item da lista normal. Costuma ser parte de outro programa.");
        if (p.Origem == Origem.Comum && string.IsNullOrWhiteSpace(p.ComandoDesinstalar)) return Cuidado("Não tem um desinstalador registrado.");
        if (string.IsNullOrWhiteSpace(fabricante)) return Cuidado("O fabricante não foi informado. Confira o que é antes de apagar.");

        // 3. Pode apagar
        return new(Classe.PodeApagar, "Não achei nada que dependa dele.");
    }

    static Veredito Nao(string motivo) => new(Classe.NaoApagar, motivo);
    static Veredito Cuidado(string motivo) => new(Classe.Cuidado, motivo);

    static string Listar(IReadOnlyList<string> nomes) => nomes.Count switch
    {
        1 => nomes[0],
        2 => $"{nomes[0]} e {nomes[1]}",
        _ => $"{nomes[0]}, {nomes[1]} e mais {nomes.Count - 2}",
    };
}
