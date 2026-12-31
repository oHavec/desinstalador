using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Desinstalador.Core;
using Microsoft.Win32;

namespace Desinstalador.Windows;

/// <param name="Copia">Onde ficou guardado: pasta ou atalho movido, arquivo .reg ou .xml.</param>
public record ItemBackup(Sobra Sobra, string Copia, string? Dado = null, RegistryValueKind Formato = RegistryValueKind.String);

/// <summary>Remove sobras guardando uma cópia de tudo, e desfaz a remoção.</summary>
public class Backup
{
    static string Raiz => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Desinstalador", "backup");

    public required string Nome { get; init; }
    public required DateTime Quando { get; init; }
    public List<ItemBackup> Itens { get; init; } = [];
    [System.Text.Json.Serialization.JsonIgnore] public string Pasta { get; private set; } = "";

    public static Backup Novo(string programa)
    {
        var agora = DateTime.Now;
        var nome = string.Concat(programa.Where(char.IsLetterOrDigit).Take(30));
        var b = new Backup { Nome = programa, Quando = agora, Pasta = Path.Combine(Raiz, $"{agora:yyyyMMdd-HHmmss-fff}-{nome}") };
        Directory.CreateDirectory(b.Pasta);
        return b;
    }

    public static List<Backup> Listar()
    {
        var lista = new List<Backup>();
        if (!Directory.Exists(Raiz)) return lista;
        foreach (var pasta in Directory.GetDirectories(Raiz))
            try
            {
                var b = JsonSerializer.Deserialize<Backup>(File.ReadAllText(Path.Combine(pasta, "itens.json")))!;
                b.Pasta = pasta;
                lista.Add(b);
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return lista.OrderByDescending(b => b.Quando).ToList();
    }

    int _proximo;

    void Salvar() => File.WriteAllText(Path.Combine(Pasta, "itens.json"), JsonSerializer.Serialize(this));

    /// <summary>Guarda e remove um item. Devolve null se deu certo, ou o motivo da falha. Sem cópia, nada é removido.</summary>
    public string? Remover(Sobra s)
    {
        if (!AvaliadorDeSobras.PodeRemover(s)) return "Bloqueado por segurança.";
        ItemBackup? item = null;
        try
        {
            item = Preparar(s);
            if (item is null) return null; // já tinha saído
            Itens.Add(item);
            Salvar(); // antes de remover, para dar para desfazer mesmo se o app fechar no meio
            Apagar(item);
            return null;
        }
        catch (Exception e)
        {
            if (item is not null && AindaExiste(s)) { Itens.Remove(item); Salvar(); }
            return e is IOException or UnauthorizedAccessException && s.Tipo is TipoSobra.Pasta or TipoSobra.Atalho
                ? "Está em uso ou protegido. Feche o programa ou reinicie o Windows e tente de novo." : e.Message.Trim();
        }
    }

    ItemBackup? Preparar(Sobra s)
    {
        if (!AindaExiste(s)) return null;
        var copia = Path.Combine(Pasta, (_proximo++).ToString("000"));
        switch (s.Tipo)
        {
            case TipoSobra.Pasta or TipoSobra.Atalho:
                // Mover dentro do mesmo disco é imediato e não deixa a pasta pela metade.
                var disco = Path.GetPathRoot(s.Local)!;
                if (!disco.Equals(Path.GetPathRoot(Pasta), StringComparison.OrdinalIgnoreCase))
                {
                    var outra = Path.Combine(disco, "Desinstalador-backup", Path.GetFileName(Pasta));
                    Directory.CreateDirectory(outra);
                    copia = Path.Combine(outra, Path.GetFileName(copia));
                }
                return new(s, copia);
            case TipoSobra.ValorRegistro:
                using (var k = Registro.Abrir(s.Local)!)
                {
                    var formato = k.GetValueKind(s.Valor);
                    if (formato is not (RegistryValueKind.String or RegistryValueKind.ExpandString)) throw new InvalidOperationException("Formato de registro não esperado.");
                    return new(s, "", (string)k.GetValue(s.Valor, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!, formato);
                }
            case TipoSobra.Tarefa:
                File.Copy(ArquivoDaTarefa(s), copia + ".xml");
                return new(s, copia + ".xml");
            default:
                Rodar("reg.exe", "export", s.Local, copia + ".reg", "/y", "/reg:64");
                if (!File.Exists(copia + ".reg")) throw new IOException("Não consegui guardar uma cópia desta chave.");
                return new(s, copia + ".reg");
        }
    }

    static void Apagar(ItemBackup i)
    {
        var s = i.Sobra;
        switch (s.Tipo)
        {
            case TipoSobra.Pasta: Directory.Move(s.Local, i.Copia); break;
            case TipoSobra.Atalho: File.Move(s.Local, i.Copia); break;
            case TipoSobra.ValorRegistro: using (var k = Registro.Abrir(s.Local, true)!) k.DeleteValue(s.Valor!); break;
            case TipoSobra.Tarefa: Rodar("schtasks.exe", "/delete", "/tn", s.Local, "/f"); break;
            case TipoSobra.Servico:
                var nome = s.Local[(s.Local.LastIndexOf('\\') + 1)..];
                try { Rodar("net.exe", "stop", nome, "/y"); } catch (InvalidOperationException) { /* já estava parado */ }
                Rodar("sc.exe", "delete", nome);
                break;
            default:
                var corte = s.Local.LastIndexOf('\\');
                using (var pai = Registro.Abrir(s.Local[..corte], true)!) pai.DeleteSubKeyTree(s.Local[(corte + 1)..]);
                break;
        }
    }

    public static bool AindaExiste(Sobra s)
    {
        switch (s.Tipo)
        {
            case TipoSobra.Pasta: return Directory.Exists(s.Local);
            case TipoSobra.Atalho: return File.Exists(s.Local);
            case TipoSobra.Tarefa: return File.Exists(ArquivoDaTarefa(s));
            case TipoSobra.ValorRegistro: return Registro.Valor(s.Local, s.Valor!) is not null;
            default: using (var k = Registro.Abrir(s.Local)) return k is not null;
        }
    }

    static string ArquivoDaTarefa(Sobra s) => Path.Combine(Environment.SystemDirectory, "Tasks") + s.Local;

    /// <summary>Devolve tudo ao lugar. O que não voltar continua no backup.</summary>
    public List<string> Restaurar()
    {
        var falhas = new List<string>();
        foreach (var i in Itens.AsEnumerable().Reverse().ToList())
            try { Devolver(i); Itens.Remove(i); Salvar(); }
            catch (Exception e) { falhas.Add($"{i.Sobra.Local}: {e.Message.Trim()}"); }
        if (Itens.Count == 0) Excluir();
        return falhas;
    }

    static void Devolver(ItemBackup i)
    {
        var s = i.Sobra;
        switch (s.Tipo)
        {
            case TipoSobra.Pasta or TipoSobra.Atalho:
                if (AindaExiste(s)) throw new IOException("Já existe outro no lugar.");
                Directory.CreateDirectory(Path.GetDirectoryName(s.Local)!);
                if (s.Tipo == TipoSobra.Pasta) Directory.Move(i.Copia, s.Local); else File.Move(i.Copia, s.Local);
                break;
            case TipoSobra.ValorRegistro: using (var k = Registro.Abrir(s.Local, true)!) k.SetValue(s.Valor, i.Dado!, i.Formato); break;
            case TipoSobra.Tarefa: Rodar("schtasks.exe", "/create", "/tn", s.Local, "/xml", i.Copia, "/f"); break;
            default: Rodar("reg.exe", "import", i.Copia, "/reg:64"); break;
        }
    }

    public long Tamanho() => PastasUsadas().Sum(p => Detalhes.TamanhoDaPasta(p, default) ?? 0);

    /// <summary>Apaga as cópias de vez.</summary>
    public void Excluir()
    {
        var opcoes = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var p in PastasUsadas().Where(Directory.Exists))
        {
            foreach (var f in new DirectoryInfo(p).EnumerateFiles("*", opcoes).Where(f => f.IsReadOnly)) f.IsReadOnly = false;
            Directory.Delete(p, true);
        }
    }

    IEnumerable<string> PastasUsadas() => Itens.Where(i => i.Copia != "").Select(i => Path.GetDirectoryName(i.Copia)!)
        .Where(p => Path.GetFileName(p) == Path.GetFileName(Pasta)).Append(Pasta).Distinct(StringComparer.OrdinalIgnoreCase);

    static void Rodar(string ferramenta, params string[] argumentos)
    {
        using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, ferramenta), argumentos)
            { UseShellExecute = false, CreateNoWindow = true })!;
        if (!p.WaitForExit(60_000)) throw new InvalidOperationException($"{ferramenta} demorou demais.");
        if (p.ExitCode != 0) throw new InvalidOperationException($"{ferramenta} falhou (código {p.ExitCode}).");
    }
}
