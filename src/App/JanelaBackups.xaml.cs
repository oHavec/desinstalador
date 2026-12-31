using System.Windows;
using Desinstalador.Windows;

namespace Desinstalador;

public partial class JanelaBackups : Window
{
    record Linha(Backup Backup, string Detalhe);

    public JanelaBackups()
    {
        InitializeComponent();
        Loaded += async (_, _) => await Carregar();
    }

    async Task Carregar(string? aviso = null)
    {
        var linhas = await Task.Run(() => Backup.Listar().Select(b => new Linha(b,
            $"{b.Quando.ToString("dd/MM/yyyy HH:mm", ItemPrograma.Br)}  ·  {(b.Itens.Count == 1 ? "1 item" : $"{b.Itens.Count} itens")}  ·  {ItemPrograma.FormatarTamanho(b.Tamanho())}")).ToList());
        Lista.ItemsSource = linhas;
        Situacao.Text = aviso ?? (linhas.Count == 0 ? "Nenhum backup guardado."
            : "Restaurar devolve tudo ao lugar. Excluir apaga de vez e libera o espaço: faça isso depois de alguns dias sem problemas.");
    }

    async void Restaurar_Click(object s, RoutedEventArgs e)
    {
        var b = ((Linha)((FrameworkElement)s).DataContext).Backup;
        await Fazer(() => b.Restaurar() is { Count: > 0 } falhas ? "Não voltou: " + string.Join("; ", falhas) : $"As sobras de {b.Nome} voltaram ao lugar.");
    }

    async void Excluir_Click(object s, RoutedEventArgs e)
    {
        var b = ((Linha)((FrameworkElement)s).DataContext).Backup;
        if (MessageBox.Show(this, $"Excluir de vez o backup de {b.Nome}? Não dá para desfazer.", "Excluir backup",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        await Fazer(() => { b.Excluir(); return $"Backup de {b.Nome} excluído."; });
    }

    async Task Fazer(Func<string> acao)
    {
        IsEnabled = false;
        string aviso;
        try { aviso = await Task.Run(acao); }
        catch (Exception e) { aviso = "Não terminou: " + e.Message; }
        IsEnabled = true;
        await Carregar(aviso);
    }
}
