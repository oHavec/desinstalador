using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Desinstalador.Core;

public enum FonteUso
{
    /// <summary>Aberto por você no menu Iniciar, na barra de tarefas ou no Explorador.</summary>
    AbertoPeloUsuario,
    /// <summary>Atividade registrada pelo Windows, que também pode ter ocorrido em segundo plano.</summary>
    Atividade,
    EmExecucao,
}

public enum Confianca { Desconhecido, Estimado, Confirmado, EmUso }

/// <param name="Chave">Caminho do executável, nome do atalho (.lnk) ou identificador do aplicativo.</param>
public record Evidencia(string Chave, DateTime Quando, FonteUso Fonte);

public record Uso(Confianca Confianca, DateTime? Quando, string Explicacao)
{
    public static readonly Uso Nenhum = new(Confianca.Desconhecido, null,
        "O Windows não guardou registro de uso. Isso não quer dizer que o programa nunca foi usado.");
}

public static class UltimoUso
{
    static readonly string[] NomesDeManutencao =
        ["unins", "uninst", "setup", "install", "updat", "crash", "helper", "report", "maintenance", "repair"];

    /// <summary>Decodifica o nome de um valor do UserAssist (ROT13).</summary>
    public static string Rot13(string s) => string.Create(s.Length, s, static (d, o) =>
    {
        for (var i = 0; i < o.Length; i++)
            d[i] = o[i] switch
            {
                >= 'a' and <= 'z' => (char)('a' + (o[i] - 'a' + 13) % 26),
                >= 'A' and <= 'Z' => (char)('A' + (o[i] - 'A' + 13) % 26),
                var c => c,
            };
    });

    /// <summary>Data da última abertura num registro do UserAssist (72 bytes, FILETIME na posição 60).</summary>
    public static DateTime? DataUserAssist(byte[]? dados) =>
        dados is { Length: >= 68 } ? LerData(dados.AsSpan(60, 8)) : null;

    /// <summary>Data num registro do BAM (FILETIME nos 8 primeiros bytes).</summary>
    public static DateTime? DataBam(byte[]? dados) =>
        dados is { Length: >= 8 } ? LerData(dados.AsSpan(0, 8)) : null;

    static DateTime? LerData(ReadOnlySpan<byte> bytes)
    {
        var v = BinaryPrimitives.ReadInt64LittleEndian(bytes);
        if (v <= 0 || v > DateTime.MaxValue.ToFileTimeUtc()) return null;
        var d = DateTime.FromFileTimeUtc(v);
        return d.Year >= 2000 && d <= DateTime.UtcNow.AddDays(1) ? d : null;
    }

    /// <summary>Troca o prefixo {GUID} de pasta conhecida pelo caminho real.</summary>
    public static string ResolverPastaConhecida(string chave, Func<Guid, string?> resolver)
    {
        if (chave.Length < 39 || chave[0] != '{' || chave[37] != '}' || chave[38] != '\\') return chave;
        return Guid.TryParse(chave.AsSpan(0, 38), out var g) && resolver(g) is { } pasta
            ? pasta.TrimEnd('\\') + chave[38..] : chave;
    }

    public static IReadOnlyDictionary<string, Uso> Calcular(
        IReadOnlyCollection<Programa> programas, IEnumerable<Evidencia> evidencias)
    {
        var porFamilia = programas.Where(p => p.FamiliaPacote is not null)
            .ToLookup(p => p.FamiliaPacote!, StringComparer.OrdinalIgnoreCase);
        var comuns = programas.Where(p => p.Origem == Origem.Comum).ToList();
        var comPasta = comuns.Where(p => p.Pasta is not null).ToList();
        var porNome = comuns.ToLookup(p => ChaveDoNome(p.Nome));
        var achados = new Dictionary<string, List<Evidencia>>();

        foreach (var e in evidencias)
            foreach (var p in Donos(e.Chave))
            {
                if (!achados.TryGetValue(p.Id, out var lista)) achados[p.Id] = lista = [];
                lista.Add(e);
            }

        return programas.ToDictionary(p => p.Id, p => achados.TryGetValue(p.Id, out var l) ? Resumir(l) : Uso.Nenhum);

        IEnumerable<Programa> Donos(string chave)
        {
            var arquivo = Pastas.NomeDoArquivo(chave);

            if (chave.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                return porNome[ChaveDoNome(arquivo[..^4])];

            if (Pastas.Normalizar(chave) is { } caminho)
            {
                // Atualizadores e desinstaladores rodam sozinhos: não contam como uso.
                if (NomesDeManutencao.Any(n => arquivo.Contains(n, StringComparison.OrdinalIgnoreCase))) return [];
                var donos = comPasta.Where(p => Pastas.Contem(p.Pasta!, caminho)).ToList();
                if (donos.Count == 0) return [];
                // Um jogo dentro da pasta da Steam conta para o jogo, não para a Steam.
                var maior = donos.Max(p => p.Pasta!.Length);
                return donos.Where(p => p.Pasta!.Length == maior);
            }

            var familia = chave.Split('!')[0];
            return porFamilia.Contains(familia) ? porFamilia[familia] : porNome[ChaveDoNome(chave)];
        }
    }

    static Uso Resumir(List<Evidencia> lista)
    {
        if (lista.Any(e => e.Fonte == FonteUso.EmExecucao))
            return new(Confianca.EmUso, DateTime.UtcNow, "Está aberto ou rodando em segundo plano agora.");

        var aberto = Maior(FonteUso.AbertoPeloUsuario);
        var atividade = Maior(FonteUso.Atividade);
        if (aberto is { } a && (atividade is null || atividade.Value - a < TimeSpan.FromDays(1)))
            return new(Confianca.Confirmado, a, "Data em que você abriu o programa, segundo o Windows.");

        var texto = "Data estimada: o Windows registrou atividade, mas pode ter sido em segundo plano.";
        if (aberto is { } b)
            texto += " Última abertura confirmada: " + b.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + ".";
        return new(Confianca.Estimado, atividade, texto);

        DateTime? Maior(FonteUso f) => lista.Where(e => e.Fonte == f).Select(e => (DateTime?)e.Quando).Max();
    }

    /// <summary>Nome sem versão, arquitetura e pontuação, para casar "7-Zip 24.08 (x64)" com o atalho "7-Zip".</summary>
    public static string ChaveDoNome(string nome)
    {
        var sb = new StringBuilder();
        foreach (var palavra in nome.ToLowerInvariant().Split([' ', '(', ')', ',', '_', '-'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (palavra is "x64" or "x86" or "64" or "32" or "bit" or "bits" or "version" or "versão" or "user") continue;
            if (palavra.Contains('.') && palavra.TrimStart('v').All(c => char.IsDigit(c) || c == '.')) continue;
            foreach (var c in palavra) if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    public static string Texto(Uso uso, DateTime agoraLocal)
    {
        if (uso.Confianca == Confianca.EmUso) return "Em uso agora";
        if (uso.Quando is not { } q) return "Sem registro";
        var dias = (agoraLocal.Date - q.ToLocalTime().Date).Days;
        return dias switch
        {
            <= 0 => "Hoje",
            1 => "Ontem",
            < 30 => $"Há {dias} dias",
            < 60 => "Há 1 mês",
            < 365 => $"Há {dias / 30} meses",
            < 730 => "Há 1 ano",
            _ => $"Há {dias / 365} anos",
        };
    }
}
