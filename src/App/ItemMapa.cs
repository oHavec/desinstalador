using System.ComponentModel;
using System.Windows;
using Desinstalador.Core;

namespace Desinstalador;

/// <summary>Uma linha do mapa de pastas.</summary>
public class ItemMapa(No no, int nivel, Veredito veredito) : INotifyPropertyChanged
{
    bool _marcado, _aberto;

    public No No { get; } = no;
    public int Nivel { get; } = nivel;
    public string Nome => No.Nome;
    public Thickness Recuo => new(Nivel * 20, 0, 0, 0);
    public bool TemFilhos => No.EhPasta && No.Filhos.Count > 0;
    public string Seta => !TemFilhos ? "" : Aberto ? "▼" : "▶";
    public string Icone => No.EhPasta ? "\uE8B7" : "\uE8A5";
    public string Tamanho => No.Bytes == 0 ? "0 KB" : ItemPrograma.FormatarTamanho(No.Bytes);
    public double Parte => No.Pai is null ? 100 : No.Pai.Bytes == 0 ? 0 : 100.0 * No.Bytes / No.Pai.Bytes;
    public string ParteTexto => Parte.ToString("0", ItemPrograma.Br) + "%";
    public string Arquivos => No.Arquivos.ToString("N0", ItemPrograma.Br);
    public Classe? Classe => No.EhSoma ? null : veredito.Classe;
    public string ClasseTexto => No.EhSoma ? "" : ItemPrograma.NomeDaClasse(veredito.Classe);
    public string Motivo => No.EhSoma ? "Abra a pasta no Explorador para ver um por um."
        : No.SemAcesso ? "O Windows não deixou ler tudo. " + veredito.Motivo : veredito.Motivo;
    public bool PodeMarcar => !No.EhSoma && veredito.Classe != Core.Classe.NaoApagar;

    public bool Aberto { get => _aberto; set { _aberto = value; PropertyChanged?.Invoke(this, new(nameof(Seta))); } }
    public bool Marcado
    {
        get => _marcado;
        set { if (value && !PodeMarcar) return; _marcado = value; PropertyChanged?.Invoke(this, new(nameof(Marcado))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
