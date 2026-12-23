// P2 メイン(画面設計書 §3.2): タブ(メイン・設定・診断・はじめに)、状態、つないでいる端末、送っている大きさと fps、映す画面の選択、「端末を追加」、帯と下の帯。
// 部品の状態が変わった時(1 秒ごとの Sample を含む)に描き直す。× と Esc はトレイにしまう(AllowClose が真のときだけ本当に閉じる)。
// キーボード(§6): Ctrl+1〜4 でタブ、F5 でモニターの一覧を取り直す。
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using TabSpan.Link;
using TabSpan.Platform;

namespace TabSpan.App;

public partial class MainWindow : Window
{
    public const int TabMain = 0, TabSettings = 1, TabDiagnostics = 2, TabGuide = 3;

    private readonly AppHost _host;
    private IReadOnlyList<MonitorInfo>? _shownMonitors;
    private bool _updatingList;
    private Action? _bannerAction;

    public MainWindow(AppHost host)
    {
        _host = host;
        InitializeComponent();
        Theme.UseDarkTitleBar(this);
        SettingsPage.Attach(host);
        DiagnosticsPage.Attach(host);
        GuidePage.Attach(host, () => OnRefresh(this, new RoutedEventArgs()));
        _host.Changed += OnHostChanged;
        Refresh();
    }

    /// <summary>真なら × で本当に閉じる(トレイの「終了」のとき)。偽ならトレイにしまう。</summary>
    public bool AllowClose { get; set; }

    /// <summary>トレイからやほかの起動の合図で前に出す。</summary>
    public void ShowAndActivate()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    public void SelectTab(int index) => Tabs.SelectedIndex = index;

    private void OnHostChanged() => Dispatcher.BeginInvoke(Refresh);

    /// <summary>映す画面の一覧の 1 行(カード)。Label は読み上げ用の 1 行の文。</summary>
    internal sealed record MonitorRow(MonitorInfo Info, string Label)
    {
        public string Number { get; init; } = "";

        public string Name => Info.DisplayName;

        public string Size => $"{Info.Width} x {Info.Height}";

        public bool Primary => Info.Primary;

        public bool Virtual => Info.IsVirtual;

        public bool Detached => !Info.Attached;
    }

    /// <summary>一覧に行を並べて 1 つを選んだ形にする(部品の映す画面は変えない)。画面の写真(Smoke の --shots)で使う。</summary>
    internal void ShowRows(IReadOnlyList<MonitorRow> rows, int selectedIndex)
    {
        _updatingList = true;
        MonitorList.ItemsSource = rows;
        MonitorList.SelectedIndex = selectedIndex;
        _updatingList = false;
    }

    internal static MonitorRow RowOf(MonitorInfo m, int number) =>
        new(m, Label(m, number)) { Number = number.ToString(System.Globalization.CultureInfo.InvariantCulture) };

    /// <summary>状態の文と印(トレイと同じ分け方: 待機 = 輪郭、接続中 = 輪郭に点、映している = 塗り、問題あり = 注意の色の塗り)。</summary>
    internal void ShowState(HostState state)
    {
        StateText.Text = Strings.Get(state switch
        {
            HostState.Problem => "State_Problem",
            HostState.Waiting => "State_Waiting",
            HostState.Streaming => "State_Streaming",
            HostState.Paused => "State_Paused",
            _ => "State_Connected",
        });
        var brush = state switch
        {
            HostState.Waiting => "StateWaitingBrush",
            HostState.Streaming => "StateStreamingBrush",
            HostState.Problem => "StateProblemBrush",
            _ => "StateConnectedBrush",
        };
        // 問題ありは塗りの真ん中を抜く(映しているの塗りと形でも分ける)
        StateRing.SetResourceReference(Shape.StrokeProperty, brush);
        StateCore.SetResourceReference(Shape.FillProperty, state == HostState.Problem ? "SurfaceBrush" : brush);
        var filled = state is HostState.Streaming or HostState.Problem;
        StateRing.SetResourceReference(Shape.FillProperty, filled ? brush : "SurfaceBrush");
        StateCore.Visibility = state is HostState.Connected or HostState.Paused or HostState.Problem ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void Refresh()
    {
        var session = _host.Session;
        var second = _host.LastSecond;
        ShowState(_host.State);
        DeviceText.Text = session is null ? Strings.Get("Main_NoDevice")
            : Strings.Format("Main_DeviceLine", session.DeviceName, Strings.Get(session.IsUsb ? "Link_Usb" : "Link_Lan"));
        DisconnectButton.IsEnabled = session is not null;
        VideoText.Text = _host.Streamer is not null && second is { Width: > 0 } s
            ? Strings.Format("Main_VideoLine", s.Width, s.Height, s.Frames, Strings.Get(s.HardwareEncoder ? "Encoder_Hardware" : "Encoder_Software"))
            : "—";

        if (!ReferenceEquals(_shownMonitors, _host.Monitors))
        {
            _shownMonitors = _host.Monitors;
            _updatingList = true;
            MonitorList.ItemsSource = _host.Monitors.Select((m, i) => RowOf(m, i + 1)).ToList();
            _updatingList = false;
        }

        _updatingList = true;
        MonitorList.SelectedItem = MonitorList.Items.Cast<MonitorRow>().FirstOrDefault(r => ReferenceEquals(r.Info, _host.Source));
        _updatingList = false;

        // 仮想ディスプレイの付け外し。映している最中の物は外せない(取り込みが止まる)
        var virtualMonitor = _host.Monitors.FirstOrDefault(m => m.IsVirtual);
        VirtualToggle.Visibility = virtualMonitor is null ? Visibility.Collapsed : Visibility.Visible;
        if (virtualMonitor is not null)
        {
            VirtualToggle.Content = Strings.Get(virtualMonitor.Attached ? "Main_VirtualDetach" : "Main_VirtualAttach");
            VirtualToggle.IsEnabled = !(virtualMonitor.Attached && _host.Streamer is not null && _host.Source?.DeviceName == virtualMonitor.DeviceName);
        }

        var usbBlocked = !_host.Settings.UsbEnabled || _host.AdbMissing;
        AddDeviceButton.IsEnabled = !usbBlocked && !_host.PortUnavailable;
        HintText.Text = usbBlocked ? Strings.Get("Hint_UsbUnavailable")
            : _host.RegisteredDevices == 0 ? Strings.Get("Hint_NoDevices")
            : _host.Source is null ? Strings.Get("Hint_ChooseSource")
            : "";

        var (banner, button, action) = PickBanner(second);
        ShowBannerKind(IsWarning(banner));
        BannerText.Text = banner ?? "";
        Banner.Visibility = banner is null ? Visibility.Collapsed : Visibility.Visible;
        BannerButton.Content = button ?? "";
        BannerButton.Visibility = button is null ? Visibility.Collapsed : Visibility.Visible;
        _bannerAction = action;

        TouchCheck.Content = _host.HotKeyFailed ? Strings.Get("Touch_CheckNoHotkey") : Strings.Format("Touch_Check", _host.Settings.TouchHotkey);
        TouchCheck.IsChecked = _host.TouchEnabled;
        TouchCheck.IsEnabled = _host.TouchAvailable;
        var touchNote = !_host.TouchAvailable ? Strings.Get("Touch_Unavailable")
            : _host.HotKeyFailed ? Strings.Format("Touch_HotkeyFailed", _host.Settings.TouchHotkey)
            : null;
        TouchNote.Text = touchNote ?? "";
        TouchNote.Visibility = touchNote is null ? Visibility.Collapsed : Visibility.Visible;

        FooterText.Text = Strings.Format("Footer",
            Strings.Get(_host.Settings.UsbEnabled && !_host.AdbMissing ? "Footer_UsbOn" : "Footer_UsbOff"),
            Strings.Get(_host.Settings.LanEnabled ? "Footer_LanOn" : "Footer_LanOff"), // 待ち受けに失敗したときは帯(ポートを使えない)で出す
            _host.Settings.Port);

        SettingsPage.Refresh();
        DiagnosticsPage.Refresh();
        GuidePage.Refresh();
    }

    /// <summary>帯の種類: 何かが動いていない物は注意(黄)、使い方の案内は差し色。</summary>
    private bool IsWarning(string? banner) =>
        banner is not null && (_host.PortUnavailable || _host.CaptureError is not null || _host.PairingDataLost
            || (_host.Settings.UsbEnabled && _host.AdbMissing) || _host.Watcher is { ReverseFailing: true } || _host.DiscoveryUnavailable);

    internal void ShowBannerKind(bool warning)
    {
        Banner.SetResourceReference(Border.BackgroundProperty, warning ? "WarningSoftBrush" : "AccentSoftBrush");
        Banner.SetResourceReference(Border.BorderBrushProperty, warning ? "WarningLineBrush" : "AccentLineBrush");
        BannerDot.SetResourceReference(Shape.FillProperty, warning ? "WarningBrush" : "AccentBrush");
    }

    /// <summary>帯は優先の高い順に 1 つだけ(画面設計書 P2)。(文, ボタンの文字, ボタンの動き)。</summary>
    private (string? Text, string? Button, Action? Action) PickBanner(TabSpan.Platform.StreamSecond? second)
    {
        if (_host.PortUnavailable)
        {
            return (Strings.Format("Banner_Port", _host.Settings.Port), Strings.Get("Banner_OpenSettings"), () => SelectTab(TabSettings));
        }

        if (_host.CaptureError is { } error)
        {
            return (Strings.Format("Banner_CaptureError", error), Strings.Get("Banner_Retry"), _host.RetryCapture);
        }

        if (_host.PairingDataLost)
        {
            return (Strings.Get("Banner_PairingLost"), null, null);
        }

        if (_host.Settings.UsbEnabled && _host.AdbMissing)
        {
            return (Strings.Get("Banner_AdbMissing"), Strings.Get("Banner_OpenGuide"), () => SelectTab(TabGuide));
        }

        if (_host.Watcher is { Unauthorized.Count: > 0 })
        {
            return (Strings.Get("Banner_Unauthorized"), null, null);
        }

        if (_host.Watcher is { ReverseFailing: true })
        {
            return (Strings.Get("Banner_ReverseFailing"), null, null);
        }

        if (_host.DiscoveryUnavailable)
        {
            return (Strings.Format("Banner_Hidden", LinkOptions.DefaultPort), null, null);
        }

        if (!_host.Monitors.Any(m => m.IsVirtual))
        {
            return (Strings.Get("Banner_NoVirtual"), Strings.Get("Banner_OpenGuide"), () => SelectTab(TabGuide));
        }

        if (_host.Streamer is not null && second is { Width: > 0, HardwareEncoder: false })
        {
            return (Strings.Get("Banner_SoftwareEncoder"), Strings.Get("Banner_OpenSettings"), () => SelectTab(TabSettings));
        }

        return (null, null, null);
    }

    private static string Label(MonitorInfo m, int number)
    {
        var tags = (m.Primary ? "  " + Strings.Get("Monitor_Primary") : "")
            + (m.IsVirtual ? "  " + Strings.Get("Monitor_Virtual") + "  " + Strings.Get("Monitor_Extend") : "")
            + (m.Attached ? "" : "  " + Strings.Get("Monitor_Detached"));
        return Strings.Format("Monitor_Line", number, m.DisplayName, m.Width, m.Height, tags);
    }

    private void OnBannerButton(object sender, RoutedEventArgs e) => _bannerAction?.Invoke();

    private void OnSourceSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingList && MonitorList.SelectedItem is MonitorRow row && !ReferenceEquals(row.Info, _host.Source))
        {
            _host.SelectSource(row.Info.DeviceName);
        }
    }

    private void OnRefresh(object sender, RoutedEventArgs e)
    {
        _host.RefreshMonitors();
        Refresh();
    }

    private void OnVirtualToggle(object sender, RoutedEventArgs e)
    {
        if (_host.Monitors.FirstOrDefault(m => m.IsVirtual) is { } v && !_host.SetVirtualAttached(v.DeviceName, !v.Attached))
        {
            MessageBox.Show(this, Strings.Get("Main_VirtualFailed"), Strings.Get("App_Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnAddDevice(object sender, RoutedEventArgs e) => new PairWindow(_host) { Owner = this }.ShowDialog();

    private void OnDisconnect(object sender, RoutedEventArgs e) => _ = _host.DisconnectAsync();

    private void OnTouchClick(object sender, RoutedEventArgs e) => _host.SetTouchEnabled(TouchCheck.IsChecked == true);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is >= Key.D1 and <= Key.D4)
        {
            SelectTab(e.Key - Key.D1);
            e.Handled = true;
        }
        else if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
        {
            OnRefresh(this, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            Hide(); // トレイにしまう
            e.Handled = true;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true; // × はトレイにしまう(本当の終了はトレイの「終了」)
            Hide();
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _host.Changed -= OnHostChanged;
        SettingsPage.Detach();
        base.OnClosed(e);
    }
}
