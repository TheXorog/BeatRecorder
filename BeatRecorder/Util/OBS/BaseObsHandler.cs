namespace BeatRecorder.Util.OBS;

public abstract class BaseObsHandler
{
    internal abstract Task StartRecording();
    internal abstract Task StopRecording(bool ForceStop = false);
    internal abstract void PauseRecording();
    internal abstract void ResumeRecording();
    internal abstract void SetCurrentScene(string scene);

    /// <summary>
    /// Records without applying the automatic recording rules, the file is left alone afterwards
    /// </summary>
    internal abstract void StartRecordingManually();
    internal abstract void StopRecordingManually();

    internal abstract void RequestScenes();

    internal string[] Scenes { get; set; } = Array.Empty<string>();
    internal string CurrentScene { get; set; } = "";
    protected bool ManualRecording { get; set; } = false;

    internal event Action ScenesChanged;
    protected void RaiseScenesChanged()
    {
        Log.Debug("OBS scenes: {Scenes} (current: {CurrentScene})", string.Join(", ", this.Scenes), this.CurrentScene);
        this.ScenesChanged?.Invoke();
    }

    internal abstract bool GetIsRunning();
    internal abstract void Disconnect();
    internal abstract bool GetIsRecording();
    internal abstract bool GetIsPaused();
    internal abstract int GetRecordingSeconds();
}
