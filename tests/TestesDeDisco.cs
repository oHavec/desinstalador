using System.Text;
using Desinstalador.Core;
using Xunit;

public class TestesDeDisco : IDisposable
{
    readonly string _raiz = Directory.CreateTempSubdirectory("mapa").FullName;
    public void Dispose() => Directory.Delete(_raiz, true);

    static readonly RegrasDoMapa Regras = new(
        [(@"C:\Program Files (x86)\Steam", "Steam"), (@"D:\Jogos\Xadrez", "Xadrez")], @"C:\Users\ana\Downloads\Desinstalador\Desinstalador.exe");

    [Theory]
    [InlineData(TipoDisco.Ssd, "C: /L /U")]
    [InlineData(TipoDisco.Hd, "C: /D /U")]
    [InlineData(TipoDisco.Desconhecido, "C: /O /U")]
    public void EscolheAOtimizacaoPeloTipo(TipoDisco t, string esperado) => Assert.Equal(esperado, Otimizacao.Argumentos('C', t));

    [Theory]
    [InlineData(0, TipoDisco.Desconhecido)]
    [InlineData(3, TipoDisco.Hd)]
    [InlineData(4, TipoDisco.Ssd)]
    public void ReconheceOTipo(int media, TipoDisco t) => Assert.Equal(t, Otimizacao.Tipo(media));

    [Fact]
    public void LeASaidaDoDefragNasDuasCodificacoes()
    {
        const string s = "Otimização:  5% concluído...\r\tOtimização:  42% concluído...\r\n\r\n";
        Assert.Equal(s, Otimizacao.Texto(Encoding.Unicode.GetBytes(s), Encoding.Latin1));
        Assert.Equal(s, Otimizacao.Texto(Encoding.Latin1.GetBytes(s), Encoding.Latin1));
        Assert.Equal(42, Otimizacao.Progresso(s));
        Assert.Null(Otimizacao.Progresso("Invocando a otimização em (C:)..."));
        Assert.Equal("Otimização:  42% concluído...", Otimizacao.UltimaLinha(s));
    }

    [Theory]
    [InlineData(@"C:\", Classe.NaoApagar)]
    [InlineData(@"\\servidor\x", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\Downloads\..\..\..\Windows", Classe.NaoApagar)]
    [InlineData(@"C:\Windows\Temp\x", Classe.NaoApagar)]
    [InlineData(@"C:\pagefile.sys", Classe.NaoApagar)]
    [InlineData(@"C:\Windows.old", Classe.NaoApagar)]
    [InlineData(@"C:\Program Files", Classe.NaoApagar)]
    [InlineData(@"C:\Program Files\WindowsApps\x", Classe.NaoApagar)]
    [InlineData(@"C:\Program Files\Resto", Classe.Cuidado)]
    [InlineData(@"C:\Program Files (x86)\Steam", Classe.NaoApagar)]
    [InlineData(@"c:\program files (x86)\steam\steamapps\common\Jogo", Classe.NaoApagar)]
    [InlineData(@"C:\Program Files (x86)\Steam2", Classe.Cuidado)]
    [InlineData(@"D:\Jogos", Classe.NaoApagar)]
    [InlineData(@"D:\Jogos\Outro", Classe.Cuidado)]
    [InlineData(@"C:\ProgramData", Classe.NaoApagar)]
    [InlineData(@"C:\ProgramData\Microsoft\x", Classe.NaoApagar)]
    [InlineData(@"C:\ProgramData\App", Classe.Cuidado)]
    [InlineData(@"C:\Users", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\NTUSER.DAT", Classe.NaoApagar)]
    [InlineData(@"C:\Users\Default\Desktop\x", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\Downloads", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\Downloads\filme.mkv", Classe.PodeApagar)]
    [InlineData(@"C:\Users\ana\Downloads\Desinstalador", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\Downloads\Desinstalador\Desinstalador.exe", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\OneDrive", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\OneDrive\Fotos", Classe.Cuidado)]
    [InlineData(@"C:\Users\ana\.gradle", Classe.Cuidado)]
    [InlineData(@"C:\Users\ana\AppData\Local", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\AppData\Local\Microsoft\Edge", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\AppData\Local\Temp", Classe.NaoApagar)]
    [InlineData(@"C:\Users\ana\AppData\Local\Temp\x", Classe.PodeApagar)]
    [InlineData(@"C:\Users\ana\AppData\Roaming\discord", Classe.Cuidado)]
    [InlineData(@"C:\Users\ana\AppData\Local\Desinstalador\backup", Classe.NaoApagar)]
    public void TravaDoMapa(string caminho, Classe esperada) => Assert.Equal(esperada, Regras.Avaliar(caminho).Classe);

    void Arquivo(string nome, long bytes)
    {
        var c = Path.Combine(_raiz, nome);
        Directory.CreateDirectory(Path.GetDirectoryName(c)!);
        using var f = File.Create(c);
        f.SetLength(bytes);
    }

    No Ler() => new MapaDePastas(c => new DirectoryInfo(c).LinkTarget is not null, _ => null).Ler(_raiz, default);

    [Fact]
    public void SomaOrdenaENaoSegueLigacoes()
    {
        Arquivo("a/grande.bin", 20L << 20);
        Arquivo("a/x/y/z/w/p.txt", 1000);
        Arquivo("b/1.txt", 500);
        Arquivo("b/2.txt", 700);
        Directory.CreateSymbolicLink(Path.Combine(_raiz, "ligacao"), Path.Combine(_raiz, "a"));
        var r = Ler();
        Assert.Equal((20L << 20) + 2200, r.Bytes);
        Assert.Equal(4, r.Arquivos);
        Assert.Equal(["a", "b"], r.Filhos.Select(f => f.Nome));
        Assert.Equal(["grande.bin", "x"], r.Filhos[0].Filhos.Select(f => f.Nome));
        Assert.Equal("2 arquivos pequenos", Assert.Single(r.Filhos[1].Filhos).Nome);
        Assert.Equal(Path.Combine(_raiz, "a", "x"), r.Filhos[0].Filhos[1].Caminho);
    }

    [Fact]
    public void RemoverDescontaDasPastasAcima()
    {
        Arquivo("a/m/grande.bin", 20L << 20);
        Arquivo("b/medio.bin", 12L << 20);
        var r = Ler();
        var m = r.Filhos[0].Filhos[0];
        Assert.Equal([r.Filhos[0]], RegrasDoMapa.SemRepetir([m, m.Filhos[0], r.Filhos[0]]));
        m.Remover();
        Assert.Equal((12L << 20, 1L), (r.Bytes, r.Arquivos));
        Assert.Equal(["b", "a"], r.Filhos.Select(f => f.Nome));
    }

    [Fact]
    public void LeituraPodeSerCancelada() =>
        Assert.ThrowsAny<OperationCanceledException>(() => new MapaDePastas(_ => false, _ => null).Ler(_raiz, new(true)));

    [Fact]
    public void LeMuitasPastasEmParaleloSemTravar()
    {
        for (var i = 0; i < 12; i++) for (var j = 0; j < 6; j++) for (var k = 0; k < 6; k++) Arquivo($"{i}/{j}/{k}/v/a.txt", 10);
        var r = Ler();
        Assert.Equal((432L, 4320L), (r.Arquivos, r.Bytes));
        var v = r.Visiveis(10).ToList();
        Assert.Equal(("mais 2 itens menores", 4320L, true), (v[10].Nome, v.Sum(n => n.Bytes), v[10].EhSoma));
    }
}
