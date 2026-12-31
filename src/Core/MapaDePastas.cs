using System.IO.Enumeration;

namespace Desinstalador.Core;

/// <summary>Uma pasta ou arquivo grande. Caminho null marca a soma dos arquivos pequenos de uma pasta.</summary>
public class No(string nome, No? pai, bool ehPasta)
{
    public string Nome { get; } = nome;
    public No? Pai { get; } = pai;
    public bool EhPasta { get; } = ehPasta;
    public bool EhSoma { get; init; }
    public long Bytes { get; internal set; }
    public long Arquivos { get; internal set; }
    public bool SemAcesso { get; internal set; }
    /// <summary>Do maior para o menor.</summary>
    public List<No> Filhos { get; internal set; } = [];

    public string Caminho => Pai is null ? Nome : Path.Join(Pai.Caminho, Nome);

    /// <summary>Os filhos para mostrar. Acima do limite, os menores viram uma linha só: há pastas do Windows com dezenas de milhares.</summary>
    public IEnumerable<No> Visiveis(int limite = 500)
    {
        if (Filhos.Count <= limite) return Filhos;
        var resto = Filhos[limite..];
        return Filhos[..limite].Append(new($"mais {resto.Count} itens menores", this, false)
            { EhSoma = true, Bytes = resto.Sum(f => f.Bytes), Arquivos = resto.Sum(f => f.Arquivos) });
    }

    /// <summary>Tira este item da árvore e desconta o tamanho das pastas acima.</summary>
    public void Remover()
    {
        if (Pai is null || !Pai.Filhos.Remove(this)) return;
        for (var p = Pai; p is not null; p = p.Pai)
        {
            p.Bytes -= Bytes;
            p.Arquivos -= Arquivos;
            p.Pai?.Filhos.Sort(MapaDePastas.MaiorPrimeiro);
        }
    }
}

/// <summary>Soma o tamanho de cada pasta. Só lê.</summary>
/// <param name="ehLigacao">Diz se a pasta é um atalho do sistema para outro lugar. Entrar nela contaria tudo em dobro.</param>
/// <param name="tamanhoNoDisco">Tamanho real de um arquivo compactado ou esparso.</param>
public class MapaDePastas(Func<string, bool> ehLigacao, Func<string, long?> tamanhoNoDisco)
{
    public const long ArquivoGrande = 10L << 20;
    // Arquivos que estão só na nuvem (OneDrive) mostram tamanho, mas não ocupam o disco.
    const FileAttributes SoNaNuvem = FileAttributes.Offline | (FileAttributes)0x400000;

    static readonly EnumerationOptions Opcoes = new() { AttributesToSkip = 0, IgnoreInaccessible = false, RecurseSubdirectories = false };

    long _arquivos, _bytes, _semAcesso;
    public long Arquivos => Interlocked.Read(ref _arquivos);
    public long Bytes => Interlocked.Read(ref _bytes);
    public long SemAcesso => Interlocked.Read(ref _semAcesso);

    internal static readonly Comparison<No> MaiorPrimeiro = (a, b) =>
        a.Bytes != b.Bytes ? b.Bytes.CompareTo(a.Bytes) : string.Compare(a.Nome, b.Nome, StringComparison.OrdinalIgnoreCase);

    public No Ler(string raiz, CancellationToken cancelar)
    {
        var no = new No(raiz, null, true);
        var paralelo = new ParallelOptions
        {
            CancellationToken = cancelar,
            TaskScheduler = new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default, 4).ConcurrentScheduler,
        };
        Preencher(no, raiz, 0, paralelo);
        return no;
    }

    void Preencher(No no, string caminho, int nivel, ParallelOptions paralelo)
    {
        paralelo.CancellationToken.ThrowIfCancellationRequested();
        var pastas = new List<No>();
        var filhos = new List<No>();
        long pequenos = 0, pequenosBytes = 0;
        try
        {
            var itens = new FileSystemEnumerable<(string? Nome, bool Pasta, long Bytes, FileAttributes Atributos)>(caminho, (ref FileSystemEntry e) =>
            {
                var especial = !e.IsDirectory && (e.Attributes & (FileAttributes.Compressed | FileAttributes.SparseFile)) != 0;
                return (e.IsDirectory || especial || e.Length >= ArquivoGrande ? e.FileName.ToString() : null, e.IsDirectory, e.Length, e.Attributes);
            }, Opcoes);
            foreach (var i in itens)
            {
                if (i.Pasta)
                {
                    if ((i.Atributos & FileAttributes.ReparsePoint) == 0 || !ehLigacao(Path.Join(caminho, i.Nome)))
                        pastas.Add(new(i.Nome!, no, true));
                    continue;
                }
                var bytes = (i.Atributos & SoNaNuvem) != 0 ? 0
                    : (i.Atributos & (FileAttributes.Compressed | FileAttributes.SparseFile)) != 0 ? tamanhoNoDisco(Path.Join(caminho, i.Nome)) ?? i.Bytes
                    : i.Bytes;
                Interlocked.Increment(ref _arquivos);
                Interlocked.Add(ref _bytes, bytes);
                if (bytes >= ArquivoGrande) filhos.Add(new(i.Nome!, no, false) { Bytes = bytes, Arquivos = 1 });
                else { pequenos++; pequenosBytes += bytes; }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            no.SemAcesso = true;
            Interlocked.Increment(ref _semAcesso);
        }

        if (nivel < 3 && pastas.Count > 1) Parallel.ForEach(pastas, paralelo, p => Preencher(p, Path.Join(caminho, p.Nome), nivel + 1, paralelo));
        else foreach (var p in pastas) Preencher(p, Path.Join(caminho, p.Nome), nivel + 1, paralelo);

        filhos.AddRange(pastas);
        if (pequenos > 0) filhos.Add(new(pequenos == 1 ? "1 arquivo pequeno" : $"{pequenos} arquivos pequenos", no, false)
            { EhSoma = true, Bytes = pequenosBytes, Arquivos = pequenos });
        filhos.Sort(MaiorPrimeiro);
        filhos.TrimExcess();
        no.Filhos = filhos;
        no.Bytes = filhos.Sum(f => f.Bytes);
        no.Arquivos = filhos.Sum(f => f.Arquivos);
    }
}
