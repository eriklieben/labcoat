using Labcoat;
using Labcoat.Tests.Api;

namespace Labcoat.Tests.Unit;

/// <summary>ImpactedTests: a result is marked when a file it depends on was written after it.</summary>
[TestClass]
public class ImpactedTestsTests
{
    public TestContext TestContext { get; set; }

    private static readonly DateTime RunAt = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private static string WriteFile(string path, DateTime writtenAt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "class X {}");
        File.SetLastWriteTimeUtc(path, writtenAt);
        return path;
    }

    private static TestNode Ran(ApiHost h, string id, string? file)
    {
        var t = h.Test(id, Outcome.Passed);
        t.FilePath = file;
        t.LastRunAt = new DateTimeOffset(RunAt).ToString("o");
        return t;
    }

    [TestMethod]
    public async Task Marks_results_older_than_a_write_of_their_test_file_or_a_file_they_executed()
    {
        await using var h = await ApiHost.StartAsync();
        var dir = Path.Combine(h.Workspace, ApiHost.ProjectId);
        var oldTest = WriteFile(Path.Combine(dir, "OldTests.cs"), RunAt.AddMinutes(-5));
        var editedTest = WriteFile(Path.Combine(dir, "EditedTests.cs"), RunAt.AddMinutes(5));
        var product = WriteFile(Path.Combine(h.Workspace, "Shop", "OrderService.cs"), RunAt.AddMinutes(5));
        var unchangedProduct = WriteFile(Path.Combine(h.Workspace, "Shop", "Money.cs"), RunAt.AddMinutes(-5));

        var untouched = Ran(h, "untouched", oldTest);
        var edited = Ran(h, "edited", editedTest);
        var covers = Ran(h, "covers", oldTest);
        var coversUnchanged = Ran(h, "coversUnchanged", oldTest);
        var mapped = Ran(h, "mapped", "/_/src/PathMapped.cs");     // a path that doesn't exist here is no change
        var running = Ran(h, "running", editedTest);
        running.Outcome = Outcome.Running;
        var neverRun = h.Test("neverRun");
        neverRun.FilePath = editedTest;
        h.Seed(untouched, edited, covers, coversUnchanged, mapped, running, neverRun);
        lock (h.Explorer.Sync)
        {
            h.Explorer.ImpactMapState.Record(ApiHost.ProjectId, ["covers"], new() { [product] = [new LineSpan(1, 3)] });
            h.Explorer.ImpactMapState.Record(ApiHost.ProjectId, ["coversUnchanged"], new() { [unchangedProduct] = [new LineSpan(1, 3)] });
        }

        h.Explorer.Impacted.Refresh();
        string? By(string id) => h.Explorer.GetTest(ApiHost.ProjectId, id)!.ImpactedBy;
        Assert.AreEqual(editedTest, By("edited"));
        Assert.AreEqual(product, By("covers"));
        foreach (var id in new[] { "untouched", "coversUnchanged", "mapped", "running", "neverRun" }) Assert.IsNull(By(id), id);

        // the file is reverted to an older time: the mark goes; a new result clears it too
        File.SetLastWriteTimeUtc(editedTest, RunAt.AddMinutes(-1));
        h.Explorer.Impacted.Refresh();
        Assert.IsNull(By("edited"));
        var fresh = h.Explorer.GetTest(ApiHost.ProjectId, "covers")!;
        MtpMapping.ApplyResult(fresh, fresh.Copy(), Outcome.Passed, "passed");
        Assert.IsNull(fresh.ImpactedBy);
    }

    [TestMethod]
    public async Task The_checkImpacted_command_refreshes_the_marks()
    {
        await using var h = await ApiHost.StartAsync();
        var file = WriteFile(Path.Combine(h.Workspace, ApiHost.ProjectId, "CartTests.cs"), RunAt.AddMinutes(1));
        h.Seed(Ran(h, "t1", file));

        Assert.IsNull(await h.Explorer.HandleCommandAsync(new ClientCommand { Type = "checkImpacted" }));
        Assert.AreEqual(file, h.Explorer.GetTest(ApiHost.ProjectId, "t1")!.ImpactedBy);
    }
}
