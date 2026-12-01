using Microsoft.Net.Http.Headers;
using StandFast.Application.Dtos;
using StandFast.Application.Services;
using StandFast.Ui.Common;

namespace StandFast.Ui.Services;

/// <summary>
/// Serves profile photos and images in task notes as ordinary image responses, so the browser caches them and the Blazor circuit never carries the bytes.
/// They carry no authorization metadata, so the fallback policy protects them exactly like a page.
/// </summary>
public static class ImageEndpoints
{
    /// <summary>A photo address includes the photo's save time, and an image in task notes is never changed once saved, so a cached copy can never be stale and may be kept for a year.</summary>
    private const string CacheControl = "private, max-age=31536000, immutable";

    public static void MapStandFastImages(this WebApplication app)
    {
        app.MapGet(UiRoutes.PersonPhotoTemplate, async (Guid personId, IPersonService people, HttpContext context, CancellationToken cancellationToken) =>
            Serve(await people.GetPhotoAsync(personId, cancellationToken), context));

        app.MapGet(UiRoutes.TaskImageTemplate, async (Guid ownerPersonId, Guid imageId, ITaskService tasks, HttpContext context, CancellationToken cancellationToken) =>
            Serve(await tasks.GetImageAsync(ownerPersonId, imageId, cancellationToken), context));
    }

    private static IResult Serve(ImageDto? image, HttpContext context)
    {
        if (image is null)
        {
            return Results.NotFound();
        }

        context.Response.Headers[HeaderNames.CacheControl] = CacheControl;
        return Results.File(image.Content, image.ContentType);
    }
}
