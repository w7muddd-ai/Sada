namespace Sada.Services;

/// <summary>Tiny file logger: %LOCALAPPDATA%\Sada\logs\sada.log (rotated at 1 MB).</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string? _path;

    public static string Folder => Path.Combine(AppState.DataDir, "logs");

    private static string FilePath
    {
        get
        {
            if (_path is null)
            {
                Directory.CreateDirectory(Folder);
                _path = Path.Combine(Folder, "sada.log");
            }
            return _path;
        }
    }

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null)
        => Write("ERROR", ex is null ? message : $"{message}: {ex}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 1_000_000)
                {
                    var old = FilePath + ".1";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(FilePath, old);
                }
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // logging must never crash the app
        }
    }
}
