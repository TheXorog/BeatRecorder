namespace BeatRecorder.Util.OBS;

/// <summary>
/// Asks GPU Screen Recorder what it can capture and lets the user pick the portal source
/// </summary>
internal static class GsrTools
{
    internal const string Executable = "gpu-screen-recorder";

    /// <summary>
    /// The portal remembers its choice in this file, so games don't prompt again
    /// </summary>
    internal static string TokenPath => Path.GetFullPath("gsr_portal_token");

    internal static async Task<string[]> List(string option)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Executable, option) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
            var output = await process.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(5));
            return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Failed to run {Executable} {Option}", Executable, option);
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// Records a few seconds so the portal shows its picker, which stores the choice for later recordings
    /// </summary>
    internal static async Task<(bool ok, string message)> PickPortalSource()
    {
        try
        {
            File.Delete(TokenPath);

            var test = Path.Combine(Path.GetTempPath(), $"beatrecorder-pick-{Guid.NewGuid():N}.mp4");

            ProcessStartInfo info = new(Executable) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

            foreach (var arg in new[] { "-w", "portal", "-restore-portal-session", "yes", "-portal-session-token-filepath", TokenPath, "-f", "5", "-o", test })
                info.ArgumentList.Add(arg);

            using var process = Process.Start(info);

            // The picker stays open until the user decides, give up when nobody does
            var waited = 0;
            while (!File.Exists(TokenPath) && !process.HasExited && waited < 120)
            {
                await Task.Delay(500);
                waited++;
            }

            var chosen = File.Exists(TokenPath);

            if (!process.HasExited)
            {
                GsrHandler.Signal(process, GsrHandler.SigInt);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)).ContinueWith(_ => { });

                if (!process.HasExited)
                    process.Kill();
            }

            File.Delete(test);

            return chosen ? (true, "Source selected, it is remembered.") : (false, "Nothing was selected.");
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Portal pick failed");
            return (false, "Couldn't run gpu-screen-recorder, is it installed?");
        }
    }
}
