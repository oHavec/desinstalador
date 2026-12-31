using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using Desinstalador.Core;
using Desinstalador.Windows;
using global::Windows.ApplicationModel;

namespace Desinstalador;

public partial class JanelaSobras : Window
{
    List<ItemSobra> _itens = [];
    bool _limpando;

    public JanelaSobras(IReadOnlyList<Programa> removidos)
    {
        InitializeComponent();
        Loaded += async (_, _) => await Procurar(removidos);
    }

    async Task Procurar(IReadOnlyList<Programa> removidos)
    {
        Situacao.Text = removidos.Count == 1 ? $"Olhando pastas, atalhos e registro de {removidos[0].Nome}." : $"Olhando pastas, atalhos e registro de {removidos.Count} programas.";
        try { _itens = await Task.Run(() => Buscar(removidos)); }
        catch (Exception e)
        {
            Terminar("A busca não terminou", "Nada foi removido. " + e.Message);
            return;
        }
        foreach (var i in _itens) i.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ItemSobra.Marcada)) Contar(); };
        var visao = new ListCollectionView(_itens);
        visao.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ItemSobra.Programa)));
        Lista.ItemsSource = visao;
        if (_itens.Count == 0) Terminar("Nenhuma sobra encontrada", "Não achei nada ligado aos programas que você desinstalou por aqui.");
        else Terminar(_itens.Count == 1 ? "1 sobra encontrada" : $"{_itens.Count} sobras encontradas",
            "Só o que tem ligação clara já vem marcado. Pastas podem ter configurações e jogos salvos: confira antes.");
    }

    static List<ItemSobra> Buscar(IReadOnlyList<Programa> removidos)
    {
        var instalados = LeitorRegistro.Ler();
        // Sem saber o que ainda está instalado, a busca poderia propor pastas de outros programas.
        instalados.AddRange(LeitorLoja.Ler(new Dictionary<string, Package>()));
        var vistos = new HashSet<(TipoSobra, string, string?)>();
        return removidos.Where(p => !instalados.Any(i => i.Id == p.Id || i.Nome.Equals(p.Nome, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(p => BuscadorDeSobras.Buscar(p, instalados)
                .Where(s => vistos.Add((s.Tipo, s.Local.ToLowerInvariant(), s.Valor)))
                .Select(s => new ItemSobra(p.Nome, s, s.Tipo == TipoSobra.Pasta ? Detalhes.TamanhoDaPasta(s.Local, default) : null)))
            .ToList();
    }

    void Terminar(string titulo, string situacao)
    {
        (Titulo.Text, Situacao.Text) = (titulo, situacao);
        Barra.Visibility = Visibility.Collapsed;
        Contar();
    }

    void Contar()
    {
        var m = _itens.Where(i => i.Marcada && i.Pendente).ToList();
        BotaoLimpar.IsEnabled = m.Count > 0 && !_limpando;
        BotaoLimpar.Content = m.Count == 0 ? "Limpar marcadas" : $"Limpar marcadas ({m.Count})";
    }

    async void Limpar_Click(object s, RoutedEventArgs e)
    {
        var marcadas = _itens.Where(i => i.Marcada && i.Pendente).ToList();
        var duvidosas = marcadas.Count(i => !i.Certa);
        if (MessageBox.Show(this, (marcadas.Count == 1 ? "Remover 1 item?" : $"Remover {marcadas.Count} itens?")
                + (duvidosas > 0 ? $"\n\nAtenção: {duvidosas} sem ligação clara com o programa." : "")
                + "\n\nTudo vai para um backup, e você pode desfazer em Backups.",
                "Limpar sobras", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        _limpando = true;
        Lista.IsEnabled = BotaoLimpar.IsEnabled = BotaoFechar.IsEnabled = BotaoBackups.IsEnabled = false;
        Barra.Visibility = Visibility.Visible;
        Titulo.Text = "Limpando";
        try
        {
            foreach (var grupo in marcadas.GroupBy(i => i.Programa))
            {
                var backup = Backup.Novo(grupo.Key);
                // Serviços e tarefas primeiro: eles podem estar segurando os arquivos.
                foreach (var i in grupo.OrderBy(i => i.Sobra.Tipo)) i.Concluir(await Task.Run(() => backup.Remover(i.Sobra)));
                if (backup.Itens.Count == 0) backup.Excluir();
            }
            var ok = marcadas.Count(i => i.Estado == Estado.Removido);
            Terminar(ok == 1 ? "1 sobra removida" : $"{ok} sobras removidas",
                (ok < marcadas.Count ? "Veja em vermelho o que não saiu. " : "") + "O espaço só é liberado quando você excluir o backup.");
        }
        catch (Exception x) { Terminar("A limpeza parou", "O que já saiu está no backup. " + x.Message); }
        finally
        {
            _limpando = false;
            Lista.IsEnabled = BotaoFechar.IsEnabled = BotaoBackups.IsEnabled = true;
            Contar();
        }
    }

    void Backups_Click(object s, RoutedEventArgs e) => new JanelaBackups { Owner = this }.ShowDialog();

    void Fechando(object? s, CancelEventArgs e) => e.Cancel = _limpando;
}
