using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Desinstalador.Core;
using Desinstalador.Windows;

namespace Desinstalador;

public partial class JanelaMapa : Window
{
    record OpcaoDisco(string Raiz, string Texto);

    ObservableCollection<ItemMapa> _linhas = [];
    RegrasDoMapa _regras = new([]);
    CancellationTokenSource _cancelar = new();
    string _raiz = "";
    bool _apagando;

    public JanelaMapa()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            var discos = DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady)
                .Select(d => new OpcaoDisco(d.Name, $"{d.Name[..2]}  {ItemPrograma.FormatarTamanho(d.TotalSize - d.TotalFreeSpace)} ocupados")).ToList();
            Discos.ItemsSource = discos;
            var windows = Path.GetPathRoot(Environment.SystemDirectory);
            Discos.SelectedItem = discos.FirstOrDefault(d => d.Raiz.Equals(windows, StringComparison.OrdinalIgnoreCase)) ?? discos.FirstOrDefault();
        };
        Closed += (_, _) => _cancelar.Cancel();
    }

    async void Disco_Mudou(object s, SelectionChangedEventArgs e) { if (Discos.SelectedItem is OpcaoDisco d) await Ler(d.Raiz); }
    async void Ler_Click(object s, RoutedEventArgs e) { if (_raiz != "") await Ler(_raiz); }

    async void Pasta_Click(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = "Escolha a pasta para medir" };
        if (d.ShowDialog(this) != true) return;
        Discos.SelectedItem = null;
        await Ler(d.FolderName);
    }

    async Task Ler(string raiz)
    {
        _cancelar.Cancel();
        _cancelar = new();
        var cancelar = _cancelar.Token;
        _raiz = raiz;
        Trocar([]);
        Barra.Visibility = Visibility.Visible;
        var mapa = new MapaDePastas(LeitorDeArquivos.EhLigacao, LeitorDeArquivos.TamanhoNoDisco);
        void Andamento() => Situacao.Text = $"Medindo {raiz}  ·  {mapa.Arquivos.ToString("N0", ItemPrograma.Br)} arquivos, {ItemPrograma.FormatarTamanho(mapa.Bytes)}";
        Andamento();
        var relogio = new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Background, (_, _) => Andamento(), Dispatcher);
        try
        {
            var (no, regras) = await Task.Run(() => (mapa.Ler(raiz, cancelar), LerRegras()), cancelar);
            if (cancelar.IsCancellationRequested) return;
            _regras = regras;
            var topo = Item(no, 0);
            Trocar([topo]);
            Abrir(topo);
            Situacao.Text = $"{raiz} tem {ItemPrograma.FormatarTamanho(no.Bytes)} em {no.Arquivos.ToString("N0", ItemPrograma.Br)} arquivos. As pastas mais pesadas vêm primeiro."
                + (mapa.SemAcesso > 0 ? $" O Windows não deixou ler {(mapa.SemAcesso == 1 ? "1 pasta" : $"{mapa.SemAcesso} pastas")}." : "");
        }
        catch (OperationCanceledException) { }
        finally
        {
            relogio.Stop();
            if (!cancelar.IsCancellationRequested) Barra.Visibility = Visibility.Collapsed;
        }
    }

    static RegrasDoMapa LerRegras() => new(LeitorRegistro.Ler().Where(p => p.Pasta is not null).Select(p => (p.Pasta!, p.Nome)), Atualizador.Executavel);

    void Trocar(List<ItemMapa> linhas)
    {
        _linhas = new(linhas);
        Lista.ItemsSource = _linhas;
        AtualizarMarcados();
    }

    ItemMapa Item(No no, int nivel)
    {
        var i = new ItemMapa(no, nivel, no.EhSoma ? new(Classe.NaoApagar, "") : _regras.Avaliar(no.Caminho));
        i.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ItemMapa.Marcado)) AtualizarMarcados(); };
        return i;
    }

    void Abrir(ItemMapa i)
    {
        if (i.Aberto || !i.TemFilhos) return;
        var onde = _linhas.IndexOf(i);
        foreach (var f in i.No.Visiveis()) _linhas.Insert(++onde, Item(f, i.Nivel + 1));
        i.Aberto = true;
    }

    void Fechar(ItemMapa i)
    {
        if (!i.Aberto) return;
        var onde = _linhas.IndexOf(i) + 1;
        while (onde < _linhas.Count && _linhas[onde].Nivel > i.Nivel) _linhas.RemoveAt(onde);
        i.Aberto = false;
        AtualizarMarcados(); // o que some da tela também deixa de estar marcado
    }

    void Alternar(ItemMapa i) { if (i.Aberto) Fechar(i); else Abrir(i); }

    void Seta_Click(object s, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1) Alternar((ItemMapa)((FrameworkElement)s).DataContext);
        e.Handled = true;
    }

    void Lista_Duplo(object s, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: ItemMapa i } o && o.TemplatedParent is not CheckBox) Alternar(i);
    }

    void Lista_Tecla(object s, KeyEventArgs e)
    {
        if (Lista.SelectedItem is not ItemMapa i || (e.Key == Key.Space && e.OriginalSource is CheckBox)) return;
        if (e.Key == Key.Space) i.Marcado = !i.Marcado;
        else if (e.Key == Key.Right) Abrir(i);
        else if (e.Key == Key.Left) Fechar(i);
        else return;
        e.Handled = true;
    }

    void Lista_Selecao(object s, SelectionChangedEventArgs e) => BotaoExplorador.IsEnabled = Lista.SelectedItem is not null;

    void AtualizarMarcados()
    {
        var m = ParaApagar();
        BotaoApagar.IsEnabled = m.Count > 0 && !_apagando;
        Marcados.Text = m.Count == 0 ? "Nada marcado" : $"{Quantos(m.Count)}  ·  {ItemPrograma.FormatarTamanho(m.Sum(n => n.Bytes))}";
    }

    List<No> ParaApagar() => RegrasDoMapa.SemRepetir(_linhas.Where(i => i.Marcado).Select(i => i.No).ToList());
    static string Quantos(int n) => n == 1 ? "1 item marcado" : $"{n} itens marcados";

    async void Apagar_Click(object s, RoutedEventArgs e)
    {
        var nos = ParaApagar();
        var nomes = string.Join("\n", nos.Take(12).Select(n => $"{n.Caminho}  ({ItemPrograma.FormatarTamanho(n.Bytes)})"));
        if (nos.Count > 12) nomes += $"\ne mais {nos.Count - 12}";
        var cuidado = nos.Any(n => _regras.Avaliar(n.Caminho).Classe == Classe.Cuidado) ? "\n\nHá itens com aviso de cuidado. Confira se nenhum programa usa essas pastas." : "";
        if (MessageBox.Show(this, $"Mover para a Lixeira?\n\n{nomes}{cuidado}\n\nVocê pode restaurar pela Lixeira até esvaziá-la. Se algo não couber nela, o Windows pergunta antes de apagar de vez.",
            "Mapa de pastas", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        _apagando = true;
        Discos.IsEnabled = BotaoPasta.IsEnabled = BotaoLer.IsEnabled = BotaoApagar.IsEnabled = Lista.IsEnabled = false;
        Barra.Visibility = Visibility.Visible;
        var falhas = new List<string>();
        long movido = 0;
        try
        {
            // Relê os programas: algo pode ter sido instalado depois da medição.
            _regras = await Task.Run(LerRegras);
            var janela = new WindowInteropHelper(this).Handle;
            foreach (var n in nos)
            {
                Situacao.Text = $"Movendo {n.Caminho}";
                if (await Lixeira.Enviar(n.Caminho, _regras, janela) is { } erro) { falhas.Add($"{n.Caminho}: {erro}"); continue; }
                movido += n.Bytes;
                n.Remover();
            }
        }
        finally
        {
            _apagando = false;
            Discos.IsEnabled = BotaoPasta.IsEnabled = BotaoLer.IsEnabled = Lista.IsEnabled = true;
            Barra.Visibility = Visibility.Collapsed;
            Redesenhar();
        }
        Situacao.Text = (movido > 0 ? $"{ItemPrograma.FormatarTamanho(movido)} foram para a Lixeira. Esvazie a Lixeira para liberar o espaço." : "Nada foi movido.")
            + (falhas.Count > 0 ? " Alguns itens não saíram; use Ler de novo para ver o que ficou." : "");
        if (falhas.Count > 0) MessageBox.Show(this, "Não consegui mover:\n\n" + string.Join("\n", falhas.Take(12)), "Mapa de pastas", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>Refaz as linhas depois de remover itens, mantendo abertas as pastas que estavam abertas.</summary>
    void Redesenhar()
    {
        if (_linhas.Count == 0) return;
        var abertas = _linhas.Where(i => i.Aberto).Select(i => i.No).ToHashSet();
        var linhas = new List<ItemMapa>();
        void Por(No no, int nivel)
        {
            var i = Item(no, nivel);
            linhas.Add(i);
            if (!i.TemFilhos || !abertas.Contains(no)) return;
            i.Aberto = true;
            foreach (var f in no.Visiveis()) Por(f, nivel + 1);
        }
        Por(_linhas[0].No, 0);
        Trocar(linhas);
    }

    void Explorador_Click(object s, RoutedEventArgs e)
    {
        if (Lista.SelectedItem is not ItemMapa i) return;
        var no = i.No.EhSoma ? i.No.Pai! : i.No;
        Explorador(no.Pai is null ? no.Caminho : no.EhPasta ? $"\"{no.Caminho}\"" : $"/select,\"{no.Caminho}\"");
    }

    void Lixeira_Click(object s, RoutedEventArgs e) => Explorador("shell:RecycleBinFolder");

    static void Explorador(string argumentos) =>
        Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), argumentos)?.Dispose();

    void Fechando(object? s, CancelEventArgs e) => e.Cancel = _apagando;
}
