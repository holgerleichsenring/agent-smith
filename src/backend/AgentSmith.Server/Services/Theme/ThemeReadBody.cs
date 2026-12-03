using AgentSmith.Application.Services.Prompts;
using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Core.Services.Images;
using Microsoft.AspNetCore.Http.Features;

namespace AgentSmith.Server.Services.Theme;

/// <summary>
/// 2026-12-03-2ab4d: the screenshots of one theme read, BOUNDED BEFORE THE BODY IS READ at the estate's per-question
/// ceiling (<see cref="DialogImageParts.MaxImages"/> parts of <see cref="TicketImageAttachment.MaxSizeBytes"/> each)
/// plus room for the multipart framing — the PoC upload's two mechanisms. Each part is typed from its bytes; a GIF,
/// which the dashboard's colours cannot come from, and anything that is no image are refused with the part's name.
/// </summary>
public sealed class ThemeReadBody(ImageKindFromBytes kinds, ILogger<ThemeReadBody> logger)
{
    private const long FramingBytes = 1024 * 1024; // not a limit: room for the multipart framing around the parts
    private const string Gif = "image/gif";

    /// <summary>The whole body's ceiling: every part at its largest, plus framing.</summary>
    public const long Ceiling = DialogImageParts.MaxImages * TicketImageAttachment.MaxSizeBytes + FramingBytes;

    public async Task<ThemeReadUpload> ReadAsync(HttpContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        Bound(context);
        if (context.Request.ContentLength > Ceiling) return TooLarge();
        if (!context.Request.HasFormContentType) return ThemeReadUpload.Refused(Count(0));
        try
        {
            var form = await context.Request.ReadFormAsync(
                new FormOptions { MultipartBodyLengthLimit = Ceiling, ValueCountLimit = DialogImageParts.MaxImages * 2 }, ct);
            return form.Files.Count is < 1 or > DialogImageParts.MaxImages
                ? ThemeReadUpload.Refused(Count(form.Files.Count)) : await ImagesAsync(form.Files, ct);
        }
        catch (InvalidDataException ex)
        {
            logger.LogInformation(ex, "A theme-read upload passed a multipart bound or was malformed — refused.");
            return ThemeReadUpload.Refused($"The upload is not a multipart body of at most {DialogImageParts.MaxImages} "
                + $"screenshots within {Ceiling} bytes: {ex.Message}");
        }
    }

    private async Task<ThemeReadUpload> ImagesAsync(IFormFileCollection files, CancellationToken ct)
    {
        var images = new List<DialogImage>(files.Count);
        foreach (var file in files)
        {
            if (file.Length > TicketImageAttachment.MaxSizeBytes)
                return ThemeReadUpload.Refused($"'{file.FileName}' is {file.Length} bytes; one screenshot may hold "
                    + $"{TicketImageAttachment.MaxSizeBytes} bytes (5 MB), the estate's image bound.");
            using var into = new MemoryStream();
            await file.CopyToAsync(into, ct);
            var kind = kinds.Of(into.GetBuffer().AsSpan(0, (int)into.Length));
            if (kind is null or Gif)
                return ThemeReadUpload.Refused($"'{file.FileName}' is not a PNG, JPEG or WebP image; a screenshot is read in one of those.");
            images.Add(new DialogImage(kind, into.ToArray()));
        }
        return new ThemeReadUpload(images, null);
    }

    private static string Count(int parts) =>
        $"A theme is read from 1 to {DialogImageParts.MaxImages} screenshots (the per-question image ceiling); this upload holds {parts}.";

    private static ThemeReadUpload TooLarge() => ThemeReadUpload.Refused(
        $"The upload is over {Ceiling} bytes: {DialogImageParts.MaxImages} screenshots of 5 MB each, plus framing.");

    // Where the server enforces a ceiling at all, it is the server that refuses first.
    private void Bound(HttpContext context)
    {
        var limit = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (limit is null || limit.IsReadOnly)
        {
            logger.LogDebug("No request-body ceiling could be set for a theme-read upload; the server exposes none.");
            return;
        }
        limit.MaxRequestBodySize = Ceiling;
    }
}
