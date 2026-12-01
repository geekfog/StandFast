namespace StandFast.Domain.Common;

/// <summary>Single source of truth for field length and value limits. Validation, UI input limits, and storage mapping all read from here.</summary>
public static class DomainLimits
{
    public const int PersonNameMaxLength = 100;

    /// <summary>Display override can be longer than a single name part, since it may hold a full preferred name.</summary>
    public const int DisplayAsMaxLength = 120;
    public const int EmailMaxLength = 256;
    public const int StandupNameMaxLength = 120;
    public const int DescriptionMaxLength = 1000;
    public const int TimeZoneIdMaxLength = 100;
    public const int TitleMaxLength = 100;
    public const int OrganizationMaxLength = 100;
    public const int DepartmentMaxLength = 100;
    public const int HolidayNameMaxLength = 100;
    public const int SprintNameMaxLength = 100;
    public const int SprintNoteMaxLength = 200;
    public const int DayOffNoteMaxLength = 200;
    public const int TaskStateTitleMaxLength = 50;
    public const int TaskTitleMaxLength = 200;

    /// <summary>Task priorities run from 1, the most urgent, to 100.</summary>
    public const int TaskPriorityHighest = 1;
    public const int TaskPriorityLowest = 100;

    /// <summary>Azure Table Storage caps a single binary property at 64 KiB.</summary>
    public const int StorageBinaryPropertyMaxBytes = 64 * 1024;

    /// <summary>Largest stored profile photo, which is kept in a single binary property.</summary>
    public const int PhotoMaxBytes = StorageBinaryPropertyMaxBytes;

    /// <summary>Longest side, in pixels, a profile photo is scaled down to before it is stored. Keeps a typical photo well under <see cref="PhotoMaxBytes"/>.</summary>
    public const int PhotoMaxDimension = 256;
    public const int CityMaxLength = 100;
    public const int StateOrRegionMaxLength = 100;

    /// <summary>Max characters for a markdown field. Azure Table Storage caps a single string property at 32,768 characters; this leaves headroom for several markdown fields plus metadata inside the 1 MB entity limit.</summary>
    public const int MarkdownMaxLength = 16000;

    /// <summary>Binary properties one image in markdown is split across. Azure Table Storage caps a whole row at 1 MiB as sent, in base64, so this leaves room for the encoding and the other columns.</summary>
    public const int MarkdownImageMaxParts = 11;

    /// <summary>Largest stored image in markdown. The browser shrinks a larger one before it is sent.</summary>
    public const int MarkdownImageMaxBytes = MarkdownImageMaxParts * StorageBinaryPropertyMaxBytes;

    /// <summary>Longest side, in pixels, the browser scales an image in markdown down to before it is sent.</summary>
    public const int MarkdownImageMaxDimension = 1920;

    /// <summary>Rows fetched when resolving the current and immediately prior entry for a participant in one range query.</summary>
    public const int CurrentAndPriorFetchCount = 2;
}
