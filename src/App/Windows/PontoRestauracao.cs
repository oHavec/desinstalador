using System.Management;
using Microsoft.Win32;

namespace Desinstalador.Windows;

static class PontoRestauracao
{
    const string Chave = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    const string Valor = "SystemRestorePointCreationFrequency";

    /// <summary>Cria um ponto de restauração e confere se ele existe mesmo. Devolve null se deu certo, ou o motivo da falha.</summary>
    public static string? Criar(string descricao)
    {
        if (!Environment.IsPrivilegedProcess) return "O app está sem permissão de administrador.";
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(Chave, true);
            var anterior = k?.GetValue(Valor);
            try
            {
                // O Windows ignora em silêncio um segundo ponto em 24 horas. Libera só durante esta chamada.
                k?.SetValue(Valor, 0, RegistryValueKind.DWord);
                var antes = Ultimo();
                using var classe = new ManagementClass(@"\\.\root\default", "SystemRestore", null);
                using var p = classe.GetMethodParameters("CreateRestorePoint");
                p["Description"] = descricao;
                p["RestorePointType"] = 1;  // desinstalação de aplicativo
                p["EventType"] = 100;       // início de mudança no sistema
                using var r = classe.InvokeMethod("CreateRestorePoint", p, null);
                var codigo = Convert.ToUInt32(r["ReturnValue"]);
                if (codigo == 1058) return "A Proteção do Sistema está desligada no Windows.";
                if (codigo != 0) return $"O Windows recusou o pedido (código {codigo}).";
                return Ultimo() > antes ? null : "O Windows não confirmou a criação do ponto.";
            }
            finally
            {
                if (anterior is null) k?.DeleteValue(Valor, false);
                else k?.SetValue(Valor, anterior, RegistryValueKind.DWord);
            }
        }
        catch (Exception e) { return "Falha ao falar com a Restauração do Sistema: " + e.Message; }
    }

    static uint Ultimo()
    {
        using var busca = new ManagementObjectSearcher(@"\\.\root\default", "SELECT SequenceNumber FROM SystemRestore");
        uint maior = 0;
        foreach (var o in busca.Get()) using (o) maior = Math.Max(maior, Convert.ToUInt32(o["SequenceNumber"]));
        return maior;
    }
}
