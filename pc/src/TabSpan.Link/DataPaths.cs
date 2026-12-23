// PC 側のデータの置き場(設定・identity・台帳と、ログ)を決める。環境変数 TABSPAN_DATA_DIR があれば両方をその下に置き換える。
// ファイルの書き込みは、同じフォルダの一時ファイルに書き、ディスクまで届けてから置き換える(仕様 §9.2)。読むときは、ほかのアプリが開いている間だけ少し待つ。
namespace TabSpan.Link;

public sealed record DataPaths(string DataDir, string LogDir)
{
    public const string OverrideVariable = "TABSPAN_DATA_DIR";

    public string Settings => Path.Combine(DataDir, "settings.json");

    public string Identity => Path.Combine(DataDir, "identity.bin");

    public string Devices => Path.Combine(DataDir, "devices.json");

    /// <summary>外した仮想ディスプレイと、TabSpan が付けた物(§9.2。Platform の VirtualDisplayKeeper が読み書きする)。</summary>
    public string State => Path.Combine(DataDir, "state.json");

    /// <summary>既定は %APPDATA%\TabSpan と %LOCALAPPDATA%\TabSpan\logs。TABSPAN_DATA_DIR があれば &lt;dir&gt; と &lt;dir&gt;\logs。</summary>
    public static DataPaths Resolve()
    {
        var dir = Environment.GetEnvironmentVariable(OverrideVariable);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            return new DataPaths(dir, Path.Combine(dir, "logs"));
        }

        return new DataPaths(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TabSpan"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TabSpan", "logs"));
    }
}

public static class AtomicFile
{
    private static readonly TimeSpan ReadWait = TimeSpan.FromSeconds(3);

    /// <summary>一時ファイルに書いてから置き換える。フォルダが無ければ作る。</summary>
    public static void Write(string path, ReadOnlySpan<byte> bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            file.Write(bytes);
            file.Flush(flushToDisk: true); // 停電で、中身の無いファイルに置き換わるのを防ぐ
        }

        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// 読む。ほかのアプリ(バックアップ・同期・ウイルス対策)が開いている間は 3 秒まで待ち、過ぎたら例外のまま出す
    /// (既定値や空で始めると、次の保存で元の中身を消してしまう)。
    /// </summary>
    public static T Read<T>(string path, Func<string, T> read)
    {
        var until = Environment.TickCount64 + (long)ReadWait.TotalMilliseconds;
        while (true)
        {
            try
            {
                return read(path);
            }
            catch (IOException) when (Environment.TickCount64 < until)
            {
                Thread.Sleep(100);
            }
        }
    }

    /// <summary>読めなかったファイルを &lt;名前&gt;.broken-&lt;yyyyMMdd-HHmmss&gt;&lt;拡張子&gt; に名前を変えて残し、その場所を返す。</summary>
    public static string SetAside(string path, DateTimeOffset now)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var broken = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(path)}.broken-{now.ToLocalTime():yyyyMMdd-HHmmss}{Path.GetExtension(path)}");
        File.Move(path, broken, overwrite: true);
        return broken;
    }
}
