using System.IO;
using Desinstalador.Core;
using global::Windows.ApplicationModel;
using global::Windows.Management.Deployment;

namespace Desinstalador.Windows;

/// <summary>Lê os aplicativos da Microsoft Store do usuário atual. Só leitura.</summary>
static class LeitorLoja
{
    public static List<Programa> Ler(Dictionary<string, Package> pacotes)
    {
        var lista = new List<Programa>();
        foreach (var p in new PackageManager().FindPackagesForUser(""))
        {
            try
            {
                if (p.IsResourcePackage || p.IsOptional) continue;
                var familia = p.Id.FamilyName;
                var id = "LOJA|" + p.Id.FullName;
                var sistema = p.SignatureKind == PackageSignatureKind.System;
                var temJanela = !p.IsFramework && Tentar(() => p.GetAppListEntries().Count, 0) > 0;
                var v = p.Id.Version;
                var nome = Tentar(() => p.DisplayName, "");
                lista.Add(new Programa
                {
                    Id = id,
                    Nome = string.IsNullOrWhiteSpace(nome) || nome.StartsWith("ms-resource") ? p.Id.Name : nome,
                    Origem = Origem.Loja,
                    Fabricante = Tentar(() => p.PublisherDisplayName, null),
                    Versao = $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}",
                    InstaladoEm = Tentar<DateTime?>(() => p.InstalledDate.LocalDateTime, null),
                    Pasta = Pastas.SoSeExclusiva(Tentar(() => p.InstalledLocation.Path, null)),
                    FamiliaPacote = familia,
                    PacoteDoSistema = sistema,
                    PacoteBase = p.IsFramework,
                    Oculto = !temJanela,
                    DependeDe = Tentar(() => p.Dependencies.Select(d => d.Id.FamilyName).ToArray(), []),
                });
                pacotes[id] = p;
            }
            catch (Exception) { /* pacote corrompido ou removido durante a leitura */ }
        }
        return lista;
    }

    static T Tentar<T>(Func<T> f, T padrao) { try { return f(); } catch (Exception) { return padrao; } }
}
