using System.Text;
using static System.Char;
using Wivuu.Sprog;
using System.Buffers;
using static Wivuu.Sprog.Utilities;

namespace SprogCsvParser;

public ref struct SprogCsvContext
{
    public bool IsPartial { get; internal set; }
    public bool IsQuoted { get; internal set; }
    public bool IsEscaped { get; internal set; }

    public SprogCsvContext(bool IsPartial, bool IsQuoted, bool IsEscaped)
    {
        this.IsPartial = IsPartial;
        this.IsQuoted = IsQuoted;
        this.IsEscaped = IsEscaped;
    }
}

public static class ParserExtensions
{
    static readonly SearchValues<char> IsCommaOrNewline = SearchValues.Create(",\r\n");

    /// <summary>
    /// Take a column from a CSV file
    /// </summary>
    /// <param name="parser">The parser</param>
    /// <param name="column">The output column</param>
    /// <returns>True if we have a complete column or EOL, false if we need more data</returns>
    public static bool TakeCsvColumn(this ref Parser parser, ref SprogCsvContext context, out string? column)
    {
        var escaped = context.IsEscaped;
        var quoted  = context.IsQuoted;
        var partial = context.IsPartial;

        // Continue reading & returning true until we find a comma or newline
        bool StringSequence(char c)
        {
            if (c == '\\' && !escaped)
                escaped = true;
            else if (c == '"')
            {
                if (escaped)
                {
                    escaped = false;
                    return true;
                }
                else if (quoted)
                    return false;
                else
                    throw new InvalidOperationException("Unexpected quote");
            }

            // If not quoted, we continue until we find a comma or newline
            if (!quoted && IsCommaOrNewline.Contains(c))
                return false;

            return true;
        }

        // Continue where we left off
        if (partial)
        {
            throw new NotImplementedException();
        }
        else
        {
            // Skip leading whitespace
            parser = parser
                .Skip(IsWhiteSpace)
                .Skip('"', out bool isStartQuote);

            if (isStartQuote)
                quoted = true;
        }

        // Parse the column until we find a comma or newline
        parser = parser.Take(StringSequence, out string match);

        context.IsPartial = partial;
        context.IsQuoted  = quoted;
        context.IsEscaped = escaped;

        column = match;
        return partial;
    }
}

public class SprogCsvReader(TextReader reader, int bufferSize = 1024) : IDisposable
{
    string[] _header;
    char[] _buffer = new char[bufferSize];

    /// <summary>
    /// Read a buffer of data, returning false if no data was read
    /// </summary>
    public bool Read()
    {
        var read = reader.Read(_buffer, 0, bufferSize);

        if (read == 0)
            return false;

        return true;
    }

    /// <summary>
    /// Read the header of the CSV file
    /// </summary>
    /// <exception cref="InvalidOperationException"></exception>
    public void ReadHeader()
    {
        if (_buffer is null)
            throw new InvalidOperationException("Must call Read() before ReadHeader()");

        // Read until we find an unescaped newline
        var partialColumn = new StringBuilder();
        var parser        = new Parser(_buffer);
        var headers       = new List<string>();

        do
        {
            // Create context for the parser
            var context = new SprogCsvContext(IsPartial: false, IsQuoted: false, IsEscaped: false);

            // While we do not have a complete column, read more data
            string? column;
            while (!parser.TakeCsvColumn(ref context, out column))
            {
                if (!Read())
                {
                    if (context.IsPartial)
                        throw new InvalidOperationException("Unexpected end of file");
                    else
                        break;
                }

                partialColumn.Append(column);
                continue;
            }

            if (column is null)
                break;

            // We have a complete column, add it to the header
            partialColumn.Append(column);
            headers.Add(partialColumn.ToString());
            partialColumn.Clear();
        }
        while (true);
    }

    public T GetField<T>(string column)
    {
        throw new NotImplementedException();
    }

    public string GetField(string column)
    {
        throw new NotImplementedException();
    }

    public void Dispose() => reader.Dispose();
}

public class TestSprogCsvReader
{
    [Fact]
    public void TestCsv()
    {
        using var sr = new StringReader("""
            Name, Age, Height, Weight
            John, 25, 5'10"", 180
            Jane, 23, 5'8"", 140
            """);
        using var csv = new SprogCsvReader(sr, bufferSize: 10);

        csv.Read();
        csv.ReadHeader();

        Assert.True(csv.Read());
        Assert.Equal("John", csv.GetField("Name"));
        Assert.Equal(25, csv.GetField<int>("Age"));
        Assert.Equal(5.10m, csv.GetField<decimal>("Height"));
        Assert.Equal(180, csv.GetField<int>("Weight"));

        Assert.True(csv.Read());
        Assert.Equal("Jane", csv.GetField("Name"));
        Assert.Equal(23, csv.GetField<int>("Age"));
        Assert.Equal(5.8m, csv.GetField<decimal>("Height"));
        Assert.Equal(140, csv.GetField<int>("Weight"));

        Assert.False(csv.Read());
    }
}