namespace StandFast.Domain.Entities;

/// <summary>
/// An image shown in task notes, on its owner's list. It belongs to the list rather than to one task, because adding several tasks at once gives each the
/// same notes, and the image is uploaded before any of them is saved.
/// </summary>
public sealed class TaskImage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The person whose list the image is on.</summary>
    public Guid OwnerPersonId { get; set; }

    /// <summary>One of <see cref="Common.MarkdownImageFormat.ContentTypes"/>.</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Empty when the image was listed rather than read, which leaves the bytes in storage.</summary>
    public byte[] Content { get; set; } = [];

    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>True when the markdown links to this image. Each image's address carries its id, which is unique, so finding the id is enough.</summary>
    public bool IsReferencedBy(string? markdown) => markdown?.Contains(Id.ToString("D"), StringComparison.OrdinalIgnoreCase) == true;
}
