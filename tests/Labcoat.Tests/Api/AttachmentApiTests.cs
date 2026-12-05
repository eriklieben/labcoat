using System.Net;
using Labcoat;

namespace Labcoat.Tests.Api;

/// <summary>GET /api/tests/attachment: the files a test attached to its result, by index.</summary>
[TestClass]
public class AttachmentApiTests
{
    public TestContext TestContext { get; set; }

    private Task<HttpResponseMessage> Get(ApiHost h, string query) => h.Client.GetAsync("/api/tests/attachment?" + query, TestContext.CancellationToken);

    [TestMethod]
    public async Task Serves_the_listed_files_inline_or_as_a_download()
    {
        await using var h = await ApiHost.StartAsync();
        // attachments are usually written to the test results folder, outside the source roots
        var dir = Directory.CreateDirectory(Path.Combine(h.Dir.FullName, "TestResults")).FullName;
        var log = Path.Combine(dir, "run.log");
        await File.WriteAllTextAsync(log, "line 1\nline 2", TestContext.CancellationToken);
        var png = Path.Combine(dir, "shot.png");
        await File.WriteAllBytesAsync(png, [137, 80, 78, 71, 0, 1], TestContext.CancellationToken);
        var html = Path.Combine(dir, "page.html");
        await File.WriteAllTextAsync(html, "<script>alert(1)</script>", TestContext.CancellationToken);
        var zip = Path.Combine(dir, "trace.zip");
        await File.WriteAllBytesAsync(zip, [80, 75, 3, 4, 0, 0], TestContext.CancellationToken);
        var t = h.Test("t1", Outcome.Failed);
        t.Attachments = [new(log), new(png), new(html), new(zip), new(Path.Combine(dir, "gone.txt"))];
        h.Seed(t);

        using var text = await Get(h, $"projectId={ApiHost.ProjectId}&id=t1&index=0");
        Assert.AreEqual(HttpStatusCode.OK, text.StatusCode);
        Assert.AreEqual("text/plain", text.Content.Headers.ContentType!.MediaType);
        Assert.AreEqual("line 1\nline 2", await text.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.AreEqual("no-store", text.Headers.CacheControl!.ToString());

        using var image = await Get(h, "id=t1&index=1");
        Assert.AreEqual("image/png", image.Content.Headers.ContentType!.MediaType);
        Assert.IsNull(image.Content.Headers.ContentDisposition);

        // markup is never rendered in Labcoat's origin
        using var page = await Get(h, "id=t1&index=2");
        Assert.AreEqual("text/plain", page.Content.Headers.ContentType!.MediaType);

        using var bin = await Get(h, "id=t1&index=3");
        Assert.AreEqual("application/octet-stream", bin.Content.Headers.ContentType!.MediaType);
        Assert.AreEqual("trace.zip", bin.Content.Headers.ContentDisposition!.FileName);

        Assert.AreEqual(HttpStatusCode.NotFound, (await Get(h, "id=t1&index=4")).StatusCode);  // deleted since
        Assert.AreEqual(HttpStatusCode.NotFound, (await Get(h, "id=t1&index=5")).StatusCode);  // no such index
        Assert.AreEqual(HttpStatusCode.NotFound, (await Get(h, "id=t1&index=-1")).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, (await Get(h, "id=nope&index=0")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await Get(h, "id=t1")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await Get(h, "index=0")).StatusCode);
    }

    [TestMethod]
    public async Task Attachments_are_part_of_the_test_in_the_state()
    {
        await using var h = await ApiHost.StartAsync();
        var t = h.Test("t1", Outcome.Failed);
        t.Attachments = [new(Path.Combine(h.Dir.FullName, "a.png"), "Screenshot", "after login")];
        h.Seed(t);

        var a = (await h.GetJson("/api/state?lean=1"))["tests"]![0]!["attachments"]![0]!;
        Assert.AreEqual(("Screenshot", "after login"), (a["name"]!.GetValue<string>(), a["description"]!.GetValue<string>()));
    }
}
