using System.ComponentModel;
using Desinstalador.Core;
using Desinstalador.Windows;

namespace Desinstalador;

/// <summary>Uma sobra na janela de limpeza.</summary>
public class ItemSobra(string programa, Sobra sobra, long? bytes) : INotifyPropertyChanged
{
    bool _marcada = sobra.Certa;

    public Sobra Sobra { get; } = sobra;
    public string Programa { get; } = programa;
    public long? Bytes { get; } = bytes;
    public string Local => Sobra.Valor is { } v ? $"{Sobra.Local}\\{v}" : Sobra.Local;
    public bool Certa => Sobra.Certa;
    public string Tamanho => Bytes is { } b ? ItemPrograma.FormatarTamanho(b) : "";
    public string Texto { get; private set; } = $"{Tipo(sobra.Tipo)}. {sobra.Motivo}";
    public Estado Estado { get; private set; } = Estado.NaFila;
    public bool Pendente => Estado != Estado.Removido;
    public bool Marcada { get => _marcada; set { _marcada = value; PropertyChanged?.Invoke(this, new(nameof(Marcada))); } }

    static string Tipo(TipoSobra t) => t switch
    {
        TipoSobra.Servico => "Serviço",
        TipoSobra.Tarefa => "Tarefa agendada",
        TipoSobra.ValorRegistro => "Inicialização",
        TipoSobra.ChaveRegistro => "Registro",
        TipoSobra.Atalho => "Atalho",
        _ => "Pasta",
    };

    public void Concluir(string? erro)
    {
        (Estado, Texto) = erro is null ? (Estado.Removido, "Removida. Está guardada no backup.") : (Estado.Falhou, erro);
        _marcada = false;
        PropertyChanged?.Invoke(this, new(null));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
