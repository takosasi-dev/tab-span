// P1 トレイ: 4 つの状態を形と色の両方で分けたアイコン(待機 = 輪郭、接続中 = 輪郭に点、映している = 塗り、問題あり = 警告の印)とメニュー。
// メニュー: 開く / タッチを受け付ける / 映すのを止める(映している間だけ) / 終了。ダブルクリックで開く。通知(画面 §5)もここから出す。
// Show() を呼ぶまでアイコンは出ない(確かめでは出さない)。
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace TabSpan.App;

public sealed class Tray : IDisposable
{
    // NotifyIcon.Text の上限(超えると例外)。端末の名前が長いときに切る
    private const int MaxTipLength = 63;

    private readonly Forms.NotifyIcon _icon = new();
    private readonly Forms.ToolStripMenuItem _open, _touch, _stopStreaming, _exit;
    private readonly Dictionary<HostState, Icon> _icons = [];

    public Tray(Action open, Action<bool> setTouch, Action stopStreaming, Action exit)
    {
        foreach (var s in Enum.GetValues<HostState>())
        {
            _icons[s] = DrawIcon(s, Forms.SystemInformation.SmallIconSize.Width);
        }

        _open = new Forms.ToolStripMenuItem(Strings.Get("Tray_Open"), null, (_, _) => open());
        _open.Font = new Font(_open.Font, System.Drawing.FontStyle.Bold);
        _touch = new Forms.ToolStripMenuItem(Strings.Get("Tray_Touch")) { CheckOnClick = true };
        _touch.Click += (_, _) => setTouch(_touch.Checked);
        _stopStreaming = new Forms.ToolStripMenuItem(Strings.Get("Tray_StopStreaming"), null, (_, _) => stopStreaming());
        _exit = new Forms.ToolStripMenuItem(Strings.Get("Tray_Exit"), null, (_, _) => exit());
        var menu = new Forms.ContextMenuStrip();
        menu.Items.AddRange([_open, _touch, _stopStreaming, new Forms.ToolStripSeparator(), _exit]);
        _icon.ContextMenuStrip = menu;
        _icon.DoubleClick += (_, _) => open();
        Update(HostState.Waiting, Strings.Get("Tray_Waiting"), touchEnabled: false, touchAvailable: false);
    }

    public HostState State { get; private set; }

    public string Tip => _icon.Text;

    public void Show() => _icon.Visible = true;

    /// <summary>部品の状態からアイコン・ツールチップ・メニューを描き直す。</summary>
    public void Refresh(AppHost host)
    {
        var state = host.State;
        var name = host.Session?.DeviceName ?? "";
        var tip = state switch
        {
            HostState.Waiting => Strings.Get("Tray_Waiting"),
            HostState.Problem => Strings.Get("Tray_Problem"),
            HostState.Streaming when host.LastSecond is { Width: > 0 } s => Strings.Format("Tray_Streaming", name, s.Width, s.Height, s.Fps),
            _ => Strings.Format("Tray_Connected", name),
        };
        Update(state, tip, host.TouchEnabled, host.TouchAvailable);
    }

    private void Update(HostState state, string tip, bool touchEnabled, bool touchAvailable)
    {
        State = state;
        _icon.Icon = _icons[state];
        _icon.Text = tip.Length > MaxTipLength ? tip[..(MaxTipLength - 1)] + "…" : tip;
        _touch.Checked = touchEnabled;
        _touch.Enabled = touchAvailable;
        _stopStreaming.Visible = state == HostState.Streaming;
    }

    /// <summary>通知を出す。アイコンが出ていなければ何もしない。</summary>
    public void Notify(string title, string body)
    {
        if (_icon.Visible)
        {
            _icon.ShowBalloonTip(5000, title, body, Forms.ToolTipIcon.None);
        }
    }

    /// <summary>アイコンの形の目印(16 を 1 辺とした目盛り)。確かめ(Smoke)が同じ所の画素を見る。</summary>
    internal const float DotCenter = 6.5f; // 接続中の点の中心(画面の中)

    /// <summary>
    /// 状態ごとのアイコン: 画面(台つき)の右下に小さな端末が重なる絵(アプリのアイコンの「画面が橋でつながる」を 16px でも読める形にした物)。
    /// 待機 = 輪郭だけ、接続中 = 輪郭に点、映している = 塗り、問題あり = 端末の代わりに警告の三角。形でも分けるので、色が見分けられなくても分かる。
    /// 色は Theme.xaml の状態の色と同じ。
    /// </summary>
    internal static Icon DrawIcon(HostState state, int size)
    {
        if (state == HostState.Paused)
        {
            state = HostState.Connected; // アイコンは 4 つ(一時停止中は接続中と同じ)
        }

        var color = state switch
        {
            HostState.Waiting => Color.FromArgb(0x8F, 0xA3, 0xB5),
            HostState.Connected => Color.FromArgb(0x5B, 0x9B, 0xF0),
            HostState.Streaming => Color.FromArgb(0x2E, 0xC4, 0xB6),
            _ => Color.FromArgb(0xF5, 0xA5, 0x24),
        };
        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var u = size / 16f;
            using var brush = new SolidBrush(color);
            using var clear = new SolidBrush(Color.Transparent);

            // 画面(x 1〜13、y 2〜11)と台
            using var screen = RoundRect(new RectangleF(1 * u, 2 * u, 12 * u, 9 * u), 2 * u);
            if (state == HostState.Streaming)
            {
                g.FillPath(brush, screen);
            }

            using (var pen = new Pen(color, 1.5f * u))
            {
                g.DrawPath(pen, screen);
            }

            // 台は端末の隙間に掛からないよう少し左寄せ(x 4.5〜8.5)。問題ありは三角と重なって欠けるので描かない
            if (state != HostState.Problem)
            {
                g.FillRectangle(brush, 5.75f * u, 11 * u, 1.5f * u, 1.8f * u);
                using var stand = RoundRect(new RectangleF(4.5f * u, 12.6f * u, 4 * u, 1.6f * u), 0.8f * u);
                g.FillPath(brush, stand);
            }

            if (state == HostState.Connected)
            {
                g.FillEllipse(brush, (DotCenter - 2) * u, (DotCenter - 2) * u, 4 * u, 4 * u);
            }

            // 右下の印: 端末(問題ありのときは警告の三角)。重なる所は透明の隙間で切り離す
            g.CompositingMode = CompositingMode.SourceCopy;
            if (state == HostState.Problem)
            {
                PointF[] tri = [new(11 * u, 7.5f * u), new(16 * u, 16 * u), new(6 * u, 16 * u)];
                using (var gap = new GraphicsPath())
                {
                    gap.AddPolygon(tri);
                    using var widen = new Pen(Color.Black, 2.4f * u) { LineJoin = LineJoin.Round };
                    gap.Widen(widen);
                    g.FillPath(clear, gap);
                }

                g.FillPolygon(clear, tri);
                g.CompositingMode = CompositingMode.SourceOver;
                g.FillPolygon(brush, tri);
                using var ink = new Pen(Color.FromArgb(0x0F, 0x17, 0x20), 1.5f * u);
                g.DrawLine(ink, 11 * u, 10.5f * u, 11 * u, 13.2f * u);
                g.DrawLine(ink, 11 * u, 14.1f * u, 11 * u, 15.2f * u);
            }
            else
            {
                var tablet = new RectangleF(10 * u, 7.5f * u, 5.25f * u, 5.5f * u);
                using (var gap = RoundRect(RectangleF.Inflate(tablet, 1.4f * u, 1.4f * u), 2.2f * u))
                {
                    g.FillPath(clear, gap);
                }

                g.CompositingMode = CompositingMode.SourceOver;
                using var body = RoundRect(tablet, 1.2f * u);
                if (state == HostState.Streaming)
                {
                    g.FillPath(brush, body);
                }

                using var pen = new Pen(color, 1.3f * u);
                g.DrawPath(pen, body);
            }
        }

        var handle = bmp.GetHicon();
        try
        {
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone(); // 写しを持ち、元のハンドルはすぐ返す
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        var d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
        foreach (var i in _icons.Values)
        {
            i.Dispose();
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
