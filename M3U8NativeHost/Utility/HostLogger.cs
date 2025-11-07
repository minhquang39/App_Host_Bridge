using System;
using System.IO;
using System.Text;

namespace M3U8NativeHost.Utility;

internal static class HostLogger
{
    private static readonly object Gate = new();
    private static string? _configuredPath;

    public static void Configure(string? logFile)
    {
        var target = !string.IsNullOrWhiteSpace(logFile)
            ? Expand(logFile)
            : GetDefaultPath();

        try
        {
            var directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
            _configuredPath = target;
        }
        catch
        {
            _configuredPath = null;
        }
    }

    public static void Log(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || string.IsNullOrWhiteSpace(_configuredPath))
        {
            return;
        }

        var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";

        try
        {
            lock (Gate)
            {
                File.AppendAllText(_configuredPath, line, Encoding.UTF8);
            }
        }
        catch
        {
            // Ignore logging failures.
        }
    }

    private static string GetDefaultPath()
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "M3U8NativeHost");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "host.log");
    }

    private static string Expand(string value)
    {
        var expanded = Environment.ExpandEnvironmentVariables(value);
        try
        {
            return Path.GetFullPath(expanded);
        }
        catch
        {
            return expanded;
        }
    }
}
