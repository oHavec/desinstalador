using System.ComponentModel;
using System.Windows;
using Desinstalador.Windows;

namespace Desinstalador;

public partial class JanelaDesinstalar : Window
{
    readonly List<ItemDesinstalar> _itens;
    CancellationTokenSource _espera = new();
    bool _rodando, _parar, _semPonto;

    /// <summary>Algum desinstalador chegou a ser aberto, então a lista principal precisa ser relida.</summary>
    public bool Executou { get; private set; }

    public JanelaDesinstalar(List<ItemPrograma> marcados)
    {
        InitializeComponent();
        _itens = marcados.Select(i => new ItemDesinstalar(i)).ToList();
        Itens.ItemsSource = _itens;
        Titulo.Text = _itens.Count == 1 ? "Desinstalar este programa?" : $"Desinstalar estes {_itens.Count} programas?";
        Situacao.Text = "Eles saem um de cada vez, pelo desinstalador oficial. Alguns podem abrir uma janela própria.";
    }

    async void Iniciar_Click(object s, RoutedEventArgs e)
    {
        BotaoIniciar.Visibility = Opcoes.Visibility = Visibility.Collapsed;
        BotaoFechar.Content = "Parar";
        Barra.Visibility = Visibility.Visible;
        Barra.IsIndeterminate = _rodando = true;
        try
        {
            if (ComPonto.IsChecked == true && !await CriarPonto()) { Encerrar("Nada foi desinstalado."); return; }

            Barra.IsIndeterminate = false;
            Barra.Maximum = _itens.Count;
            BotaoPular.Visibility = Visibility.Visible;
            var reiniciar = false;
            for (var n = 0; n < _itens.Count; n++)
            {
                var i = _itens[n];
                if (_parar) { i.Mudar(Estado.Pulado, "Não foi desinstalado: você parou antes."); continue; }
                Titulo.Text = $"Desinstalando {n + 1} de {_itens.Count}";
                Situacao.Text = $"{i.Nome}. Se abrir uma janela, siga as instruções nela.";
                i.Mudar(Estado.Rodando, "Desinstalando…");
                Executou = true;
                _espera = new();
                var r = await Executor.Desinstalar(i.Item.Programa, i.Item.Classe, SemJanelas.IsChecked == true, _espera.Token);
                i.PodeForcar = r.PodeForcar;
                i.Mudar(r.Estado, r.Texto);
                Historico.Gravar(i.Item.Programa, r);
                reiniciar |= r.Reiniciar;
                Barra.Value = n + 1;
            }
            var ok = _itens.Count(i => i.Estado == Estado.Removido);
            Encerrar((ok == _itens.Count ? "Tudo certo." : "Veja abaixo o que ficou pendente.")
                + (_semPonto ? " Foi feito sem ponto de restauração." : "")
                + (reiniciar ? " Reinicie o Windows para concluir." : ""),
                ok == 1 ? "1 programa desinstalado" : $"{ok} programas desinstalados");
        }
        finally { _rodando = false; }
    }

    async Task<bool> CriarPonto()
    {
        Titulo.Text = "Criando o ponto de restauração";
        Situacao.Text = "Isso pode levar alguns minutos.";
        string? erro = null;
        if (Environment.IsPrivilegedProcess && PontoRestauracao.Desligada())
        {
            var ligar = MessageBox.Show(this,
                "A Proteção do Sistema está desligada, e sem ela o Windows não cria pontos de restauração.\n\nQuer ligar agora? Ela usa uma parte do disco para guardar os pontos.",
                "Ligar a proteção?", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
            erro = ligar ? await Task.Run(PontoRestauracao.Ligar) : "A Proteção do Sistema continua desligada.";
        }
        erro ??= await Task.Run(() => PontoRestauracao.Criar("Antes de desinstalar programas"));
        if (_parar) return false;
        _semPonto = erro is not null;
        return erro is null || MessageBox.Show(this, erro + "\n\nQuer desinstalar mesmo assim, sem o ponto?",
            "Ponto de restauração não criado", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    void Encerrar(string situacao, string titulo = "Cancelado")
    {
        _rodando = false;
        (Titulo.Text, Situacao.Text) = (titulo, situacao);
        Barra.Visibility = BotaoPular.Visibility = Visibility.Collapsed;
        BotaoFechar.Content = "Fechar";
        BotaoFechar.IsEnabled = true;
        if (_itens.Any(i => i.Estado == Estado.Removido)) BotaoSobras.Visibility = Visibility.Visible;
        if (_itens.Any(i => i.PodeForcar)) BotaoForcar.Visibility = Visibility.Visible;
    }

    void Sobras_Click(object s, RoutedEventArgs e) =>
        new JanelaSobras(_itens.Where(i => i.Estado == Estado.Removido).Select(i => i.Item.Programa).ToList()) { Owner = this }.ShowDialog();

    void Forcar_Click(object s, RoutedEventArgs e)
    {
        BotaoForcar.Visibility = Visibility.Collapsed;
        new JanelaSobras(_itens.Where(i => i.PodeForcar).Select(i => i.Item.Programa).ToList(), forcar: true) { Owner = this }.ShowDialog();
    }

    void Pular_Click(object s, RoutedEventArgs e) => _espera.Cancel();

    void Fechar_Click(object s, RoutedEventArgs e) => Close();

    void Fechando(object? s, CancelEventArgs e)
    {
        if (!_rodando) return;
        // Interromper um desinstalador no meio pode deixar o programa quebrado: para só depois do atual.
        e.Cancel = _parar = true;
        BotaoFechar.Content = "Parando depois deste…";
        BotaoFechar.IsEnabled = false;
    }
}
