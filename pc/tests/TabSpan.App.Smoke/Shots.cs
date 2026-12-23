// 画面の写真(--shots <フォルダ>): 窓を Show せず、窓の中身を外して決まった大きさで Measure/Arrange し、RenderTargetBitmap で PNG にする。
// データは確かめと同じ一時フォルダ(本物の %APPDATA%\TabSpan に触らない)。モニターの一覧は作り物の行に差し替える(この PC の画面名を写さない)。
// 書く物: メインの各タブ(日本語・英語)、狭い窓、端末を追加(待っている・要求が来た)、起動画面、トレイのアイコン 4 状態 x 16/24/32px の拡大。
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TabSpan.Link;
using TabSpan.Platform;
using Drawing = System.Drawing;

namespace TabSpan.App.Smoke;

internal static partial class Program
{
    private static void RunShots(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var (_, clock) = Seed();
        var app = new App();
        app.InitializeComponent();
        Pump();
        var host = new AppHost(new FakeRunKey(), new FakeAdb(), new FakeHotKeys().Register, clock, new FakeResume().Watch);
        try
        {
            WaitFor(() => host.AdbMissing); // 帯(adb が見つからない)が出た形を写す
            foreach (var lang in new[] { "ja", "en" })
            {
                Strings.UseLanguage(lang);
                MainShots(host, lang, outDir);
                PairShots(host, lang, outDir);
            }

            TrayShot(outDir);
            SplashShot(outDir);
        }
        finally
        {
            Strings.UseLanguage("ja");
            host.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
        }
    }

    private static IReadOnlyList<MainWindow.MonitorRow> FakeRows(string lang) =>
    [
        MainWindow.RowOf(new MonitorInfo(@"\\.\DISPLAY1", lang == "ja" ? "内蔵ディスプレイ" : "Built-in display", "A", 0, 0, 1920, 1200, true, true, false), 1),
        MainWindow.RowOf(new MonitorInfo(@"\\.\DISPLAY2", lang == "ja" ? "仮想ディスプレイ" : "Virtual display", "B", 1920, 0, 2560, 1600, false, true, true), 2),
        MainWindow.RowOf(new MonitorInfo(@"\\.\DISPLAY3", "DELL U2720Q", "C", -3840, 0, 3840, 2160, false, true, false), 3),
    ];

    private static void MainShots(AppHost host, string lang, string outDir)
    {
        var main = new MainWindow(host);
        main.Refresh();
        main.ShowRows(FakeRows(lang), 0);
        var stage = Stage(main);

        // メイン: 待機中(帯 = adb が見つからない、注意)
        Shot(stage, 680, 700, Path.Combine(outDir, $"main-waiting-{lang}.png"));

        // メイン: 映している(帯なし、仮想を選んだ)
        main.ShowState(HostState.Streaming);
        main.DeviceText.Text = Strings.Format("Main_DeviceLine", "dtab d-01J", Strings.Get("Link_Usb"));
        main.VideoText.Text = Strings.Format("Main_VideoLine", 2560, 1600, 60, Strings.Get("Encoder_Hardware"));
        main.DisconnectButton.IsEnabled = true;
        main.Banner.Visibility = Visibility.Collapsed;
        main.HintText.Text = "";
        main.ShowRows(FakeRows(lang), 1);
        Shot(stage, 680, 700, Path.Combine(outDir, $"main-streaming-{lang}.png"));
        Shot(stage, 560, 520, Path.Combine(outDir, $"main-narrow-{lang}.png"));

        // メイン: 接続中(帯 = 案内、仮想が外れている行)
        main.ShowState(HostState.Connected);
        main.VideoText.Text = "—";
        main.ShowBannerKind(warning: false);
        main.BannerText.Text = Strings.Get("Banner_SoftwareEncoder");
        main.BannerButton.Content = Strings.Get("Banner_OpenSettings");
        main.Banner.Visibility = Visibility.Visible;
        var rows = FakeRows(lang).ToList();
        rows[1] = MainWindow.RowOf(rows[1].Info with { Attached = false }, 2);
        main.ShowRows(rows, -1);
        main.HintText.Text = Strings.Get("Hint_ChooseSource");
        Shot(stage, 680, 700, Path.Combine(outDir, $"main-connected-{lang}.png"));

        // README の写真: 作者の実機で確かめた形(実在のモニターの複製、ソフトウェアのエンコーダー = 上の帯が出たまま)。下の帯の文は動いている時の物にする
        main.ShowState(HostState.Streaming);
        main.VideoText.Text = Strings.Format("Main_VideoLine", 1920, 1080, 60, Strings.Get("Encoder_Software"));
        main.FooterText.Text = Strings.Format("Footer", Strings.Get("Footer_UsbOn"), Strings.Get("Footer_LanOff"), 47815);
        main.HintText.Text = "";
        main.ShowRows([MainWindow.RowOf(rows[0].Info with { DisplayName = "DELL P2422H", Height = 1080 }, 1), rows[1]], 0);
        Shot(stage, 680, 600, Path.Combine(outDir, $"readme-main-{lang}.png"));

        // 問題あり(状態の印だけ見る)
        main.ShowState(HostState.Problem);
        Shot(stage, 680, 300, Path.Combine(outDir, $"main-problem-{lang}.png"));

        string[] names = ["settings", "diagnostics", "guide"];
        for (var i = 1; i <= 3; i++)
        {
            main.SelectTab(i);
            Pump();
            Shot(stage, 680, 700, Path.Combine(outDir, $"{names[i - 1]}-{lang}.png"));
            Shot(stage, 680, null, Path.Combine(outDir, $"{names[i - 1]}-full-{lang}.png")); // 下まで(スクロールの先も)
            Shot(stage, 560, null, Path.Combine(outDir, $"{names[i - 1]}-narrow-{lang}.png")); // いちばん狭い窓の幅
        }

        main.AllowClose = true;
        main.Close();
    }

    private static void PairShots(AppHost host, string lang, string outDir)
    {
        var pair = new PairWindow(host);
        var stage = Stage(pair);
        Shot(stage, 480, null, Path.Combine(outDir, $"pair-waiting-{lang}.png"));
        var decision = new TaskCompletionSource<bool>();
        pair.ShowRequest(new PairingPrompt("dev-x", "dtab d-01J", "407193"), decision);
        Shot(stage, 480, null, Path.Combine(outDir, $"pair-request-{lang}.png"));
        decision.TrySetResult(false);
        pair.Close();
    }

    /// <summary>窓の中身を外し、窓と同じ地・文字の色・字体の入れ物に入れる(窓は出さない)。</summary>
    private static Border Stage(Window window)
    {
        var content = (UIElement)window.Content;
        window.Content = null;
        var stage = new Border { Background = window.Background, Child = content, UseLayoutRounding = true };
        TextElement.SetForeground(stage, window.Foreground);
        TextElement.SetFontFamily(stage, window.FontFamily);
        TextElement.SetFontSize(stage, window.FontSize);
        TextOptions.SetTextFormattingMode(stage, TextOptions.GetTextFormattingMode(window));
        return stage;
    }

    private static void Shot(FrameworkElement stage, double width, double? height, string path)
    {
        stage.InvalidateMeasure(); // 同じ大きさで測り直すと前の高さのままになる(中身の出し入れを拾う)
        stage.UpdateLayout();
        stage.Measure(new Size(width, height ?? double.PositiveInfinity));
        var h = height ?? Math.Ceiling(stage.DesiredSize.Height);
        stage.Arrange(new Rect(0, 0, width, h));
        stage.UpdateLayout();
        Pump();
        stage.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)width, (int)h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(stage);
        Save(bmp, path);
    }

    private static void Save(BitmapSource bmp, string path)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(path);
        enc.Save(f);
        Check(true, path);
        Console.WriteLine("書いた: " + path);
    }

    /// <summary>トレイのアイコン 4 状態 x 16/24/32px を 8 倍(ぼかさず)で、暗いタスクバーと明るいタスクバーの上に並べる。</summary>
    private static void TrayShot(string outDir)
    {
        HostState[] states = [HostState.Waiting, HostState.Connected, HostState.Streaming, HostState.Problem];
        int[] sizes = [16, 24, 32];
        const int Zoom = 8, Cell = 32 * Zoom + 24;
        Drawing.Color[] backs = [Drawing.Color.FromArgb(0x20, 0x20, 0x20), Drawing.Color.FromArgb(0xF3, 0xF3, 0xF3)];
        using var sheet = new Drawing.Bitmap(Cell * states.Length + Cell / 2, Cell * sizes.Length * backs.Length);
        using (var g = Drawing.Graphics.FromImage(sheet))
        {
            g.InterpolationMode = Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = Drawing.Drawing2D.PixelOffsetMode.Half;
            for (var b = 0; b < backs.Length; b++)
            {
                for (var r = 0; r < sizes.Length; r++)
                {
                    var y = (b * sizes.Length + r) * Cell;
                    using (var back = new Drawing.SolidBrush(backs[b]))
                    {
                        g.FillRectangle(back, 0, y, sheet.Width, Cell);
                    }

                    for (var c = 0; c < states.Length; c++)
                    {
                        using var icon = Tray.DrawIcon(states[c], sizes[r]).ToBitmap();
                        var px = sizes[r] * Zoom;
                        g.DrawImage(icon, new Drawing.Rectangle(c * Cell + 12, y + 12, px, px));
                        // 実寸も横に添える
                        g.DrawImage(icon, new Drawing.Rectangle(states.Length * Cell + c * (Cell / 8), y + 12, sizes[r], sizes[r]));
                    }
                }
            }
        }

        var path = Path.Combine(outDir, "tray-icons.png");
        sheet.Save(path, Drawing.Imaging.ImageFormat.Png);
        Check(true, path);
        Console.WriteLine("書いた: " + path);
    }

    /// <summary>起動画面の絵を、デスクトップに見立てた地の上に置く(角の透明が生きているか見る)。</summary>
    private static void SplashShot(string outDir)
    {
        var asm = typeof(App).Assembly;
        using var stream = new System.Resources.ResourceManager(asm.GetName().Name + ".g", asm).GetStream(App.SplashResource.ToLowerInvariant())!;
        using var card = new Drawing.Bitmap(stream);
        using var sheet = new Drawing.Bitmap(card.Width + 80, card.Height + 80);
        using (var g = Drawing.Graphics.FromImage(sheet))
        {
            g.Clear(Drawing.Color.FromArgb(0x3A, 0x6E, 0xA5));
            g.DrawImage(card, 40, 40, card.Width, card.Height);
        }

        var path = Path.Combine(outDir, "splash.png");
        sheet.Save(path, Drawing.Imaging.ImageFormat.Png);
        Check(true, path);
        Console.WriteLine("書いた: " + path);
    }
}
