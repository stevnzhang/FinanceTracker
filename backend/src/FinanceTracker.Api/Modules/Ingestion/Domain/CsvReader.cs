using System.Text;

namespace FinanceTracker.Api.Modules.Ingestion.Domain;

/// <summary>The header and data rows of a file; Lines holds each row's line number in the file</summary>
public sealed record CsvTable(
    IReadOnlyList<string> Header,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlyList<int>? Lines = null)
{
    public int LineOf(int rowIndex) => Lines is not null && rowIndex < Lines.Count ? Lines[rowIndex] : rowIndex + 2;
}

/// <summary>Reads comma-separated text; rows may have more or fewer fields than the header</summary>
public static class CsvReader
{
    public static CsvTable Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > 0 && text[0] == '﻿')
            text = text[1..];

        var records = new List<(int Line, List<string> Fields)>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;      // inside a quoted field
        var wasQuoted = false;   // the current field started with a quote
        var recordQuoted = false;
        var line = 1;
        var recordLine = 1;

        void EndField()
        {
            fields.Add(field.ToString());
            field.Clear();
            wasQuoted = false;
        }

        void EndRecord()
        {
            EndField();
            var blank = fields.Count == 1 && fields[0].Length == 0 && !recordQuoted;
            if (!blank)
                records.Add((recordLine, fields));
            fields = [];
            recordQuoted = false;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else quoted = false;
                }
                else
                {
                    if (c == '\n') line++;
                    field.Append(c);
                }
            }
            else if (c == '"' && field.Length == 0 && !wasQuoted)
            {
                quoted = true;
                wasQuoted = true;
                recordQuoted = true;
            }
            else if (c == ',')
            {
                EndField();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                EndRecord();
                line++;
                recordLine = line;
            }
            else
            {
                field.Append(c);
            }
        }

        if (quoted)
            throw new ImportFileException("The file has a quote that never closes");
        if (field.Length > 0 || fields.Count > 0)
            EndRecord();

        if (records.Count == 0)
            throw new ImportFileException("The file is empty");

        var header = records[0].Fields.Select(f => f.Trim()).ToList();
        var rows = records.Skip(1).Select(r => (IReadOnlyList<string>)r.Fields).ToList();
        var lines = records.Skip(1).Select(r => r.Line).ToList();
        return new CsvTable(header, rows, lines);
    }
}
