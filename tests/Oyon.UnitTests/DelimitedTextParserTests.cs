using Oyon.ComparisonEngine;

namespace Oyon.UnitTests;

public sealed class DelimitedTextParserTests
{
    [Fact]
    public void Parse_CommaCsvWithQuotes_ParsesFieldsCorrectly()
    {
        const string csv = "id,name,note\n1,Alice,\"Hello, world\"\n2,Bob,\"Line \"\"quoted\"\"\"";

        var dataset = DelimitedTextParser.Parse(csv, "csv");

        Assert.Equal(["id", "name", "note"], dataset.Columns);
        Assert.Equal(2, dataset.Rows.Count);
        Assert.Equal("Hello, world", dataset.Rows[0]["note"]);
        Assert.Equal("Line \"quoted\"", dataset.Rows[1]["note"]);
    }

    [Fact]
    public void Parse_SemicolonCsv_AutoDetectsSemicolonDelimiter()
    {
        const string csv = "id;name;tier\n10;Budi;pro\n11;Sari;free";

        var dataset = DelimitedTextParser.Parse(csv, "csv");

        Assert.Equal(["id", "name", "tier"], dataset.Columns);
        Assert.Equal(2, dataset.Rows.Count);
        Assert.Equal("Budi", dataset.Rows[0]["name"]);
        Assert.Equal("free", dataset.Rows[1]["tier"]);
    }

    [Fact]
    public void Parse_Tsv_ParsesTabDelimiter()
    {
        const string tsv = "id\tname\tactive\n1\tNia\ttrue";

        var dataset = DelimitedTextParser.Parse(tsv, "tsv");

        Assert.Equal(["id", "name", "active"], dataset.Columns);
        Assert.Single(dataset.Rows);
        Assert.Equal("true", dataset.Rows[0]["active"]);
    }

    [Fact]
    public void Parse_WholeLineQuotedCsv_UnwrapsAndParsesColumns()
    {
        const string csv = "\"PassengerId,Survived,Name\"\n\"1,0,\"\"Braund, Mr. Owen\"\"\"\n\"2,1,\"\"Cumings, Mrs. John\"\"\"";

        var dataset = DelimitedTextParser.Parse(csv, "csv");

        Assert.Equal(["PassengerId", "Survived", "Name"], dataset.Columns);
        Assert.Equal(2, dataset.Rows.Count);
        Assert.Equal("1", dataset.Rows[0]["PassengerId"]);
        Assert.Equal("0", dataset.Rows[0]["Survived"]);
        Assert.Equal("Braund, Mr. Owen", dataset.Rows[0]["Name"]);
    }

    [Fact]
    public void Parse_UnquotedHeaderWithWholeLineQuotedRows_SplitsRowsCorrectly()
    {
        const string csv = "PassengerId,Survived,Pclass,Name,Sex\n\"1,0,3,\"\"Braund, Mr. Owen\"\",male\"\n\"2,1,1,\"\"Cumings, Mrs. John\"\",female\"";

        var dataset = DelimitedTextParser.Parse(csv, "csv");

        Assert.Equal(["PassengerId", "Survived", "Pclass", "Name", "Sex"], dataset.Columns);
        Assert.Equal(2, dataset.Rows.Count);
        Assert.Equal("1", dataset.Rows[0]["PassengerId"]);
        Assert.Equal("0", dataset.Rows[0]["Survived"]);
        Assert.Equal("Braund, Mr. Owen", dataset.Rows[0]["Name"]);
        Assert.Equal("female", dataset.Rows[1]["Sex"]);
    }
}
