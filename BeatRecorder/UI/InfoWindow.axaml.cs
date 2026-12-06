using Avalonia.Controls;
using Avalonia.Interactivity;
using Brushes = Avalonia.Media.Brushes;
using Avalonia.Platform;
using Avalonia.Threading;
using System.Drawing.Imaging;
using Xorog.UniversalExtensions.Enums;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;

namespace BeatRecorder.UI;

public partial class InfoWindow : Window
{
    private readonly Program program;
    private SettingsWindow settings;

    private System.Drawing.Bitmap lastCover;

    public InfoWindow()
    {
        this.InitializeComponent();
    }

    internal InfoWindow(Program program) : this()
    {
        this.program = program;

        this.Version.Text = $"v{Program.Version}";
        this.Topmost = program.LoadedConfig.DisplayUITopmost;

        this.program.UI.Info = this;

        _ = Task.Run(this.UpdateLoop);
    }

    internal void OpenSettings(bool required)
    {
        // OBS keeps asking for the password while it is missing
        if (this.settings is not null)
            return;

        this.settings = new SettingsWindow(this.program, required) { Topmost = this.Topmost };
        this.settings.Closed += (_, _) => this.settings = null;
        this.settings.Show(this);
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e) => this.OpenSettings(false);

    private void Restart_Click(object sender, RoutedEventArgs e) => UiHost.Restart();

    private void CheckForUpdates_Click(object sender, RoutedEventArgs e)
        => _ = Process.Start(new ProcessStartInfo("https://github.com/TheXorog/BeatRecorder/releases") { UseShellExecute = true });

    /// <summary>
    /// The status is built from scratch on every call and may download images, so it is read off the UI thread
    /// </summary>
    private async Task UpdateLoop()
    {
        while (true)
        {
            try
            {
                var obs = this.program.ObsClient;
                var obsRunning = obs?.GetIsRunning() ?? false;
                var obsRecording = obsRunning && obs.GetIsRecording();

                var bsRunning = this.program.BeatSaberClient?.GetIsRunning() ?? false;
                var cur = bsRunning ? this.program.BeatSaberClient.GetCurrentStatus() : null;
                var seconds = bsRunning ? obs?.GetRecordingSeconds() ?? 0 : 0;

                var warning = "";

                if (this.program.RunningPrerelease)
                    warning = "Pre-release: expect bugs or unfinished features.\n";

                if (this.program.LoadedConfig.Mod == "beatsaberplus")
                    warning += "BeatSaberPlus: filenames won't show whether you finished a song.\n";

                warning += this.program.UpdateNotice;

                AvaloniaBitmap newCover = null;

                if (cur?.BeatmapInfo.Cover is { } cover && !ReferenceEquals(cover, this.lastCover))
                {
                    using MemoryStream ms = new();
                    cover.Save(ms, ImageFormat.Png);
                    ms.Position = 0;
                    newCover = new AvaloniaBitmap(ms);
                    this.lastCover = cover;
                }

                Dispatcher.UIThread.Post(() =>
                {
                    this.Warning.Text = warning;
                    this.Topmost = this.program.LoadedConfig.DisplayUITopmost;

                    this.ObsChip.Background = obsRecording ? Brushes.Orange : obsRunning ? Brushes.DarkGreen : Brushes.DarkRed;
                    this.ObsChipText.Text = obsRecording ? "(REC) OBS" : "OBS";
                    this.BeatSaberChip.Background = bsRunning ? Brushes.DarkGreen : Brushes.DarkRed;

                    if (cur is null)
                        return;

                    this.SongName.Text = cur.BeatmapInfo.Name ?? "Title";
                    this.SongAuthor.Text = cur.BeatmapInfo.Author ?? "Artist";
                    this.Mapper.Text = cur.BeatmapInfo.Creator ?? "Mapper";
                    this.ProgressText.Text = TimeSpan.FromSeconds(seconds).GetShortHumanReadable(TimeFormat.Minutes);

                    this.Score.Text = string.Format("{0:n0}", cur.PerformanceInfo.Score);
                    this.Combo.Text = $"{cur.PerformanceInfo?.Combo ?? 0}x";
                    this.Accuracy.Text = $"{cur.PerformanceInfo.Accuracy}%";
                    this.Misses.Text = $"{cur.PerformanceInfo.CombinedMisses ?? 0} Misses";

                    if (newCover is not null)
                    {
                        (this.Cover.Source as IDisposable)?.Dispose();
                        this.Cover.Source = newCover;
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogDebug("GUI update failed", ex);
            }

            await Task.Delay(1000);
        }
    }
}
