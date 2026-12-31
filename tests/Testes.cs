using Desinstalador.Core;
using Xunit;

public class Testes
{
    static Programa P(string nome, string? fab = "Alguém", string? pasta = null, bool oculto = false) => new()
    { Id = nome, Nome = nome, Fabricante = fab, Pasta = pasta, Oculto = oculto, ComandoDesinstalar = "x.exe" };

    static Programa Loja(string familia, string nome = "App", string fab = "Microsoft Corporation") => new()
    { Id = familia, Nome = nome, Fabricante = fab, Origem = Origem.Loja, FamiliaPacote = familia };

    static Classe C(Programa p) => Classificador.ClassificarTodos([p])[p.Id].Classe;

    [Theory]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.40.33810", "Microsoft Corporation")]
    [InlineData("Microsoft Visual C++ 2010  x64 Redistributable - 10.0.40219", "Microsoft Corporation")]
    [InlineData("Microsoft Windows Desktop Runtime - 8.0.10 (x64)", "Microsoft Corporation")]
    [InlineData("Microsoft .NET Runtime - 8.0.10 (x64)", "Microsoft Corporation")]
    [InlineData("Microsoft Edge", "Microsoft Corporation")]
    [InlineData("Microsoft Edge WebView2 Runtime", "Microsoft Corporation")]
    [InlineData("NVIDIA Driver de gráficos 560.94", "NVIDIA Corporation")]
    [InlineData("NVIDIA Graphics Driver 560.94", "NVIDIA Corporation")]
    [InlineData("Realtek Audio Console", "Realtek Semiconductor Corp.")]
    [InlineData("AMD Chipset Software", "Advanced Micro Devices, Inc.")]
    [InlineData("Intel(R) Management Engine Components", "Intel Corporation")]
    public void NaoApagar(string nome, string fab) => Assert.Equal(Classe.NaoApagar, C(P(nome, fab)));

    [Theory]
    [InlineData("Avast Free Antivirus", "Avast Software")]
    [InlineData("Python 3.12.4 (64-bit)", "Python Software Foundation")]
    [InlineData("Git", "The Git Development Community")]
    [InlineData("Warsaw 2.30", "Topaz")]
    [InlineData("Bitwarden", "Bitwarden Inc.")]
    [InlineData("Dell SupportAssist", "Dell Inc.")]
    [InlineData("Microsoft OneDrive", "Microsoft Corporation")]
    [InlineData("NVIDIA App 11.0", "NVIDIA Corporation")]
    [InlineData("AMD Install Manager", "Advanced Micro Devices, Inc.")]
    [InlineData("AMD Privacy View", "Eyeware Tech SA")]
    [InlineData("Coisa estranha", null)]
    public void Cuidado(string nome, string? fab) => Assert.Equal(Classe.Cuidado, C(P(nome, fab)));

    [Theory]
    [InlineData("Google Chrome", "Google LLC")]
    [InlineData("Driver Booster 11", "IObit")]
    [InlineData("VLC media player", "VideoLAN")]
    [InlineData("GitHub Desktop", "GitHub, Inc.")]
    [InlineData("Mozilla Firefox (x64 pt-BR)", "Mozilla")]
    [InlineData("JavaScript Editor", "Alguém")]
    [InlineData("WinRAR 7.01 (64-bit)", "win.rar GmbH")]
    public void PodeApagar(string nome, string fab) => Assert.Equal(Classe.PodeApagar, C(P(nome, fab)));

    [Theory]
    [InlineData("Microsoft.WindowsStore_8wekyb3d8bbwe", Classe.NaoApagar)]
    [InlineData("MicrosoftWindows.Client.WebExperience_cw5n1h2txyewy", Classe.NaoApagar)]
    [InlineData("Microsoft.HEIFImageExtension_8wekyb3d8bbwe", Classe.Cuidado)]
    [InlineData("Microsoft.Windows.Photos_8wekyb3d8bbwe", Classe.PodeApagar)]
    [InlineData("Microsoft.BingWeather_8wekyb3d8bbwe", Classe.PodeApagar)]
    public void PacotesDaLoja(string familia, Classe esperada) => Assert.Equal(esperada, C(Loja(familia)));

    [Fact]
    public void DependenciaBloqueiaEPastaCompartilhadaAvisa()
    {
        var lib = Loja("Fulano.Lib_1", "Lib", "Fulano");
        var app = Loja("Fulano.App_1", "Editor", "Fulano") with { DependeDe = ["Fulano.Lib_1"] };
        var steam = P("Steam", "Valve", @"C:\Program Files (x86)\Steam");
        var jogo = P("Jogo", "Estúdio", @"C:\Program Files (x86)\Steam\steamapps\common\Jogo");
        var r = Classificador.ClassificarTodos([lib, app, steam, jogo]);
        Assert.Equal(Classe.NaoApagar, r[lib.Id].Classe);
        Assert.Contains("Editor", r[lib.Id].Motivo);
        Assert.Equal(Classe.Cuidado, r["Steam"].Classe);
        Assert.Equal(Classe.PodeApagar, r["Jogo"].Classe);
    }

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Windows\System32")]
    [InlineData(@"C:\Program Files\")]
    [InlineData(@"C:\Program Files (x86)\Common Files")]
    [InlineData(@"C:\Users\ana")]
    [InlineData(@"C:\Users\ana\AppData\Local\Programs")]
    [InlineData(@"C:\ProgramData\Package Cache\{abc}")]
    [InlineData(@"C:\Program Files\App\..")]
    [InlineData("")]
    public void PastaCompartilhadaNuncaEhDoPrograma(string caminho) => Assert.Null(Pastas.SoSeExclusiva(caminho));

    [Fact]
    public void DescobrePasta()
    {
        Assert.Equal(@"C:\Program Files\VLC", Pastas.DescobrirPasta(null, "\"C:\\Program Files\\VLC\\vlc.exe\",0", null));
        Assert.Equal(@"D:\Apps\X", Pastas.DescobrirPasta("", @"C:\Windows\Installer\{a}\i.ico", @"D:\Apps\X\unins000.exe /S"));
        Assert.Null(Pastas.DescobrirPasta(null, null, "MsiExec.exe /X{abc}"));
    }

    static byte[] UserAssist(DateTime d) { var b = new byte[72]; BitConverter.GetBytes(d.ToFileTimeUtc()).CopyTo(b, 60); return b; }

    [Fact]
    public void LeDatas()
    {
        var d = new DateTime(2025, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        Assert.Equal(d, UltimoUso.DataUserAssist(UserAssist(d)));
        Assert.Null(UltimoUso.DataUserAssist(new byte[72]));
        Assert.Null(UltimoUso.DataUserAssist(new byte[16]));
        Assert.Equal(d, UltimoUso.DataBam(BitConverter.GetBytes(d.ToFileTimeUtc())));
        Assert.Equal(@"C:\Hello.exe", UltimoUso.Rot13(@"P:\Uryyb.rkr"));
        Assert.Equal(@"C:\Program Files\A\a.exe", UltimoUso.ResolverPastaConhecida(
            @"{6D809377-6AF0-444B-8957-A3773F02200E}\A\a.exe", _ => @"C:\Program Files"));
    }

    [Fact]
    public void CasaUsoComPrograma()
    {
        var agora = DateTime.UtcNow;
        var steam = P("Steam", "Valve", @"C:\Steam");
        var jogo = P("Jogo", "E", @"C:\Steam\common\Jogo");
        var zip = P("7-Zip 24.08 (x64)", "Igor Pavlov");
        var foto = Loja("Fulano.Foto_1", "Foto", "Fulano");
        var velho = P("Velho", "E", @"C:\Velho");
        var misto = P("Misto", "E", @"C:\Misto");
        var r = UltimoUso.Calcular([steam, jogo, zip, foto, velho, misto],
        [
            new(@"C:\Steam\common\Jogo\jogo.exe", agora.AddDays(-3), FonteUso.AbertoPeloUsuario),
            new(@"C:\ProgramData\Menu\7-Zip.lnk", agora.AddDays(-40), FonteUso.AbertoPeloUsuario),
            new("Fulano.Foto_1!App", agora.AddDays(-2), FonteUso.Atividade),
            new(@"C:\Velho\unins000.exe", agora, FonteUso.Atividade),
            new(@"C:\Misto\m.exe", agora.AddDays(-100), FonteUso.AbertoPeloUsuario),
            new(@"C:\Misto\servico.exe", agora, FonteUso.Atividade),
        ]);
        Assert.Equal(Confianca.Desconhecido, r["Steam"].Confianca);
        Assert.Equal(Confianca.Confirmado, r["Jogo"].Confianca);
        Assert.Equal(Confianca.Confirmado, r[zip.Id].Confianca);
        Assert.Equal(Confianca.Estimado, r[foto.Id].Confianca);
        Assert.Equal(Confianca.Desconhecido, r["Velho"].Confianca);
        Assert.Equal(Confianca.Estimado, r["Misto"].Confianca);
        Assert.Contains("confirmada", r["Misto"].Explicacao);
        Assert.Equal("Há 1 mês", UltimoUso.Texto(r[zip.Id], DateTime.Now));
        Assert.Equal("Sem registro", UltimoUso.Texto(r["Velho"], DateTime.Now));
    }

    static string? Achar(string c) => c.ToLowerInvariant() switch
    {
        "msiexec.exe" or "msiexec" => @"C:\Windows\System32\msiexec.exe",
        @"c:\program files\app\un.exe" => @"C:\Program Files\App\un.exe",
        _ => null,
    };
    const string Guid1 = "{12345678-ABCD-1234-ABCD-1234567890AB}";

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\un.exe\" /a b", null, true, "/a b", false)]
    [InlineData(@"C:\Program Files\App\un.exe /a", null, true, "/a", false)]
    [InlineData(@"C:\Program Files\App\un.exe", @"C:\Program Files\App\un.exe /S", true, "/S", true)]
    [InlineData(@"C:\Program Files\App\un.exe", @"C:\Program Files\App\un.exe /S", false, "", false)]
    [InlineData("MsiExec.exe /I" + Guid1, null, true, "/x" + Guid1 + " /norestart /qb", true)]
    [InlineData("MsiExec.exe /X" + Guid1, null, false, "/x" + Guid1 + " /norestart", false)]
    public void MontaComando(string normal, string? quieto, bool semJanelas, string args, bool esperado)
    {
        var c = MontadorDeComando.Montar(P("App") with { ComandoDesinstalar = normal, ComandoSilencioso = quieto }, semJanelas, Achar);
        Assert.Equal((args, esperado), (c!.Argumentos, c.SemJanelas));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"C:\\sumiu\\un.exe\" /S")]
    [InlineData(@"C:\Program Files\Outro\un.exe /S")]
    [InlineData("MsiExec.exe /I sem codigo")]
    [InlineData("evil.exe /x")]
    public void RecusaComandoSemConfianca(string? comando) =>
        Assert.Null(MontadorDeComando.Montar(P("App") with { ComandoDesinstalar = comando }, true, Achar));

    static string Release(string tag, string digest, string url = "https://github.com/eu/app/releases/download/v1/Desinstalador.exe") =>
        $$"""{"tag_name":"{{tag}}","assets":[{"name":"Desinstalador.exe","size":3,"digest":"{{digest}}","browser_download_url":"{{url}}"}]}""";
    static readonly string Hash = "sha256:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("abc"u8));

    [Fact]
    public void SoAceitaVersaoMaiorEConfiavel()
    {
        var atual = new Version(0, 2, 0);
        Assert.NotNull(Atualizacao.Escolher(Release("v0.10.0", Hash), atual, "eu/app"));
        Assert.Null(Atualizacao.Escolher(Release("v0.2.0", Hash), atual, "eu/app"));
        Assert.Null(Atualizacao.Escolher(Release("v0.1.9", Hash), atual, "eu/app"));
        Assert.Null(Atualizacao.Escolher(Release("v0.3.0", ""), atual, "eu/app"));
        Assert.Null(Atualizacao.Escolher(Release("v0.3.0", Hash, "https://outro.com/Desinstalador.exe"), atual, "eu/app"));
    }

    [Theory]
    [InlineData("abc", true, "abc")]
    [InlineData("abd", false, "velho")]
    [InlineData("ab", false, "velho")]
    public void SoTrocaSeOArquivoConferir(string baixado, bool troca, string final)
    {
        var pasta = Directory.CreateTempSubdirectory().FullName;
        var (novo, destino) = (Path.Combine(pasta, "n"), Path.Combine(pasta, "d"));
        File.WriteAllText(novo, baixado); File.WriteAllText(destino, "velho");
        var v = Atualizacao.Escolher(Release("v1.0.0", Hash), new(0, 2, 0), "eu/app")!;
        Assert.Equal(troca, Atualizacao.Trocar(novo, destino, v));
        Assert.Equal(final, File.ReadAllText(destino));
        Directory.Delete(pasta, true);
    }

    [Theory]
    [InlineData(@"\\?\Volume{8b0a}\:Windows(C%3A)", true)]
    [InlineData(@"\\?\Volume{8b0a}\:(C:)", true)]
    [InlineData(@"\\?\Volume{8b0a}\:Dados(D%3A)", false)]
    [InlineData(null, false)]
    public void ReconheceProtecaoDoDisco(string? disco, bool esperado) =>
        Assert.Equal(esperado, ProtecaoDoSistema.Protege(disco is null ? null : [disco], 'C'));
}
