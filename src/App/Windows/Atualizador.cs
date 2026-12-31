using System.IO;
using System.Net.Http;
using Desinstalador.Core;

namespace Desinstalador.Windows;

/// <summary>Busca versões novas no GitHub ao abrir. Não envia nenhum dado do computador.</summary>
static class Atualizador
{
    const string Repositorio = "oHavec/desinstalador";
    public static string Executavel => Environment.ProcessPath!;

    /// <summary>Baixa e instala a versão nova. Devolve a versão que passa a valer na próxima abertura, ou null.</summary>
    public static async Task<Version?> Atualizar()
    {
        var novo = Executavel + ".novo";
        try
        {
            File.Delete(Executavel + ".antigo");
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Desinstalador");
            var json = await http.GetStringAsync($"https://api.github.com/repos/{Repositorio}/releases/latest");
            var atual = typeof(Atualizador).Assembly.GetName().Version!;
            if (Atualizacao.Escolher(json, new(atual.Major, atual.Minor, atual.Build), Repositorio) is not { } v) return null;

            await using (var origem = await http.GetStreamAsync(v.Endereco))
            await using (var arquivo = File.Create(novo))
                await origem.CopyToAsync(arquivo);
            return await Task.Run(() => Atualizacao.Trocar(novo, Executavel, v)) ? v.Versao : null;
        }
        // Sem internet, sem versão publicada ou pasta protegida: segue com a versão atual e tenta na próxima vez.
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException
            or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException) { return null; }
        finally { try { File.Delete(novo); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }
}
