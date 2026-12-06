using System.Runtime.InteropServices;
using BeatRecorder.Enums;

namespace BeatRecorder.Util.OBS;

/// <summary>
/// Records with GPU Screen Recorder (Linux) instead of OBS. Runs it as a child process: SIGINT stops and saves, SIGUSR2 toggles pause.
/// It sits behind the OBS handler contract so the mod handlers don't care which recorder is used.
/// </summary>
internal class GsrHandler : BaseObsHandler
{
    private const string Executable = GsrTools.Executable;
    internal const int SigInt = 2;
    private const int SigUsr2 = 12;

    [DllImport("libc", SetLastError = true)]
    private static extern int kill(int pid, int sig);

    private Program Program;
    private Process process;
    private string outputPath;
    private bool IsRecording = false;
    private bool IsPaused = false;
    private bool stopRequested = false;
    private int RecordingSeconds = 0;
    private bool available = false;

    private CancellationTokenSource StopRecordingDelayCancel = new();

    internal static BaseObsHandler Initialize(Program program)
    {
        _logger.LogInfo("Using GPU Screen Recorder as the recorder..");

        GsrHandler handler = new() { Program = program };

        try
        {
            using var check = Process.Start(new ProcessStartInfo(Executable, "--version") { RedirectStandardOutput = true, UseShellExecute = false });
            check.WaitForExit(3000);
            handler.available = check.ExitCode == 0;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Couldn't run {Executable}, is it installed and in your PATH?", ex);
        }

        if (handler.available)
            _logger.LogInfo("GPU Screen Recorder is available.");

        return handler;
    }

    // Two mod clients can ask at once, two recorders would capture the same game twice
    private readonly object startGate = new();

    private bool Start(bool manual)
    {
        lock (this.startGate)
            return this.StartLocked(manual);
    }

    private bool StartLocked(bool manual)
    {
        if (this.process is { HasExited: false })
        {
            _logger.LogWarn("GPU Screen Recorder is already running, not starting a second one.");
            return false;
        }

        if (!this.available)
        {
            _logger.LogError($"{Executable} isn't available.");
            return false;
        }

        var config = this.Program.LoadedConfig;
        var folder = config.GsrOutputFolder.IsNullOrWhiteSpace()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "BeatRecorder")
            : config.GsrOutputFolder;

        Directory.CreateDirectory(folder);
        this.outputPath = Path.Combine(folder, $"BeatRecorder_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.mp4");

        ProcessStartInfo info = new(Executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        var target = config.GsrCaptureTarget.IsNullOrWhiteSpace() ? "portal" : config.GsrCaptureTarget;

        void Add(params string[] args)
        {
            foreach (var arg in args)
                info.ArgumentList.Add(arg);
        }

        Add("-w", target);

        // The portal asks which window to record, remembering it keeps the prompt out of the game
        if (target == "portal")
            Add("-restore-portal-session", "yes", "-portal-session-token-filepath", GsrTools.TokenPath);

        Add("-f", Math.Clamp(config.GsrFps, 1, 240).ToString());

        if (!config.GsrQuality.IsNullOrWhiteSpace())
            Add("-q", config.GsrQuality);

        foreach (var source in (config.GsrAudioSources ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            Add("-a", source);

        // Older versions of the settings kept fps and audio in here
        var extra = config.GsrExtraArguments == "-f 60 -a default_output" ? "" : config.GsrExtraArguments ?? "";

        foreach (var arg in extra.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            Add(arg);

        info.ArgumentList.Add("-o");
        info.ArgumentList.Add(this.outputPath);

        this.ManualRecording = manual;
        this.stopRequested = false;

        Process spawned;

        try
        {
            spawned = Process.Start(info);
            spawned.EnableRaisingEvents = true;
            spawned.OutputDataReceived += (_, e) => { if (e.Data is not null) _logger.LogDebug($"gsr: {e.Data}"); };
            spawned.ErrorDataReceived += (_, e) => { if (e.Data is not null) _logger.LogDebug($"gsr: {e.Data}"); };
            spawned.BeginOutputReadLine();
            spawned.BeginErrorReadLine();
            spawned.Exited += (_, _) => _ = Task.Run(() => this.Exited(spawned));
        }
        catch (Exception ex)
        {
            _logger.LogError("Failed to start GPU Screen Recorder", ex);
            return false;
        }

        this.process = spawned;

        this.IsRecording = true;
        this.IsPaused = false;
        this.RecordingSeconds = 0;
        _logger.LogInfo("Recording started.");
        this.Program.steamNotifications?.SendNotification("Recording started", 1000, MessageType.INFO);

        var current = spawned;

        _ = Task.Run(async () =>
        {
            while (this.IsRecording && this.process == current)
            {
                if (!this.IsPaused)
                    this.RecordingSeconds++;

                await Task.Delay(1000);
            }
        });

        return true;
    }

    private void Exited(Process exited)
    {
        // A newer recording may already be running, only the current process counts
        if (exited != this.process)
            return;

        this.IsRecording = false;
        this.IsPaused = false;

        if (!this.stopRequested)
            _logger.LogError($"GPU Screen Recorder exited unexpectedly (code {exited.ExitCode}).");
        else
            _logger.LogInfo("Recording stopped.");

        this.Program.steamNotifications?.SendNotification("Recording stopped", 1000, MessageType.INFO);

        if (this.ManualRecording)
        {
            this.ManualRecording = false;
            _logger.LogInfo("Manual recording left untouched.");
            return;
        }

        if (File.Exists(this.outputPath))
            this.Program.BeatSaberClient?.HandleFile(this.outputPath, this.RecordingSeconds, this.Program.BeatSaberClient.GetLastCompletedStatus(), this.Program);
    }

    internal static void Signal(Process target, int signal)
    {
        if (target is { HasExited: false })
            _ = kill(target.Id, signal);
    }

    private void Signal(int signal) => Signal(this.process, signal);

    private async Task StopAndWait()
    {
        this.stopRequested = true;
        this.Signal(SigInt);

        var stopping = this.process;

        if (stopping is not null)
            await stopping.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15)).ContinueWith(_ => { });
    }

    internal override async Task StartRecording()
    {
        if (!this.Program.LoadedConfig.AutomaticRecording)
            return;

        if (this.IsRecording)
            await this.StopRecording(true);

        Thread.Sleep(Math.Clamp(this.Program.LoadedConfig.MininumWaitUntilRecordingCanStart, 200, 2000));
        _ = this.Start(false);
    }

    internal override async Task StopRecording(bool ForceStop = false)
    {
        if (!this.Program.LoadedConfig.AutomaticRecording)
            return;

        if (!ForceStop)
        {
            try
            {
                var seconds = Math.Clamp(this.Program.LoadedConfig.StopRecordingDelay, 1, 20);
                await Task.Delay(seconds * 1000, this.StopRecordingDelayCancel.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
        else
        {
            this.StopRecordingDelayCancel.Cancel();
            this.StopRecordingDelayCancel = new();
        }

        if (this.IsRecording)
            await this.StopAndWait();
    }

    internal override void StartRecordingManually() => _ = this.Start(true);

    internal override void StopRecordingManually() => _ = this.StopAndWait();

    internal override void PauseRecording()
    {
        if (!this.IsRecording || this.IsPaused)
            return;

        this.Signal(SigUsr2);
        this.IsPaused = true;
        _logger.LogInfo("Recording paused.");
    }

    internal override void ResumeRecording()
    {
        if (!this.IsRecording || !this.IsPaused)
            return;

        this.Signal(SigUsr2);
        this.IsPaused = false;
        _logger.LogInfo("Recording resumed.");
    }

    // GPU Screen Recorder has no scenes
    internal override void SetCurrentScene(string scene) { }
    internal override void RequestScenes() { }

    internal override void Disconnect()
    {
        if (this.IsRecording)
            this.StopAndWait().GetAwaiter().GetResult();
    }

    internal override bool GetIsRunning() => this.available;
    internal override bool GetIsRecording() => this.IsRecording;
    internal override bool GetIsPaused() => this.IsPaused;
    internal override int GetRecordingSeconds() => this.RecordingSeconds;
}
