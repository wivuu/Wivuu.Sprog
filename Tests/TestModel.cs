using System.Buffers;
using System.Numerics;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;
using static Custard;

namespace Wivuu.Sprog;

using Buffer = FSharpList<ushort>;

/// <summary>
/// Runs the C# next to the code that proofs/generate.sh generates from its F*
/// model, and compares the results. Covers every string over a small alphabet, and
/// every predicate on that alphabet.
/// </summary>
public class TestModel
{
    // Two ordinary characters, and the two that the code or its results treat
    // specially: newline, and default(char)
    const string Alphabet = "ab\n\0";

    static readonly string[] Inputs   = [.. AllStrings(5)];
    static readonly string[] Literals = [.. AllStrings(3)];

    static readonly Predicate[] Predicates =
    [
        .. Enumerable
            .Range(0, 1 << Alphabet.Length)
            .Select(set => new Predicate(c => (set >> Alphabet.IndexOf(c) & 1) == 1))
    ];

    static IEnumerable<string> AllStrings(int maxLength) =>
        Enumerable.Range(0, maxLength + 1).SelectMany(StringsOfLength);

    static IEnumerable<string> StringsOfLength(int length) =>
        length == 0
        ? [""]
        : StringsOfLength(length - 1).SelectMany(s => Alphabet.Select(c => s + c));

    #region Conversions

    static Buffer ToModel(string value) =>
        ListModule.OfSeq(value.Select(c => (ushort)c));

    static FSharpFunc<ushort, bool> ToModel(Predicate predicate) =>
        FuncConvert.FromFunc((ushort c) => predicate((char)c));

    static string FromModel(Buffer value) =>
        string.Concat(value.Select(c => (char)c));

    static (string, string) FromModel(Tuple<Buffer, Buffer> value) =>
        (FromModel(value.Item1), FromModel(value.Item2));

    static (bool, string) FromModel(Tuple<bool, Buffer> value) =>
        (value.Item1, FromModel(value.Item2));

    static (char, string) FromModel(Tuple<ushort, Buffer> value) =>
        ((char)value.Item1, FromModel(value.Item2));

    static string FromModel(sprog_Parser_outcome value) => value switch
    {
        sprog_Parser_outcome.Sprog_Parser_Continues c => $"continues {FromModel(c.Item)}",
        sprog_Parser_outcome.Sprog_Parser_Throws t    => $"throws {t.Item}",
        _ => throw new InvalidOperationException()
    };

    delegate Parser Operation();

    static string Outcome(Operation operation)
    {
        try
        {
            return $"continues {operation().ToString()}";
        }
        catch (ParserException e)
        {
            return $"throws {e.Remaining}";
        }
    }

    #endregion

    [Fact]
    public void TestInput()
    {
        foreach (var input in Inputs)
        {
            var parser = new Parser(input);
            var model  = ToModel(input);

            Assert.Equal(sprog_Parser_is_eof(model), parser.IsEOF());
            Assert.Equal(FromModel(sprog_Parser_skip_one(model)), parser.SkipOne().ToString());

            var rest = parser.Take(out char match);
            Assert.Equal(FromModel(sprog_Parser_take_one(model)), (match, rest.ToString()));

            rest = parser.Peek(out match);
            Assert.Equal((char)sprog_Parser_peek_one(model), match);
            Assert.Equal(input, rest.ToString());

            Assert.Equal(FromModel(sprog_Parser_fail(model)), $"throws {parser.Fail("").Remaining}");

            foreach (var assertion in new[] { true, false })
                Assert.Equal(
                    FromModel(sprog_Parser_assert_that(assertion, model)),
                    Outcome(() => new Parser(input).Assert(assertion, "message")));
        }
    }

    [Fact]
    public void TestCharacter()
    {
        foreach (var input in Inputs)
        foreach (var c in Alphabet)
        {
            var parser = new Parser(input);
            var model  = ToModel(input);
            var equals = ToModel(x => x == c);

            Assert.Equal(sprog_Parser_starts_with_if(equals, model), parser.StartsWith(c));
            Assert.Equal(FromModel(sprog_Parser_skip_one_if(equals, model)), parser.SkipOne(c).ToString());
            var rest = parser.Skip(c, out var skipped);
            Assert.Equal(FromModel(sprog_Parser_skip_char_out(c, model)), (skipped, rest.ToString()));

            Assert.Equal(FromModel(sprog_Concat_concat_span_char(model, c)), input.AsSpan().Concat(c));
            Assert.Equal(FromModel(sprog_Concat_concat_char_span(c, model)), c.Concat(input.AsSpan()));
        }
    }

    [Fact]
    public void TestPredicate()
    {
        foreach (var input in Inputs)
        foreach (var predicate in Predicates)
        {
            var parser = new Parser(input);
            var model  = ToModel(input);
            var modelPredicate = ToModel(predicate);

            Assert.Equal(sprog_Parser_starts_with_if(modelPredicate, model), parser.StartsWith(predicate));
            Assert.Equal(FromModel(sprog_Parser_skip_one_if(modelPredicate, model)), parser.SkipOne(predicate).ToString());
            Assert.Equal(FromModel(sprog_Parser_skip_while(modelPredicate, model)), parser.Skip(predicate).ToString());

            var skipped = parser.SkipIf(predicate, out var rest);
            Assert.Equal(FromModel(sprog_Parser_skip_if(modelPredicate, model)), (skipped, rest.ToString()));

            rest = parser.Take(predicate, out char match);
            Assert.Equal(FromModel(sprog_Parser_take_if(modelPredicate, model)), (match, rest.ToString()));

            var (modelMatch, modelRest) = sprog_Parser_take_while(modelPredicate, model);
            rest = parser.Take(predicate, out string matches);
            Assert.Equal((FromModel(modelMatch), FromModel(modelRest)), (matches, rest.ToString()));
            rest = parser.Take(predicate, out ReadOnlySpan<char> span);
            Assert.Equal((FromModel(modelMatch), FromModel(modelRest)), (span.ToString(), rest.ToString()));
        }
    }

    static void CompareUntil(string input, char c)
    {
        var parser   = new Parser(input);
        var model    = ToModel(input);
        var expected = FromModel(sprog_Parser_take_until(ToModel(x => x == c), model));

        var rest = parser.TakeUntil(c, out string match);
        Assert.Equal(expected, (match, rest.ToString()));
        rest = parser.TakeUntil(c, out ReadOnlySpan<char> span);
        Assert.Equal(expected, (span.ToString(), rest.ToString()));

        Assert.Equal(FromModel(sprog_Parser_skip_until(c, model)), parser.SkipUntil(c).ToString());
    }

    static void CompareUntil(string input, string set)
    {
        var parser   = new Parser(input);
        var model    = ToModel(input);
        var values   = SearchValues.Create(set);
        var isInSet  = ToModel(set.Contains);
        var expected = FromModel(sprog_Parser_take_until(isInSet, model));

        var rest = parser.TakeUntil(values, out string match);
        Assert.Equal(expected, (match, rest.ToString()));
        rest = parser.TakeUntil(values, out ReadOnlySpan<char> span);
        Assert.Equal(expected, (span.ToString(), rest.ToString()));

        Assert.Equal(FromModel(sprog_Parser_skip_until_any(isInSet, model)), parser.SkipUntil(values).ToString());
    }

    static void CompareWhile(string input, string set)
    {
        var parser   = new Parser(input);
        var model    = ToModel(input);
        var values   = SearchValues.Create(set);
        var isInSet  = ToModel(set.Contains);
        var expected = FromModel(sprog_Parser_take_while_in(isInSet, model));

        var rest = parser.Take(values, out string match);
        Assert.Equal(expected, (match, rest.ToString()));
        rest = parser.Take(values, out ReadOnlySpan<char> span);
        Assert.Equal(expected, (span.ToString(), rest.ToString()));

        Assert.Equal(FromModel(sprog_Parser_skip_while_in(isInSet, model)), parser.Skip(values).ToString());
    }

    static void CompareWhiteSpace(string input) =>
        Assert.Equal(
            FromModel(sprog_Parser_skip_white_space(ToModel(input))),
            new Parser(input).SkipWhiteSpace().ToString());

    [Fact]
    public void TestSets()
    {
        string[] sets = [.. Predicates.Select(p => string.Concat(Alphabet.Where(c => p(c))))];

        foreach (var input in Inputs)
        {
            foreach (var c in Alphabet)
                CompareUntil(input, c);

            foreach (var set in sets)
            {
                CompareUntil(input, set);
                CompareWhile(input, set);
            }

            CompareWhiteSpace(input);
        }
    }

    /// <summary>
    /// The search is vectorized, so it treats long inputs differently
    /// </summary>
    [Fact]
    public void TestSetsLongInput()
    {
        for (var length = 0; length <= 70; ++length)
        for (var position = 0; position <= length; ++position)
        {
            // The second 'b' must not be found instead of the first
            var input = new string('a', position) + "b" + new string('a', length - position) + "b";

            CompareUntil(input, 'b');
            CompareUntil(input, "b\n");
            CompareUntil(input, "\n\u3042");   // Not found, and not ASCII

            CompareWhile(input, "a");
            CompareWhile(input, "a\u3042");
            CompareWhile(input, "ab");         // All of it

            CompareWhiteSpace(input.Replace('a', ' '));
        }
    }

    [Fact]
    public void TestWhiteSpace()
    {
        for (int c = char.MinValue; c <= char.MaxValue; ++c)
        {
            Assert.Equal(sprog_Parser_is_white_space((ushort)c), char.IsWhiteSpace((char)c));
            CompareWhiteSpace($"{(char)c} {(char)c}a ");
        }
    }

    [Fact]
    public void TestCombinedPredicates()
    {
        foreach (var left in Predicates)
        foreach (var c in Alphabet)
        {
            Assert.Equal(sprog_Parser_not_(ToModel(left), c), Utilities.Not(left)(c));

            foreach (var right in Predicates)
                Assert.Equal(
                    sprog_Parser_or_(ToModel(left), ToModel(right), c),
                    Utilities.Or(left, right)(c));
        }
    }

    [Fact]
    public void TestStatefulPredicate()
    {
        // Matches at most two characters, up to a newline, and counts the calls
        static (bool, int) next(int calls, char c) => (calls < 2 && c != '\n', calls + 1);

        var modelPredicate = FuncConvert.FromFunc((int calls, ushort c) => next(calls, (char)c).ToTuple());

        foreach (var input in Inputs)
        {
            var calls = 0;
            var rest  = new Parser(input).Skip(c =>
            {
                (var matches, calls) = next(calls, c);
                return matches;
            });

            var (length, modelCalls) = sprog_Parser_match_while_stateful(modelPredicate, 0, ToModel(input), 0, 0);
            Assert.Equal(((int)length, modelCalls), (input.Length - rest.Length, calls));
        }
    }

    [Fact]
    public void TestLiteral()
    {
        foreach (var input in Inputs)
        foreach (var literal in Literals)
        {
            var parser = new Parser(input);
            var model  = ToModel(input);
            var modelLiteral = ToModel(literal);

            Assert.Equal(sprog_Parser_starts_with_span(modelLiteral, model), parser.StartsWith(literal));
            Assert.Equal(FromModel(sprog_Parser_skip_span(modelLiteral, model)), parser.Skip(literal).ToString());

            var rest = parser.Skip(literal, out var skipped);
            Assert.Equal(FromModel(sprog_Parser_skip_span_out(modelLiteral, model)), (skipped, rest.ToString()));

            skipped = parser.SkipIf(literal, out rest);
            Assert.Equal(FromModel(sprog_Parser_skip_if_span(modelLiteral, model)), (skipped, rest.ToString()));
        }

        foreach (var input in Literals)
        foreach (var message in Literals)
            Assert.Equal(
                FromModel(sprog_Parser_assert_message(ToModel(message), ToModel(input))),
                Outcome(() => new Parser(input).Assert(message)));
    }

    [Fact]
    public void TestPeekLength()
    {
        foreach (var input in Inputs)
        for (var length = -2; length <= input.Length + 2; ++length)
        {
            var model = sprog_Parser_peek(length, ToModel(input));

            if (model.IsSprog_Parser_OutOfRange)
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => { new Parser(input).Peek(length, out string? _); });
                Assert.Throws<ArgumentOutOfRangeException>(() => { new Parser(input).Peek(length, out ReadOnlySpan<char> _); });
                continue;
            }

            var expected = model is sprog_Parser_peeked.Sprog_Parser_Match m ? FromModel(m.Item) : null;

            Assert.Equal(input, new Parser(input).Peek(length, out string? match).ToString());
            Assert.Equal(expected, match);
            Assert.Equal(input, new Parser(input).Peek(length, out ReadOnlySpan<char> span).ToString());
            Assert.Equal(expected ?? "", span.ToString());
        }
    }

    [Fact]
    public void TestTakeMany()
    {
        foreach (var input in Inputs)
        foreach (var predicate in Predicates)
        {
            // Consumes a character even when it fails
            (bool, char) condition(ref Parser rest)
            {
                var hasInput = !rest.IsEOF();
                rest = rest.Take(out char c);
                return (hasInput && predicate(c), c);
            }

            var modelCondition = FuncConvert.FromFunc((Buffer b) =>
            {
                var (c, rest) = sprog_Parser_take_one(b);
                return Tuple.Create(!sprog_Parser_is_eof(b) && predicate((char)c), c, rest);
            });

            var (modelItems, modelRest) = sprog_Parser_take_many(modelCondition, ToModel(input));
            var actualRest = new Parser(input).TakeMany<char>(condition, out var items);

            Assert.Equal((FromModel(modelItems), FromModel(modelRest)), (string.Concat(items), actualRest.ToString()));
        }
    }

    [Fact]
    public void TestWords()
    {
        foreach (var input in Inputs)
        foreach (var space in Predicates)
        {
            var actualRest = new Parser(input).TakeMany(
                (ref Parser rest) => rest
                    .Skip(space)
                    .Take(Utilities.Not(space), out string word)
                    .Rest(out rest)
                    .Return((word.Length > 0, word)),
                out var words
            );

            var (modelWords, modelRest) = sprog_Words_words(ToModel(space), ToModel(input));

            Assert.Equal(modelWords.Select(FromModel), words);
            Assert.Equal(FromModel(modelRest), actualRest.ToString());
        }
    }

    [Fact]
    public void TestLineAndColumn()
    {
        foreach (var input in Inputs)
        for (var remaining = -2; remaining <= input.Length + 2; ++remaining)
        {
            var (line, col) = sprog_Position_calculate_line_and_col(ToModel(input), remaining);
            var error = new ParserError(remaining, "expected").CalculateLineAndCol(input);

            Assert.Equal(((int)line, (int)col), error.LineAndColumn);
        }
    }
}
