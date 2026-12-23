// 使えなかった物が後から使えるようになった時の確かめ: adb・待ち受けのポート・台帳の保存・スリープからの復帰。
// それぞれ自分の AppHost を作る(偽の口だけ)。やり直しの間隔は RetryEvery を短くして待つ。形は DeskSlate 40b8e0e の Smoke にならった。
// 端末の認証はしない: セッションが始まると本物の画面の取り込みが動くため(つないだままの事は Link の試験が見る)。
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using TabSpan.Core;
using TabSpan.Link;

namespace TabSpan.App.Smoke;

internal static partial class Program
{
    private static void CheckRecovery(DataPaths paths)
    {
        var every = AppHost.RetryEvery;
        AppHost.RetryEvery = TimeSpan.FromMilliseconds(100);
        try
        {
            CheckAdbFoundLater(paths);
            CheckPortFreedLater(paths);
            CheckResume(paths);
            CheckUnpairUnsaved(paths);
            CheckResetKeepsListening(paths);
        }
        finally
        {
            AppHost.RetryEvery = every;
        }
    }

    /// <summary>設定を書いて AppHost を作り、確かめて、閉じる。</summary>
    private static void WithHost(DataPaths paths, object settings, FakeAdb adb, FakeResume resume, Action<AppHost, ConcurrentQueue<string>> check)
    {
        File.WriteAllText(paths.Settings, JsonSerializer.Serialize(settings));
        var host = new AppHost(new FakeRunKey(), adb, new FakeHotKeys().Register, null, resume.Watch);
        var lines = new ConcurrentQueue<string>();
        host.Log.Written += lines.Enqueue;
        try
        {
            check(host, lines);
        }
        finally
        {
            Check(host.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30)), "確かめの AppHost を 30 秒以内に閉じる");
            Check(resume.Live == 0, "閉じたら、復帰の知らせを外す");
        }
    }

    private static string FakeAdbFile(DataPaths paths)
    {
        var file = Path.Combine(Path.GetDirectoryName(paths.Settings)!, "adb.exe");
        File.WriteAllText(file, "");
        return file;
    }

    private static bool CanConnect(int port)
    {
        using var client = new TcpClient();
        try
        {
            client.Connect(IPAddress.Loopback, port);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static void CheckAdbFoundLater(DataPaths paths)
    {
        var adb = new FakeAdb();
        WithHost(paths, new { schemaVersion = 1, port = FreePort(), touchEnabled = false, adbPath = FakeAdbFile(paths) }, adb, new FakeResume(), (host, lines) =>
        {
            Check(WaitFor(() => host.AdbMissing), "adb が使えない間は「見つからない」");
            Thread.Sleep(500); // 何回かやり直す
            Check(lines.Count(l => l.Contains("adb が見つからない", StringComparison.Ordinal)) <= 1, "見つからない間、ログは 1 行だけ");
            adb.Working = true; // 後から入れた・アップデートの途中だった
            Check(WaitFor(() => !host.AdbMissing && adb.Reverses == 1), "後から使えるようになった adb を自分で拾い、USB の端末に reverse を張る");
            Check(host.AdbFound is not null, "見つけた adb の場所を画面に出せる");
        });
    }

    private static void CheckPortFreedLater(DataPaths paths)
    {
        var port = FreePort();
        var other = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
        other.Start();
        try
        {
            WithHost(paths, new { schemaVersion = 1, port, touchEnabled = false, usbEnabled = false }, new FakeAdb(), new FakeResume(), (host, lines) =>
            {
                Check(host.PortUnavailable && host.State == HostState.Problem, "ポートをほかのアプリが使っていると「問題があります」");
                Thread.Sleep(500);
                Check(host.PortUnavailable && lines.IsEmpty, $"使えない間、やり直してもログを増やさない: {string.Join(" | ", lines)}");
                other.Stop();
                Check(WaitFor(() => !host.PortUnavailable) && host.State == HostState.Waiting, "ほかのアプリがポートを放したら、自分で待ち受けを始める");
                Check(CanConnect(port), "そのポートにつながる");
            });
        }
        finally
        {
            other.Stop();
        }
    }

    /// <summary>スリープからの復帰(§10): 待ち受けを作り直し、USB の端末に reverse を張り直す。</summary>
    private static void CheckResume(DataPaths paths)
    {
        var adb = new FakeAdb { Working = true };
        var resume = new FakeResume();
        var port = FreePort();
        WithHost(paths, new { schemaVersion = 1, port, touchEnabled = false, adbPath = FakeAdbFile(paths) }, adb, resume, (host, lines) =>
        {
            Check(resume.Live == 1, "起動で復帰の知らせを(偽に)付ける");
            Check(WaitFor(() => adb.Reverses == 1), "USB の端末に reverse を 1 回張る");
            resume.Fire();
            Check(WaitFor(() => adb.Reverses == 2 && lines.Any(l => l.Contains("待ち受けを作り直した", StringComparison.Ordinal))),
                $"復帰で待ち受けを作り直し、reverse を張り直す(張った数 {adb.Reverses}): {string.Join(" | ", lines)}");
            Check(CanConnect(port) && host.State == HostState.Waiting, $"作り直した後も同じポートで待つ({host.State})");
        });
    }

    private static void CheckUnpairUnsaved(DataPaths paths)
    {
        DeviceStore.Save(paths.Devices, [new DeviceEntry("dev-old", "端末 B", new string('b', 64), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch)]);
        WithHost(paths, new { schemaVersion = 1, port = FreePort(), touchEnabled = false, usbEnabled = false }, new FakeAdb(), new FakeResume(), (host, lines) =>
        {
            Check(host.Devices.Count == 1, "台帳の 1 台");
            using (new FileStream(paths.Devices, FileMode.Open, FileAccess.Read, FileShare.None)) // ほかのアプリが開いたままのふり
            {
                var unpair = host.UnpairAsync("dev-old");
                Check(WaitFor(() => unpair.IsCompleted) && unpair.IsCompletedSuccessfully && host.Devices.Count == 0, "台帳を書けなくても、解除は今すぐ効く");
                Thread.Sleep(300);
                Check(lines.Count(l => l.Contains("端末の一覧を保存できない", StringComparison.Ordinal)) == 1, $"書けていない事を 1 行だけログに残す: {string.Join(" | ", lines)}");
            }

            Check(WaitFor(() => DeviceStore.Load(paths.Devices, SystemClock.Instance).Entries.Count == 0), "書けるようになったら自分で書く(起動し直しても、解除した端末が戻らない)");
        });
    }

    /// <summary>鍵の作り直し(§10)は待ち受けを一度閉じる。閉じた間にポートを取られても、鍵のファイルを消せなくても、止まったままにならない。</summary>
    private static void CheckResetKeepsListening(DataPaths paths)
    {
        var port = FreePort();
        TcpListener? other = null;
        try
        {
            WithHost(paths, new { schemaVersion = 1, port, touchEnabled = false, usbEnabled = false }, new FakeAdb(), new FakeResume(), (host, _) =>
            {
                using (new FileStream(paths.Identity, FileMode.Open, FileAccess.Read, FileShare.Read)) // ほかのアプリが開いていて消せないふり
                {
                    var failed = host.ResetIdentityAsync();
                    Check(WaitFor(() => failed.IsCompleted) && failed.IsFaulted && failed.Exception!.InnerException is IOException, "鍵のファイルを消せなければ、失敗を呼んだ側に返す");
                }

                Check(CanConnect(port) && !host.PortUnavailable, "鍵を作り直せなくても、待ち受けは続ける");

                host.Log.Written += line =>
                {
                    if (other is null && line.Contains("鍵を作り直し、台帳を空にした", StringComparison.Ordinal)) // 待ち受けを閉じた後、開き直す前
                    {
                        other = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
                        other.Start();
                    }
                };
                var reset = host.ResetIdentityAsync();
                Check(WaitFor(() => reset.IsCompleted) && reset.IsCompletedSuccessfully && other is not null && host.State == HostState.Problem,
                    $"作り直しの間にポートを取られたら「問題があります」({host.State})");
                other?.Stop();
                Check(WaitFor(() => !host.PortUnavailable) && CanConnect(port), "空いたら、自分で待ち受けを戻す");
            });
        }
        finally
        {
            other?.Stop();
        }
    }

    /// <summary>復帰の知らせの偽(SystemEvents に触らない)。Fire で「戻った」を出す。</summary>
    private sealed class FakeResume
    {
        private Action? _resumed;

        public int Live => _resumed is null ? 0 : 1;

        public void Fire() => _resumed?.Invoke();

        public IDisposable Watch(Action resumed)
        {
            _resumed = resumed;
            return new Releaser(this);
        }

        private sealed class Releaser(FakeResume owner) : IDisposable
        {
            public void Dispose() => owner._resumed = null;
        }
    }
}
