using BeatRecorder.Entities;

namespace BeatRecorder.Util;

/// <summary>
/// The last recordings and what happened to them, kept in history.json next to Settings.json
/// </summary>
internal class HistoryStore
{
    private const int Max = 100;
    private const string FileName = "history.json";

    private readonly object gate = new();
    private readonly List<HistoryEntry> entries = new();

    internal event Action Changed;

    internal HistoryStore()
    {
        try
        {
            if (File.Exists(FileName))
                this.entries = JsonConvert.DeserializeObject<List<HistoryEntry>>(File.ReadAllText(FileName)) ?? new();
        }
        catch (Exception ex)
        {
            _logger.LogError("Failed to load the recording history, starting empty", ex);
        }
    }

    /// <summary>
    /// Newest first
    /// </summary>
    internal HistoryEntry[] Snapshot()
    {
        lock (this.gate)
            return this.entries.OrderByDescending(x => x.Time).ToArray();
    }

    internal void Add(HistoryEntry entry)
    {
        lock (this.gate)
        {
            this.entries.Add(entry);

            if (this.entries.Count > Max)
                this.entries.RemoveRange(0, this.entries.Count - Max);

            this.Save();
        }

        this.Changed?.Invoke();
    }

    internal void Clear()
    {
        lock (this.gate)
        {
            this.entries.Clear();
            this.Save();
        }

        this.Changed?.Invoke();
    }

    private void Save()
    {
        try
        {
            File.WriteAllText(FileName, JsonConvert.SerializeObject(this.entries, Formatting.Indented));
        }
        catch (Exception ex)
        {
            _logger.LogError("Failed to save the recording history", ex);
        }
    }
}
