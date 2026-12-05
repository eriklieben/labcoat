using System.Globalization;

namespace Labcoat;

/// <summary>
/// Marks the results that may no longer hold (<see cref="TestNode.ImpactedBy"/>, the UI's <c>is:impacted</c>): a source
/// file the test depends on was written after the result. A test depends on its own source file and on every file the
/// <see cref="ImpactMap"/> says it executed, so without impact data only an edit of the test's own file counts. It is
/// the file's write time, not its content, and the whole file, not the methods the test ran: an over-approximation, like
/// the impact map's class-level data. Checked after every run and discovery and when a client asks (checkImpacted, sent
/// when the browser tab gets the focus back); no watchers or timers, so it also works with watch mode off.
/// </summary>
internal sealed class ImpactedTests(WorkspaceState state, ImpactMap impact, IExplorerEffects effects)
{
    /// <summary>Re-checks every test with a result and publishes the ones whose mark changed.</summary>
    public void Refresh()
    {
        var deps = Dependencies();
        var writes = new Dictionary<string, DateTimeOffset?>(ImpactMap.PathComparer);
        var marks = new Dictionary<(string ProjectId, string Id), string?>(deps.Count);
        foreach (var (key, (_, at, files)) in deps)
            marks[key] = files.FirstOrDefault(f => WrittenAfter(writes, f, at));
        lock (state.Sync)
        {
            var changed = new List<TestNode>();
            foreach (var (key, mark) in marks)
            {
                // a result that arrived while the files were checked is newer than what was compared
                if (!state.Tests.TryGetValue(key, out var t) || t.LastRunAt != deps[key].LastRunAt || t.ImpactedBy == mark) continue;
                t.ImpactedBy = mark;
                changed.Add(t);
            }
            if (changed.Count > 0) effects.PublishTests(changed);
        }
    }

    /// <summary>Per test with a result (not queued or running): the result's time and the files it depends on.</summary>
    private Dictionary<(string ProjectId, string Id), (string LastRunAt, DateTimeOffset At, List<string> Files)> Dependencies()
    {
        var result = new Dictionary<(string ProjectId, string Id), (string, DateTimeOffset, List<string>)>();
        lock (state.Sync)
        {
            foreach (var (key, t) in state.Tests)
            {
                if (t.Outcome is Outcome.Queued or Outcome.Running || !TryParse(t.LastRunAt, out var at)) continue;
                var files = new List<string>();
                if (t.FilePath is { } own) files.Add(own);
                files.AddRange(impact.FilesOf(key.ProjectId, key.Id));
                result[key] = (t.LastRunAt!, at, files);
            }
        }
        return result;
    }

    /// <summary>The file was written after <paramref name="at"/> (<paramref name="writes"/> caches the stats).</summary>
    private static bool WrittenAfter(Dictionary<string, DateTimeOffset?> writes, string file, DateTimeOffset at)
    {
        if (!writes.TryGetValue(file, out var written))
        {
            written = LastWrite(file);
            writes[file] = written;
        }
        return written is { } w && w > at;
    }

    private static bool TryParse(string? at, out DateTimeOffset value) =>
        DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value);

    /// <summary>
    /// The file's last write time; null when it doesn't exist here (a path-mapped build reports paths such as
    /// <c>/_/src/…</c>) or can't be read: not a change Labcoat can see.
    /// </summary>
    private static DateTimeOffset? LastWrite(string path)
    {
        try { return File.Exists(path) ? new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
