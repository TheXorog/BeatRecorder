using BeatRecorder.Entities;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BeatRecorder.UI;

public partial class SettingsWindow : Window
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

    private readonly Program program;
    private readonly Config config;
    private bool required;
    private bool loading = true;

    public SettingsWindow()
    {
        this.InitializeComponent();
    }

    internal SettingsWindow(Program program, bool required) : this()
    {
        this.program = program;
        this.required = required;

        // The window edits the file, not the running config, so untouched options survive the save
        this.config = File.Exists("Settings.json")
            ? JsonConvert.DeserializeObject<Config>(File.ReadAllText("Settings.json"))
            : null;

        if (this.config is null)
        {
            _logger.LogError("Failed to load settings for the GUI");
            this.Opened += (_, _) => this.Close();
            return;
        }

        this.CancelButton.IsVisible = !required;

        MenuFlyout menu = new();
        foreach (var (label, token) in Placeholders)
        {
            MenuItem item = new() { Header = label };
            item.Click += (_, _) => this.InsertPlaceholder(token);
            menu.Items.Add(item);
        }
        this.PlaceholderButton.Flyout = menu;

        this.Load();

        this.Closing += (_, e) =>
        {
            // Closing the window counts as saving while a password is missing
            if (this.required)
            {
                e.Cancel = true;
                this.Save();
            }
        };
    }

    private void Load()
    {
        this.ModBox.SelectedIndex = Array.IndexOf(new[] { "http-status", "datapuller", "beatsaberplus" }, this.config.Mod);
        this.ObsPasswordBox.Text = this.config.OBSPassword;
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

        this.BeatSaberIpBox.Text = this.config.BeatSaberUrl;
        this.BeatSaberPortBox.Text = this.config.BeatSaberPort;
        this.ObsIpBox.Text = this.config.OBSUrl;
        this.ObsPortBox.Text = this.config.OBSPortModern;
        this.ObsLegacyPortBox.Text = this.config.OBSPortLegacy;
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

    private void ModBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Don't overwrite a custom port while the saved settings are still being loaded
        if (this.loading)
            return;

        this.BeatSaberPortBox.Text = (this.ModBox.SelectedItem as ComboBoxItem)?.Content switch
        {
            "datapuller" => "2946",
            "http-status" => "6557",
            "beatsaberplus" => "2947",
            _ => this.BeatSaberPortBox.Text
        };
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => this.Close();

    private void Save_Click(object sender, RoutedEventArgs e) => this.Save();

    private void Save()
    {
        this.required = false;

        this.config.Mod = (this.ModBox.SelectedItem as ComboBoxItem)?.Content as string ?? this.config.Mod;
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

        this.config.BeatSaberUrl = this.BeatSaberIpBox.Text ?? "";
        this.config.BeatSaberPort = this.BeatSaberPortBox.Text ?? "";
        this.config.OBSUrl = this.ObsIpBox.Text ?? "";
        this.config.OBSPortModern = this.ObsPortBox.Text ?? "";
        this.config.OBSPortLegacy = this.ObsLegacyPortBox.Text ?? "";
        this.config.DisplayUI = this.DisplayUiCheck.IsChecked == true;
        this.config.AutomaticRecording = this.AutomaticRecordingCheck.IsChecked == true;

        File.WriteAllText("Settings.json", JsonConvert.SerializeObject(this.config, Formatting.Indented));
        _logger.LogDebug("Settings updated via GUI");

        this.program.ApplyConfig(this.config);
        this.Close();
    }
}
