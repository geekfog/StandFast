using System.Text.RegularExpressions;

namespace StandFast.Domain.Common;

/// <summary>The image formats an image in markdown is stored in. The browser converts anything else to one of them before it reaches the server.</summary>
public static partial class MarkdownImageFormat
{
    /// <summary>Raster formats every browser shows inline. SVG is left out because it can carry script.</summary>
    public static readonly IReadOnlyList<string> ContentTypes = ["image/png", "image/jpeg", "image/webp", "image/gif"];

    /// <summary>What the browser converts an image to when it has to shrink it. It keeps transparency and is smaller than PNG for screenshots.</summary>
    public const string ShrunkContentType = "image/webp";

    /// <summary>What the browser converts to instead when it cannot write <see cref="ShrunkContentType"/>.</summary>
    public const string ShrunkFallbackContentType = PhotoFormat.ContentType;

    public static bool IsSupported(string? contentType) => ContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase);

    /// <summary>The address of every image the markdown shows, in order.</summary>
    public static IEnumerable<string> Addresses(string? markdown) =>
        string.IsNullOrEmpty(markdown) ? [] : ImageReference().Matches(markdown).Select(match => match.Groups["address"].Value);

    /// <summary>
    /// True for an address on the app's own site, which is where every saved image is served from. Anything else, such as another site, a <c>blob:</c>
    /// address in another page's memory, or inline <c>data:</c>, depends on something outside the app.
    /// </summary>
    public static bool IsStoredAddress(string address) => address.StartsWith('/') && !address.StartsWith("//", StringComparison.Ordinal);

    /// <summary>An image in markdown, <c>![description](address)</c>, with the address optionally in angle brackets.</summary>
    [GeneratedRegex(@"!\[[^\]]*\]\(\s*<?(?<address>[^\s)>]*)")]
    private static partial Regex ImageReference();
}
