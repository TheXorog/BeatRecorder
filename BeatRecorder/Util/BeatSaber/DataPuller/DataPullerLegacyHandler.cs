using BeatRecorder.Entities;
using BeatRecorder.Entities.Legacy;
using BeatRecorder.Enums;
using DataPullerData = BeatRecorder.Entities.Legacy.DataPullerData;
using DataPullerMain = BeatRecorder.Entities.Legacy.DataPullerMain;

namespace BeatRecorder.Util.BeatSaber;

internal class DataPullerLegacyHandler : BaseBeatSaberHandler
{
    private Program Program = null;

    private WebsocketClient mainSocket { get; set; }
    private WebsocketClient dataSocket { get; set; }

    internal SharedStatus CurrentStatus => new(this.CurrentMain, this.CurrentData, this.CurrentMaxCombo, this);
    internal SharedStatus LastCompletedStatus { get; set; }

    private DataPullerMain CurrentMain = null;
    private DataPullerData CurrentData = null;

    ConnectionTypeWarning LastWarning = ConnectionTypeWarning.Connected;

    int CurrentMaxCombo = 0;
    private bool InLevel = false;
    private bool IsPaused = false;

    public override BaseBeatSaberHandler Initialize(Program program)
    {
        Log.Information("Initializing Connection to Beat Saber via DataPuller..");

        this.Program = program;

        var factory = new Func<ClientWebSocket>(() => new ClientWebSocket
        {
            Options =
            {
            KeepAliveInterval = TimeSpan.FromSeconds(5)
            }
        });

        var mainConn = Task.Run(() =>
        {
            this.mainSocket = new WebsocketClient(new Uri($"ws://{this.Program.LoadedConfig.BeatSaberUrl}:{this.Program.LoadedConfig.BeatSaberPort}/BSDataPuller/MapData"), factory)
            {
                ReconnectTimeout = null,
                ErrorReconnectTimeout = TimeSpan.FromSeconds(3)
            };

            _ = this.mainSocket.MessageReceived.Subscribe(msg => this.MainMessageRecieved(msg.Text));
            _ = this.mainSocket.ReconnectionHappened.Subscribe(type => this.Reconnected(type));
            _ = this.mainSocket.DisconnectionHappened.Subscribe(type => this.Disconnected(type));

            this.mainSocket.Start().Wait();

            while (!this.mainSocket.IsRunning)
                Thread.Sleep(50);

            Log.Information("Connected to Beat Saber via DataPuller Main Socket");
        });

        var dataConn = Task.Run(() =>
        {
            this.dataSocket = new WebsocketClient(new Uri($"ws://{this.Program.LoadedConfig.BeatSaberUrl}:{this.Program.LoadedConfig.BeatSaberPort}/BSDataPuller/LiveData"), factory)
            {
                ReconnectTimeout = null,
                ErrorReconnectTimeout = TimeSpan.FromSeconds(3)
            };

            _ = this.dataSocket.MessageReceived.Subscribe(msg => this.DataMessageRecieved(msg.Text));
            _ = this.dataSocket.ReconnectionHappened.Subscribe(type => this.Reconnected(type));
            _ = this.dataSocket.DisconnectionHappened.Subscribe(type => this.Disconnected(type));

            this.dataSocket.Start().Wait();

            while (!this.dataSocket.IsRunning)
                Thread.Sleep(50);

            Log.Information("Connected to Beat Saber via DataPuller Data Socket");
        });

        while (!mainConn.IsCompleted || !dataConn.IsCompleted)
            Thread.Sleep(50);

        return this;
    }

    public override SharedStatus GetCurrentStatus() => this.CurrentStatus;
    public override SharedStatus GetLastCompletedStatus() => this.LastCompletedStatus;

    private void MainMessageRecieved(string text)
    {
        DataPullerMain _status;

        try
        {
            _status = JsonConvert.DeserializeObject<DataPullerMain>(text);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unable to convert message into object");
            return;
        }

        if (this.InLevel != _status.InLevel)
        {
            if (!this.InLevel && _status.InLevel)
            {
                this.InLevel = true;
                Log.Information("Started playing \"{SongName}\" by \"{SongAuthor}\"", _status.SongName, _status.SongAuthor);

                this.CurrentMain = _status;
                this.CurrentMaxCombo = 0;

                if (!this.Program.LoadedConfig.OBSIngameScene.IsNullOrWhiteSpace())
                    this.Program.ObsClient.SetCurrentScene(this.Program.LoadedConfig.OBSIngameScene);

                _ = this.Program.ObsClient.StartRecording();
            }
            else if (this.InLevel && !_status.InLevel)
            {
                Thread.Sleep(500);
                this.InLevel = false;
                this.IsPaused = false;

                Log.Information("Stopped playing \"{SongName}\" by \"{SongAuthor}\"", _status.SongName, _status.SongAuthor);

                this.CurrentMain = _status;

                this.CurrentStatus.Update(new SharedStatus(this.CurrentMain, this.CurrentData, this.CurrentMaxCombo, this));
                this.LastCompletedStatus = this.CurrentStatus.Clone();

                _ = this.Program.ObsClient.StopRecording();

                if (!this.Program.LoadedConfig.OBSMenuScene.IsNullOrWhiteSpace())
                    this.Program.ObsClient.SetCurrentScene(this.Program.LoadedConfig.OBSMenuScene);

                if (this.Program.LoadedConfig.PauseRecordingOnIngamePause)
                    this.Program.ObsClient.ResumeRecording();
            }
        }

        if (_status.InLevel)
        {
            // The cover arrives in a later message than the song start
            this.CurrentMain = _status;

            if (this.IsPaused != _status.LevelPaused)
            {
                if (!this.IsPaused && _status.LevelPaused)
                {
                    this.IsPaused = true;
                    Log.Information("Song paused.");

                    if (this.Program.LoadedConfig.PauseRecordingOnIngamePause)
                        this.Program.ObsClient.PauseRecording();

                    if (!this.Program.LoadedConfig.OBSPauseScene.IsNullOrWhiteSpace())
                        this.Program.ObsClient.SetCurrentScene(this.Program.LoadedConfig.OBSPauseScene);
                }
                else if (this.IsPaused && !_status.LevelPaused)
                {
                    this.IsPaused = false;
                    Log.Information("Song resumed.");

                    if (this.Program.LoadedConfig.PauseRecordingOnIngamePause)
                        this.Program.ObsClient.ResumeRecording();

                    if (!this.Program.LoadedConfig.OBSIngameScene.IsNullOrWhiteSpace())
                        this.Program.ObsClient.SetCurrentScene(this.Program.LoadedConfig.OBSIngameScene);
                }
            }
        }
    }

    private void DataMessageRecieved(string text)
    {
        DataPullerData _status;

        try
        {
            _status = JsonConvert.DeserializeObject<DataPullerData>(text);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unable to convert message into object");
            return;
        }

        if (this.InLevel && (this.CurrentData?.unixTimestamp ?? 0) < _status.unixTimestamp)
            this.CurrentData = _status;

        if (this.CurrentMaxCombo < _status.Combo)
            this.CurrentMaxCombo = _status.Combo;
    }

    private bool stopped = false;

    internal override void Disconnect()
    {
        this.stopped = true;
        this.mainSocket?.Dispose();
        this.dataSocket?.Dispose();
    }

    private void Disconnected(DisconnectionInfo msg)
    {
        if (this.stopped)
            return;

        try
        {
            var processCollection = Process.GetProcesses();

            if (!processCollection.Any(x => x.ProcessName.ToLower().Replace(" ", "").StartsWith("beatsaber")))
            {
                if (this.LastWarning != ConnectionTypeWarning.NoProcess)
                {
                    Log.Warning("Couldn't find a BeatSaber process, is BeatSaber started? ({Reason})", msg.Type);
                    this.Program.steamNotifications?.SendNotification("Disconnected from Beat Saber", 1000, MessageType.ERROR);
                }
                this.LastWarning = ConnectionTypeWarning.NoProcess;
            }
            else
            {
                var FoundWebSocketDll = false;

                var InstallationDirectory = processCollection.First(x => x.ProcessName.ToLower().Replace(" ", "").StartsWith("beatsaber")).MainModule.FileName;
                InstallationDirectory = Path.GetDirectoryName(InstallationDirectory);

                if (Directory.GetDirectories(InstallationDirectory).Any(x => x.ToLower().EndsWith("plugins")))
                {
                    if (Directory.GetFiles(Path.Combine(InstallationDirectory, "Plugins")).Any(x => x.Contains("DataPuller") && x.EndsWith(".dll")))
                    {
                        FoundWebSocketDll = true;
                    }
                }
                else
                {
                    if (this.LastWarning != ConnectionTypeWarning.NotModded)
                    {
                        Log.Warning("Beat Saber seems to be running but the BSDataPuller modifaction doesn't seem to be installed. Is your game even modded? (If haven't modded it, please do it: https://bit.ly/2TAvenk. If already modded, install BSDataPuller: https://bit.ly/3mcvC7g) ({Reason})", msg.Type);
                        this.Program.steamNotifications?.SendNotification("Disconnected from Beat Saber", 1000, MessageType.ERROR);
                    }
                    this.LastWarning = ConnectionTypeWarning.NotModded;
                    return;
                }

                if (FoundWebSocketDll)
                {
                    if (this.LastWarning != ConnectionTypeWarning.ModInstalled)
                    {
                        Log.Warning("Beat Saber seems to be running and the BSDataPuller modifaction seems to be installed. Please make sure you put in the right port and you installed all of BSDataPuller' dependiencies! (If not installed, please install it: https://bit.ly/3mcvC7g) ({Reason})", msg.Type);
                        this.Program.steamNotifications?.SendNotification("Disconnected from Beat Saber", 1000, MessageType.ERROR);
                    }
                    this.LastWarning = ConnectionTypeWarning.ModInstalled;
                }
                else
                {
                    if (this.LastWarning != ConnectionTypeWarning.ModNotInstalled)
                    {
                        Log.Warning("Beat Saber seems to be running but the BSDataPuller modifaction doesn't seem to be installed. Please make sure to install BSDataPuller! (If not installed, please install it: https://bit.ly/3mcvC7g) ({Reason})", msg.Type);
                        this.Program.steamNotifications?.SendNotification("Disconnected from Beat Saber", 1000, MessageType.ERROR);
                    }
                    this.LastWarning = ConnectionTypeWarning.ModNotInstalled;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to check if BSDataPuller is installed: (Disconnect Reason: {Reason})", msg.Type);
        }
    }

    private void Reconnected(ReconnectionInfo msg)
    {
        this.Program.steamNotifications?.SendNotification("Connected to Beat Saber", 1000, MessageType.INFO);

        if (msg.Type != ReconnectionType.Initial)
            Log.Information("Beat Saber Connection via DataPuller re-established: {Reason}", msg.Type);

        this.LastWarning = ConnectionTypeWarning.Connected;
    }

    internal override bool GetIsRunning() => (this.mainSocket?.IsRunning ?? false) && (this.dataSocket?.IsRunning ?? false);
}
