using BeatRecorder.Entities;
using BeatRecorder.Util.OBS;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace BeatRecorder.UI;

/// <summary>
/// GPU Screen Recorder options with lists from the recorder itself and a manual field for each, shared by the wizard and the settings
/// </summary>
public partial class GsrOptions : UserControl
{
    private static readonly string[] Qualities = { "medium", "high", "very_high", "ultra" };

    private bool syncing = false;

    public GsrOptions()
    {
        this.InitializeComponent();
        this.QualityBox.ItemsSource = Qualities;
    }

    internal void Load(Config config)
    {
        this.TargetBox.Text = config.GsrCaptureTarget;
        this.AudioBox.Text = config.GsrAudioSources;
        this.FpsBox.Value = config.GsrFps;
        this.QualityBox.Text = config.GsrQuality;
        this.FolderBox.Text = config.GsrOutputFolder;
        this.ExtraBox.Text = config.GsrExtraArguments;

        _ = this.Refresh();
    }

    internal void Apply(Config config)
    {
        config.GsrCaptureTarget = this.TargetBox.Text?.Trim() ?? "";
        config.GsrAudioSources = this.AudioBox.Text ?? "";
        config.GsrFps = (int)(this.FpsBox.Value ?? 60);
        config.GsrQuality = this.QualityBox.Text?.Trim() ?? "";
        config.GsrOutputFolder = this.FolderBox.Text ?? "";
        config.GsrExtraArguments = this.ExtraBox.Text ?? "";
    }

    private string[] Sources => (this.AudioBox.Text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task Refresh()
    {
        var monitors = GsrTools.List("--list-monitors");
        var devices = GsrTools.List("--list-audio-devices");
        var apps = GsrTools.List("--list-application-audio");

        var monitorNames = (await monitors).Select(x => x.Split('|')[0]).ToArray();
        var deviceEntries = (await devices).Select(x => x.Split('|')).Select(x => (id: x[0], label: x.Length > 1 ? x[1] : x[0])).ToList();
        var appEntries = (await apps).Select(x => ($"app:{x}", $"Application: {x}")).ToList();

        Dispatcher.UIThread.Post(() =>
        {
            var text = this.TargetBox.Text;
            this.TargetBox.ItemsSource = new[] { "portal", "screen" }.Concat(monitorNames).ToArray();
            this.TargetBox.Text = text;

            this.AudioList.Children.Clear();

            foreach (var (id, label) in deviceEntries.Concat(appEntries))
            {
                CheckBox box = new() { Content = label, Tag = id, IsChecked = this.Sources.Contains(id) };
                box.IsCheckedChanged += (_, _) => this.AudioToggled(id, box.IsChecked == true);
                this.AudioList.Children.Add(box);
            }
        });
    }

    // The manual field stays the source of truth, the boxes only edit it
    private void AudioToggled(string id, bool on)
    {
        if (this.syncing)
            return;

        var sources = this.Sources.ToList();

        if (on && !sources.Contains(id))
            sources.Add(id);
        else if (!on)
            sources.Remove(id);

        this.AudioBox.Text = string.Join(';', sources);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = this.Refresh();

    private void Pick_Click(object sender, RoutedEventArgs e) => this.Pick();

    internal async void Pick()
    {
        this.PickButton.IsEnabled = false;
        this.PickResult.Text = "Waiting for you to pick Beat Saber in the dialog…";

        var (ok, message) = await GsrTools.PickPortalSource();

        if (ok)
            this.TargetBox.Text = "portal";

        this.PickResult.Text = message;
        this.PickResult.Foreground = Avalonia.Application.Current.TryFindResource(ok ? "OkBrush" : "BadBrush", out var brush) ? brush as Avalonia.Media.IBrush : null;
        this.PickButton.IsEnabled = true;
    }
}
