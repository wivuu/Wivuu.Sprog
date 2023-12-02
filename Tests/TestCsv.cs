namespace Wivuu.Sprog;

public class SprogCsvReader(TextReader reader) : IDisposable
{
    string[] _header;
    char[] _buffer = new char[1024];

    /// <summary>
    /// Read a single row
    /// </summary>
    public bool Read()
    {
        var read = reader.Read(_buffer, 0, _buffer.Length);

        if (read == 0)
            return false;


        return true;
    }

    public void ReadHeader()
    {
        throw new NotImplementedException();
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
        var csv = new SprogCsvReader(new StringReader("""
            Name, Age, Height, Weight
            John, 25, 5'10"", 180
            Jane, 23, 5'8"", 140
            """));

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