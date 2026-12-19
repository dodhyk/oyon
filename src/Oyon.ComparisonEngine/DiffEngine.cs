namespace Oyon.ComparisonEngine;

public sealed record TabularDataset(
    IReadOnlyList<string> Columns,
    IReadOnlyList<Dictionary<string, string>> Rows);

public sealed record DiffItem(
    string RowKey,
    string Column,
    string SourceValue,
    string TargetValue,
    string Status);

public sealed record DiffComparisonResult(
    int MatchedCount,
    int ModifiedCount,
    int AddedCount,
    int RemovedCount,
    IReadOnlyList<DiffItem> Differences);

public static class DiffEngine
{
    public static DiffComparisonResult Compare(
        TabularDataset source,
        TabularDataset target,
        string? keyColumn = null)
    {
        var allColumns = source.Columns
            .Union(target.Columns, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var resolvedKey = ResolveKeyColumn(allColumns, source.Columns, target.Columns, keyColumn);

        var sourceMap = IndexRows(source.Rows, resolvedKey);
        var targetMap = IndexRows(target.Rows, resolvedKey);

        var differences = new List<DiffItem>();
        var matchedCount = 0;
        var modifiedRows = 0;
        var addedRows = 0;
        var removedRows = 0;

        foreach (var (key, srcRow) in sourceMap)
        {
            if (!targetMap.TryGetValue(key, out var tgtRow))
            {
                removedRows++;
                var summaryCol = allColumns.FirstOrDefault(c => !c.Equals(resolvedKey, StringComparison.OrdinalIgnoreCase))
                    ?? resolvedKey;
                srcRow.TryGetValue(summaryCol, out var val);
                differences.Add(new DiffItem(key, summaryCol, val ?? "", "—", "Removed"));
                continue;
            }

            var rowModified = false;
            foreach (var col in allColumns)
            {
                if (col.Equals(resolvedKey, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                srcRow.TryGetValue(col, out var srcVal);
                tgtRow.TryGetValue(col, out var tgtVal);
                var s = srcVal ?? "";
                var t = tgtVal ?? "";

                if (!string.Equals(s, t, StringComparison.Ordinal))
                {
                    rowModified = true;
                    differences.Add(new DiffItem(key, col, s, t, "Modified"));
                }
            }

            if (rowModified)
            {
                modifiedRows++;
            }
            else
            {
                matchedCount++;
            }
        }

        foreach (var (key, tgtRow) in targetMap)
        {
            if (sourceMap.ContainsKey(key))
            {
                continue;
            }

            addedRows++;
            var summaryCol = allColumns.FirstOrDefault(c => !c.Equals(resolvedKey, StringComparison.OrdinalIgnoreCase))
                ?? resolvedKey;
            tgtRow.TryGetValue(summaryCol, out var val);
            differences.Add(new DiffItem(key, summaryCol, "—", val ?? "", "Added"));
        }

        return new DiffComparisonResult(
            MatchedCount: matchedCount,
            ModifiedCount: modifiedRows,
            AddedCount: addedRows,
            RemovedCount: removedRows,
            Differences: differences);
    }

    private static string ResolveKeyColumn(
        IReadOnlyList<string> allColumns,
        IReadOnlyList<string> sourceColumns,
        IReadOnlyList<string> targetColumns,
        string? explicitKey)
    {
        if (!string.IsNullOrWhiteSpace(explicitKey))
        {
            return explicitKey;
        }

        var idCol = allColumns.FirstOrDefault(c => c.Equals("id", StringComparison.OrdinalIgnoreCase));
        if (idCol is not null)
        {
            return idCol;
        }

        var firstCommon = sourceColumns.FirstOrDefault(c =>
            targetColumns.Contains(c, StringComparer.OrdinalIgnoreCase));
        return firstCommon ?? allColumns.FirstOrDefault() ?? "__row";
    }

    private static Dictionary<string, Dictionary<string, string>> IndexRows(
        IReadOnlyList<Dictionary<string, string>> rows,
        string keyColumn)
    {
        var map = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var normalized = new Dictionary<string, string>(row, StringComparer.OrdinalIgnoreCase);
            var key = normalized.TryGetValue(keyColumn, out var rawKey) && !string.IsNullOrWhiteSpace(rawKey)
                ? rawKey
                : $"row_{i + 1}";

            if (map.ContainsKey(key))
            {
                key = $"{key}#{i + 1}";
            }

            map[key] = normalized;
        }
        return map;
    }
}
