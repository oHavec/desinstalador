using System.ComponentModel;
using System.Windows;
using Desinstalador.Core;
using Desinstalador.Windows;

namespace Desinstalador;

public partial class JanelaDiscos : Window
{
    List<ItemDisco> _itens = [];
    CancellationTokenSource? _parar;
    bool _fechar;

    public JanelaDiscos()
    {
        InitializeComponent();
        Loaded += async (_, _) => await Carregar();
    }

    async Task Carregar()
    {
        _itens = (await Task.Run(OtimizadorDeDisco.Ler)).Select(d => new ItemDisco(d)).ToList();
        Lista.ItemsSource = _itens;
        if (_itens.Count == 0) { Situacao.Text = "Não encontrei nenhum disco que o Windows possa otimizar."; return; }
        Situacao.Text = "Usa o otimizador do próprio Windows. Seus arquivos não são apagados, e você pode continuar usando o computador.";
        // O Windows só faz uma operação por vez em cada disco: os botões esperam a análise.
        foreach (var i in _itens.Where(i => i.Disco.Tipo == TipoDisco.Hd))
        {
            var r = await Task.Run(() => OtimizadorDeDisco.Analisar(i.Disco.Letra));
            i.Mudar(Estado.NaFila, r is not { } a ? "Será desfragmentado. Não consegui medir a fragmentação antes."
                : $"{a.Fragmentado}% fragmentado. " + (a.Recomenda ? "Vale a pena desfragmentar. Pode levar horas." : "Não precisa desfragmentar agora."));
        }
        BotaoTodos.IsEnabled = true;
    }

    async void Um_Click(object s, RoutedEventArgs e) => await Otimizar([(ItemDisco)((FrameworkElement)s).DataContext]);
    async void Todos_Click(object s, RoutedEventArgs e) => await Otimizar(_itens);

    async Task Otimizar(List<ItemDisco> itens)
    {
        _parar = new();
        BotaoTodos.IsEnabled = false;
        BotaoParar.IsEnabled = true;
        BotaoParar.Visibility = Visibility.Visible;
        foreach (var i in itens)
        {
            if (_parar.IsCancellationRequested) break;
            var fazendo = i.Disco.Tipo switch { TipoDisco.Ssd => "Fazendo o TRIM", TipoDisco.Hd => "Desfragmentando", _ => "Otimizando" };
            i.Mudar(Estado.Rodando, fazendo + "…");
            var progresso = new Progress<int>(v => { if (i.Rodando && v > 0) i.Mudar(Estado.Rodando, $"{fazendo}: {v}% desta fase", v); });
            var erro = await OtimizadorDeDisco.Otimizar(i.Disco, progresso, _parar.Token);
            i.Mudar(erro is null ? Estado.Pronto : _parar.IsCancellationRequested ? Estado.Pulado : Estado.Falhou,
                erro ?? $"Otimizado às {DateTime.Now:HH:mm}.");
        }
        _parar = null;
        BotaoParar.Visibility = Visibility.Collapsed;
        BotaoTodos.IsEnabled = true;
        if (_fechar) Close();
    }

    void Parar_Click(object s, RoutedEventArgs e) => Parar();

    void Parar()
    {
        BotaoParar.IsEnabled = false;
        _parar?.Cancel();
    }

    void Fechando(object? s, CancelEventArgs e)
    {
        if (_parar is null) return;
        e.Cancel = true;
        if (_fechar || MessageBox.Show(this, "Parar a otimização e fechar?", "Otimizar discos", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _fechar = true;
        Parar();
        if (_parar is null) e.Cancel = false;
    }
}
