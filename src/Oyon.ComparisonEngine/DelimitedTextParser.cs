using Microsoft.VisualBasic.FileIO;

namespace Oyon.ComparisonEngine;

/// <summary>
/// Parses CSV and TSV text into a <see cref="TabularDataset"/> using .NET's built-in
/// <see cref="TextFieldParser"/>, supporting quoted fields and comma/semicolon auto-detection.
/// </summary>
public static class DelimitedTextParser
{
    public static TabularDataset Parse(string rawText, string format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawText);

        var cleaned = rawText.TrimStart('\uFEFF');
        var delimiter = ResolveDelimiter(cleaned, format);

        using var reader = new StringReader(cleaned);
        using var parser = new TextFieldParser(reader)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        parser.SetDelimiters(delimiter);

        if (parser.EndOfData)
        {
            return new TabularDataset([], []);
        }

        var rawHeaders = parser.ReadFields() ?? [];
        var columns = rawHeaders
            .Select((h, idx) => string.IsNullOrWhiteSpace(h) ? $"column_{idx + 1}" : h.Trim())
            .ToList();

        var rows = new List<Dictionary<string, string>>();
        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields();
            if (fields is null || (fields.Length == 1 && string.IsNullOrWhiteSpace(fields[0])))
            {
                continue;
            }

            // Handle CSVs where the header is normal (columns.Count > 1) but individual data rows
            // are wrapped in outer quotes (fields.Length == 1 containing the delimiter).
            if (columns.Count > 1
                && fields.Length == 1
                && !format.Equals("tsv", StringComparison.OrdinalIgnoreCase)
                && fields[0].Contains(delimiter))
            {
                fields = ParseSingleLine(fields[0], delimiter);
            }

            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < columns.Count; i++)
            {
                row[columns[i]] = i < fields.Length ? fields[i] ?? "" : "";
            }
            rows.Add(row);
        }

        // If a CSV file has every line wrapped in outer quotes (1 column containing delimiters),
        // unwrap and re-parse the inner CSV lines automatically.
        if (columns.Count == 1
            && !format.Equals("tsv", StringComparison.OrdinalIgnoreCase)
            && (columns[0].Contains(',') || columns[0].Contains(';')))
        {
            var unwrappedLines = new List<string> { columns[0] };
            unwrappedLines.AddRange(rows.Select(r => r[columns[0]]));
            return Parse(string.Join('\n', unwrappedLines), format);
        }

        return new TabularDataset(columns, rows);
    }

    private static string ResolveDelimiter(string text, string format)
    {
        if (format.Equals("tsv", StringComparison.OrdinalIgnoreCase))
        {
            return "\t";
        }

        var firstLineEnd = text.IndexOfAny(['\r', '\n']);
        var headerLine = firstLineEnd >= 0 ? text[..firstLineEnd] : text;

        var commaCount = CountOutsideQuotes(headerLine, ',');
        var semicolonCount = CountOutsideQuotes(headerLine, ';');

        return semicolonCount > commaCount ? ";" : ",";
    }

    private static string[] ParseSingleLine(string line, string delimiter)
    {
        using var sr = new StringReader(line);
        using var inner = new TextFieldParser(sr)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        inner.SetDelimiters(delimiter);
        return inner.ReadFields() ?? [line];
    }

    private static int CountOutsideQuotes(string line, char target)
    {
        var count = 0;
        var inQuotes = false;
        foreach (var ch in line)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes && ch == target)
            {
                count++;
            }
        }
        return count;
    }
}
