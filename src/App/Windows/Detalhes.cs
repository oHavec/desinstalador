using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Desinstalador.Core;
using global::Windows.ApplicationModel;

namespace Desinstalador.Windows;

/// <summary>Ícones e tamanhos, lidos depois que a lista já apareceu.</summary>
static class Detalhes
{
    public static ImageSource? IconeComum(string? valor)
    {
        var (arquivo, indice) = Pastas.SepararIcone(Environment.ExpandEnvironmentVariables(valor ?? ""));
        if (arquivo is null || !File.Exists(arquivo)) return null;
        var grandes = new nint[1];
        if (ExtractIconEx(arquivo, indice, grandes, null, 1) == 0 || grandes[0] == 0) return null;
        try
        {
            var img = Imaging.CreateBitmapSourceFromHIcon(grandes[0], Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
        finally { DestroyIcon(grandes[0]); }
    }

    public static async Task<ImageSource?> IconeLoja(Package pacote)
    {
        try
        {
            using var origem = await pacote.GetLogoAsRandomAccessStreamReference(new(32, 32)).OpenReadAsync();
            using var memoria = new MemoryStream();
            await origem.AsStreamForRead().CopyToAsync(memoria);
            memoria.Position = 0;
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.DecodePixelWidth = 32;
            img.StreamSource = memoria;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch (Exception) { return null; }
    }

    public static long? TamanhoDaPasta(string pasta, CancellationToken cancelar)
    {
        try
        {
            long total = 0;
            var opcoes = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };
            foreach (var f in new DirectoryInfo(pasta).EnumerateFiles("*", opcoes))
            {
                cancelar.ThrowIfCancellationRequested();
                try { total += f.Length; } catch (IOException) { }
            }
            return total > 0 ? total : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern uint ExtractIconEx(string arquivo, int indice, nint[]? grandes, nint[]? pequenos, uint n);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(nint h);
}
