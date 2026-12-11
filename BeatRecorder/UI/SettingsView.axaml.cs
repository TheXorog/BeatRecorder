using Serilog.Events;
using BeatRecorder.Entities;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BeatRecorder.UI;

public partial class SettingsView : UserControl
{
    private static readonly (string Label, string Token)[] Placeholders =
    {
        ("Difficulty", "<difficulty>"),
        ("Short Difficulty", "<short-difficulty>"),
        ("Song Name", "<song-name>"),
        ("Song Name with Sub Name", "<song-name-with-sub>"),
        ("Song Sub Name", "<song-sub-name>"),
        ("Song Author", "<song-author>"),
        ("Mapper", "<mapper>"),
        ("Level Id/Hash", "<levelid>"),
        ("BPM", "<bpm>"),
        ("Rank", "<rank>"),
        ("Accuracy", "<accuracy>"),
        ("Misses", "<misses>"),
        ("Max-Combo", "<max-combo>"),
        ("Score", "<score>"),
        ("Raw Score", "<raw-score>"),
    };

    private Program program;
    private Config config;
    private bool loading = true;

    public SettingsView()
    {
        this.InitializeComponent();
    }

    internal void Initialize(Program program)
    {
        this.program = program;

        // The live config, so the view and the running app can't disagree
        this.config = program.LoadedConfig.Clone();

        MenuFlyout menu = new();
        foreach (var (label, token) in Placeholders)
        {
            MenuItem item = new() { Header = label };
            item.Click += (_, _) => this.InsertPlaceholder(token);
            menu.Items.Add(item);
        }
        this.PlaceholderButton.Flyout = menu;

        // The checkbox sits in a row with its help tip, which has to go with it
        ((Control)this.SteamNotificationsCheck.Parent).IsVisible = OperatingSystem.IsWindows();

        this.ConnectScenePicker(this.MenuScenePick, this.MenuSceneBox);
        this.ConnectScenePicker(this.IngameScenePick, this.IngameSceneBox);
        this.ConnectScenePicker(this.PauseScenePick, this.PauseSceneBox);

        this.Load();

        // Focus lands on the last control otherwise and scrolls the view down
        Avalonia.Threading.Dispatcher.UIThread.Post(() => this.Scroller.Offset = default);
    }

    /// <summary>
    /// Fills the flyout with the scenes OBS reported each time it opens
    /// </summary>
    private void ConnectScenePicker(Button button, TextBox target)
    {
        // Built on every click: the flyout's Opening event didn't reliably show a refreshed item list
        button.Click += (_, _) =>
        {
            MenuFlyout flyout = new();
            var scenes = this.program.ObsClient?.Scenes ?? Array.Empty<string>();

            if (scenes.Length == 0)
                flyout.Items.Add(new MenuItem { Header = "Connect to OBS to list scenes", IsEnabled = false });

            foreach (var scene in scenes)
            {
                MenuItem item = new() { Header = scene };
                item.Click += (_, _) => target.Text = scene;
                flyout.Items.Add(item);
            }

            MenuItem none = new() { Header = "Don't switch" };
            none.Click += (_, _) => target.Text = "";
            flyout.Items.Add(none);

            flyout.ShowAt(button);
        };
    }

    internal void ShowNotice(string text)
    {
        this.Notice.Text = text;
        this.NoticeCard.IsVisible = !string.IsNullOrWhiteSpace(text);
    }

    /// <summary>
    /// Shows the live config again, for when something else (the wizard) changed it
    /// </summary>
    internal void Reload()
    {
        this.config = this.program.LoadedConfig.Clone();
        this.Load();

        if (!this.config.OBSPassword.IsNullOrWhiteSpace())
            this.ShowNotice(null);
    }

    private void Load()
    {
        this.loading = true;
        this.ModBox.SelectedIndex = Array.IndexOf(new[] { "http-status", "datapuller", "beatsaberplus" }, this.config.Mod);
        this.ObsPasswordBox.Text = this.config.OBSPassword;

        // GPU Screen Recorder only exists on Linux
        this.RecorderPanel.IsVisible = OperatingSystem.IsLinux();
        this.RecorderBox.SelectedIndex = this.config.Recorder == "gsr" && OperatingSystem.IsLinux() ? 1 : 0;
        this.Gsr.Load(this.config);
        this.ApplyRecorderState();

        this.FileFormatBox.Text = this.config.FileFormat;
        this.StopDelayBox.Value = this.config.StopRecordingDelay;
        this.DeleteShorterBox.Value = this.config.DeleteIfShorterThan;

        this.DeleteQuitCheck.IsChecked = this.config.DeleteQuit;
        this.DeleteQuitSoftFailedCheck.IsChecked = this.config.DeleteIfQuitAfterSoftFailed;
        this.DeleteFailedCheck.IsChecked = this.config.DeleteFailed;
        this.DeleteSoftFailedCheck.IsChecked = this.config.DeleteSoftFailed;

        this.MenuSceneBox.Text = this.config.OBSMenuScene;
        this.IngameSceneBox.Text = this.config.OBSIngameScene;
        this.PauseSceneBox.Text = this.config.OBSPauseScene;

        this.PauseOnIngamePauseCheck.IsChecked = this.config.PauseRecordingOnIngamePause;
        this.SteamNotificationsCheck.IsChecked = this.config.DisplaySteamNotifications;
        this.TopmostCheck.IsChecked = this.config.DisplayUITopmost;
        this.MinimizeOnCloseCheck.IsChecked = this.config.DisplayUIMinimizeOnClose;
        this.ScaleBox.Value = (decimal)this.config.DisplayUIScale;

        this.LogLevelBox.ItemsSource = Enum.GetValues<LogEventLevel>();
        this.LogLevelBox.SelectedItem = this.config.ConsoleLogLevel;
        this.BeatSaberIpBox.Text = this.config.BeatSaberUrl;
        this.BeatSaberPortBox.Text = this.config.BeatSaberPort;
        this.ObsIpBox.Text = this.config.OBSUrl;
        this.ObsPortBox.Text = this.config.OBSPortModern;
        this.DisplayUiCheck.IsChecked = this.config.DisplayUI;
        this.AutomaticRecordingCheck.IsChecked = this.config.AutomaticRecording;

        this.loading = false;
    }

    private void InsertPlaceholder(string token)
    {
        var text = this.FileFormatBox.Text ?? "";
        var at = Math.Clamp(this.FileFormatBox.CaretIndex, 0, text.Length);

        this.FileFormatBox.Text = text.Insert(at, token);
        this.FileFormatBox.CaretIndex = at + token.Length;
    }

    private bool UsesGsr => OperatingSystem.IsLinux() && (this.RecorderBox.SelectedItem as ComboBoxItem)?.Tag as string == "gsr";

    /// <summary>
    /// The OBS only options stay visible but can't be used with GPU Screen Recorder
    /// </summary>
    private void ApplyRecorderState()
    {
        var obs = !this.UsesGsr;

        this.GsrCard.IsVisible = !obs;
        this.ObsPasswordBox.IsEnabled = obs;
        this.ObsIpBox.IsEnabled = obs;
        this.ObsPortBox.IsEnabled = obs;

        foreach (var control in new Control[] { this.MenuSceneBox, this.MenuScenePick, this.IngameSceneBox, this.IngameScenePick, this.PauseSceneBox, this.PauseScenePick })
            control.IsEnabled = obs;
    }

    private void RecorderBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!this.loading)
            this.ApplyRecorderState();
    }

    private void ModBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Don't overwrite a custom port while the saved settings are still being loaded
        if (this.loading)
            return;

        this.BeatSaberPortBox.Text = Config.DefaultPort((this.ModBox.SelectedItem as ComboBoxItem)?.Tag as string);
    }

    private void Save_Click(object sender, RoutedEventArgs e) => this.Save();

    // VisualRoot is an internal host in Avalonia 12, the window is the TopLevel
    private void Wizard_Click(object sender, RoutedEventArgs e) => (TopLevel.GetTopLevel(this) as MainWindow)?.OpenWizard();

    private void Restart_Click(object sender, RoutedEventArgs e) => UiHost.Restart();

    private void Save()
    {
        this.config.Mod = (this.ModBox.SelectedItem as ComboBoxItem)?.Tag as string ?? this.config.Mod;
        this.config.Recorder = this.UsesGsr ? "gsr" : "obs";
        this.Gsr.Apply(this.config);
        this.config.OBSPassword = this.ObsPasswordBox.Text ?? "";
        this.config.FileFormat = this.FileFormatBox.Text ?? "";
        this.config.StopRecordingDelay = (int)(this.StopDelayBox.Value ?? 0);
        this.config.DeleteIfShorterThan = (int)(this.DeleteShorterBox.Value ?? 0);

        this.config.DeleteQuit = this.DeleteQuitCheck.IsChecked == true;
        this.config.DeleteIfQuitAfterSoftFailed = this.DeleteQuitSoftFailedCheck.IsChecked == true;
        this.config.DeleteFailed = this.DeleteFailedCheck.IsChecked == true;
        this.config.DeleteSoftFailed = this.DeleteSoftFailedCheck.IsChecked == true;

        this.config.OBSMenuScene = this.MenuSceneBox.Text ?? "";
        this.config.OBSIngameScene = this.IngameSceneBox.Text ?? "";
        this.config.OBSPauseScene = this.PauseSceneBox.Text ?? "";

        this.config.PauseRecordingOnIngamePause = this.PauseOnIngamePauseCheck.IsChecked == true;
        this.config.DisplaySteamNotifications = this.SteamNotificationsCheck.IsChecked == true;
        this.config.DisplayUITopmost = this.TopmostCheck.IsChecked == true;
        this.config.DisplayUIMinimizeOnClose = this.MinimizeOnCloseCheck.IsChecked == true;
        this.config.DisplayUIScale = (double)(this.ScaleBox.Value ?? 1m);

        this.config.ConsoleLogLevel = this.LogLevelBox.SelectedItem is LogEventLevel level ? level : this.config.ConsoleLogLevel;
        this.config.BeatSaberUrl = this.BeatSaberIpBox.Text ?? "";
        this.config.BeatSaberPort = this.BeatSaberPortBox.Text ?? "";
        this.config.OBSUrl = this.ObsIpBox.Text ?? "";
        this.config.OBSPortModern = this.ObsPortBox.Text ?? "";
        this.config.DisplayUI = this.DisplayUiCheck.IsChecked == true;
        this.config.AutomaticRecording = this.AutomaticRecordingCheck.IsChecked == true;

        this.program.SaveConfig(this.config);
        this.ShowNotice(null);

        // Confirmation on the button itself, then back to normal
        this.SaveText.Text = "Saved";
        this.SaveIcon.Data = (Avalonia.Media.Geometry)Avalonia.Application.Current.FindResource("IconCheck");
        Avalonia.Threading.DispatcherTimer.RunOnce(() =>
        {
            this.SaveText.Text = "Save";
            this.SaveIcon.Data = (Avalonia.Media.Geometry)Avalonia.Application.Current.FindResource("IconSave");
        }, TimeSpan.FromSeconds(2));
    }
}
