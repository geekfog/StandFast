using System.Text;

namespace StandFast.Application.Import;

/// <summary>One record read from comma-separated text, with the line it starts on, counted from one.</summary>
public sealed record CsvRecord(int Line, IReadOnlyList<string> Fields);

/// <summary>
/// Reads comma-separated text as RFC 4180 describes it: a field wrapped in double quotes can hold commas and line breaks, and a doubled quote inside one
/// stands for a single quote. Blank lines are skipped, and unquoted fields are trimmed.
/// </summary>
public static class CsvText
{
    private const char Separator = ',';
    private const char Quote = '"';

    public static IReadOnlyList<CsvRecord> Read(string? text)
    {
        List<CsvRecord> records = [];
        List<string> fields = [];
        StringBuilder field = new();
        bool inQuotes = false;
        bool wasQuoted = false;
        int line = 1;
        int recordLine = 1;
        string source = (text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

        void EndField()
        {
            fields.Add(wasQuoted ? field.ToString() : field.ToString().Trim());
            field.Clear();
            wasQuoted = false;
        }

        void EndRecord()
        {
            EndField();
            if (fields.Any(value => value.Length > 0))
            {
                records.Add(new CsvRecord(recordLine, [.. fields]));
            }

            fields.Clear();
            recordLine = line;
        }

        for (int index = 0; index < source.Length; index++)
        {
            char current = source[index];
            if (inQuotes)
            {
                if (current == Quote && index + 1 < source.Length && source[index + 1] == Quote)
                {
                    field.Append(Quote);
                    index++;
                }
                else if (current == Quote)
                {
                    inQuotes = false;
                }
                else
                {
                    line += current == '\n' ? 1 : 0;
                    field.Append(current);
                }
            }
            else if (current == Quote && field.ToString().Trim().Length == 0)
            {
                field.Clear();
                inQuotes = true;
                wasQuoted = true;
            }
            else if (current == Separator)
            {
                EndField();
            }
            else if (current == '\n')
            {
                line++;
                EndRecord();
            }
            else if (!wasQuoted)
            {
                field.Append(current);
            }
        }

        EndRecord();

        return records;
    }
}
