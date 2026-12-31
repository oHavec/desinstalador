using System.ComponentModel;
using Desinstalador.Core;
using Desinstalador.Windows;

namespace Desinstalador;

/// <summary>Um disco na janela de otimização.</summary>
public class ItemDisco(Disco disco) : INotifyPropertyChanged
{
    public Disco Disco { get; } = disco;
    public string Nome => $"{Disco.Nome} ({Disco.Letra}:)";
    public string Tipo => Disco.Tipo switch { TipoDisco.Ssd => "SSD", TipoDisco.Hd => "HD", _ => "Tipo não identificado" };
    public string Espaco => $"{ItemPrograma.FormatarTamanho(Disco.Livre)} livres de {ItemPrograma.FormatarTamanho(Disco.Total)}";
    public double Usado => Disco.Total == 0 ? 0 : 100.0 * (Disco.Total - Disco.Livre) / Disco.Total;

    public string Texto { get; private set; } = disco.Tipo switch
    {
        TipoDisco.Ssd => "Será feito o TRIM, a otimização certa para SSD. Ele não será desfragmentado, para não gastar o disco.",
        TipoDisco.Hd => "Analisando a fragmentação…",
        _ => "O Windows vai escolher a otimização certa para este disco.",
    };
    public Estado Estado { get; private set; } = Estado.NaFila;
    public bool Rodando => Estado == Estado.Rodando;
    public int Progresso { get; private set; }
    public bool SemProgresso => Progresso == 0;

    public void Mudar(Estado estado, string texto, int progresso = 0)
    {
        (Estado, Texto, Progresso) = (estado, texto, progresso);
        PropertyChanged?.Invoke(this, new(null));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
