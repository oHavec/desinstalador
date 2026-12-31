using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Desinstalador.Core;

namespace Desinstalador;

/// <summary>Uma linha da lista.</summary>
public class ItemPrograma(Programa programa, Veredito veredito, Uso uso) : INotifyPropertyChanged
{
    public static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    ImageSource? _icone;
    long? _tamanho = programa.TamanhoBytes;
    bool _marcado;

    public Programa Programa { get; } = programa;
    public string Nome => Programa.Nome;
    public string Inicial => Nome[..1].ToUpper(Br);
    public string Detalhe => string.Join("  ·  ", new[]
        { Programa.Fabricante ?? "Fabricante desconhecido", Programa.Versao, Programa.Origem == Origem.Loja ? "Microsoft Store" : null }
        .Where(s => !string.IsNullOrWhiteSpace(s)));

    public Classe Classe => veredito.Classe;
    public string Motivo => veredito.Motivo;
    public string ClasseTexto => NomeDaClasse(Classe);
    public bool PodeMarcar => Classe != Classe.NaoApagar;

    public Confianca Confianca => uso.Confianca;
    public string UsoTexto => UltimoUso.Texto(uso, DateTime.Now);
    public string UsoDetalhe => uso.Confianca switch
    {
        Confianca.Desconhecido or Confianca.EmUso => "",
        Confianca.Estimado => uso.Quando!.Value.ToLocalTime().ToString("dd/MM/yyyy", Br) + " (estimado)",
        _ => uso.Quando!.Value.ToLocalTime().ToString("dd/MM/yyyy", Br),
    };
    public string UsoExplicacao => uso.Explicacao;
    // Sem registro vai para o fim ao ordenar do uso mais antigo para o mais recente.
    public DateTime UsoOrdem => uso.Quando ?? DateTime.MaxValue;

    public string InstaladoTexto => Programa.InstaladoEm?.ToString("dd/MM/yyyy", Br) ?? "—";
    public DateTime InstaladoOrdem => Programa.InstaladoEm ?? DateTime.MaxValue;

    public long? Tamanho { get => _tamanho; set { _tamanho = value; Avisar(); Avisar(nameof(TamanhoTexto)); Avisar(nameof(TamanhoOrdem)); } }
    public string TamanhoTexto => Tamanho is { } t ? FormatarTamanho(t) : "—";
    public long TamanhoOrdem => Tamanho ?? -1;

    public ImageSource? Icone { get => _icone; set { _icone = value; Avisar(); } }
    public bool Marcado { get => _marcado; set { if (_marcado == value || (value && !PodeMarcar)) return; _marcado = value; Avisar(); } }

    public static string NomeDaClasse(Classe c) => c switch
    {
        Classe.PodeApagar => "Pode apagar",
        Classe.Cuidado => "Cuidado",
        _ => "Não apagar",
    };

    public static string FormatarTamanho(long bytes) => bytes switch
    {
        >= 1L << 30 => (bytes / (double)(1L << 30)).ToString("0.0", Br) + " GB",
        >= 1L << 20 => (bytes / (double)(1L << 20)).ToString("0", Br) + " MB",
        _ => Math.Max(1, bytes >> 10).ToString(Br) + " KB",
    };

    public event PropertyChangedEventHandler? PropertyChanged;
    void Avisar([CallerMemberName] string? nome = null) => PropertyChanged?.Invoke(this, new(nome));
}
