using System.IO;
using System.Globalization;
using Desinstalador.Core;
using Microsoft.Win32;

namespace Desinstalador.Windows;

/// <summary>Lê os programas comuns registrados no Windows. Só leitura.</summary>
static class LeitorRegistro
{
    const string Chave = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public static List<Programa> Ler()
    {
        var lista = new List<Programa>();
        LerRaiz(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM64", lista);
        LerRaiz(RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM32", lista);
        LerRaiz(RegistryHive.CurrentUser, RegistryView.Default, "HKCU", lista);
        // O mesmo programa às vezes aparece nas visões de 32 e 64 bits.
        return lista.GroupBy(p => (Sub: p.Id[(p.Id.IndexOf('|') + 1)..].ToLowerInvariant(), p.Nome, p.Versao))
            .Select(g => g.First()).ToList();
    }

    /// <summary>Confere se o registro do programa ainda existe, para saber se a desinstalação terminou.</summary>
    public static bool AindaRegistrado(string id)
    {
        var i = id.IndexOf('|');
        var (hive, visao) = id[..i] switch
        {
            "HKLM64" => (RegistryHive.LocalMachine, RegistryView.Registry64),
            "HKLM32" => (RegistryHive.LocalMachine, RegistryView.Registry32),
            _ => (RegistryHive.CurrentUser, RegistryView.Default),
        };
        using var raiz = RegistryKey.OpenBaseKey(hive, visao);
        using var k = raiz.OpenSubKey($@"{Chave}\{id[(i + 1)..]}");
        return k is not null && Texto(k, "DisplayName") is not null;
    }

    static void LerRaiz(RegistryHive hive, RegistryView visao, string prefixo, List<Programa> lista)
    {
        using var raiz = RegistryKey.OpenBaseKey(hive, visao);
        using var uninstall = raiz.OpenSubKey(Chave);
        if (uninstall is null) return;
        foreach (var sub in uninstall.GetSubKeyNames())
        {
            try
            {
                using var k = uninstall.OpenSubKey(sub);
                if (k is not null && Criar(k, $"{prefixo}|{sub}") is { } p) lista.Add(p);
            }
            catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        }
    }

    static Programa? Criar(RegistryKey k, string id)
    {
        var nome = Texto(k, "DisplayName");
        if (nome is null) return null;
        var icone = Texto(k, "DisplayIcon");
        var comando = Texto(k, "UninstallString") ?? Texto(k, "QuietUninstallString");
        var tipo = Texto(k, "ReleaseType");
        return new Programa
        {
            Id = id,
            Nome = nome,
            Fabricante = Texto(k, "Publisher"),
            Versao = Texto(k, "DisplayVersion"),
            InstaladoEm = Data(Texto(k, "InstallDate")),
            TamanhoBytes = Numero(k, "EstimatedSize") is > 0 and var kb ? kb * 1024 : null,
            Pasta = Pastas.DescobrirPasta(Texto(k, "InstallLocation"), icone, comando),
            ComandoDesinstalar = comando,
            ComandoSilencioso = Texto(k, "QuietUninstallString"),
            Icone = icone,
            Oculto = Numero(k, "SystemComponent") == 1 || Texto(k, "ParentKeyName") is not null
                  || (tipo is not null && (tipo.Contains("Update") || tipo.Contains("Hotfix"))),
            RemocaoBloqueada = Numero(k, "NoRemove") == 1,
        };
    }

    static string? Texto(RegistryKey k, string valor) =>
        k.GetValue(valor)?.ToString()?.Trim('\0', ' ') is { Length: > 0 } s ? s : null;

    static long? Numero(RegistryKey k, string valor) => k.GetValue(valor) switch
    {
        int i => (uint)i,
        long l => l,
        string s when long.TryParse(s, out var n) => n,
        _ => null,
    };

    static DateTime? Data(string? s) =>
        DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
