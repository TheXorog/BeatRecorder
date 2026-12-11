using BeatRecorder.Util;
using BeatRecorder.Util.OBS;
using BeatRecorder.Entities;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BeatRecorder.UI;

public partial class WizardWindow : Window
{
    private readonly Program program;
    private readonly Config config;
    private string page = "welcome";
    private bool loading = true;
    private bool pickedPrompted = false;

    public WizardWindow()
    {
        this.InitializeComponent();
    }

    internal WizardWindow(Program program) : this()
    {
        this.program = program;
        this.config = program.LoadedConfig.Clone();

        (this.config.Mod switch { "http-status" => this.ModHttp, "beatsaberplus" => this.ModBsp, _ => this.ModDatapuller }).IsChecked = true;
        (this.config.Recorder == "gsr" && OperatingSystem.IsLinux() ? this.RecorderGsr : this.RecorderObs).IsChecked = true;

        this.Gsr.Load(this.config);
        this.BeatSaberIpBox.Text = this.config.BeatSaberUrl;
        this.BeatSaberPortBox.Text = this.config.BeatSaberPort;
        this.ObsIpBox.Text = this.config.OBSUrl;
        this.ObsPortBox.Text = this.config.OBSPortModern;
        this.ObsPasswordBox.Text = this.config.OBSPassword;

        this.loading = false;
        this.ShowPage();

        // The authors' GitHub profile pictures replace the icons once they arrive, they're not bundled
        _ = this.LoadAvatar("WentTheFox", this.DatapullerAvatar, this.DatapullerAvatarImage, this.DatapullerFallback);
        _ = this.LoadAvatar("denpadokei", this.HttpAvatar, this.HttpAvatarImage, this.HttpFallback);
        _ = this.LoadAvatar("hardcpp", this.BspAvatar, this.BspAvatarImage, this.BspFallback);
    }

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    private async Task LoadAvatar(string user, Control holder, Avalonia.Controls.Image target, Control fallback)
    {
        try
        {
            var data = await Http.GetByteArrayAsync($"https://github.com/{user}.png?size=64");

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                target.Source = new Avalonia.Media.Imaging.Bitmap(new MemoryStream(data));
                holder.IsVisible = true;
                fallback.IsVisible = false;
            });
        }
        catch (Exception ex)
        {
            // Offline or blocked, the icon stays
            Log.Debug(ex, "Failed to load the avatar of {User}", user);
        }
    }

    // GPU Screen Recorder only exists on Linux
    private string SelectedRecorder => OperatingSystem.IsLinux() && this.RecorderGsr.IsChecked == true ? "gsr" : "obs";

    private string SelectedMod => this.ModHttp.IsChecked == true ? "http-status" : this.ModBsp.IsChecked == true ? "beatsaberplus" : "datapuller";

    /// <summary>
    /// The pages in order. The recorder choice only exists on Linux and decides which setup page follows it
    /// </summary>
    private List<string> Pages()
    {
        List<string> pages = new() { "welcome", "mod", "beatsaber" };

        if (OperatingSystem.IsLinux())
            pages.Add("recorder");

        pages.Add(this.SelectedRecorder);
        pages.Add("done");
        return pages;
    }

    private void ShowPage()
    {
        var pages = this.Pages();
        var index = Math.Max(0, pages.IndexOf(this.page));

        this.SlideTo(this.PageWelcome, "welcome");
        this.SlideTo(this.PageMod, "mod");
        this.SlideTo(this.PageBeatSaber, "beatsaber");
        this.SlideTo(this.PageRecorder, "recorder");
        this.SlideTo(this.PageObs, "obs");
        this.SlideTo(this.PageGsr, "gsr");
        this.SlideTo(this.PageDone, "done");

        // Nothing is remembered yet, so ask right away which window is Beat Saber
        if (this.page == "gsr" && !this.pickedPrompted && !File.Exists(GsrTools.TokenPath) && this.Gsr.TargetBox.Text == "portal")
        {
            this.pickedPrompted = true;
            this.Gsr.Pick();
        }

        var (title, subtitle) = this.page switch
        {
            "welcome" => ("Welcome to BeatRecorder", "A few quick steps to get BeatRecorder running."),
            "mod" => ("Beat Saber mod", "BeatRecorder reads the game state through a mod. Pick the one installed in your game."),
            "beatsaber" => ("Beat Saber connection", "Where is Beat Saber running? Keep 127.0.0.1 if it's on this PC."),
            "recorder" => ("Recorder", "What should record the game?"),
            "obs" => ("OBS connection", "Turn on the websocket server in OBS under Tools, WebSocket Server Settings, then enter its details."),
            "gsr" => ("GPU Screen Recorder", "Pick the Beat Saber window once, it is remembered."),
            _ => ("All set", "This is what will be saved.")
        };

        // Welcome and the last page aren't setup steps, so they aren't counted
        this.StepText.Text = this.page == "welcome" ? "" : this.page == "done" ? "Finished" : $"Step {index} of {pages.Count - 2}";
        this.StepText.IsVisible = this.StepText.Text.Length > 0;
        this.TitleText.Text = title;
        this.SubtitleText.Text = subtitle;

        this.BackButton.IsVisible = index > 0;
        this.SkipButton.IsVisible = this.page != "done";
        this.NextText.Text = this.page == "welcome" ? "Get started" : this.page == "done" ? "Finish" : "Next";
        this.NextIcon.Data = (Avalonia.Media.Geometry)Avalonia.Application.Current.FindResource(this.page == "done" ? "IconCheck" : "IconArrowForward");

        this.ShowProgress(pages.Count, index);

        if (this.page == "done")
        {
            this.SumMod.Text = Config.ModName(this.SelectedMod);
            this.SumBeatSaber.Text = $"{this.BeatSaberIpBox.Text}:{this.BeatSaberPortBox.Text}";
            this.SumRecorder.Text = this.SelectedRecorder == "gsr"
                ? $"GPU Screen Recorder ({this.Gsr.TargetBox.Text})"
                : $"OBS at {this.ObsIpBox.Text}:{this.ObsPortBox.Text}{(string.IsNullOrEmpty(this.ObsPasswordBox.Text) ? "" : " (password set)")}";
        }
    }

    private static readonly string[] Order = { "welcome", "mod", "beatsaber", "recorder", "obs", "gsr", "done" };

    /// <summary>
    /// Same motion as the tabs: pages before the current one leave to the left, later ones wait on the right
    /// </summary>
    private void SlideTo(Control target, string key)
    {
        var active = this.page == key;
        var offset = active ? 0 : (Array.IndexOf(Order, key) < Array.IndexOf(Order, this.page) ? -PageOffset : PageOffset);

        target.Opacity = active ? 1 : 0;
        target.IsHitTestVisible = active;
        target.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse($"translateX({offset.ToString(System.Globalization.CultureInfo.InvariantCulture)}px)");
    }

    private const double PageOffset = 60;

    private readonly List<Border> fills = new();

    /// <summary>
    /// One segment per page, each filling from the left when reached and emptying when going back
    /// </summary>
    private void ShowProgress(int count, int current)
    {
        // Rebuilt only when the number of pages changes, otherwise the segments couldn't animate
        if (this.fills.Count != count)
        {
            this.Progress.Children.Clear();
            this.Progress.ColumnDefinitions.Clear();
            this.fills.Clear();

            for (var i = 0; i < count; i++)
            {
                this.Progress.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));

                Border fill = new()
                {
                    CornerRadius = new Avalonia.CornerRadius(2),
                    Background = (Avalonia.Media.IBrush)Avalonia.Application.Current.FindResource("AccentTextBrush"),
                    RenderTransformOrigin = new Avalonia.RelativePoint(0, 0.5, Avalonia.RelativeUnit.Relative),
                    RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("scaleX(0)"),
                    Transitions = new Avalonia.Animation.Transitions
                    {
                        new Avalonia.Animation.TransformOperationsTransition { Property = Avalonia.Visual.RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(320), Easing = (Avalonia.Animation.Easings.Easing)Avalonia.Application.Current.FindResource("StandardEase") }
                    }
                };

                Border track = new()
                {
                    Height = 4,
                    CornerRadius = new Avalonia.CornerRadius(2),
                    ClipToBounds = true,
                    Background = (Avalonia.Media.IBrush)Avalonia.Application.Current.FindResource("InputBrush"),
                    Child = fill
                };

                Grid.SetColumn(track, i);
                this.Progress.Children.Add(track);
                this.fills.Add(fill);
            }
        }

        for (var i = 0; i < count; i++)
            this.fills[i].RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse(i <= current ? "scaleX(1)" : "scaleX(0)");
    }

    private void Mod_Changed(object sender, RoutedEventArgs e)
    {
        if (this.loading)
            return;

        this.BeatSaberPortBox.Text = Config.DefaultPort(this.SelectedMod);
        this.ConfirmOnce();
    }

    private void Recorder_Click(object sender, RoutedEventArgs e) => this.ConfirmOnce();

    private readonly HashSet<string> autoConfirmed = new();

    /// <summary>
    /// Picking an option the first time on a page also moves on. Once the user came back to change it, they stay
    /// </summary>
    private void ConfirmOnce()
    {
        if (this.autoConfirmed.Add(this.page))
            this.Next_Click(null, null);
    }

    private async void TestBeatSaber_Click(object sender, RoutedEventArgs e)
    {
        this.BeatSaberResult.Text = "Testing..";

        var (ok, message) = await ConnectionTester.TestBeatSaber(this.BeatSaberIpBox.Text ?? "", this.BeatSaberPortBox.Text ?? "");
        this.Show(this.BeatSaberResult, ok, message);
    }

    private async void TestObs_Click(object sender, RoutedEventArgs e)
    {
        this.ObsResult.Text = "Testing..";

        var (ok, message) = await ConnectionTester.TestObs(this.ObsIpBox.Text ?? "", this.ObsPortBox.Text ?? "", this.ObsPasswordBox.Text ?? "");
        this.Show(this.ObsResult, ok, message);
    }

    private void Show(TextBlock target, bool ok, string message)
    {
        target.Text = message;
        target.Foreground = Avalonia.Application.Current.TryFindResource(ok ? "OkBrush" : "BadBrush", out var brush) ? brush as Avalonia.Media.IBrush : null;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        var pages = this.Pages();

        this.page = pages[Math.Max(0, pages.IndexOf(this.page) - 1)];
        this.ShowPage();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        var pages = this.Pages();
        var index = pages.IndexOf(this.page);

        if (index < pages.Count - 1)
        {
            this.page = pages[index + 1];
            this.ShowPage();
            return;
        }

        this.config.Mod = this.SelectedMod;
        this.config.Recorder = this.SelectedRecorder;
        this.Gsr.Apply(this.config);
        this.config.BeatSaberUrl = this.BeatSaberIpBox.Text ?? "";
        this.config.BeatSaberPort = this.BeatSaberPortBox.Text ?? "";
        this.config.OBSUrl = this.ObsIpBox.Text ?? "";
        this.config.OBSPortModern = this.ObsPortBox.Text ?? "";
        this.config.OBSPassword = this.ObsPasswordBox.Text ?? "";

        this.program.SaveConfig(this.config);
        this.Close();
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => this.Close();
}
