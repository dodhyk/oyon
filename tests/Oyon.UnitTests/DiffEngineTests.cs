using Oyon.ComparisonEngine;

namespace Oyon.UnitTests;

public sealed class DiffEngineTests
{
    [Fact]
    public void Compare_DetectsMatchedModifiedAddedAndRemovedRows()
    {
        var source = new TabularDataset(
            Columns: ["id", "name", "tier"],
            Rows:
            [
                new Dictionary<string, string> { ["id"] = "1", ["name"] = "Alice", ["tier"] = "free" },
                new Dictionary<string, string> { ["id"] = "2", ["name"] = "Bob", ["tier"] = "pro" },
                new Dictionary<string, string> { ["id"] = "3", ["name"] = "Charlie", ["tier"] = "free" }
            ]);

        var target = new TabularDataset(
            Columns: ["id", "name", "tier"],
            Rows:
            [
                new Dictionary<string, string> { ["id"] = "1", ["name"] = "Alice", ["tier"] = "pro" },
                new Dictionary<string, string> { ["id"] = "2", ["name"] = "Bob", ["tier"] = "pro" },
                new Dictionary<string, string> { ["id"] = "4", ["name"] = "Diana", ["tier"] = "enterprise" }
            ]);

        var result = DiffEngine.Compare(source, target);

        Assert.Equal(1, result.MatchedCount);
        Assert.Equal(1, result.ModifiedCount);
        Assert.Equal(1, result.AddedCount);
        Assert.Equal(1, result.RemovedCount);

        Assert.Contains(result.Differences, d => d is { RowKey: "1", Column: "tier", SourceValue: "free", TargetValue: "pro", Status: "Modified" });
        Assert.Contains(result.Differences, d => d is { RowKey: "3", Status: "Removed" });
        Assert.Contains(result.Differences, d => d is { RowKey: "4", Status: "Added" });
    }
}
