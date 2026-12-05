namespace Labcoat;

/// <summary>GET /api/tests/attachment (docs/contract.md "Test attachments"), mapped by <see cref="LabcoatApp.Build"/>.</summary>
public static class AttachmentEndpoints
{
    /// <summary>Largest attachment shown in the browser; a bigger one is always a download.</summary>
    public const long MaxInlineBytes = VerifySnapshots.MaxFileBytes;

    public static void Map(WebApplication app, Explorer explorer) =>
        app.MapGet("/api/tests/attachment", (string? projectId, string? id, int? index, HttpContext ctx) => Attachment(explorer, projectId, id, index, ctx));

    /// <summary>
    /// Only a file that the test's current result lists is served, by its index, so the path never comes from the browser.
    /// Raster images and text are shown inline (text as text/plain, so an attached .html or .svg never runs in Labcoat's
    /// origin); everything else, and anything over <see cref="MaxInlineBytes"/>, is a download.
    /// </summary>
    private static IResult Attachment(Explorer explorer, string? projectId, string? id, int? index, HttpContext ctx)
    {
        if (string.IsNullOrEmpty(id) || index is null) return Results.BadRequest(new { error = "id and index are required" });
        var (found, attachment) = explorer.TestAttachmentAt(projectId, id, index.Value);
        if (!found) return Results.NotFound(new { error = "Unknown test" });
        if (attachment is null) return Results.NotFound(new { error = "The test has no attachment with that index" });
        var info = new FileInfo(attachment.Path);
        if (!info.Exists) return Results.NotFound(new { error = "The file no longer exists" });
        if ((info.Attributes & FileAttributes.Device) != 0) return Results.StatusCode(StatusCodes.Status403Forbidden);
        ctx.Response.Headers.CacheControl = "no-store"; // the next run may write a different file under the same name
        var kind = info.Length > MaxInlineBytes ? SnapshotKind.Binary : VerifySnapshots.KindOf(info.FullName);
        return kind switch
        {
            SnapshotKind.Text => Results.File(info.FullName, "text/plain; charset=utf-8"),
            SnapshotKind.Image => Results.File(info.FullName, VerifySnapshots.ContentType(info.FullName)),
            _ => Results.File(info.FullName, "application/octet-stream", fileDownloadName: info.Name),
        };
    }
}
