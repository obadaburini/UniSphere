using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace UniSphere.Services.LostAndFound;

public static class LostAndFoundImageResponse
{
    // Call only after the controller has checked the user's access and current item state.
    public static async Task<IActionResult> CreateAsync(Controller controller, ILostAndFoundImageStorage storage,
        string path, bool privateOnly, CancellationToken token)
    {
        var response = controller.Response;
        response.Headers.CacheControl = "no-store, no-cache";
        string? validator = null;
        // Browsers send a single validator. Ignore unsupported/malformed conditions and send 200.
        if (!privateOnly && EntityTagHeaderValue.TryParse(controller.Request.Headers.IfNoneMatch.ToString(), out var tag)
            && tag != EntityTagHeaderValue.Any)
            validator = tag.Tag.ToString();

        var image = await storage.OpenReadAsync(path, privateOnly, validator, token);
        if (image == null) return controller.NotFound();
        response.Headers["X-Content-Type-Options"] = "nosniff";
        if (!privateOnly && image.ETag != null)
        {
            // Store only in the browser, and reauthorize/revalidate on EVERY reuse, including after logout.
            response.Headers.CacheControl = "private, no-cache";
            response.Headers.Remove(HeaderNames.Pragma);
            response.Headers.ETag = image.ETag;
        }
        if (image.Content == null) return controller.StatusCode(StatusCodes.Status304NotModified);
        // MVC owns and disposes the stream, including when the client disconnects.
        return controller.File(image.Content, Path.GetExtension(path) switch
        { ".jpg" => "image/jpeg", ".png" => "image/png", _ => "image/webp" });
    }
}
