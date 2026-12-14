using System.Globalization;
using StandFast.Application.Dtos;

namespace StandFast.Application.Import;

/// <summary>Sprints read from comma-separated text, with a message for each line that could not be read. Nothing should be added while there are errors.</summary>
public sealed record SprintCsvResult(IReadOnlyList<SprintEditDto> Sprints, IReadOnlyList<string> Errors);

/// <summary>Reads the sprint dialog's bulk-add text: one sprint per line, in the order of <see cref="Columns"/>, the leader and note optional.</summary>
public static class SprintCsv
{
    /// <summary>The columns each line holds, in order. A first line naming them is taken as a header and skipped.</summary>
    public static readonly IReadOnlyList<string> Columns = ["Sprint Name", "Start Date", "End Date", "Sprint Leader", "Note"];

    /// <summary>Columns a line must hold; the leader and note after them are optional.</summary>
    private const int RequiredColumnCount = 3;

    private const int LeaderColumn = 3;

    private const int NoteColumn = 4;

    /// <summary>The date forms accepted, tried in order: year first, then month first as the invariant culture reads it.</summary>
    public static readonly IReadOnlyList<string> DateFormats = ["yyyy-MM-dd", "M/d/yyyy"];

    /// <summary>Sample text for the input, naming <paramref name="leaderName"/> as the first sprint's leader when given.</summary>
    public static string Example(string? leaderName) =>
        string.Join(Environment.NewLine, string.Join(", ", Columns), $"Sprint 30, 2027-01-04, 2027-01-15, {leaderName}, \"Holiday **freeze**, then release\"", "Sprint 31, 2027-01-18, 2027-01-29,");

    /// <summary>Reads <paramref name="text"/>, matching each leader to one of <paramref name="members"/> by display name or email, case ignored.</summary>
    public static SprintCsvResult Parse(string? text, Guid standupId, IReadOnlyList<StandupMemberDto> members)
    {
        List<SprintEditDto> sprints = [];
        List<string> errors = [];

        IReadOnlyList<CsvRecord> records = CsvText.Read(text);
        foreach (CsvRecord record in records.Where((record, index) => index > 0 || !IsHeader(record)))
        {
            if (record.Fields.Count < RequiredColumnCount || record.Fields.Count > Columns.Count)
            {
                errors.Add(LineError(record, $"expected {RequiredColumnCount} to {Columns.Count} values ({string.Join(", ", Columns)}), found {record.Fields.Count}."));
                continue;
            }

            string name = record.Fields[0];
            DateOnly? start = ParseDate(record.Fields[1]);
            DateOnly? end = ParseDate(record.Fields[2]);
            string leader = record.Fields.ElementAtOrDefault(LeaderColumn) ?? string.Empty;
            IReadOnlyList<StandupMemberDto> leaderMatches = leader.Length == 0 ? [] : [.. members.Where(member => Matches(member, leader))];
            List<string> problems = [];

            if (name.Length == 0)
            {
                problems.Add($"{Columns[0]} is empty.");
            }

            if (start is null)
            {
                problems.Add(DateError(Columns[1], record.Fields[1]));
            }

            if (end is null)
            {
                problems.Add(DateError(Columns[2], record.Fields[2]));
            }

            if (leader.Length > 0 && leaderMatches.Count != 1)
            {
                problems.Add(leaderMatches.Count == 0
                    ? $"{Columns[LeaderColumn]} \"{leader}\" is not an active member of this standup."
                    : $"{Columns[LeaderColumn]} \"{leader}\" matches more than one member; use their email.");
            }

            if (problems.Count > 0)
            {
                errors.Add(LineError(record, string.Join(' ', problems)));
                continue;
            }

            sprints.Add(new SprintEditDto { StandupId = standupId, Name = name, StartDate = start, EndDate = end, Note = record.Fields.ElementAtOrDefault(NoteColumn),
                                         LeaderPersonId = leaderMatches.SingleOrDefault()?.PersonId });
        }

        return new SprintCsvResult(sprints, errors);
    }

    private static bool IsHeader(CsvRecord record) =>
        record.Fields.Count <= Columns.Count && record.Fields.Select((field, index) => string.Equals(field, Columns[index], StringComparison.OrdinalIgnoreCase)).All(matches => matches);

    private static bool Matches(StandupMemberDto member, string leader) =>
        string.Equals(member.DisplayName, leader, StringComparison.OrdinalIgnoreCase) || string.Equals(member.Email, leader, StringComparison.OrdinalIgnoreCase);

    private static DateOnly? ParseDate(string value) =>
        DateOnly.TryParseExact(value, [.. DateFormats], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) ? date : null;

    private static string DateError(string column, string value) =>
        $"{column} {(value.Length == 0 ? "is empty" : $"\"{value}\" is not a date")}; use {string.Join(" or ", DateFormats)}.";

    private static string LineError(CsvRecord record, string message) => $"Line {record.Line}: {message}";
}
