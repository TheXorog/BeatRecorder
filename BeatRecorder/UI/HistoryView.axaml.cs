using BeatRecorder.Util;
using BeatRecorder.Entities;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Brush = Avalonia.Media.IBrush;

namespace BeatRecorder.UI;

public partial class HistoryView : UserControl
{
    private HistoryStore history;

    public HistoryView()
    {
        this.InitializeComponent();
    }

    internal void Initialize(Program program)
    {
        this.history = program.History;
        this.history.Changed += () => Dispatcher.UIThread.Post(this.Reload);
        this.Reload();
    }

    private static Brush StatusBrush(string action)
        => Avalonia.Application.Current.TryFindResource(action switch { "Deleted" => "RecBrush", "Error" => "BadBrush", _ => "OkBrush" }, out var brush) ? brush as Brush : null;

    private static string Ago(DateTime time)
    {
        var span = DateTime.Now - time;

        return span.TotalMinutes < 1 ? "just now"
            : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} min ago"
            : span.TotalDays < 1 ? $"{(int)span.TotalHours} h ago"
            : time.ToString("dd.MM. HH:mm");
    }

    private void Reload()
    {
        var entries = this.history.Snapshot();

        this.Rows.ItemsSource = entries.Select(x => new HistoryRow(
            Title: x.Song ?? "Unknown",
            Subtitle: string.Join(" · ", new[] { x.Author, x.Difficulty, x.Mapper.IsNullOrWhiteSpace() ? null : $"mapped by {x.Mapper}" }.Where(y => !y.IsNullOrWhiteSpace())),
            Result: x.Result,
            Detail: x.Result == "Finished" || x.Result == "Soft-failed" ? $"{x.Rank} · {x.Accuracy}% · {x.MaxCombo}x · {x.Misses} misses" : $"{x.Seconds}s recorded",
            Status: x.Action,
            StatusBrush: StatusBrush(x.Action),
            When: Ago(x.Time),
            File: x.File,
            CanOpen: !x.File.IsNullOrWhiteSpace() && File.Exists(x.File))).ToList();

        this.CountText.Text = entries.Length == 0 ? "" : $"{entries.Length} recent recording{(entries.Length == 1 ? "" : "s")}";
        this.EmptyText.IsVisible = entries.Length == 0;
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => this.history.Clear();

    private void Show_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string file || !File.Exists(file))
            return;

        // No portable "select this file", so the containing folder is opened
        _ = Process.Start(new ProcessStartInfo(Path.GetDirectoryName(file)) { UseShellExecute = true });
    }
}

internal record HistoryRow(string Title, string Subtitle, string Result, string Detail, string Status, Brush StatusBrush, string When, string File, bool CanOpen);
