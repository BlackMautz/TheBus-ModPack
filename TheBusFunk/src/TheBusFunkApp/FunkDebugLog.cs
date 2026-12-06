using System;
using System.IO;
using System.Text;

namespace TheBusFunkApp;

public static class FunkDebugLog
{
    private static readonly object _lock = new();
    private static string _logPath = "";

    public static void Init(string modDir)
    {
        try
        {
            string ipcDir = Path.Combine(modDir, "ipc");
            Directory.CreateDirectory(ipcDir);
            _logPath = Path.Combine(ipcDir, "debug_funk.log");
            if (File.Exists(_logPath) && new FileInfo(_logPath).Length > 2 * 1024 * 1024)
                File.Delete(_logPath);
            Write("INIT", $"=== TheBusFunk Debug Log ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");
        }
        catch { }
    }

    public static void Write(string tag, string msg)
    {
        if (string.IsNullOrEmpty(_logPath)) return;
        try
        {
            string cleanMsg = (msg ?? "").Replace("\r", " ").Replace("\n", " | ");
            string line = $"[{DateTime.Now:HH:mm:ss.fff}] [{tag}] {cleanMsg}{Environment.NewLine}";
            lock (_lock)
            {
                File.AppendAllText(_logPath, line, Encoding.UTF8);
            }
        }
        catch { }
    }
}