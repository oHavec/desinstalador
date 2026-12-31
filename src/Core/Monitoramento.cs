namespace Desinstalador.Core;

/// <summary>O que surgiu no computador enquanto um programa era instalado.</summary>
public record InstalacaoMonitorada(string Id, string Nome, DateTime Quando, List<Sobra> Itens);

public static class Monitoramento
{
    /// <summary>Compara duas fotos e devolve só o que é novo, sem repetir o que está dentro de outro item novo.</summary>
    public static List<Sobra> Novidades(IReadOnlySet<Sobra> antes, IReadOnlySet<Sobra> depois) =>
        AvaliadorDeSobras.Enxugar(depois.Where(s => !antes.Contains(s)).Where(AvaliadorDeSobras.PodeRemover));
}
