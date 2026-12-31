namespace Wivuu.Sprog;

public class TestParserError
{
    [Theory]
    [InlineData("ab\ncd", 0, 1, 1)]
    [InlineData("ab\ncd", 2, 1, 3)] // At the newline
    [InlineData("ab\ncd", 3, 2, 1)] // First character of a line
    [InlineData("ab\ncd", 4, 2, 2)]
    [InlineData("ab\ncd", 5, 2, 3)] // End of input
    [InlineData("ab\n", 3, 2, 1)]   // End of input, after a trailing newline
    [InlineData("\n\nx", 1, 2, 1)]  // Empty line
    [InlineData("\n\nx", 2, 3, 1)]
    [InlineData("a\r\nb", 3, 2, 1)]
    [InlineData("", 0, 1, 1)]
    public void TestLineAndColumn(string text, int index, int line, int col)
    {
        var error = new ParserError(text.Length - index, "expected")
            .CalculateLineAndCol(text);

        Assert.Equal((line, col), error.LineAndColumn);
    }

    [Theory]
    [InlineData("ab\ncd", 7, 1, -1)] // More remaining than the text has
    [InlineData("", 1, 1, 0)]
    [InlineData("ab\ncd", -2, 2, 5)] // Two past the end
    public void TestInvalidRemaining(string text, int remaining, int line, int col)
    {
        var error = new ParserError(remaining, "expected")
            .CalculateLineAndCol(text);

        Assert.Equal((line, col), error.LineAndColumn);
    }

    [Fact]
    public void TestToString()
    {
        var error = new ParserError(1, "Expected end tag");

        Assert.Equal("Expected end tag", error.ToString());
        Assert.Equal("(2, 1) Expected end tag", error.CalculateLineAndCol("a\nb").ToString());
    }
}
