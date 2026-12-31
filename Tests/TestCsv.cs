using System.Globalization;
using System.Text;
using Wivuu.Sprog;
using static Wivuu.Sprog.Utilities;

namespace SprogCsvParser;

/// <summary>
/// What follows a field
/// </summary>
public enum CsvEnd { Comma, Newline, EndOfInput }

public readonly record struct CsvField(string Value, bool IsQuoted, CsvEnd End);

public static class CsvParser
{
    static bool IsBlank(char c) => c is ' ' or '\t';

    static bool IsQuote(char c) => c == '"';

    static bool IsFieldEnd(char c) => c is ',' or '\r' or '\n';

    // Not() creates a delegate, so do it once rather than for every field
    static readonly Predicate NotQuote    = Not(IsQuote);
    static readonly Predicate NotFieldEnd = Not(IsFieldEnd);

    /// <summary>
    /// Take a field and the comma or newline after it. Quoted fields follow RFC 4180:
    /// they can contain commas and newlines, and "" stands for a quote. Spaces and
    /// tabs around a field are ignored, unless they are inside its quotes.
    /// </summary>
    /// <param name="isFinal">There is no more input after this</param>
    /// <param name="field">The field</param>
    /// <param name="rest">Remaining buffer</param>
    /// <returns>False if more input is needed to tell where the field ends</returns>
    public static bool TryTakeField(this Parser input, bool isFinal, out CsvField field, out Parser rest)
    {
        field = default;

        var isQuoted = input.Skip(IsBlank).SkipIf(IsQuote, out rest);
        string value;

        if (isQuoted)
        {
            if (!TryTakeQuoted(rest, isFinal, out value, out rest))
                return false;
        }
        else
        {
            rest  = rest.Take(NotFieldEnd, out ReadOnlySpan<char> text);
            value = text.TrimEnd(" \t").ToString();
        }

        if (rest.IsEOF())
        {
            field = new(value, isQuoted, CsvEnd.EndOfInput);
            return isFinal;
        }

        if (rest.SkipIf(",", out rest))
        {
            field = new(value, isQuoted, CsvEnd.Comma);
            return true;
        }

        rest.Assert(rest.StartsWith(IsFieldEnd), "Expected a comma or the end of the line after closing quote");

        // The \n of a \r\n might not have been read yet
        if (rest.Length == 1 && rest.StartsWith('\r') && !isFinal)
            return false;

        rest  = rest.SkipOne('\r').SkipOne('\n');
        field = new(value, isQuoted, CsvEnd.Newline);
        return true;
    }

    /// <summary>
    /// Take the remainder of a quoted field, after its opening quote
    /// </summary>
    static bool TryTakeQuoted(Parser input, bool isFinal, out string value, out Parser rest)
    {
        rest = input.Take(NotQuote, out value);

        StringBuilder? builder = null;

        while (true)
        {
            if (rest.IsEOF())
            {
                rest.Assert(!isFinal, "Expected closing quote");
                return false;
            }

            rest = rest.SkipOne();

            if (!rest.StartsWith(IsQuote))
                break;

            // Keep the second quote, and the text up to the next one
            rest = rest.SkipOne().Take(NotQuote, out string text);
            (builder ??= new(value)).Append('"').Append(text);
        }

        value = builder?.ToString() ?? value;
        rest  = rest.Skip(IsBlank);
        return true;
    }
}

/// <summary>
/// Reads CSV one record at a time, without loading all of it into memory
/// </summary>
/// <param name="reader">Source, disposed along with this reader</param>
/// <param name="bufferSize">Initial size of the buffer, which grows to fit the longest field</param>
public sealed class SprogCsvReader(TextReader reader, int bufferSize = 1024) : IDisposable
{
    readonly List<string> _fields = [];

    Dictionary<string, int>? _header;
    char[] _buffer = new char[bufferSize > 0 ? bufferSize : throw new ArgumentOutOfRangeException(nameof(bufferSize))];
    int _start, _end, _line = 1;
    bool _isFinal;

    /// <summary>
    /// Fields of the current record
    /// </summary>
    public IReadOnlyList<string> Fields => _fields;

    /// <summary>
    /// Move to the next record, skipping blank lines
    /// </summary>
    /// <returns>False if there are no more records</returns>
    /// <exception cref="FormatException">The record is not valid CSV</exception>
    public bool Read()
    {
        CsvField field;

        do
        {
            _fields.Clear();

            if (_start == _end && !Fill())
                return false;

            var line = _line;

            do
            {
                field = ReadField(line);
                _fields.Add(field.Value);
            }
            while (field.End == CsvEnd.Comma);
        }
        while (_fields.Count == 1 && field.Value == "" && !field.IsQuoted);

        return true;
    }

    /// <summary>
    /// Use the current record as the names of the columns
    /// </summary>
    /// <exception cref="FormatException">Two columns have the same name</exception>
    public void ReadHeader()
    {
        if (_fields.Count == 0)
            throw new InvalidOperationException("Must call Read() before ReadHeader()");

        var header = new Dictionary<string, int>();

        foreach (var name in _fields)
            if (!header.TryAdd(name, header.Count))
                throw new FormatException($"Duplicate column '{name}'");

        _header = header;
    }

    /// <summary>
    /// Get a field of the current record by the name of its column
    /// </summary>
    /// <exception cref="KeyNotFoundException">There is no such column</exception>
    /// <exception cref="FormatException">The record is too short to have this column</exception>
    public string GetField(string column)
    {
        if (_header == null)
            throw new InvalidOperationException("Must call ReadHeader() before GetField()");

        if (_fields.Count == 0)
            throw new InvalidOperationException("There is no current record");

        if (!_header.TryGetValue(column, out var index))
            throw new KeyNotFoundException($"There is no column '{column}'");

        return index < _fields.Count
            ? _fields[index]
            : throw new FormatException($"The record has no value for column '{column}'");
    }

    /// <summary>
    /// Get a field of the current record, converted using the invariant culture
    /// </summary>
    public T GetField<T>(string column) where T : IParsable<T> =>
        T.Parse(GetField(column), CultureInfo.InvariantCulture);

    public void Dispose() => reader.Dispose();

    /// <summary>
    /// Read one field, starting it again with more input for as long as it is
    /// incomplete
    /// </summary>
    CsvField ReadField(int line)
    {
        try
        {
            while (true)
            {
                var parser = new Parser(_buffer.AsSpan(_start, _end - _start));

                if (parser.TryTakeField(_isFinal, out var field, out var rest))
                {
                    var taken = parser.Buffer[..^rest.Length];

                    _line  += taken.Count('\n');
                    _start += taken.Length;
                    return field;
                }

                Fill();
            }
        }
        catch (ParserException e)
        {
            throw new FormatException($"Record starting on line {line}: {e.Assertion}", e);
        }
    }

    /// <summary>
    /// Read more input after what is left in the buffer
    /// </summary>
    /// <returns>False if there is no more</returns>
    bool Fill()
    {
        if (_isFinal)
            return false;

        if (_start > 0)
        {
            _buffer.AsSpan(_start, _end - _start).CopyTo(_buffer);
            _end  -= _start;
            _start = 0;
        }

        if (_end == _buffer.Length)
            Array.Resize(ref _buffer, _buffer.Length * 2);

        var read = reader.Read(_buffer, _end, _buffer.Length - _end);

        _end    += read;
        _isFinal = read == 0;
        return !_isFinal;
    }
}

public class TestSprogCsvReader
{
    static List<string[]> ReadAll(string text, int bufferSize = 1024)
    {
        using var csv = new SprogCsvReader(new StringReader(text), bufferSize);
        var records   = new List<string[]>();

        while (csv.Read())
            records.Add([.. csv.Fields]);

        return records;
    }

    /// <summary>
    /// Show records unambiguously, for comparison
    /// </summary>
    static string Show(IEnumerable<string[]> records) =>
        string.Join("; ", records.Select(record => string.Join(" ", record.Select(field => $"[{field}]"))));

    static IEnumerable<string> AllStrings(string alphabet, int maxLength) =>
        Enumerable.Range(0, maxLength + 1).SelectMany(length => StringsOfLength(alphabet, length));

    static IEnumerable<string> StringsOfLength(string alphabet, int length) =>
        length == 0
        ? [""]
        : StringsOfLength(alphabet, length - 1).SelectMany(s => alphabet.Select(c => s + c));

    [Fact]
    public void TestCsv()
    {
        using var sr = new StringReader(""""
            Name, Age, Height, Weight
            John, 25, "5'10""", 180.5
            Jane, 23, "5'8""", 140
            """");
        using var csv = new SprogCsvReader(sr, bufferSize: 10);

        Assert.True(csv.Read());
        csv.ReadHeader();

        Assert.True(csv.Read());
        Assert.Equal("John", csv.GetField("Name"));
        Assert.Equal(25, csv.GetField<int>("Age"));
        Assert.Equal("5'10\"", csv.GetField("Height"));
        Assert.Equal(180.5m, csv.GetField<decimal>("Weight"));

        Assert.True(csv.Read());
        Assert.Equal("Jane", csv.GetField("Name"));
        Assert.Equal(23, csv.GetField<int>("Age"));
        Assert.Equal("5'8\"", csv.GetField("Height"));
        Assert.Equal(140m, csv.GetField<decimal>("Weight"));

        Assert.False(csv.Read());
        Assert.False(csv.Read());
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("a,b\nc,d", "[a] [b]; [c] [d]")]
    [InlineData("a,b\r\nc,d\r\n", "[a] [b]; [c] [d]")]
    [InlineData("a\rb", "[a]; [b]")]
    [InlineData(",a,", "[] [a] []")]
    [InlineData(" a b ,\t c", "[a b] [c]")]                 // Blanks around a field
    [InlineData(" \" a \" , b", "[ a ] [b]")]               // Blanks inside quotes
    [InlineData("\"a,b\",\"c\r\nd\"", "[a,b] [c\r\nd]")]    // Delimiters inside quotes
    [InlineData("\"\"\"a\"\"b\"\"\"", "[\"a\"b\"]")]        // Escaped quotes
    [InlineData("a\"b,5'8\"", "[a\"b] [5'8\"]")]            // Quotes in an unquoted field
    [InlineData("\"C:\\\",b", "[C:\\] [b]")]                // Backslash is not special
    [InlineData("a\n\n \r\nb\n\n", "[a]; [b]")]             // Blank lines
    [InlineData("a\n\"\"\nb", "[a]; []; [b]")]              // A quoted empty field is not blank
    public void TestFields(string text, string expected) =>
        Assert.Equal(expected, Show(ReadAll(text)));

    [Theory]
    [InlineData("\"a", "Record starting on line 1: Expected closing quote")]
    [InlineData("a\n\"b\nc", "Record starting on line 2: Expected closing quote")]
    [InlineData("\"a\nb\"\n\nc,\"d\"e", "Record starting on line 4: Expected a comma or the end of the line after closing quote")]
    public void TestInvalid(string text, string message) =>
        Assert.Equal(message, Assert.Throws<FormatException>(() => ReadAll(text)).Message);

    [Theory]
    [InlineData("a")]
    [InlineData("a\r")]       // \n might follow
    [InlineData("\"a")]
    [InlineData("\"a\"")]     // Another quote might follow
    [InlineData("\"a\" ")]
    public void TestFieldNeedsMoreInput(string text) =>
        Assert.False(new Parser(text).TryTakeField(isFinal: false, out _, out _));

    [Fact]
    public void TestBufferSizeDoesNotMatter()
    {
        static string Result(string text, int bufferSize)
        {
            try
            {
                return Show(ReadAll(text, bufferSize));
            }
            catch (FormatException e)
            {
                return e.Message;
            }
        }

        foreach (var text in AllStrings("a,\"\r\n ", 5))
        {
            var expected = Result(text, 1024);

            for (var bufferSize = 1; bufferSize <= 3; ++bufferSize)
                Assert.Equal(expected, Result(text, bufferSize));
        }
    }

    [Fact]
    public void TestRoundTrip()
    {
        static string Quote(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

        string[] values = [.. AllStrings("a,\"\r\n ", 3)];

        // Pair each value with a different one, two pairs to a record
        var records = values.Zip(values.Reverse(), (l, r) => new[] { l, r }).ToList();
        var text    = string.Join("\r\n", records.Select(record => string.Join(",", record.Select(Quote))));

        foreach (var bufferSize in new[] { 1, 7, 1024 })
            Assert.Equal(records, ReadAll(text, bufferSize));
    }

    [Fact]
    public void TestFieldLongerThanBuffer()
    {
        var value = new string('x', 10_000);

        Assert.Equal([[value, value]], ReadAll($"{value},\"{value}\"", bufferSize: 4));
    }

    [Fact]
    public void TestMisuse()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SprogCsvReader(new StringReader(""), 0));

        using var csv = new SprogCsvReader(new StringReader("a,b\n1\nx,y"));

        Assert.Throws<InvalidOperationException>(csv.ReadHeader);
        Assert.True(csv.Read());
        Assert.Throws<InvalidOperationException>(() => csv.GetField("a"));
        csv.ReadHeader();

        Assert.True(csv.Read());
        Assert.Equal(1, csv.GetField<int>("a"));
        Assert.Throws<FormatException>(() => csv.GetField("b"));
        Assert.Throws<KeyNotFoundException>(() => csv.GetField("c"));

        Assert.True(csv.Read());
        Assert.Throws<FormatException>(() => csv.GetField<int>("a"));

        Assert.False(csv.Read());
        Assert.Throws<InvalidOperationException>(() => csv.GetField("a"));

        using var duplicate = new SprogCsvReader(new StringReader("a,a"));
        Assert.True(duplicate.Read());
        Assert.Throws<FormatException>(duplicate.ReadHeader);
    }
}
