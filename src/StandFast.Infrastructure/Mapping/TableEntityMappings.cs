using System.Globalization;
using Azure;
using Azure.Data.Tables;
using StandFast.Domain.Common;
using StandFast.Domain.Entities;
using StandFast.Domain.Enums;
using StandFast.Infrastructure.Storage;
using StandFast.Infrastructure.TableEntities;

namespace StandFast.Infrastructure.Mapping;

/// <summary>The only conversion between domain entities and their Azure Table representations, including the enum/time/date encodings storage requires.</summary>
public static class TableEntityMappings
{
    private const int MinutesPerHour = 60;

    /// <summary>Separates the enum names in a column that holds a set of them.</summary>
    private const char EnumSetSeparator = ',';

    public static Person ToDomain(this PersonTableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        FirstName = entity.FirstName,
        LastName = entity.LastName,
        Email = entity.Email,
        DisplayAs = entity.DisplayAs,
        Notes = entity.Notes,
        Title = entity.Title,
        Organization = entity.Organization,
        Department = entity.Department,
        PhotoSavedUtc = entity.PhotoSavedUtc,
        City = entity.City,
        StateOrRegion = entity.StateOrRegion,
        TimeZoneId = entity.TimeZoneId,
        StartDate = entity.StartDate is null ? null : MeetingCalendar.FromDateKey(entity.StartDate),
        SupervisorId = entity.SupervisorId,
        IsActive = entity.IsActive,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static PersonTableEntity ToTableEntity(this Person person) => new()
    {
        PartitionKey = StorageKeys.PersonPartition,
        RowKey = StorageKeys.PersonRowKey(person.Id),
        FirstName = person.FirstName,
        LastName = person.LastName,
        Email = person.Email,
        DisplayAs = person.DisplayAs,
        Notes = person.Notes,
        Title = person.Title,
        Organization = person.Organization,
        Department = person.Department,
        PhotoSavedUtc = person.PhotoSavedUtc,
        City = person.City,
        StateOrRegion = person.StateOrRegion,
        TimeZoneId = person.TimeZoneId,
        StartDate = person.StartDate is { } startDate ? MeetingCalendar.ToDateKey(startDate) : null,
        SupervisorId = person.SupervisorId,
        IsActive = person.IsActive,
        CreatedUtc = person.CreatedUtc,
        ModifiedUtc = person.ModifiedUtc,
        ETag = ToETag(person.ETag),
    };

    public static PersonPhoto ToDomain(this PersonPhotoTableEntity entity) => new()
    {
        PersonId = Guid.Parse(entity.RowKey),
        ContentType = entity.ContentType,
        Content = entity.Content,
    };

    public static PersonPhotoTableEntity ToTableEntity(this PersonPhoto photo) => new()
    {
        PartitionKey = StorageKeys.PersonPartition,
        RowKey = StorageKeys.PersonRowKey(photo.PersonId),
        ContentType = photo.ContentType,
        Content = photo.Content,
    };

    public static UserPreferences ToDomain(this UserPreferencesTableEntity entity) => new()
    {
        UserId = entity.UserId,
        Email = entity.Email,
        IsDarkMode = entity.IsDarkMode,
        IsNavigationExpanded = entity.IsNavigationExpanded ?? UserPreferences.DefaultIsNavigationExpanded,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static UserPreferencesTableEntity ToTableEntity(this UserPreferences preferences) => new()
    {
        PartitionKey = StorageKeys.UserPreferencesPartition,
        RowKey = StorageKeys.UserPreferencesRowKey(preferences.UserId),
        UserId = preferences.UserId,
        Email = preferences.Email,
        IsDarkMode = preferences.IsDarkMode,
        IsNavigationExpanded = preferences.IsNavigationExpanded,
        CreatedUtc = preferences.CreatedUtc,
        ModifiedUtc = preferences.ModifiedUtc,
        ETag = ToETag(preferences.ETag),
    };

    public static Standup ToDomain(this StandupTableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        Name = entity.Name,
        Description = entity.Description,
        RecurrenceDays = (MeetingDays)entity.RecurrenceDays,
        StartTimeLocal = new TimeOnly(entity.StartMinutesLocal / MinutesPerHour, entity.StartMinutesLocal % MinutesPerHour),
        TimeZoneId = entity.TimeZoneId,
        IsActive = entity.IsActive,
        LeadersCanPresent = entity.LeadersCanPresent,
        GuestsCanPresent = entity.GuestsCanPresent,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static StandupTableEntity ToTableEntity(this Standup standup) => new()
    {
        PartitionKey = StorageKeys.StandupPartition,
        RowKey = StorageKeys.StandupRowKey(standup.Id),
        Name = standup.Name,
        Description = standup.Description,
        RecurrenceDays = (int)standup.RecurrenceDays,
        StartMinutesLocal = (standup.StartTimeLocal.Hour * MinutesPerHour) + standup.StartTimeLocal.Minute,
        TimeZoneId = standup.TimeZoneId,
        IsActive = standup.IsActive,
        LeadersCanPresent = standup.LeadersCanPresent,
        GuestsCanPresent = standup.GuestsCanPresent,
        CreatedUtc = standup.CreatedUtc,
        ModifiedUtc = standup.ModifiedUtc,
        ETag = ToETag(standup.ETag),
    };

    /// <summary>The role is carried by the table the row came from rather than by a column, so the caller supplies the role it queried.</summary>
    public static StandupMember ToDomain(this StandupMemberTableEntity entity, RosterRole role) => new()
    {
        StandupId = Guid.Parse(entity.PartitionKey),
        PersonId = Guid.Parse(entity.RowKey),
        Role = role,
        DisplayOrder = entity.DisplayOrder,
        IsActive = entity.IsActive,
        CreatedUtc = entity.CreatedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static StandupMemberTableEntity ToTableEntity(this StandupMember member) => new()
    {
        PartitionKey = StorageKeys.StandupChildPartitionKey(member.StandupId),
        RowKey = StorageKeys.MemberRowKey(member.PersonId),
        DisplayOrder = member.DisplayOrder,
        IsActive = member.IsActive,
        CreatedUtc = member.CreatedUtc,
        ETag = ToETag(member.ETag),
    };

    public static StandupMeeting ToDomain(this StandupMeetingTableEntity entity) => new()
    {
        StandupId = Guid.Parse(entity.PartitionKey),
        MeetingDate = MeetingCalendar.FromDateKey(entity.RowKey),
        LeaderPersonId = entity.LeaderPersonId,
        AnyAttendeeCanLead = entity.AnyAttendeeCanLead,
        LockedUtc = entity.LockedUtc,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static StandupMeetingTableEntity ToTableEntity(this StandupMeeting meeting) => new()
    {
        PartitionKey = StorageKeys.StandupChildPartitionKey(meeting.StandupId),
        RowKey = StorageKeys.MeetingRowKey(meeting.MeetingDate),
        LeaderPersonId = meeting.LeaderPersonId,
        AnyAttendeeCanLead = meeting.AnyAttendeeCanLead,
        LockedUtc = meeting.LockedUtc,
        CreatedUtc = meeting.CreatedUtc,
        ModifiedUtc = meeting.ModifiedUtc,
        ETag = ToETag(meeting.ETag),
    };

    public static StandupEntry ToDomain(this StandupEntryTableEntity entity) => new()
    {
        StandupId = entity.StandupId,
        PersonId = entity.PersonId,
        MeetingDate = DateOnly.ParseExact(entity.MeetingDateKey, MeetingCalendar.DateKeyFormat, CultureInfo.InvariantCulture),
        State = (AttendanceState)entity.State,
        MarkedAvailableUtc = entity.MarkedAvailableUtc,
        PresentedUtc = entity.PresentedUtc,
        Update = entity.Update,
        Blockers = entity.Blockers,
        ParkingLot = entity.ParkingLot,
        UpdateSavedUtc = entity.UpdateSavedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static StandupEntryTableEntity ToTableEntity(this StandupEntry entry) => new()
    {
        PartitionKey = StorageKeys.EntryPartitionKey(entry.StandupId, entry.PersonId),
        RowKey = StorageKeys.EntryRowKey(entry.MeetingDate),
        StandupId = entry.StandupId,
        PersonId = entry.PersonId,
        MeetingDateKey = MeetingCalendar.ToDateKey(entry.MeetingDate),
        State = (int)entry.State,
        MarkedAvailableUtc = entry.MarkedAvailableUtc,
        PresentedUtc = entry.PresentedUtc,
        Update = entry.Update,
        Blockers = entry.Blockers,
        ParkingLot = entry.ParkingLot,
        UpdateSavedUtc = entry.UpdateSavedUtc,
        ETag = ToETag(entry.ETag),
    };

    public static Holiday ToDomain(this HolidayTableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        Date = MeetingCalendar.FromDateKey(entity.Date),
        Name = entity.Name,
        Duration = (HolidayDuration)entity.Duration,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static HolidayTableEntity ToTableEntity(this Holiday holiday) => new()
    {
        PartitionKey = StorageKeys.HolidayPartition,
        RowKey = StorageKeys.HolidayRowKey(holiday.Id),
        Date = MeetingCalendar.ToDateKey(holiday.Date),
        Name = holiday.Name,
        Duration = (int)holiday.Duration,
        CreatedUtc = holiday.CreatedUtc,
        ModifiedUtc = holiday.ModifiedUtc,
        ETag = ToETag(holiday.ETag),
    };

    public static Sprint ToDomain(this SprintTableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        StandupId = Guid.Parse(entity.PartitionKey),
        Name = entity.Name,
        StartDate = MeetingCalendar.FromDateKey(entity.StartDate),
        EndDate = MeetingCalendar.FromDateKey(entity.EndDate),
        Note = entity.Note,
        LeaderPersonId = entity.LeaderPersonId,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static SprintTableEntity ToTableEntity(this Sprint sprint) => new()
    {
        PartitionKey = StorageKeys.StandupChildPartitionKey(sprint.StandupId),
        RowKey = StorageKeys.SprintRowKey(sprint.Id),
        Name = sprint.Name,
        StartDate = MeetingCalendar.ToDateKey(sprint.StartDate),
        EndDate = MeetingCalendar.ToDateKey(sprint.EndDate),
        Note = sprint.Note,
        LeaderPersonId = sprint.LeaderPersonId,
        CreatedUtc = sprint.CreatedUtc,
        ModifiedUtc = sprint.ModifiedUtc,
        ETag = ToETag(sprint.ETag),
    };

    public static PersonDayOff ToDomain(this PersonDayOffTableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        PersonId = Guid.Parse(entity.PartitionKey),
        StartDate = MeetingCalendar.FromDateKey(entity.StartDate),
        EndDate = MeetingCalendar.FromDateKey(entity.EndDate),
        Note = entity.Note,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static PersonDayOffTableEntity ToTableEntity(this PersonDayOff dayOff) => new()
    {
        PartitionKey = StorageKeys.PersonChildPartitionKey(dayOff.PersonId),
        RowKey = StorageKeys.DayOffRowKey(dayOff.Id),
        StartDate = MeetingCalendar.ToDateKey(dayOff.StartDate),
        EndDate = MeetingCalendar.ToDateKey(dayOff.EndDate),
        Note = dayOff.Note,
        CreatedUtc = dayOff.CreatedUtc,
        ModifiedUtc = dayOff.ModifiedUtc,
        ETag = ToETag(dayOff.ETag),
    };

    public static TaskState ToDomain(this TaskStateTableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        Title = entity.Title,
        Group = (TaskStateGroup)entity.Group,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static TaskStateTableEntity ToTableEntity(this TaskState state) => new()
    {
        PartitionKey = StorageKeys.TaskStatePartition,
        RowKey = StorageKeys.TaskStateRowKey(state.Id),
        Title = state.Title,
        Group = (int)state.Group,
        CreatedUtc = state.CreatedUtc,
        ModifiedUtc = state.ModifiedUtc,
        ETag = ToETag(state.ETag),
    };

    public static WorkTask ToDomain(this WorkTaskTableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        OwnerPersonId = Guid.Parse(entity.PartitionKey),
        Title = entity.Title,
        StateId = entity.StateId,
        Priority = entity.Priority,
        DueDate = entity.DueDate is null ? null : MeetingCalendar.FromDateKey(entity.DueDate),
        RequestedByPersonId = entity.RequestedByPersonId,
        Notes = entity.Notes,
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static WorkTaskTableEntity ToTableEntity(this WorkTask task) => new()
    {
        PartitionKey = StorageKeys.PersonChildPartitionKey(task.OwnerPersonId),
        RowKey = StorageKeys.TaskRowKey(task.Id),
        Title = task.Title,
        StateId = task.StateId,
        Priority = task.Priority,
        DueDate = task.DueDate is { } dueDate ? MeetingCalendar.ToDateKey(dueDate) : null,
        RequestedByPersonId = task.RequestedByPersonId,
        Notes = task.Notes,
        CreatedUtc = task.CreatedUtc,
        ModifiedUtc = task.ModifiedUtc,
        ETag = ToETag(task.ETag),
    };

    /// <summary>Joins the content parts in order, stopping at the first one missing, so an image listed without its content comes back with none.</summary>
    public static TaskImage ToTaskImage(this TableEntity entity) => new()
    {
        Id = Guid.Parse(entity.RowKey),
        OwnerPersonId = Guid.Parse(entity.PartitionKey),
        ContentType = entity.GetString(TaskImageColumns.ContentType) ?? string.Empty,
        CreatedUtc = entity.GetDateTimeOffset(TaskImageColumns.CreatedUtc) ?? default,
        Content = [.. Enumerable.Range(0, DomainLimits.MarkdownImageMaxParts)
            .Select(index => entity.GetBinary(TaskImageColumns.ContentPart(index)))
            .TakeWhile(part => part is not null)
            .SelectMany(part => part!)],
    };

    public static TableEntity ToTableEntity(this TaskImage image)
    {
        TableEntity entity = new(StorageKeys.PersonChildPartitionKey(image.OwnerPersonId), StorageKeys.TaskImageRowKey(image.Id))
        {
            [TaskImageColumns.ContentType] = image.ContentType,
            [TaskImageColumns.CreatedUtc] = image.CreatedUtc,
        };

        byte[][] parts = image.Content.Chunk(DomainLimits.StorageBinaryPropertyMaxBytes).ToArray();
        for (int index = 0; index < parts.Length; index++)
        {
            entity[TaskImageColumns.ContentPart(index)] = parts[index];
        }

        return entity;
    }

    public static OrganizationSettings ToDomain(this OrganizationSettingsTableEntity entity) => new()
    {
        SelfFirstSections = entity.SelfFirstSections is { } sections
            ? ToEnumSet<AttendanceState>(sections)
            : entity.SelfFirstOnBoard == true ? Enum.GetValues<AttendanceState>().ToHashSet() : [],
        CreatedUtc = entity.CreatedUtc,
        ModifiedUtc = entity.ModifiedUtc,
        ETag = entity.ETag.ToString(),
    };

    public static OrganizationSettingsTableEntity ToTableEntity(this OrganizationSettings settings) => new()
    {
        PartitionKey = StorageKeys.OrganizationSettingsPartition,
        RowKey = StorageKeys.OrganizationSettingsRowKey,
        SelfFirstSections = string.Join(EnumSetSeparator, settings.SelfFirstSections.Order()),
        CreatedUtc = settings.CreatedUtc,
        ModifiedUtc = settings.ModifiedUtc,
        ETag = ToETag(settings.ETag),
    };

    /// <summary>Reads a column of comma-separated enum names, skipping any name the enum no longer has.</summary>
    private static HashSet<TEnum> ToEnumSet<TEnum>(string names) where TEnum : struct, Enum =>
        [.. names.Split(EnumSetSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => Enum.TryParse(name, out TEnum value) && Enum.IsDefined(value) ? value : (TEnum?)null).OfType<TEnum>()];

    private static ETag ToETag(string? value) => string.IsNullOrWhiteSpace(value) ? ETag.All : new ETag(value);
}
