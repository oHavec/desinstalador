using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Desinstalador.Core;
using Desinstalador.Windows;

namespace Desinstalador;

public partial class JanelaMonitorar : Window
{
    HashSet<Sobra> _antes = [];
    HashSet<string> _programasAntes = [];
    bool _ocupado;

    /// <summary>Um programa novo apareceu, então a lista principal precisa ser relida.</summary>
    public bool Instalou { get; private set; }

    public JanelaMonitorar() => InitializeComponent();

    async void Escolher_Click(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Escolha o instalador", Filter = "Instaladores|*.exe;*.msi" };
        if (d.ShowDialog(this) == true) await Comecar(d.FileName);
    }

    async void Eu_Click(object s, RoutedEventArgs e) => await Comecar(null);

    async Task Comecar(string? instalador)
    {
        BotaoEscolher.Visibility = BotaoEu.Visibility = Visibility.Collapsed;
        if (!await Ocupar("Anotando o que existe agora", () =>
            {
                _programasAntes = LeitorRegistro.Ler().Select(p => p.Id).ToHashSet();
                _antes = BuscadorDeSobras.Fotografar();
            })) return;
        try
        {
            if (instalador is not null)
                Process.Start(new ProcessStartInfo(instalador) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(instalador)! })?.Dispose();
        }
        catch (Win32Exception x) { Mostrar("O instalador não abriu", x.Message.Trim() + " Se quiser, abra você mesmo e depois clique em Terminei de instalar."); }
        if (Titulo.Text != "O instalador não abriu")
            Mostrar("Instale o programa agora", (instalador is null ? "Abra o instalador e siga até o fim. " : "Siga o instalador até o fim. ")
                + "Se puder, abra o programa uma vez para ele criar as pastas dele. Depois clique em Terminei de instalar.");
        BotaoTerminei.Visibility = Visibility.Visible;
    }

    async void Terminei_Click(object s, RoutedEventArgs e)
    {
        List<Programa> novos = [];
        List<Sobra> itens = [];
        BotaoTerminei.Visibility = Visibility.Collapsed;
        if (!await Ocupar("Comparando com o que havia antes", () =>
            {
                novos = LeitorRegistro.Ler().Where(p => !p.Oculto && !_programasAntes.Contains(p.Id)).ToList();
                itens = Monitoramento.Novidades(_antes, BuscadorDeSobras.Fotografar());
                foreach (var p in novos) Desinstalador.Windows.Monitor.Gravar(new(p.Id, p.Nome, DateTime.Now, itens));
            })) return;
        if (novos.Count == 0)
        {
            Mostrar("Nenhum programa novo apareceu", "Se a instalação ainda está em andamento, espere ela acabar e clique de novo em Terminei de instalar.");
            BotaoTerminei.Visibility = Visibility.Visible;
            return;
        }
        Instalou = true;
        BotaoFechar.Content = "Fechar";
        Lista.ItemsSource = itens.Select(i => i.Valor is { } v ? $@"{i.Local}\{v}" : i.Local).ToList();
        Mostrar(string.Join(", ", novos.Select(p => p.Nome)), itens.Count == 0 ? "Programa registrado. Nada novo fora da lista de programas."
            : (itens.Count == 1 ? "1 item novo anotado." : $"{itens.Count} itens novos anotados.") + " A limpeza vai usar esta lista quando você desinstalar.");
    }

    async Task<bool> Ocupar(string titulo, Action acao)
    {
        Mostrar(titulo, "Isso leva alguns segundos.");
        Barra.Visibility = Visibility.Visible;
        _ocupado = true;
        try { await Task.Run(acao); return true; }
        catch (Exception e) { Mostrar("Não deu para continuar", e.Message); return false; }
        finally { _ocupado = false; Barra.Visibility = Visibility.Collapsed; }
    }

    void Mostrar(string titulo, string situacao) => (Titulo.Text, Situacao.Text) = (titulo, situacao);

    void Fechando(object? s, CancelEventArgs e) => e.Cancel = _ocupado;
}
