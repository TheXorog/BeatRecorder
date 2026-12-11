using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Xorog.UniversalExtensions.Enums;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;
using Brush = Avalonia.Media.IBrush;
using Brushes = Avalonia.Media.Brushes;

namespace BeatRecorder.UI;

public partial class MainWindow : Window
{
    private const double BaseWidth = 560;

    private readonly Program program;

    private byte[] lastCover;
    private string notice;
    private bool quitting = false;
    private bool updatingScenes = false;
    private string[] shownScenes = Array.Empty<string>();

    public MainWindow()
    {
        this.InitializeComponent();

        this.TabBar.SizeChanged += (_, _) => this.SelectTab(this.selectedTab);
        this.SelectTab(0);
    }

    internal MainWindow(Program program) : this()
    {
        this.program = program;

        this.Title = $"BeatRecorder v{Program.Version}";
        this.Topmost = program.LoadedConfig.DisplayUITopmost;

        this.Settings.Initialize(program);
        this.History.Initialize(program);
        this.program.UI.Main = this;

        // Optionally closing minimizes, so a recording running in the background can't be ended by a stray click
        this.Closing += (_, e) =>
        {
            if (this.quitting || !this.program.LoadedConfig.DisplayUIMinimizeOnClose)
                return;

            e.Cancel = true;
            this.WindowState = WindowState.Minimized;
        };

        _ = Task.Run(this.UpdateLoop);

        if (program.FirstRun)
            this.Opened += (_, _) => this.OpenWizard();
    }

    internal async void OpenWizard()
    {
        try
        {
            await new WizardWindow(this.program).ShowDialog(this);

            // The wizard saved on its own, the settings tab still shows the old values
            this.Settings.Reload();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to open the setup wizard");
        }
    }

    /// <summary>
    /// Shows a problem in the status card and the settings tab, used when OBS asks for a password that isn't configured.
    /// The tools stay collapsed, the status card is always visible.
    /// </summary>
    internal void OpenSettings(string notice = null)
    {
        this.notice = notice;
        this.Settings.ShowNotice(notice);

        if (this.WindowState == WindowState.Minimized)
            this.WindowState = WindowState.Normal;

        this.Activate();
    }

    private static Geometry IconGeometry(string key) => (Geometry)Avalonia.Application.Current.FindResource(key);

    private const double TabsHeight = 380;
    private const double PageOffset = 60;

    private bool toolsVisible;
    private int selectedTab;

    private void Tools_Click(object sender, RoutedEventArgs e) => this.SetToolsVisible(!this.toolsVisible);

    private void SetToolsVisible(bool visible)
    {
        this.toolsVisible = visible;
        this.TabsHost.Height = visible ? TabsHeight : 0;
        this.TabsHost.Margin = visible ? new Thickness(0) : new Thickness(0, 0, 0, -10);
        this.TabsHost.IsHitTestVisible = visible;
        this.ToolsText.Text = visible ? "Hide history & settings" : "Show history & settings";
        this.ToolsIcon.Data = IconGeometry(visible ? "IconExpandLess" : "IconExpandMore");
    }

    private void Update_Click(object sender, RoutedEventArgs e)
        => _ = Process.Start(new ProcessStartInfo(this.program.UpdateUrl) { UseShellExecute = true });

    private void HistoryTab_Click(object sender, RoutedEventArgs e) => this.SelectTab(0);

    private void SettingsTab_Click(object sender, RoutedEventArgs e) => this.SelectTab(1);

    /// <summary>
    /// The pages slide out and in along the direction of travel, the indicator slides under the tab
    /// </summary>
    private void SelectTab(int index)
    {
        this.selectedTab = index;

        this.HistoryTab.Classes.Set("active", index == 0);
        this.SettingsTab.Classes.Set("active", index == 1);

        // The indicator is as wide as one tab, so it moves by its own width
        this.TabIndicator.Width = this.TabBar.Bounds.Width / 2;
        this.TabIndicator.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse($"translateX({(index == 0 ? 0 : this.TabBar.Bounds.Width / 2).ToString(System.Globalization.CultureInfo.InvariantCulture)}px)");

        this.ShowPage(this.History, 0, index);
        this.ShowPage(this.Settings, 1, index);
    }

    private void ShowPage(Control page, int pageIndex, int selected)
    {
        var active = pageIndex == selected;
        var offset = active ? 0 : (pageIndex < selected ? -PageOffset : PageOffset);

        page.Opacity = active ? 1 : 0;
        page.IsHitTestVisible = active;
        page.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse($"translateX({offset.ToString(System.Globalization.CultureInfo.InvariantCulture)}px)");
    }

    private void Record_Click(object sender, RoutedEventArgs e)
    {
        var obs = this.program.ObsClient;

        if (obs is null)
            return;

        if (obs.GetIsRecording())
            obs.StopRecordingManually();
        else
            obs.StartRecordingManually();
    }

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        var obs = this.program.ObsClient;

        if (obs is null)
            return;

        if (obs.GetIsPaused())
            obs.ResumeRecording();
        else
            obs.PauseRecording();
    }

    private void Scene_Changed(object sender, SelectionChangedEventArgs e)
    {
        var obs = this.program.ObsClient;

        if (this.updatingScenes || obs is null || this.SceneBox.SelectedItem is not string scene || scene == obs.CurrentScene)
            return;

        obs.SetCurrentScene(scene);
    }

    private void Quit_Click(object sender, RoutedEventArgs e)
    {
        this.quitting = true;
        this.Close();
    }

    private static Brush StateBrush(bool ok)
        => (Brush)Avalonia.Application.Current.FindResource(ok ? "OkBrush" : "BadBrush");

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
                // Building the status can fail (it downloads the cover), which must not hide the connection state
                BeatRecorder.Entities.SharedStatus cur = null;

                try
                {
                    cur = bsRunning ? this.program.BeatSaberClient.GetCurrentStatus() : null;
                }
                catch (Exception ex)
                {
                    Log.Debug(ex, "Failed to read the Beat Saber status");
                }

                var obsPaused = obsRecording && obs.GetIsPaused();
                var scenes = obs?.Scenes ?? Array.Empty<string>();
                var currentScene = obs?.CurrentScene ?? "";
                var seconds = obsRunning ? obs.GetRecordingSeconds() : 0;

                var warnings = new List<string>();

                if (this.program.RunningPrerelease)
                    warnings.Add("Pre-release: expect bugs or unfinished features.");

                if (this.program.LoadedConfig.Mod == "beatsaberplus")
                    warnings.Add("BeatSaberPlus: filenames won't show whether you finished a song.");

                if (!obsRunning && !this.notice.IsNullOrWhiteSpace())
                    warnings.Add(this.notice);

                if (!this.program.UpdateNotice.IsNullOrWhiteSpace())
                    warnings.Add(this.program.UpdateNotice);

                AvaloniaBitmap newCover = null;

                // Compared by reference, the same cover is returned until the song changes
                var coverData = cur?.BeatmapInfo.CoverData;

                if (coverData is not null && !ReferenceEquals(coverData, this.lastCover))
                {
                    try
                    {
                        newCover = new AvaloniaBitmap(new MemoryStream(coverData));
                        this.lastCover = coverData;
                    }
                    catch (Exception ex)
                    {
                        Log.Debug(ex, "Failed to decode the cover");
                        this.lastCover = coverData;
                    }
                }

                Dispatcher.UIThread.Post(() =>
                {
                    this.Warning.Text = string.Join('\n', warnings);
                    this.WarningCard.IsVisible = warnings.Count > 0;
                    this.UpdateButton.IsVisible = !this.program.UpdateUrl.IsNullOrWhiteSpace();
                    this.Topmost = this.program.LoadedConfig.DisplayUITopmost;
                    this.QuitButton.IsVisible = this.program.LoadedConfig.DisplayUIMinimizeOnClose;

                    var scale = Math.Clamp(this.program.LoadedConfig.DisplayUIScale, 0.5, 3);

                    if (this.Scaler.LayoutTransform is not ScaleTransform current || current.ScaleX != scale)
                    {
                        this.Scaler.LayoutTransform = new ScaleTransform(scale, scale);
                        this.Width = BaseWidth * scale;
                    }

                    // The only notice is the missing OBS password, which no longer applies once OBS is connected
                    if (obsRunning)
                    {
                        this.notice = null;
                        this.Settings.ShowNotice(null);
                    }

                    this.ObsDot.Fill = StateBrush(obsRunning);
                    this.ObsDot.Classes.Set("rec", obsRecording);
                    var gsr = this.program.LoadedConfig.Recorder == "gsr";
                    this.ObsChipText.Text = obsRecording ? (gsr ? "Recording" : "OBS · recording") : obsRunning ? (gsr ? "GPU Screen Recorder · ready" : "OBS · connected") : (gsr ? "GPU Screen Recorder · unavailable" : "OBS · offline");
                    this.BeatSaberDot.Fill = StateBrush(bsRunning);
                    this.BeatSaberChipText.Text = bsRunning ? "Beat Saber · connected" : "Beat Saber · offline";

                    this.RecordButton.IsEnabled = obsRunning;
                    this.RecordText.Text = obsRecording ? "Stop" : "Record";
                    this.RecordIcon.Data = IconGeometry(obsRecording ? "IconStop" : "IconFiberManualRecord");
                    this.PauseButton.IsEnabled = obsRecording;
                    this.PauseText.Text = obsPaused ? "Resume" : "Pause";
                    this.PauseIcon.Data = IconGeometry(obsPaused ? "IconPlayArrow" : "IconPause");

                    this.updatingScenes = true;

                    if (!scenes.SequenceEqual(this.shownScenes))
                    {
                        this.shownScenes = scenes;
                        this.SceneBox.ItemsSource = scenes;
                    }

                    this.SceneBox.SelectedItem = scenes.Contains(currentScene) ? currentScene : null;
                    this.SceneBox.IsEnabled = obsRunning && scenes.Length > 0;
                    this.SceneBox.IsVisible = !gsr;
                    this.updatingScenes = false;

                    this.ProgressText.Text = TimeSpan.FromSeconds(seconds).GetShortHumanReadable(TimeFormat.Minutes);

                    if (cur is null)
                        return;

                    this.SongName.Text = cur.BeatmapInfo.Name ?? "Waiting for a song";
                    this.SongAuthor.Text = cur.BeatmapInfo.Author ?? "";
                    this.Mapper.Text = cur.BeatmapInfo.Creator.IsNullOrWhiteSpace() ? "" : $"mapped by {cur.BeatmapInfo.Creator}";

                    this.Score.Text = string.Format("{0:n0}", cur.PerformanceInfo.Score);
                    this.Combo.Text = $"{cur.PerformanceInfo?.Combo ?? 0}x";
                    this.Accuracy.Text = $"{cur.PerformanceInfo.Accuracy}%";
                    this.Misses.Text = $"{cur.PerformanceInfo.CombinedMisses ?? 0}";

                    if (newCover is not null)
                    {
                        (this.Cover.Source as IDisposable)?.Dispose();
                        this.Cover.Source = newCover;
                    }
                });
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "GUI update failed");
            }

            await Task.Delay(1000);
        }
    }
}
