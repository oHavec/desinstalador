using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Desinstalador.Core;
using Desinstalador.Windows;
using global::Windows.ApplicationModel;

namespace Desinstalador;

public partial class JanelaPrincipal : Window
{
    List<ItemPrograma> _itens = [];
    ICollectionView? _visao;
    CancellationTokenSource _cancelar = new();
    string _avisos = "";

    public JanelaPrincipal()
    {
        InitializeComponent();
        Title += " " + typeof(JanelaPrincipal).Assembly.GetName().Version!.ToString(3);
        Loaded += async (_, _) => { _ = BuscarVersaoNova(); await Carregar(); };
        Closed += (_, _) => _cancelar.Cancel();
    }

    async Task Carregar()
    {
        _cancelar.Cancel();
        _cancelar = new();
        var cancelar = _cancelar.Token;
        BotaoAtualizar.IsEnabled = BotaoExportar.IsEnabled = false;
        Resumo.Text = "Lendo os programas…";
        var marcados = _itens.Where(i => i.Marcado).Select(i => i.Programa.Id).ToHashSet();
        try
        {
            var pacotes = new Dictionary<string, Package>();
            (_itens, _avisos) = await Task.Run(() => LerTudo(pacotes));
            foreach (var i in _itens)
            {
                i.Marcado = marcados.Contains(i.Programa.Id);
                i.PropertyChanged += Item_Mudou;
            }

            // Mantém a ordem que o usuário escolheu ao atualizar a lista.
            var ordem = _visao?.SortDescriptions.ToList() ?? [];
            if (ordem.Count == 0) ordem.Add(new(nameof(ItemPrograma.Nome), ListSortDirection.Ascending));
            _visao = new ListCollectionView(_itens) { Filter = Passa };
            foreach (var o in ordem) _visao.SortDescriptions.Add(o);
            Lista.ItemsSource = _visao;
            foreach (var c in Lista.Columns)
                c.SortDirection = c.SortMemberPath == ordem[0].PropertyName ? ordem[0].Direction : null;

            AtualizarContagens();
            _ = CarregarDetalhes(_itens, pacotes, cancelar);
        }
        finally { BotaoAtualizar.IsEnabled = BotaoExportar.IsEnabled = true; }
    }

    static (List<ItemPrograma>, string) LerTudo(Dictionary<string, Package> pacotes)
    {
        var avisos = new List<string>();
        var programas = LeitorRegistro.Ler();
        try { programas.AddRange(LeitorLoja.Ler(pacotes)); }
        catch (Exception) { avisos.Add("Não consegui ler os aplicativos da Microsoft Store."); }

        List<Evidencia> evidencias = [];
        try
        {
            evidencias = LeitorUso.Ler(out var atividade);
            if (!atividade) avisos.Add("Histórico de uso incompleto.");
        }
        catch (Exception) { avisos.Add("Não consegui ler o histórico de uso."); }

        var classes = Classificador.ClassificarTodos(programas);
        var usos = UltimoUso.Calcular(programas, evidencias);
        return (programas.Select(p => new ItemPrograma(p, classes[p.Id], usos[p.Id])).ToList(), string.Join(" ", avisos));
    }

    async Task CarregarDetalhes(List<ItemPrograma> itens, Dictionary<string, Package> pacotes, CancellationToken cancelar)
    {
        try
        {
            foreach (var i in itens.OrderBy(i => i.Programa.Oculto))
            {
                cancelar.ThrowIfCancellationRequested();
                var icone = pacotes.TryGetValue(i.Programa.Id, out var pacote)
                    ? await Task.Run(() => Detalhes.IconeLoja(pacote), cancelar)
                    : await Task.Run(() => Detalhes.IconeComum(i.Programa.Icone), cancelar);
                if (icone is not null) i.Icone = icone;
            }
            foreach (var i in itens.Where(i => i.Tamanho is null && i.Programa.Pasta is not null).OrderBy(i => i.Programa.Oculto))
                if (await Task.Run(() => Detalhes.TamanhoDaPasta(i.Programa.Pasta!, cancelar), cancelar) is { } t) i.Tamanho = t;
            AtualizarMarcados();
        }
        catch (OperationCanceledException) { }
    }

    bool Passa(object o)
    {
        var i = (ItemPrograma)o;
        if (i.Programa.Oculto && MostrarOcultos.IsChecked != true) return false;
        if (FPode.IsChecked == true && i.Classe != Classe.PodeApagar) return false;
        if (FCuidado.IsChecked == true && i.Classe != Classe.Cuidado) return false;
        if (FNao.IsChecked == true && i.Classe != Classe.NaoApagar) return false;
        if (OComuns.IsChecked == true && i.Programa.Origem != Origem.Comum) return false;
        if (OLoja.IsChecked == true && i.Programa.Origem != Origem.Loja) return false;
        var busca = Busca.Text.Trim();
        return busca == "" || Tem(i.Nome) || Tem(i.Programa.Fabricante);

        bool Tem(string? s) => s is not null && ItemPrograma.Br.CompareInfo.IndexOf(s, busca,
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
    }

    void AtualizarContagens()
    {
        var visiveis = _itens.Where(i => (!i.Programa.Oculto || MostrarOcultos.IsChecked == true)
            && (OTodas.IsChecked == true || i.Programa.Origem == (OLoja.IsChecked == true ? Origem.Loja : Origem.Comum))).ToList();
        int N(Classe c) => visiveis.Count(i => i.Classe == c);
        FTodos.Content = $"Todos  {visiveis.Count}";
        FPode.Content = $"Pode apagar  {N(Classe.PodeApagar)}";
        FCuidado.Content = $"Cuidado  {N(Classe.Cuidado)}";
        FNao.Content = $"Não apagar  {N(Classe.NaoApagar)}";
        var ocultos = _itens.Count(i => i.Programa.Oculto);
        Resumo.Text = $"{Contar(_itens.Count - ocultos, "programa", "programas")} e {Contar(ocultos, "componente oculto", "componentes ocultos")}. {_avisos}".Trim();
        Vazia.Visibility = _visao is { IsEmpty: true } ? Visibility.Visible : Visibility.Collapsed;
        AtualizarMarcados();
    }

    static string Contar(int n, string um, string varios) => n == 1 ? "1 " + um : $"{n} {varios}";

    void AtualizarMarcados()
    {
        var m = _itens.Where(i => i.Marcado).ToList();
        BotaoDesinstalar.IsEnabled = BotaoLimpar.IsEnabled = m.Count > 0;
        var total = m.Sum(i => i.Tamanho ?? 0);
        Marcados.Text = m.Count == 0 ? "Nenhum programa marcado"
            : (m.Count == 1 ? "1 programa marcado" : $"{m.Count} programas marcados")
              + (total > 0 ? $"  ·  cerca de {ItemPrograma.FormatarTamanho(total)}" : "");
    }

    void Item_Mudou(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ItemPrograma.Marcado)) AtualizarMarcados();
    }

    void Filtro_Mudou(object s, RoutedEventArgs e) => Refiltrar();

    void Busca_Mudou(object s, TextChangedEventArgs e)
    {
        DicaBusca.Visibility = Busca.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        Refiltrar();
    }

    void Refiltrar()
    {
        if (_visao is null) return;
        _visao.Refresh();
        AtualizarContagens();
    }

    void Lista_Tecla(object s, KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.OriginalSource is CheckBox || Lista.SelectedItem is not ItemPrograma i) return;
        i.Marcado = !i.Marcado;
        e.Handled = true;
    }

    void Sobras_Click(object s, RoutedEventArgs e) => new JanelaSobras(Historico.Desinstalados()) { Owner = this }.ShowDialog();

    void Discos_Click(object s, RoutedEventArgs e) => new JanelaDiscos { Owner = this }.ShowDialog();

    void Mapa_Click(object s, RoutedEventArgs e) => new JanelaMapa { Owner = this }.ShowDialog();

    async void Monitorar_Click(object s, RoutedEventArgs e)
    {
        var janela = new JanelaMonitorar { Owner = this };
        janela.ShowDialog();
        if (janela.Instalou) await Carregar();
    }

    void Desmarcar_Click(object s, RoutedEventArgs e) => _itens.ForEach(i => i.Marcado = false);

    async void Desinstalar_Click(object s, RoutedEventArgs e)
    {
        var janela = new JanelaDesinstalar(_itens.Where(i => i.Marcado).ToList()) { Owner = this };
        janela.ShowDialog();
        if (!janela.Executou) return;
        _itens.ForEach(i => i.Marcado = false);
        await Carregar();
    }

    async Task BuscarVersaoNova()
    {
        if (await Atualizador.Atualizar() is not { } v) return;
        BotaoReiniciar.Content = $"Abrir a versão {v}";
        BotaoReiniciar.ToolTip = "A versão nova já foi instalada e vale a partir da próxima abertura.";
        BotaoReiniciar.Visibility = Visibility.Visible;
    }

    void Reiniciar_Click(object s, RoutedEventArgs e)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Atualizador.Executavel) { UseShellExecute = true });
        Close();
    }

    async void Atualizar_Click(object s, RoutedEventArgs e) => await Carregar();

    void Exportar_Click(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.SaveFileDialog { FileName = "programas.csv", Filter = "Planilha CSV|*.csv" };
        if (d.ShowDialog(this) != true) return;
        try { File.WriteAllText(d.FileName, Csv(), new UTF8Encoding(true)); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Não consegui salvar o arquivo. Ele pode estar aberto em outro programa.", "Desinstalador");
        }
    }

    string Csv()
    {
        var sb = new StringBuilder("Programa;Fabricante;Versão;Origem;Oculto;Classificação;Motivo;Último uso;Data do último uso;Tamanho;Instalado em\r\n");
        foreach (var i in _itens.OrderBy(i => i.Nome, StringComparer.Create(ItemPrograma.Br, true)))
            sb.AppendJoin(';', new[]
            {
                i.Nome, i.Programa.Fabricante, i.Programa.Versao, i.Programa.Origem == Origem.Loja ? "Microsoft Store" : "Comum",
                i.Programa.Oculto ? "Sim" : "Não", i.ClasseTexto, i.Motivo, i.UsoTexto, i.UsoDetalhe, i.TamanhoTexto, i.InstaladoTexto,
            }.Select(Campo)).Append("\r\n");
        return sb.ToString();
    }

    // Aspas protegem os separadores; o apóstrofo impede que o Excel trate um nome como fórmula.
    static string Campo(string? s)
    {
        s ??= "";
        if (s.Length > 0 && "=+-@".Contains(s[0])) s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}
