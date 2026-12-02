// 窓の題の帯を暗くする(Theme.xaml の地の色に合わせる)。Windows 10 の古い版・11 より前で効かない属性は黙って無視する。
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace TabSpan.App;

internal static class Theme
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35; // Windows 11 から
    private const int CaptionBgr = 0x0020170F; // #0F1720(Bg)を COLORREF(0x00BBGGRR)で

    /// <summary>窓の HWND ができた時に、題の帯を暗い色にする。</summary>
    public static void UseDarkTitleBar(Window window) => window.SourceInitialized += (_, _) =>
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        var on = 1;
        _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref on, sizeof(int));
        var color = CaptionBgr;
        _ = DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref color, sizeof(int));
    };

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
