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
}
