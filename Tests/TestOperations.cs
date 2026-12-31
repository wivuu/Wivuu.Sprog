namespace Wivuu.Sprog;

/// <summary>
/// Runs operations on every short input and compares them with the behavior
/// proved in proofs/, which is about a model of this code
/// </summary>
public class TestOperations
{
    static readonly string[] Inputs   = [.. AllStrings("abc", 5)];
    static readonly string[] Literals = [.. AllStrings("abc", 3)];

    static IEnumerable<string> AllStrings(string alphabet, int maxLength)
    {
        IEnumerable<string> current = [""];

        for (var length = 0; length <= maxLength; ++length)
        {
            foreach (var value in current)
                yield return value;

            current = [.. current.SelectMany(value => alphabet.Select(c => value + c))];
        }
    }

    static bool IsA(char c) => c == 'a';

    [Fact]
    public void TestSingleCharacter()
    {
        foreach (var input in Inputs)
        {
            var parser  = new Parser(input);
            var matches = input is ['a', ..];
            var skipped = matches ? input[1..] : input;

            Assert.Equal(input.Length == 0, parser.IsEOF());
            Assert.Equal(input, parser.Peek(out char peeked).ToString());
            Assert.Equal(input.FirstOrDefault(), peeked);

            Assert.Equal(input.Length > 0 ? input[1..] : "", parser.Take(out char taken).ToString());
            Assert.Equal(input.FirstOrDefault(), taken);

            Assert.Equal(matches, parser.StartsWith('a'));
            Assert.Equal(matches, parser.StartsWith(IsA));

            Assert.Equal(skipped, parser.SkipOne('a').ToString());
            Assert.Equal(skipped, parser.SkipOne(IsA).ToString());

            Assert.Equal(skipped, parser.Skip('a', out var didSkip).ToString());
            Assert.Equal(matches, didSkip);

            Assert.Equal(matches, parser.SkipIf(IsA, out var rest));
            Assert.Equal(skipped, rest.ToString());
        }
    }

    [Fact]
    public void TestLiteral()
    {
        foreach (var input in Inputs)
        foreach (var literal in Literals)
        {
            var parser  = new Parser(input);
            var matches = input.StartsWith(literal, StringComparison.Ordinal);
            var skipped = matches ? input[literal.Length..] : input;

            Assert.Equal(matches, parser.StartsWith(literal));
            Assert.Equal(skipped, parser.Skip(literal).ToString());

            Assert.Equal(skipped, parser.Skip(literal, out var didSkip).ToString());
            Assert.Equal(matches, didSkip);

            Assert.Equal(matches, parser.SkipIf(literal, out var rest));
            Assert.Equal(skipped, rest.ToString());
        }
    }

    [Fact]
    public void TestWhile()
    {
        foreach (var input in Inputs)
        {
            var parser = new Parser(input);
            var rest   = input.TrimStart('a');
            var match  = input[..^rest.Length];

            Assert.Equal(rest, parser.Take(IsA, out string taken).ToString());
            Assert.Equal(match, taken);
            Assert.Equal(rest, parser.Skip(IsA).ToString());

            var index = input.IndexOf('c');
            Assert.Equal(index < 0 ? "" : input[index..], parser.SkipUntil('c').ToString());
        }
    }

    [Fact]
    public void TestPeekLength()
    {
        foreach (var input in Inputs)
        for (var length = 0; length <= input.Length + 1; ++length)
        {
            Assert.Equal(input, new Parser(input).Peek(length, out string? match).ToString());
            Assert.Equal(length <= input.Length ? input[..length] : null, match);
        }
    }

    [Fact]
    public void TestPeekNegativeLength()
    {
        foreach (var input in Inputs)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new Parser(input).Peek(-1, out string? _); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new Parser(input).Peek(-1, out ReadOnlySpan<char> _); });
        }
    }

    [Fact]
    public void TestPredicateIsCalledOncePerCharacterInOrder()
    {
        foreach (var input in Inputs)
        {
            var calls = "";

            new Parser(input).Skip(c => { calls += c; return c == 'a'; });

            var matched = input.Length - input.TrimStart('a').Length;
            Assert.Equal(input[..Math.Min(matched + 1, input.Length)], calls);
        }
    }

    [Fact]
    public void TestWords()
    {
        static bool isSpace(char c) => c == 'c';

        foreach (var input in Inputs)
        {
            var rest = new Parser(input).TakeMany(
                (ref Parser rest) => rest
                    .Skip(isSpace)
                    .Take(Utilities.Not(isSpace), out string word)
                    .Rest(out rest)
                    .Return((word.Length > 0, word)),
                out var words
            );

            Assert.True(rest.IsEOF());
            Assert.Equal(input.Split('c', StringSplitOptions.RemoveEmptyEntries), words);
        }
    }

    [Fact]
    public void TestTakeManyKeepsInputConsumedByFailure()
    {
        // Consumes a character even when it fails
        static (bool, char) TakeA(ref Parser input)
        {
            input = input.Take(out char c);
            return (c == 'a', c);
        }

        foreach (var input in Inputs)
        {
            var rest  = input.TrimStart('a');
            var count = input.Length - rest.Length;

            var remaining = new Parser(input).TakeMany<char>(TakeA, out var items);

            Assert.Equal(new string('a', count), string.Concat(items));
            Assert.Equal(rest.Length > 0 ? rest[1..] : "", remaining.ToString());
        }
    }

    [Fact]
    public void TestConcatAll()
    {
        foreach (var input in Inputs)
        {
            Assert.Equal(input + "!", input.AsSpan().Concat('!'));
            Assert.Equal("!" + input, '!'.Concat(input.AsSpan()));

            foreach (var literal in Literals)
                Assert.Equal(input + literal, input.AsSpan().Concat(literal.AsSpan()));
        }
    }

    [Fact]
    public void TestAssert()
    {
        foreach (var input in Inputs)
        {
            Assert.Equal(input, new Parser(input).Assert(true, "message").ToString());
            Assert.Equal(input, new Parser(input).Assert("").ToString());

            var fromBool    = Assert.Throws<ParserException>(() => { new Parser(input).Assert(false, "message"); });
            var fromMessage = Assert.Throws<ParserException>(() => { new Parser(input).Assert("message"); });
            var fromFail    = new Parser(input).Fail("message");

            foreach (var error in new[] { fromBool, fromMessage, fromFail })
            {
                Assert.Equal("message", error.Assertion);
                Assert.Equal(input.Length, error.Remaining);
            }
        }
    }
}
