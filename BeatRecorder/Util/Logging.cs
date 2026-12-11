using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace BeatRecorder;

internal static class Logging
{
    private const string Template = "[{Timestamp:dd.MM.yyyy HH:mm:ss:fff}] [{Level:u3}] {Message:lj}{NewLine}{Exception}";
    private const int RetainedFiles = 14;

    private static readonly LoggingLevelSwitch consoleLevel = new(LogEventLevel.Information);
    private static readonly List<string> blacklist = new();

    /// <summary>
    /// Console follows <see cref="SetConsoleLevel"/>, the file always gets everything.
    /// </summary>
    internal static void Start(string directory = "logs")
    {
        _ = Directory.CreateDirectory(directory);
        RemoveLegacyLogs(directory);

        var formatter = new MaskingFormatter();

        Serilog.Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .WriteTo.Console(formatter, levelSwitch: consoleLevel)
            .WriteTo.File(formatter, Path.Combine(directory, "log-.log"),
                rollingInterval: RollingInterval.Day, rollOnFileSizeLimit: true, fileSizeLimitBytes: 10 * 1024 * 1024,
                retainedFileCountLimit: RetainedFiles)
            .CreateLogger();
    }

    internal static void SetConsoleLevel(LogEventLevel level) => consoleLevel.MinimumLevel = level;

    /// <summary>
    /// Strings that are replaced with asterisks in everything that gets logged.
    /// </summary>
    internal static void AddBlacklist(params string[] values)
    {
        lock (blacklist)
            blacklist.AddRange(values.Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    // Before Serilog every start wrote its own dd-MM-yyyy_HH-mm-ss.log, which Serilog's retention doesn't know about
    private static void RemoveLegacyLogs(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "??-??-????_??-??-??.log"))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-RetainedFiles))
                    File.Delete(file);
            }
            catch (Exception) { }
        }
    }

    // Masks the rendered text, which also covers exception messages and stack traces
    private sealed class MaskingFormatter : ITextFormatter
    {
        private readonly MessageTemplateTextFormatter inner = new(Template);

        public void Format(LogEvent logEvent, TextWriter output)
        {
            var writer = new StringWriter();
            this.inner.Format(logEvent, writer);

            var text = writer.ToString();

            lock (blacklist)
                foreach (var secret in blacklist)
                    text = text.Replace(secret, new string('*', secret.Length), StringComparison.CurrentCultureIgnoreCase);

            output.Write(text);
        }
    }
}
