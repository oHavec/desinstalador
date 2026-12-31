namespace Desinstalador.Core;

public enum Origem { Comum, Loja }

public enum Classe { PodeApagar, Cuidado, NaoApagar }

public record Veredito(Classe Classe, string Motivo);

/// <summary>O que foi lido do Windows sobre um programa, sem interpretação.</summary>
public record Programa
{
    public required string Id { get; init; }
    public required string Nome { get; init; }
    public Origem Origem { get; init; }
    public string? Fabricante { get; init; }
    public string? Versao { get; init; }
    public DateTime? InstaladoEm { get; init; }
    public long? TamanhoBytes { get; init; }
    /// <summary>Pasta exclusiva do programa, já sem pastas compartilhadas como Program Files.</summary>
    public string? Pasta { get; init; }
    public string? ComandoDesinstalar { get; init; }
    public string? ComandoSilencioso { get; init; }
    public string? Icone { get; init; }
    /// <summary>Componente que o próprio Windows esconde da lista de aplicativos.</summary>
    public bool Oculto { get; init; }
    public bool RemocaoBloqueada { get; init; }

    // Só para aplicativos da Microsoft Store
    public string? FamiliaPacote { get; init; }
    public bool PacoteDoSistema { get; init; }
    public bool PacoteBase { get; init; }
    public IReadOnlyList<string> DependeDe { get; init; } = [];
}
