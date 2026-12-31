namespace Desinstalador.Core;

public static class ProtecaoDoSistema
{
    /// <summary>O Windows guarda os discos protegidos como "\\?\Volume{...}\:Nome(C%3A)".</summary>
    public static bool Protege(IEnumerable<string>? discosProtegidos, char letra) =>
        discosProtegidos?.Any(d => d.EndsWith($"({letra}%3A)", StringComparison.OrdinalIgnoreCase)
                                || d.EndsWith($"({letra}:)", StringComparison.OrdinalIgnoreCase)) == true;
}
