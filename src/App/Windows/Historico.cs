using System.IO;
using System.Text.Json;
using Desinstalador.Core;

namespace Desinstalador.Windows;

/// <summary>Guarda o que foi desinstalado. A limpeza profunda (etapa 3) usa isto para saber o que procurar.</summary>
static class Historico
{
    static readonly string Arquivo = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Desinstalador", "historico.jsonl");

    public static void Gravar(Programa p, Resultado r)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
            File.AppendAllText(Arquivo, JsonSerializer.Serialize(new
            {
                Quando = DateTime.Now, Estado = r.Estado.ToString(), r.Texto, p.Id, p.Nome, p.Fabricante, p.Versao,
                p.Pasta, p.FamiliaPacote, p.ComandoDesinstalar,
            }) + Environment.NewLine);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Programas já desinstalados pelo app, do mais recente para o mais antigo.</summary>
    public static List<Programa> Desinstalados()
    {
        var lista = new Dictionary<string, Programa>();
        try
        {
            foreach (var linha in File.Exists(Arquivo) ? File.ReadLines(Arquivo) : [])
                try
                {
                    var r = JsonDocument.Parse(linha).RootElement;
                    string? T(string nome) => r.TryGetProperty(nome, out var v) ? v.GetString() : null;
                    if (T("Id") is not { } id || T("Nome") is not { Length: > 0 } nome) continue;
                    lista.Remove(id);
                    if (T("Estado") != nameof(Estado.Removido)) continue;
                    lista[id] = new() { Id = id, Nome = nome, Fabricante = T("Fabricante"), Pasta = T("Pasta"), FamiliaPacote = T("FamiliaPacote"),
                        Origem = T("FamiliaPacote") is null ? Origem.Comum : Origem.Loja };
                }
                catch (Exception e) when (e is JsonException or InvalidOperationException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return lista.Values.Reverse().ToList();
    }
}
