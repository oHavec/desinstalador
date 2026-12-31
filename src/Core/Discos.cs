using System.Text;
using System.Text.RegularExpressions;

namespace Desinstalador.Core;

public enum TipoDisco { Desconhecido, Hd, Ssd }

public static class Otimizacao
{
    /// <summary>Um SSD nunca recebe /D (desfragmentar). Sem saber o tipo, /O deixa o Windows escolher o que é certo para o disco.</summary>
    public static string Argumentos(char letra, TipoDisco tipo) => $"{letra}: " + tipo switch
    {
        TipoDisco.Ssd => "/L",
        TipoDisco.Hd => "/D",
        _ => "/O",
    } + " /U";

    /// <summary>MediaType de MSFT_PhysicalDisk: 3 = HD, 4 = SSD, 5 = memória persistente.</summary>
    public static TipoDisco Tipo(int mediaType) => mediaType switch { 3 => TipoDisco.Hd, 4 or 5 => TipoDisco.Ssd, _ => TipoDisco.Desconhecido };

    /// <summary>A saída do defrag vem em UTF-16 ou na página de código do console, conforme a versão do Windows.</summary>
    public static string Texto(byte[] saida, Encoding console) =>
        (Array.IndexOf(saida, (byte)0) >= 0 ? Encoding.Unicode : console).GetString(saida).TrimStart('\uFEFF');

    /// <summary>Última porcentagem escrita, ou null se ainda não há nenhuma.</summary>
    public static int? Progresso(string texto) =>
        Regex.Matches(texto, @"(?<!\d)(\d{1,3})\s?%").LastOrDefault() is { } m && int.Parse(m.Groups[1].Value) is <= 100 and var n ? n : null;

    public static string UltimaLinha(string texto) =>
        texto.Split('\r', '\n').Select(l => l.Trim()).LastOrDefault(l => l != "") ?? "";
}
