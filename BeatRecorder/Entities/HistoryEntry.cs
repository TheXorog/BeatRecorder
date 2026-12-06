namespace BeatRecorder.Entities;

internal class HistoryEntry
{
    public DateTime Time { get; set; }
    public string Song { get; set; }
    public string Author { get; set; }
    public string Mapper { get; set; }
    public string Difficulty { get; set; }

    /// <summary>
    /// Finished, Quit, Failed or Soft-failed
    /// </summary>
    public string Result { get; set; }

    public string Rank { get; set; }
    public double? Accuracy { get; set; }
    public long? Score { get; set; }
    public long? MaxCombo { get; set; }
    public long? Misses { get; set; }
    public int Seconds { get; set; }

    /// <summary>
    /// Kept, Deleted or Error
    /// </summary>
    public string Action { get; set; }

    /// <summary>
    /// The renamed recording, empty when it was deleted
    /// </summary>
    public string File { get; set; }
}
