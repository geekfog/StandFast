namespace StandFast.Ui.Common;

/// <summary>Every route and query-string name the app links to. Referenced by both the <c>@page</c> directives and the navigation code.</summary>
public static class UiRoutes
{
    public const string Board = "/board";
    public const string People = "/people";
    public const string Standups = "/standups";
    public const string Backup = "/backup";
    public const string Reports = "/reports";
    public const string Organization = "/organization";
    public const string Tasks = "/tasks";
    public const string About = "/about";
    public const string Profile = "/profile";

    /// <summary>Endpoint that streams the backup file. Separate from the page because a download is a plain HTTP response with its own headers, not a Blazor navigation.</summary>
    public const string BackupDownload = "/backup/download";

    /// <summary>Endpoint that serves one person's profile photo. <see cref="PersonPhoto"/> builds the address; the template is what the endpoint is mapped to.</summary>
    public const string PersonPhotoTemplate = $"{People}/{{personId:guid}}/{PhotoSegment}";

    public static string PersonPhoto(Guid personId) => $"{People}/{personId:D}/{PhotoSegment}";

    private const string PhotoSegment = "photo";

    /// <summary>Endpoint that serves one image in task notes. <see cref="TaskImage"/> builds the address; the template is what the endpoint is mapped to.</summary>
    public const string TaskImageTemplate = $"{Tasks}/{{ownerPersonId:guid}}/{TaskImageSegment}/{{imageId:guid}}";

    public static string TaskImage(Guid ownerPersonId, Guid imageId) => $"{Tasks}/{ownerPersonId:D}/{TaskImageSegment}/{imageId:D}";

    private const string TaskImageSegment = "images";

    /// <summary>Query-string key carrying the photo's save time, which changes the address whenever the photo is replaced.</summary>
    public const string PhotoVersionQueryKey = "v";

    public const string StandupQueryKey = "standupId";
    public const string DateQueryKey = "date";

    /// <summary>Which report the reports page is showing, and how many days back it covers. Both live in the URL so a report view can be shared.</summary>
    public const string ReportQueryKey = "report";
    public const string DaysQueryKey = "days";

    public const string SignIn = "/auth/login";
    public const string SignOut = "/auth/logout";

    /// <summary>Query-string key carrying where to send the user once sign-in completes.</summary>
    public const string ReturnUrlQueryKey = "returnUrl";

    public const string HealthCheck = "/healthz";

    /// <summary>The web app manifest, which lets a browser install the site as an app in its own window.</summary>
    public const string Manifest = "/manifest.webmanifest";
}
