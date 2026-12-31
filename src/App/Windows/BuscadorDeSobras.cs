using System.IO;
using System.Security;
using System.Xml.Linq;
using Desinstalador.Core;
using Microsoft.Win32;
using static System.Environment;

namespace Desinstalador.Windows;

/// <summary>Procura o que ficou de um programa desinstalado. Só leitura.</summary>
static class BuscadorDeSobras
{
    const string Atual = @"Microsoft\Windows\CurrentVersion";
    const string ChaveServicos = @"HKLM\SYSTEM\CurrentControlSet\Services";
    static readonly string RaizTarefas = Path.Combine(SystemDirectory, "Tasks");
    static readonly string[] Softwares = [@"HKCU\Software", @"HKLM\SOFTWARE", @"HKLM\SOFTWARE\WOW6432Node"];

    public static List<Sobra> Buscar(Programa p, IReadOnlyCollection<Programa> instalados)
    {
        var a = new AvaliadorDeSobras(p, instalados);
        var achados = new List<Sobra>();
        foreach (var parte in new Action[]
            { () => PastasDoPrograma(p, a, achados), () => Atalhos(a, achados), () => Chaves(a, achados), () => Inicializacao(a, achados),
              () => Servicos(a, achados), () => Tarefas(a, achados) })
            try { parte(); } catch (Exception e) when (Esperado(e)) { }
        foreach (var s in Monitor.ItensDe(p))
            try
            {
                if (!achados.Any(o => o.Tipo == s.Tipo && o.Valor == s.Valor && o.Local.Equals(s.Local, StringComparison.OrdinalIgnoreCase))
                    && !(s.Tipo == TipoSobra.Pasta && a.UsadaPorOutro(s.Local)) && !AvaliadorDeSobras.EhRegistroDeInstalacao(s) && Backup.AindaExiste(s))
                    achados.Add(s with { Certa = false, Motivo = "Surgiu durante a instalação monitorada, mas o nome não confirma que é dele." });
            }
            catch (Exception e) when (Esperado(e)) { }
        return AvaliadorDeSobras.Enxugar(achados.Where(AvaliadorDeSobras.PodeRemover));
    }

    /// <summary>Lista o que existe agora nos mesmos lugares da busca, para comparar antes e depois de uma instalação.</summary>
    public static HashSet<Sobra> Fotografar()
    {
        var foto = new HashSet<Sobra>();
        void Anotar(TipoSobra t, string local, string? valor = null) => foto.Add(new(t, local, "", false, valor));

        foreach (var raiz in RaizesDePastas())
            foreach (var pasta in PastasIn(raiz))
            {
                Anotar(TipoSobra.Pasta, pasta);
                if (!AvaliadorDeSobras.Protegido(Path.GetFileName(pasta))) foreach (var sub in PastasIn(pasta)) Anotar(TipoSobra.Pasta, sub);
            }
        foreach (var lnk in ArquivosDeAtalho()) Anotar(TipoSobra.Atalho, lnk);
        foreach (var raiz in Softwares)
        {
            foreach (var nome in Subchaves(raiz))
            {
                Anotar(TipoSobra.ChaveRegistro, $@"{raiz}\{nome}");
                if (!AvaliadorDeSobras.Protegido(nome)) foreach (var sub in Subchaves($@"{raiz}\{nome}")) Anotar(TipoSobra.ChaveRegistro, $@"{raiz}\{nome}\{sub}");
            }
            foreach (var nome in Subchaves($@"{raiz}\{Atual}\App Paths")) Anotar(TipoSobra.ChaveRegistro, $@"{raiz}\{Atual}\App Paths\{nome}");
            foreach (var chave in new[] { $@"{raiz}\{Atual}\Run", $@"{raiz}\{Atual}\RunOnce" })
                using (var k = Registro.Abrir(chave))
                    foreach (var valor in k?.GetValueNames() ?? []) Anotar(TipoSobra.ValorRegistro, chave, valor);
        }
        foreach (var nome in Subchaves(ChaveServicos)) Anotar(TipoSobra.Servico, $@"{ChaveServicos}\{nome}");
        foreach (var arquivo in ArquivosDeTarefa()) Anotar(TipoSobra.Tarefa, arquivo[RaizTarefas.Length..]);
        return foto;
    }

    static bool Esperado(Exception e) => e is IOException or UnauthorizedAccessException or SecurityException;

    static IEnumerable<string> PastasIn(string raiz)
    {
        try { return Directory.Exists(raiz) ? Directory.GetDirectories(raiz) : []; }
        catch (Exception e) when (Esperado(e)) { return []; }
    }

    static bool EhLink(string pasta) => (File.GetAttributes(pasta) & FileAttributes.ReparsePoint) != 0;

    static IEnumerable<string> RaizesDePastas()
    {
        var local = GetFolderPath(SpecialFolder.LocalApplicationData);
        string[] raizes =
        [
            GetFolderPath(SpecialFolder.ApplicationData), local, Path.Combine(GetFolderPath(SpecialFolder.UserProfile), @"AppData\LocalLow"),
            Path.Combine(local, "Programs"), GetFolderPath(SpecialFolder.CommonApplicationData),
            GetFolderPath(SpecialFolder.ProgramFiles), GetFolderPath(SpecialFolder.ProgramFilesX86),
            GetFolderPath(SpecialFolder.CommonProgramFiles), GetFolderPath(SpecialFolder.CommonProgramFilesX86),
            GetFolderPath(SpecialFolder.Programs), GetFolderPath(SpecialFolder.CommonPrograms),
        ];
        return raizes.Where(r => r != "").Distinct(StringComparer.OrdinalIgnoreCase);
    }

    static void PastasDoPrograma(Programa p, AvaliadorDeSobras a, List<Sobra> achados)
    {
        if (a.Pasta is { } instalada && Directory.Exists(instalada) && !EhLink(instalada))
            achados.Add(new(TipoSobra.Pasta, instalada, a.PastaCerta ? "Era a pasta do programa."
                : "Era a pasta de instalação, mas o nome não lembra o programa. Confira o que há dentro.", a.PastaCerta));

        var local = GetFolderPath(SpecialFolder.LocalApplicationData);
        if (p.FamiliaPacote is { } familia && Directory.Exists(Path.Combine(local, "Packages", familia)))
            achados.Add(new(TipoSobra.Pasta, Path.Combine(local, "Packages", familia), "Dados do aplicativo da Microsoft Store.", true));

        foreach (var raiz in RaizesDePastas())
            foreach (var pasta in PastasIn(raiz))
            {
                Avaliar(pasta, false);
                if (a.EhDoFabricante(Path.GetFileName(pasta))) foreach (var sub in PastasIn(pasta)) Avaliar(sub, true);
            }

        void Avaliar(string pasta, bool dentro)
        {
            var l = a.Nome(Path.GetFileName(pasta), dentro);
            if (l != Ligacao.Nenhuma && !a.UsadaPorOutro(pasta) && !EhLink(pasta)) achados.Add(new(TipoSobra.Pasta, pasta, Motivo(l), l == Ligacao.Certa));
        }
    }

    static string Motivo(Ligacao l) => l == Ligacao.Certa ? "Tem o mesmo nome do programa." : "O nome é parecido, mas pode ser de outro programa. Confira.";

    static void Atalhos(AvaliadorDeSobras a, List<Sobra> achados)
    {
        if (a.Pasta is null || Type.GetTypeFromProgID("WScript.Shell") is not { } tipo) return;
        dynamic shell = Activator.CreateInstance(tipo)!;
        foreach (var lnk in ArquivosDeAtalho())
            try
            {
                var l = a.Alvo((string)shell.CreateShortcut(lnk).TargetPath);
                if (l != Ligacao.Nenhuma) achados.Add(new(TipoSobra.Atalho, lnk, "Abre um arquivo da pasta do programa.", l == Ligacao.Certa));
            }
            catch (Exception) { /* atalho ilegível */ }
    }

    static IEnumerable<string> ArquivosDeAtalho() =>
        new[] { SpecialFolder.StartMenu, SpecialFolder.CommonStartMenu, SpecialFolder.DesktopDirectory, SpecialFolder.CommonDesktopDirectory }
            .Select(GetFolderPath).Where(r => r != "" && Directory.Exists(r))
            .SelectMany(r => Directory.EnumerateFiles(r, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true }));

    static void Chaves(AvaliadorDeSobras a, List<Sobra> achados)
    {
        foreach (var raiz in Softwares)
        {
            foreach (var nome in Subchaves(raiz))
            {
                Avaliar($@"{raiz}\{nome}", nome, false);
                if (a.EhDoFabricante(nome)) foreach (var sub in Subchaves($@"{raiz}\{nome}")) Avaliar($@"{raiz}\{nome}\{sub}", sub, true);
            }
            var caminhos = $@"{raiz}\{Atual}\App Paths";
            foreach (var nome in Subchaves(caminhos))
                if (a.Alvo(Limpo(Registro.Valor($@"{caminhos}\{nome}", ""))) is var l and not Ligacao.Nenhuma)
                    achados.Add(new(TipoSobra.ChaveRegistro, $@"{caminhos}\{nome}", "Aponta para a pasta do programa.", l == Ligacao.Certa));
        }

        void Avaliar(string chave, string nome, bool dentro)
        {
            var l = a.Nome(nome, dentro);
            if (l != Ligacao.Nenhuma) achados.Add(new(TipoSobra.ChaveRegistro, chave, Motivo(l), l == Ligacao.Certa));
        }
    }

    static void Inicializacao(AvaliadorDeSobras a, List<Sobra> achados)
    {
        foreach (var chave in Softwares.SelectMany(s => new[] { $@"{s}\{Atual}\Run", $@"{s}\{Atual}\RunOnce" }))
        {
            using var k = Registro.Abrir(chave);
            foreach (var valor in k?.GetValueNames() ?? [])
                if (valor != "" && a.Alvo(Limpo(k!.GetValue(valor))) is var l and not Ligacao.Nenhuma)
                    achados.Add(new(TipoSobra.ValorRegistro, chave, "Tenta abrir o programa junto com o Windows.", l == Ligacao.Certa, valor));
        }
    }

    static void Servicos(AvaliadorDeSobras a, List<Sobra> achados)
    {
        foreach (var nome in Subchaves(ChaveServicos))
            if (a.Alvo(Limpo(Registro.Valor($@"{ChaveServicos}\{nome}", "ImagePath"))) is var l and not Ligacao.Nenhuma)
                achados.Add(new(TipoSobra.Servico, $@"{ChaveServicos}\{nome}", "Usa a pasta do programa.", l == Ligacao.Certa));
    }

    static void Tarefas(AvaliadorDeSobras a, List<Sobra> achados)
    {
        foreach (var arquivo in ArquivosDeTarefa())
            try
            {
                var comandos = XDocument.Load(arquivo).Descendants().Where(e => e.Name.LocalName == "Command").Select(e => a.Alvo(Limpo(e.Value))).ToList();
                if (comandos.Any(l => l != Ligacao.Nenhuma))
                    achados.Add(new(TipoSobra.Tarefa, arquivo[RaizTarefas.Length..], "Abre o programa.", comandos.All(l => l == Ligacao.Certa)));
            }
            catch (Exception e) when (Esperado(e) || e is System.Xml.XmlException) { }
    }

    static IEnumerable<string> ArquivosDeTarefa() => !Directory.Exists(RaizTarefas) ? []
        : Directory.EnumerateFiles(RaizTarefas, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true });

    static string[] Subchaves(string chave)
    {
        try { using var k = Registro.Abrir(chave); return k?.GetSubKeyNames() ?? []; }
        catch (Exception e) when (Esperado(e)) { return []; }
    }

    /// <summary>Tira aspas e argumentos e resolve variáveis como %ProgramFiles%.</summary>
    static string? Limpo(object? comando)
    {
        var c = ExpandEnvironmentVariables(comando?.ToString() ?? "").Trim();
        if (c.StartsWith(@"\??\")) c = c[4..];
        return Pastas.ExecutavelDoComando(c) ?? Pastas.Normalizar(c);
    }
}
