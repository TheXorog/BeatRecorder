using BeatRecorder.Entities;
using Serilog.Events;
using BeatRecorder.Util;
using BeatRecorder.Util.BeatSaber;
using BeatRecorder.Util.OBS;
using BeatRecorder.Util.OpenVR;
using BeatRecorder.UI;
using System.Reflection;
using BeatRecorder.Enums;

namespace BeatRecorder;

public class Program
{
    public static string Version = "3.0.0-RC2";

    public bool RunningPrerelease = false;

    internal Config LoadedConfig { get; set; } = null;

    public BaseObsHandler ObsClient { get; set; }

    public BaseBeatSaberHandler BeatSaberClient { get; set; } = null;

    public SteamNotifications steamNotifications { get; set; } = null;

    internal UiHost UI { get; private set; } = null;

    internal HistoryStore History { get; } = new();

    /// <summary>
    /// Settings.json didn't exist at startup
    /// </summary>
    internal bool FirstRun { get; private set; } = false;

    /// <summary>
    /// True from the moment the GUI is about to start until it failed to start or was closed
    /// </summary>
    internal bool UiActive { get; private set; } = false;

    /// <summary>
    /// Set when a newer release exists, shown in the GUI
    /// </summary>
    internal string UpdateNotice { get; private set; } = "";

    private readonly ManualResetEventSlim ConfigLoaded = new(false);


    [STAThread]
    static void Main(string[] args)
    {
        Program program = new();
        _ = Avalonia.Threading.Dispatcher.UIThread;

        var core = Task.Run(() => program.MainAsync(args));

        // MainAsync exits the process itself if the config is unusable
        program.ConfigLoaded.Wait();

        // Avalonia has to own the main thread
        if (program.LoadedConfig.DisplayUI)
        {
            program.UI = new UiHost(program);
            program.UiActive = true;

            try
            {
                program.UI.Run(args);
                Log.Debug("GUI closed");
                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                program.UiActive = false;
                Log.Error(ex, "Failed to start the GUI, continuing in the console");
            }
        }

        core.GetAwaiter().GetResult();
    }

    private async Task MainAsync(string[] args)
    {
        Console.ResetColor();

        Logging.Start();

        _ = Task.Run(async () =>
        {
            await Task.Delay(1000);

            if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Assembly.GetEntryAssembly().Location)).Length > 1)
            {
                Log.Error("Only one instance of this application is allowed");
                await Task.Delay(1000);
                Environment.Exit(0);
                return;
            }
        });

        if (!File.Exists("Settings.json"))
        {
            this.FirstRun = true;
            File.WriteAllText("Settings.json", JsonConvert.SerializeObject(new Config(), Formatting.Indented));
        }

        try
        {
            this.LoadedConfig = JsonConvert.DeserializeObject<Config>(File.ReadAllText("Settings.json"));

            if (this.LoadedConfig.Mod is not "http-status" and not "datapuller" and not "beatsaberplus")
                throw new ArgumentException($"Invalid mod selected: {this.LoadedConfig.Mod}");

            Logging.SetConsoleLevel(this.LoadedConfig.ConsoleLogLevel);

            #if DEBUG
            Logging.SetConsoleLevel(LogEventLevel.Verbose);
            #endif

            if (!string.IsNullOrWhiteSpace(this.LoadedConfig.OBSPassword))
                Logging.AddBlacklist(this.LoadedConfig.OBSPassword);

            Logging.AddBlacklist(Environment.UserName);
            Logging.AddBlacklist(Environment.UserDomainName);
            Logging.AddBlacklist(Environment.MachineName);

            Log.Information("Settings loaded");
            this.ConfigLoaded.Set();
            Log.Debug("Config: {Config}", JsonConvert.SerializeObject(this.LoadedConfig));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load config");
            await Task.Delay(500);
            Environment.Exit(1);
            throw;
        }

        Log.Debug("Environment: .NET {DotnetVersion}, {OSVersion}, 64-bit OS {Is64BitOS}, 64-bit process {Is64BitProcess}, current directory {CurrentDirectory}, base directory {BaseDirectory}, command line {CommandLine}",
            Environment.Version, Environment.OSVersion, Environment.Is64BitOperatingSystem, Environment.Is64BitProcess, Environment.CurrentDirectory, AppDomain.CurrentDomain.BaseDirectory, Environment.CommandLine);

        _ = Task.Run(() =>
        {
            if (this.LoadedConfig.DisplaySteamNotifications)
                this.steamNotifications = SteamNotifications.Initialize();
        });

        _ = Task.Run(async () =>
        {
#if DEBUG
            Version += "-dev";
#endif

            this.RunningPrerelease = (Version.Contains("dev", StringComparison.CurrentCultureIgnoreCase) || Version.Contains("rc", StringComparison.CurrentCultureIgnoreCase) || Version.Contains("beta", StringComparison.CurrentCultureIgnoreCase) || Version.Contains("alpha", StringComparison.CurrentCultureIgnoreCase));

            if (this.RunningPrerelease)
                Log.Warning("You're running a pre-release version of BeatRecorder. If you find any bugs, please report them at https://github.com/TheXorog/BeatRecorder");

            var github = new GitHubClient(new ProductHeaderValue("BeatRecorderUpdateCheck"));
            string announced = null;

            // Rechecked hourly for long-running sessions; the log only announces each version once
            while (true)
            {
                try
                {
                    var releases = await github.Repository.Release.GetAll("TheXorog", "BeatRecorder");

                    // Newest eligible release by version, not by list order
                    Release repo = null;

                    foreach (var rel in releases)
                    {
                        if (rel.Prerelease && !this.RunningPrerelease)
                            continue;

                        if (repo is null || IsNewer(rel.TagName, repo.TagName))
                            repo = rel;
                    }

                    if (repo is null)
                        throw new Exception("Failed to get latest version.");

                    if (announced is null)
                        Log.Information("Current latest release is \"{TagName}\". You're currently running: \"{Version}\"", repo.TagName, Version);

                    if (IsNewer(repo.TagName, Version) && !Version.Contains("dev"))
                    {
                        if (announced != repo.TagName)
                            Log.Warning("You're running an outdated version of BeatRecorder, please update at https://github.com/TheXorog/BeatRecorder/releases/latest. What changed in the new version:\n\n{Changelog}\n", repo.Body);

                        this.UpdateNotice = $"Version {repo.TagName} is available.";
                    }

                    announced = repo.TagName;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Unable to get latest version");
                }

                await Task.Delay(TimeSpan.FromMinutes(60));
            }
        });

        _ = Task.Run(this.StartObs);

        _ = Task.Run(this.StartBeatSaber);

        await Task.Delay(-1);
    }

    /// <summary>
    /// Whether version <paramref name="a"/> is newer than <paramref name="b"/>. A pre-release suffix ranks below the plain version (3.0.0-RC2 &lt; 3.0.0).
    /// </summary>
    private static bool IsNewer(string a, string b)
    {
        static (System.Version Base, string Suffix) Parse(string v)
        {
            var parts = v.Split('-', 2);
            return (System.Version.TryParse(parts[0], out var ver) ? ver : new System.Version(0, 0), parts.Length > 1 ? parts[1] : null);
        }

        var (baseA, suffixA) = Parse(a);
        var (baseB, suffixB) = Parse(b);

        if (baseA != baseB)
            return baseA > baseB;

        if (suffixA is null || suffixB is null)
            return suffixA is null && suffixB is not null;

        return string.Compare(suffixA, suffixB, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.CompareOptions.NumericOrdering | System.Globalization.CompareOptions.IgnoreCase) > 0;
    }

    // Every start gets a number, so a start that is still retrying notices that settings changed meanwhile
    private int obsAttempt = 0;

    private async Task StartObs()
    {
        var attempt = Interlocked.Increment(ref this.obsAttempt);

        if (this.LoadedConfig.Recorder == "gsr" && OperatingSystem.IsLinux())
        {
            this.ObsClient = GsrHandler.Initialize(this);
            return;
        }

        HttpClient httpClient = new();
        httpClient.Timeout = TimeSpan.FromSeconds(3);

        async Task<bool?> UseModernSocket()
        {
            try
            {
                Log.Debug("Checking if obs-websocket v5 is available at {OBSUrl}:{OBSPortModern}..", this.LoadedConfig.OBSUrl, this.LoadedConfig.OBSPortModern);
                var response = await httpClient.GetAsync($"http://{this.LoadedConfig.OBSUrl}:{this.LoadedConfig.OBSPortModern}");
                Log.Debug("obs-websocket v5 is available");
                return true;
            }
            catch (Exception)
            {
                Log.Warning("obs-websocket is not available, attempting fall back to legacy..");

                try
                {
                    var response = await httpClient.GetAsync($"http://{this.LoadedConfig.OBSUrl}:{this.LoadedConfig.OBSPortLegacy}");
                    Log.Warning("obs-websocket v4 is available. While still supported, you should update to obs websocket v5 here: https://github.com/obsproject/obs-websocket/releases");
                    return false;
                }
                catch (Exception)
                {
                    Log.Warning("obs-websocket v4 is not available, re-checking..");
                    await Task.Delay(1000);

                    if (attempt != this.obsAttempt)
                        return null;

                    return await UseModernSocket();
                }
            }
        }

        var modern = await UseModernSocket();

        if (modern is null || attempt != this.obsAttempt)
        {
            Log.Debug("OBS connection attempt dropped, the settings changed");
            return;
        }

        this.ObsClient = modern.Value ? ObsHandler.Initialize(this) : LegacyObsHandler.Initialize(this);
    }

    // Same idea as obsAttempt: a start that waited for OBS while another one began must not create a second client
    private int beatSaberAttempt = 0;

    private async Task StartBeatSaber()
    {
        var attempt = Interlocked.Increment(ref this.beatSaberAttempt);

        while (this.ObsClient is null)
        {
            await Task.Delay(100);

            if (attempt != this.beatSaberAttempt)
                return;
        }

        switch (this.LoadedConfig.Mod)
        {
            case "http-status":
            {
                this.BeatSaberClient = new HttpStatusHandler().Initialize(this); // 6557
                break;
            }
            case "datapuller":
            {
                if (this.LoadedConfig.BeatSaberUseLegacyIfAvailable)
                    this.BeatSaberClient = new DataPullerLegacyHandler().Initialize(this); // 2946
                else
                    this.BeatSaberClient = new DataPullerHandler().Initialize(this);
                break;
            }
            case "beatsaberplus":
            {
                Log.Warning("BeatSaberPlus Integration is currently incomplete. BSP does not provide a way of knowing if a song was failed or finished, making filenames always seem like the song was finished.");
                Log.Warning("To continue anyways, wait 10 seconds.");
                await Task.Delay(10000);
                this.BeatSaberClient = new BeatSaberPlusHandler().Initialize(this); // 2947
                break;
            }
        }
    }

    /// <summary>
    /// Swaps in new settings without a restart. Everything reads <see cref="LoadedConfig"/> per use, so
    /// copying the values over is enough, except for the connections that were built from them.
    /// </summary>
    internal void SaveConfig(Config next)
    {
        File.WriteAllText("Settings.json", JsonConvert.SerializeObject(next, Formatting.Indented));
        Log.Debug("Settings saved");

        this.ApplyConfig(next);
    }

    internal void ApplyConfig(Config next)
    {
        var old = this.LoadedConfig.Clone();

        foreach (var prop in typeof(Config).GetProperties())
            // OBSPort is a write-only alias for old config files
            if (prop.CanRead && prop.CanWrite)
                prop.SetValue(this.LoadedConfig, prop.GetValue(next));

        var current = this.LoadedConfig;

        Logging.SetConsoleLevel(current.ConsoleLogLevel);

#if DEBUG
        Logging.SetConsoleLevel(LogEventLevel.Verbose);
#endif

        if (!string.IsNullOrWhiteSpace(current.OBSPassword))
            Logging.AddBlacklist(current.OBSPassword);

        if (current.DisplaySteamNotifications && this.steamNotifications is null)
            this.steamNotifications = SteamNotifications.Initialize();
        else if (!current.DisplaySteamNotifications)
            this.steamNotifications = null;

        var obsChanged = old.Recorder != current.Recorder || old.OBSUrl != current.OBSUrl || old.OBSPortModern != current.OBSPortModern || old.OBSPortLegacy != current.OBSPortLegacy || old.OBSPassword != current.OBSPassword;
        var beatSaberChanged = old.Mod != current.Mod || old.BeatSaberUrl != current.BeatSaberUrl || old.BeatSaberPort != current.BeatSaberPort || old.BeatSaberUseLegacyIfAvailable != current.BeatSaberUseLegacyIfAvailable;

        if (!obsChanged && !beatSaberChanged)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                Log.Information("Connection settings changed, reconnecting..");

                if (beatSaberChanged)
                {
                    var client = this.BeatSaberClient;
                    this.BeatSaberClient = null;
                    client?.Disconnect();
                }

                if (obsChanged)
                {
                    var client = this.ObsClient;
                    this.ObsClient = null;
                    client?.Disconnect();
                    await this.StartObs();
                }

                if (beatSaberChanged || obsChanged && this.BeatSaberClient is null)
                    await this.StartBeatSaber();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to reconnect after changing settings");
            }
        });
    }
}
