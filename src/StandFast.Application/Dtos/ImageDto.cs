namespace StandFast.Application.Dtos;

/// <summary>An image's bytes and media type, as uploaded in a dialog or served to an image request: a profile photo, or an image in task notes.</summary>
public sealed record ImageDto(string ContentType, byte[] Content);
