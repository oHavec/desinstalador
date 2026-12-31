using Microsoft.Win32;

namespace Desinstalador.Windows;

/// <summary>Abre chaves no formato "HKLM\SOFTWARE\...", sempre na visão de 64 bits.</summary>
static class Registro
{
    public static RegistryKey? Abrir(string chave, bool escrever = false)
    {
        var i = chave.IndexOf('\\');
        var hive = chave[..i] switch
        {
            "HKCU" => RegistryHive.CurrentUser,
            "HKLM" => RegistryHive.LocalMachine,
            _ => throw new ArgumentException("Raiz de registro desconhecida: " + chave),
        };
        using var raiz = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        return raiz.OpenSubKey(chave[(i + 1)..], escrever);
    }

    public static object? Valor(string chave, string nome) { using var k = Abrir(chave); return k?.GetValue(nome); }
}
