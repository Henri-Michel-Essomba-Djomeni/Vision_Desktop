using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Vision.Desktop.Services;

// Barre de titre sombre native (Windows 10 20H1+ / 11), repli silencieux
public static class WindowThemeService
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Apply(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;
                int dark = 1;
                DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));

                // Couleurs Windows 11 uniquement ; echec sans consequence sur Windows 10
                if (Environment.OSVersion.Version.Build < 22000) return;
                int caption = ColorRef("Brush.Background");
                DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref caption, sizeof(int));
                int text = ColorRef("Brush.Text");
                DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref text, sizeof(int));
            }
            catch
            {
                // Repli silencieux : le contenu reste sombre via le theme WPF
            }
        };
    }

    private static int ColorRef(string resourceKey)
    {
        if (System.Windows.Application.Current?.TryFindResource(resourceKey) is not SolidColorBrush brush) return 0;
        var c = brush.Color;
        return c.R | (c.G << 8) | (c.B << 16); // COLORREF = 0x00BBGGRR
    }
}
