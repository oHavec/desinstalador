using System.IO;
using System.Text.Json;
using Desinstalador.Core;

namespace Desinstalador.Windows;

/// <summary>Guarda e consulta o que cada instalação monitorada criou.</summary>
static class Monitor
{
    static readonly string Arquivo = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Desinstalador", "instalacoes.jsonl");

    public static void Gravar(InstalacaoMonitorada i)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.AppendAllText(Arquivo, JsonSerializer.Serialize(i) + Environment.NewLine);
    }

    public static IEnumerable<Sobra> ItensDe(Programa p) => Ler()
        .Where(i => i.Id == p.Id || i.Nome.Equals(p.Nome, StringComparison.OrdinalIgnoreCase)).SelectMany(i => i.Itens);

    static List<InstalacaoMonitorada> Ler()
    {
        var lista = new List<InstalacaoMonitorada>();
        try
        {
            foreach (var linha in File.Exists(Arquivo) ? File.ReadLines(Arquivo) : [])
                try { if (JsonSerializer.Deserialize<InstalacaoMonitorada>(linha) is { Itens: not null, Nome: not null } i) lista.Add(i); }
                catch (JsonException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return lista;
    }
}
