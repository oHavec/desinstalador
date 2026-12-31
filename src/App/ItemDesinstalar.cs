using System.ComponentModel;
using Desinstalador.Core;
using Desinstalador.Windows;

namespace Desinstalador;

/// <summary>Um programa na janela de desinstalação.</summary>
public class ItemDesinstalar(ItemPrograma item) : INotifyPropertyChanged
{
    public ItemPrograma Item { get; } = item;
    public string Nome => Item.Nome;
    public Estado Estado { get; private set; } = Estado.NaFila;
    public string Texto { get; private set; } = string.Join(" ", new[]
    {
        item.Classe == Classe.Cuidado ? "Cuidado: " + item.Motivo : null,
        item.Confianca == Confianca.EmUso ? "Está aberto agora: salve o que estiver fazendo nele." : null,
    }.Where(s => s is not null)) is { Length: > 0 } aviso ? aviso : "Pronto para desinstalar.";
    public bool PodeForcar { get; set; }
    public bool TemAviso { get; } = item.Classe == Classe.Cuidado || item.Confianca == Confianca.EmUso;

    public void Mudar(Estado estado, string texto)
    {
        (Estado, Texto) = (estado, texto);
        PropertyChanged?.Invoke(this, new(null));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
