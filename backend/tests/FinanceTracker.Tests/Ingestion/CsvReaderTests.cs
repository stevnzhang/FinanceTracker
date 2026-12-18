using FinanceTracker.Api.Modules.Ingestion.Domain;

namespace FinanceTracker.Tests.Ingestion;

public class CsvReaderTests
{
    [Fact]
    public void Quoted_fields_keep_commas_doubled_quotes_and_line_breaks()
    {
        var table = CsvReader.Read("a,b\r\n\"x, y\",\"say \"\"hi\"\"\"\r\n\"two\r\nlines\",z\r\n");

        Assert.Equal(["a", "b"], table.Header);
        Assert.Equal(["x, y", "say \"hi\""], table.Rows[0]);
        Assert.Equal(["two\r\nlines", "z"], table.Rows[1]);
        Assert.Equal([2, 3], [table.LineOf(0), table.LineOf(1)]);
    }

    [Fact]
    public void A_BOM_LF_endings_and_blank_lines_are_handled()
    {
        var table = CsvReader.Read("﻿Date,Amount\n\n1/2/2026,-5\n\n1/3/2026,6");

        Assert.Equal(["Date", "Amount"], table.Header);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(["1/3/2026", "6"], table.Rows[1]);
        Assert.Equal(5, table.LineOf(1));
    }

    [Fact]
    public void Rows_with_more_or_fewer_fields_than_the_header_are_kept()
    {
        var table = CsvReader.Read("a,b,c\n1,2\n1,2,3,4\n");

        Assert.Equal(2, table.Rows[0].Count);
        Assert.Equal(4, table.Rows[1].Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("﻿")]
    [InlineData("\r\n\r\n")]
    public void An_empty_file_is_refused(string text) =>
        Assert.Throws<ImportFileException>(() => CsvReader.Read(text));

    [Fact]
    public void A_quote_that_never_closes_is_refused() =>
        Assert.Throws<ImportFileException>(() => CsvReader.Read("a,b\n\"oops,1\n"));

    [Fact]
    public void A_row_of_empty_fields_is_not_a_blank_line()
    {
        var table = CsvReader.Read("a,b\n,\n");
        Assert.Single(table.Rows);
    }

    [Fact]
    public void Header_signature_ignores_case_and_spacing()
    {
        var a = HeaderSignature.Of([" Transaction  Date", "Description", "Amount"]);
        var b = HeaderSignature.Of(["transaction date", "DESCRIPTION ", "amount"]);

        Assert.Equal("transaction date|description|amount", a);
        Assert.Equal(a, b);
        Assert.NotEqual(a, HeaderSignature.Of(["transaction date", "description"]));
    }
}
