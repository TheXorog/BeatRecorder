using BeatRecorder.Entities;
using BeatRecorder.Enums;

namespace BeatRecorder.Util.BeatSaber;

public abstract class BaseBeatSaberHandler
{
    public abstract BaseBeatSaberHandler Initialize(Program program);
    public abstract SharedStatus GetCurrentStatus();
    public abstract SharedStatus GetLastCompletedStatus();
    internal abstract bool GetIsRunning();
    internal abstract void Disconnect();

    public void HandleFile(string fileName, long RecordingLength, SharedStatus sharedStatus, Program program)
    {
        if (sharedStatus is null)
        {
            Log.Error("Last completed status is null.");
            return;
        }

        Log.Verbose("File name: {FileName}", fileName);
        Log.Verbose("Recording length: {RecordingLength}", RecordingLength);
        Log.Verbose("Status: {Status}", JsonConvert.SerializeObject(sharedStatus));

        var DeleteFile = false;
        var result = "Finished";
        var NewName = program.LoadedConfig.FileFormat;

        var GeneratedAccuracy = "";

        if (sharedStatus.PerformanceInfo.SoftFailed.Value)
        {
            if (program.LoadedConfig.DeleteSoftFailed)
            {
                Log.Debug("Song Soft-Failed. Deletion requested");
                DeleteFile = true;
            }

            GeneratedAccuracy = $"NF-";
        }

        if (sharedStatus.PerformanceInfo.SoftFailed.Value)
            result = "Soft-failed";

        if (sharedStatus.PerformanceInfo.Finished.Value)
            GeneratedAccuracy += sharedStatus.PerformanceInfo.Accuracy.ToString();
        else
        {
            if (program.LoadedConfig.DeleteQuit)
            {
                Log.Debug("Song Quit. Deletion requested");
                DeleteFile = true;

                if (GeneratedAccuracy == "NF-")
                    if (!program.LoadedConfig.DeleteIfQuitAfterSoftFailed)
                    {
                        Log.Debug("Song Soft-Failed but quit, deletion request reverted.");
                        DeleteFile = false;
                    }
            }

            GeneratedAccuracy += $"QUIT";
            result = "Quit";
        }

        if (sharedStatus.PerformanceInfo.Failed.Value)
        {
            if (program.LoadedConfig.DeleteFailed)
            {
                Log.Debug("Song failed. Deletion requested");
                DeleteFile = true;
            }
            else
                DeleteFile = false;

            GeneratedAccuracy = $"FAILED";
            result = "Failed";
        }

        if (program.LoadedConfig.DeleteIfShorterThan > RecordingLength)
        {
            Log.Debug("Recording too short. Deletion requested");
            DeleteFile = true;
        }

        var ShortDifficulty = sharedStatus.BeatmapInfo.Difficulty.ToLower() switch
        {
            "expert" => "EX",
            "expert+" or "expertplus" => "EX+",
            _ => sharedStatus.BeatmapInfo.Difficulty.Truncate(1),
        };

        var missesText = sharedStatus.PerformanceInfo?.CombinedMisses?.ToString() ?? "0";

        NewName = NewName.Replace("<rank>", sharedStatus.PerformanceInfo.Rank ?? "Z");
        NewName = NewName.Replace("<accuracy>", (GeneratedAccuracy.IsNullOrWhiteSpace() ? "Z" : GeneratedAccuracy));
        NewName = NewName.Replace("<max-combo>", sharedStatus.PerformanceInfo?.MaxCombo?.ToString() ?? "0");
        NewName = NewName.Replace("<score>", sharedStatus.PerformanceInfo?.Score?.ToString() ?? "0");
        NewName = NewName.Replace("<raw-score>", sharedStatus.PerformanceInfo?.RawScore?.ToString() ?? "0");
        NewName = NewName.Replace("<misses>", (missesText == "0" ? "FC" : missesText));

        NewName = NewName.Replace("<song-name>", sharedStatus.BeatmapInfo?.Name ?? "Unknown");
        NewName = NewName.Replace("<song-sub-name>", sharedStatus.BeatmapInfo?.SubName ?? "Unknown");
        NewName = NewName.Replace("<song-name-with-sub>", sharedStatus.BeatmapInfo?.NameWithSub ?? "Unknown");
        NewName = NewName.Replace("<song-author>", sharedStatus.BeatmapInfo?.Author ?? "Unknown");
        NewName = NewName.Replace("<mapper>", sharedStatus.BeatmapInfo?.Creator ?? "Unknown");
        NewName = NewName.Replace("<levelid>", sharedStatus.BeatmapInfo?.IdOrHash ?? "Unknown");
        NewName = NewName.Replace("<bpm>", sharedStatus.BeatmapInfo?.Bpm?.ToString() ?? "Unknown");
        NewName = NewName.Replace("<difficulty>", sharedStatus.BeatmapInfo?.Difficulty ?? "Unknown");
        NewName = NewName.Replace("<short-difficulty>", ShortDifficulty ?? "Unknown");

        if (!File.Exists(fileName))
        {
            Log.Error("{FileName} does not exist.", fileName);
            return;
        }

        foreach (var b in Path.GetInvalidFileNameChars())
        {
            NewName = NewName.Replace(b, '_');
        }

        var FileExist = "";
        var FileExistCount = 2;

        FileInfo fileInfo = new(fileName);

        while (File.Exists(Path.Combine(fileInfo.Directory.FullName, $"{NewName}{FileExist}{fileInfo.Extension}")))
        {
            FileExist = $" ({FileExistCount})";
            FileExistCount++;
        }

        var NewFileName = Path.Combine(fileInfo.Directory.FullName, $"{NewName}{FileExist}{fileInfo.Extension}");
        var action = "Kept";

        try
        {
            if (DeleteFile)
            {
                File.Delete(fileName);
                action = "Deleted";
                Log.Information("Recording deleted");

                program.steamNotifications?.SendNotification("Recording deleted", 1000, MessageType.INFO);
            }
            else
            {
                File.Move(fileName, NewFileName);
                Log.Information("Recording renamed");

                program.steamNotifications?.SendNotification("Recording renamed", 1000, MessageType.INFO);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to rename or delete '{FileName}'", fileName);
            action = "Error";
        }

        program.History.Add(new HistoryEntry
        {
            Time = DateTime.Now,
            Song = sharedStatus.BeatmapInfo?.NameWithSub,
            Author = sharedStatus.BeatmapInfo?.Author,
            Mapper = sharedStatus.BeatmapInfo?.Creator,
            Difficulty = sharedStatus.BeatmapInfo?.Difficulty,
            Result = result,
            Rank = sharedStatus.PerformanceInfo.Rank,
            Accuracy = sharedStatus.PerformanceInfo.Accuracy,
            Score = sharedStatus.PerformanceInfo.Score,
            MaxCombo = sharedStatus.PerformanceInfo.MaxCombo,
            Misses = sharedStatus.PerformanceInfo.CombinedMisses,
            Seconds = (int)RecordingLength,
            Action = action,
            File = action == "Kept" ? NewFileName : ""
        });
    }

    public Dictionary<string, Image> ImageCache = new();
    public Dictionary<string, byte[]> CoverCache = new();
}
