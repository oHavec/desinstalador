using System.IO;
using System.Management;
using Desinstalador.Core;
using Microsoft.Win32;

namespace Desinstalador.Windows;

static class PontoRestauracao
{
    const string Chave = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    const string Valor = "SystemRestorePointCreationFrequency";

    const string Clientes = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SPP\Clients";
    const string Cliente = "{09F7EDC5-294E-4180-AF6A-FB0E6A0E9513}";
    static readonly string Disco = Path.GetPathRoot(Environment.SystemDirectory)!;

    public static bool Desligada()
    {
        using var k = Registry.LocalMachine.OpenSubKey(Clientes);
        return !ProtecaoDoSistema.Protege(k?.GetValue(Cliente) as string[], Disco[0]);
    }

    /// <summary>Liga a Proteção do Sistema no disco do Windows. Devolve null se deu certo, ou o motivo da falha.</summary>
    public static string? Ligar()
    {
        try
        {
            using var classe = new ManagementClass(@"\\.\root\default", "SystemRestore", null);
            using var p = classe.GetMethodParameters("Enable");
            p["Drive"] = Disco;
            using var r = classe.InvokeMethod("Enable", p, null);
            var codigo = Convert.ToUInt32(r["ReturnValue"]);
            if (codigo != 0) return $"O Windows não deixou ligar a proteção (código {codigo}).";
            return Esperar(() => !Desligada(), 20) ? null : "O Windows não confirmou que a proteção foi ligada.";
        }
        catch (Exception e) { return "Não consegui ligar a proteção: " + e.Message; }
    }

    static bool Esperar(Func<bool> pronto, int segundos)
    {
        for (var i = 0; i < segundos; i++)
        {
            if (pronto()) return true;
            Thread.Sleep(1000);
        }
        return pronto();
    }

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
                // O ponto pode demorar a aparecer na lista.
                return Esperar(() => Ultimo() > antes, 60) ? null
                    : "A proteção está ligada, mas o Windows não criou o ponto. Pode faltar espaço reservado para ele.";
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
