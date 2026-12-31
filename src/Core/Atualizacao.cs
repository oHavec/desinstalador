using System.Security.Cryptography;
using System.Text.Json;

namespace Desinstalador.Core;

public record VersaoNova(Version Versao, Uri Endereco, string Sha256, long Tamanho);

/// <summary>Regras da atualização: qual versão aceitar, conferir o arquivo e trocar o executável.</summary>
public static class Atualizacao
{
    public const string Arquivo = "Desinstalador.exe";

    /// <summary>Lê a resposta do GitHub. Só aceita versão maior, arquivo do próprio repositório e com SHA-256 informado.</summary>
    public static VersaoNova? Escolher(string json, Version atual, string repositorio)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        if (!Version.TryParse(r.GetProperty("tag_name").GetString()?.TrimStart('v'), out var versao) || versao <= atual) return null;
        foreach (var a in r.GetProperty("assets").EnumerateArray())
        {
            if (a.GetProperty("name").GetString() != Arquivo) continue;
            var digest = a.TryGetProperty("digest", out var d) ? d.GetString() : null;
            var url = a.GetProperty("browser_download_url").GetString();
            if (digest is not { Length: 71 } || !digest.StartsWith("sha256:")) return null;
            if (url is null || !url.StartsWith($"https://github.com/{repositorio}/releases/download/", StringComparison.OrdinalIgnoreCase)) return null;
            return new(versao, new(url), digest[7..], a.GetProperty("size").GetInt64());
        }
        return null;
    }

    /// <summary>Troca o executável, que pode estar aberto. Se algo falhar, o antigo volta para o lugar.</summary>
    public static bool Trocar(string novo, string destino, VersaoNova versao)
    {
        using (var f = new FileStream(novo, FileMode.Open, FileAccess.Read, FileShare.Read))
            if (f.Length != versao.Tamanho || !Convert.ToHexString(SHA256.HashData(f)).Equals(versao.Sha256, StringComparison.OrdinalIgnoreCase))
                return false;
        var antigo = destino + ".antigo";
        File.Delete(antigo);
        File.Move(destino, antigo);
        try { File.Move(novo, destino); }
        catch { File.Move(antigo, destino); throw; }
        return true;
    }
}
