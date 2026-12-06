using BeatRecorder.Util;
using BeatRecorder.Util.OBS;
using BeatRecorder.Entities;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BeatRecorder.UI;

public partial class WizardWindow : Window
{
    private static readonly string[] Titles = { "Beat Saber mod", "Beat Saber connection", "OBS connection", "All set" };

    private readonly Program program;
    private readonly Config config;
    private int step = 0;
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

        this.ModBox.SelectedIndex = Math.Max(0, new[] { "datapuller", "http-status", "beatsaberplus" }.ToList().IndexOf(this.config.Mod));
        // GPU Screen Recorder only exists on Linux
        this.RecorderPanel.IsVisible = OperatingSystem.IsLinux();
        this.RecorderBox.SelectedIndex = this.config.Recorder == "gsr" && OperatingSystem.IsLinux() ? 1 : 0;

        this.Gsr.Load(this.config);
        this.BeatSaberIpBox.Text = this.config.BeatSaberUrl;
        this.BeatSaberPortBox.Text = this.config.BeatSaberPort;
        this.ObsIpBox.Text = this.config.OBSUrl;
        this.ObsPortBox.Text = this.config.OBSPortModern;
        this.ObsPasswordBox.Text = this.config.OBSPassword;

        this.loading = false;
        this.ShowModHint();
        this.ShowStep();
    }

    private string SelectedRecorder => OperatingSystem.IsLinux() && (this.RecorderBox.SelectedItem as ComboBoxItem)?.Tag as string == "gsr" ? "gsr" : "obs";

    private string SelectedMod => (this.ModBox.SelectedItem as ComboBoxItem)?.Content as string ?? "datapuller";

    private void ShowStep()
    {
        this.Step1.IsVisible = this.step == 0;
        this.Step2.IsVisible = this.step == 1;
        this.Step3.IsVisible = this.step == 2 && this.SelectedRecorder != "gsr";
        this.Step3Gsr.IsVisible = this.step == 2 && this.SelectedRecorder == "gsr";

        // Nothing is remembered yet, so ask right away which window is Beat Saber
        if (this.Step3Gsr.IsVisible && !this.pickedPrompted && !File.Exists(GsrTools.TokenPath) && this.Gsr.TargetBox.Text == "portal")
        {
            this.pickedPrompted = true;
            this.Gsr.Pick();
        }
        this.Step4.IsVisible = this.step == 3;

        this.StepText.Text = $"Step {this.step + 1} of {Titles.Length}";
        this.TitleText.Text = this.step == 2 && this.SelectedRecorder == "gsr" ? "Recording" : Titles[this.step];
        this.BackButton.IsVisible = this.step > 0;
        this.NextButton.Content = this.step == Titles.Length - 1 ? "Finish" : "Next";

        if (this.step == Titles.Length - 1)
            this.Summary.Text = $"Mod: {this.SelectedMod}\nBeat Saber: {this.BeatSaberIpBox.Text}:{this.BeatSaberPortBox.Text}\n{(this.SelectedRecorder == "gsr" ? $"Recorder: GPU Screen Recorder ({this.Gsr.TargetBox.Text})" : $"OBS: {this.ObsIpBox.Text}:{this.ObsPortBox.Text}{(string.IsNullOrEmpty(this.ObsPasswordBox.Text) ? "" : " (password set)")}")}";
    }

    private void Mod_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (this.loading)
            return;

        this.ShowModHint();
        this.BeatSaberPortBox.Text = Config.DefaultPort(this.SelectedMod);
    }

    private void ShowModHint()
    {
        this.ModHint.Text = this.SelectedMod switch
        {
            "datapuller" => "Recommended. Install DataPuller (the maintained fork by WentTheFox) in Beat Saber.",
            "http-status" => "Install HttpSiraStatus in Beat Saber.",
            _ => "Experimental: filenames can't tell a finished song from a failed one."
        };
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

        var (ok, message) = await ConnectionTester.TestObs(this.ObsIpBox.Text ?? "", this.ObsPortBox.Text ?? "", this.config.OBSPortLegacy, this.ObsPasswordBox.Text ?? "");
        this.Show(this.ObsResult, ok, message);
    }

    private void Show(TextBlock target, bool ok, string message)
    {
        target.Text = message;
        target.Foreground = Avalonia.Application.Current.TryFindResource(ok ? "OkBrush" : "BadBrush", out var brush) ? brush as Avalonia.Media.IBrush : null;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        this.step--;

        this.ShowStep();
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (this.step < Titles.Length - 1)
        {
            this.step++;

            this.ShowStep();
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
