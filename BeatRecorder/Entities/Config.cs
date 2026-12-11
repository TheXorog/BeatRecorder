using Serilog.Events;

namespace BeatRecorder.Entities;

internal class Config
{
    internal Config Clone() => (Config)this.MemberwiseClone();

    /// <summary>
    /// Instructions to go to the repository for help
    /// </summary>
    public string README { get; set; } = "!! Please check https://github.com/TheXorog/BeatRecorder for more info and explainations for each config options !!";

    /// <summary>
    /// The lowest log level shown in the console
    /// </summary>
    [JsonConverter(typeof(ConsoleLogLevelConverter))]
    public LogEventLevel ConsoleLogLevel { get; set; } = LogEventLevel.Information;

    /// <summary>
    /// What mod to connect to
    /// </summary>
    public string Mod { get; set; } = "datapuller";

    /// <summary>
    /// Whether to display the GUI
    /// </summary>
    public bool DisplayUI { get; set; } = true;

    /// <summary>
    /// Whether the GUI should always be above other windows
    /// </summary>
    public bool DisplayUITopmost { get; set; } = true;

    /// <summary>
    /// Whether closing the window minimizes it instead of exiting
    /// </summary>
    public bool DisplayUIMinimizeOnClose { get; set; } = false;

    /// <summary>
    /// Scale of the graphical user interface, 1 is 100%
    /// </summary>
    public double DisplayUIScale { get; set; } = 1;

    /// <summary>
    /// Record automatically
    /// </summary>
    public bool AutomaticRecording { get; set; } = true;

    /// <summary>
    /// Display Steam Notifications
    /// </summary>
    public bool DisplaySteamNotifications { get; set; } = false;

    /// <summary>
    /// The websocket server to connect to for fetching the ingame status
    /// </summary>
    public string BeatSaberUrl { get; set; } = "127.0.0.1";

    /// <summary>
    /// The port of the websocket server for the ingame status
    /// </summary>
    public string BeatSaberPort { get; set; } = "2946";

    /// <summary>
    /// How a mod is called in the interface, the config keeps the lowercase id
    /// </summary>
    public static string ModName(string mod) => mod switch
    {
        "http-status" => "HttpSiraStatus",
        "beatsaberplus" => "BeatSaberPlus",
        "datapuller" => "DataPuller",
        _ => mod
    };

    /// <summary>
    /// The port each mod listens on by default
    /// </summary>
    public static string DefaultPort(string mod) => mod switch
    {
        "http-status" => "6557",
        "beatsaberplus" => "2947",
        _ => "2946"
    };

    /// <summary>
    /// Whether to use the legacy handler of the selected mod, if supported.
    /// Currently supports: DataPuller.
    /// </summary>
    public bool BeatSaberUseLegacyIfAvailable { get; set; } = false;

    /// <summary>
    /// What records the game: `obs`, or `gsr` (GPU Screen Recorder, Linux only)
    /// </summary>
    public string Recorder { get; set; } = "obs";

    /// <summary>
    /// Folder GPU Screen Recorder saves into, empty uses ~/Videos/BeatRecorder
    /// </summary>
    public string GsrOutputFolder { get; set; } = "";

    /// <summary>
    /// What GPU Screen Recorder captures (its -w option): `portal` (asks once which window), `screen`, a monitor name like `DP-1`
    /// </summary>
    public string GsrCaptureTarget { get; set; } = "portal";

    /// <summary>
    /// Audio GPU Screen Recorder records, separated by `;`. Each entry is one -a option, for example `default_output`, `device:name`, `app:Beat Saber.exe` or `default_output|app:firefox` to mix
    /// </summary>
    public string GsrAudioSources { get; set; } = "default_output";

    /// <summary>
    /// Frame rate of GPU Screen Recorder
    /// </summary>
    public int GsrFps { get; set; } = 60;

    /// <summary>
    /// Quality preset of GPU Screen Recorder: medium, high, very_high or ultra
    /// </summary>
    public string GsrQuality { get; set; } = "very_high";

    /// <summary>
    /// Extra command line options for GPU Screen Recorder
    /// </summary>
    public string GsrExtraArguments { get; set; } = "";

    /// <summary>
    /// The websocket server to connect to for obs
    /// </summary>
    public string OBSUrl { get; set; } = "127.0.0.1";

    /// <summary>
    /// The port of the websocket server for v5.0+ versions of obs-websocket
    /// </summary>
    public string OBSPortModern { get; set; } = "4455";

    /// <summary>
    /// The password for the obs websocket
    /// </summary>
    public string OBSPassword { get; set; } = "";

    /// <summary>
    /// How long to wait before starting another recording, used to avoid an issue where the recording doesn't start again after stopping
    /// </summary>
    public int MininumWaitUntilRecordingCanStart { get; set; } = 500;

    /// <summary>
    /// Only used when GUI is disabled. Whether to ask to save the password each time it was put in
    /// </summary>
    public bool AskToSaveOBSPassword { get; set; } = true;

    /// <summary>
    /// Whether the recording should be paused when the game has been paused
    /// </summary>
    public bool PauseRecordingOnIngamePause { get; set; } = false;

    /// <summary>
    /// The file name
    /// </summary>
    public string FileFormat { get; set; } = "[<rank>][<accuracy>][<max-combo>x] <song-name-with-sub> - <song-author> [<mapper>]";

    /// <summary>
    /// How long to wait before actually stopping the recording after exiting a song
    /// </summary>
    public int StopRecordingDelay { get; set; } = 5;

    /// <summary>
    /// Delete a song if shorter than x seconds
    /// </summary>
    public int DeleteIfShorterThan { get; set; } = 0;

    /// <summary>
    /// Whether to delete recordings where the song has been quit midway through
    /// </summary>
    public bool DeleteQuit { get; set; } = false;

    /// <summary>
    /// Whether to delete recordings where the song has been quit midway through, after failing with no-fail on
    /// </summary>
    public bool DeleteIfQuitAfterSoftFailed { get; set; } = false;

    /// <summary>
    /// Whether to delete recordings where the song has been failed
    /// </summary>
    public bool DeleteFailed { get; set; } = false;

    /// <summary>
    /// Whether to delete recordings where the song was failed with no-fail on
    /// </summary>
    public bool DeleteSoftFailed { get; set; } = false;

    /// <summary>
    /// What scene to switch to when in the menu
    /// </summary>
    public string OBSMenuScene { get; set; } = "";

    /// <summary>
    /// What scene to switch to when going ingame
    /// </summary>
    public string OBSIngameScene { get; set; } = "";

    /// <summary>
    /// What scene to switch to when pausing a song
    /// </summary>
    public string OBSPauseScene { get; set; } = "";

}

/// <summary>
/// Writes the level by name. Settings.json files from before Serilog hold the old numeric levels (None, Fatal, Error, Warn, Info, Debug, Debug2, Trace, Trace2).
/// </summary>
internal class ConsoleLogLevelConverter : JsonConverter<LogEventLevel>
{
    private static readonly LogEventLevel[] Legacy =
    {
        LogEventLevel.Fatal, LogEventLevel.Fatal, LogEventLevel.Error, LogEventLevel.Warning, LogEventLevel.Information,
        LogEventLevel.Debug, LogEventLevel.Debug, LogEventLevel.Verbose, LogEventLevel.Verbose
    };

    public override LogEventLevel ReadJson(JsonReader reader, Type objectType, LogEventLevel existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Integer)
            return Legacy[Math.Clamp(Convert.ToInt32(reader.Value), 0, Legacy.Length - 1)];

        return Enum.TryParse<LogEventLevel>(reader.Value?.ToString(), true, out var level) ? level : LogEventLevel.Information;
    }

    public override void WriteJson(JsonWriter writer, LogEventLevel value, JsonSerializer serializer) => writer.WriteValue(value.ToString());
}
