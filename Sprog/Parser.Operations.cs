using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Wivuu.Sprog;

public partial struct Parser
{
    #region MatchWhile

    /// <summary>
    /// Iterate through input until the predicate returns false
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <returns>Index match end</returns>
    int MatchWhile(Predicate predicate)
    {
        var buffer = Buffer;
        var len    = buffer.Length;

        var i = 0;
        while (i < len && predicate(buffer[i]))
            ++i;

        return i;
    }

    /// <summary>
    /// Iterate through input until a character is not in the set
    /// </summary>
    /// <param name="values">Characters to match</param>
    /// <returns>Index match end</returns>
    int MatchWhile(SearchValues<char> values)
    {
        var i = Buffer.IndexOfAnyExcept(values);

        return i < 0 ? Buffer.Length : i;
    }

    #endregion

    #region MatchUntil

    /// <summary>
    /// Find the first occurrence of a character
    /// </summary>
    /// <param name="value">Character to find</param>
    /// <returns>Index of the character, or the end of input if there is none</returns>
    int MatchUntil(char value)
    {
        var i = Buffer.IndexOf(value);

        return i < 0 ? Buffer.Length : i;
    }

    /// <summary>
    /// Find the first occurrence of any of a set of characters
    /// </summary>
    /// <param name="values">Characters to find</param>
    /// <returns>Index of the character, or the end of input if there is none</returns>
    int MatchUntil(SearchValues<char> values)
    {
        var i = Buffer.IndexOfAny(values);

        return i < 0 ? Buffer.Length : i;
    }

    #endregion

    #region Take

    /// <summary>
    /// Take one character
    /// </summary>
    /// <param name="match">Matching character</param>
    /// <returns>Remainder of input</returns>
    public Parser Take(out char match)
    {
        var buffer = Buffer;
        if (buffer.Length > 0)
        {
            match = buffer[0];
            return buffer[1..];
        }
        else
        {
            match = default;
            return buffer;
        }
    }

    /// <summary>
    /// Take one character, if matching
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <param name="match">Matching character</param>
    /// <returns>Remainder of input</returns>
    public Parser Take(Predicate predicate, out char match)
    {
        var buffer = Buffer;
        if (buffer.Length > 0 && predicate(buffer[0]))
        {
            match = buffer[0];
            return buffer[1..];
        }
        else
        {
            match = default;
            return buffer;
        }
    }

    /// <summary>
    /// Take multiple characters, while matching
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <param name="match">Matching characters</param>
    /// <returns>Remainder of input</returns>
    public Parser Take(Predicate predicate, out ReadOnlySpan<char> match)
    {
        var i = MatchWhile(predicate);
        match = Buffer[..i];

        return Buffer[i..];
    }

    /// <summary>
    /// Take multiple characters, while matching
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <param name="match">Matching characters</param>
    /// <returns>Remainder of input</returns>
    public Parser Take(Predicate predicate, out string match)
    {
        var i = MatchWhile(predicate);
        match = Buffer[..i].ToString();

        return Buffer[i..];
    }

    /// <summary>
    /// Take multiple characters, while they are in a set. Faster than the equivalent
    /// <c>Take(predicate)</c>
    /// </summary>
    /// <param name="values">Characters to take. Create this once, and reuse it</param>
    /// <param name="match">Matching characters</param>
    /// <returns>Remainder of input</returns>
    public Parser Take(SearchValues<char> values, out ReadOnlySpan<char> match)
    {
        var i = MatchWhile(values);
        match = Buffer[..i];

        return Buffer[i..];
    }

    /// <summary>
    /// Take multiple characters, while they are in a set. Faster than the equivalent
    /// <c>Take(predicate)</c>
    /// </summary>
    /// <param name="values">Characters to take. Create this once, and reuse it</param>
    /// <param name="match">Matching characters</param>
    /// <returns>Remainder of input</returns>
    public Parser Take(SearchValues<char> values, out string match)
    {
        var i = MatchWhile(values);
        match = Buffer[..i].ToString();

        return Buffer[i..];
    }

    #endregion

    #region TakeUntil

    /// <summary>
    /// Take everything before the first occurrence of a character, or all of the
    /// input if there is none. Faster than the equivalent <c>Take(predicate)</c>
    /// </summary>
    /// <param name="value">Character to stop at, which is not taken</param>
    /// <param name="match">Characters before it</param>
    /// <returns>Remainder of input</returns>
    public Parser TakeUntil(char value, out ReadOnlySpan<char> match)
    {
        var i = MatchUntil(value);
        match = Buffer[..i];

        return Buffer[i..];
    }

    /// <summary>
    /// Take everything before the first occurrence of a character, or all of the
    /// input if there is none. Faster than the equivalent <c>Take(predicate)</c>
    /// </summary>
    /// <param name="value">Character to stop at, which is not taken</param>
    /// <param name="match">Characters before it</param>
    /// <returns>Remainder of input</returns>
    public Parser TakeUntil(char value, out string match)
    {
        var i = MatchUntil(value);
        match = Buffer[..i].ToString();

        return Buffer[i..];
    }

    /// <summary>
    /// Take everything before the first occurrence of any of a set of characters, or
    /// all of the input if there is none. Faster than the equivalent
    /// <c>Take(predicate)</c>
    /// </summary>
    /// <param name="values">Characters to stop at, which are not taken. Create this
    /// once, and reuse it</param>
    /// <param name="match">Characters before them</param>
    /// <returns>Remainder of input</returns>
    public Parser TakeUntil(SearchValues<char> values, out ReadOnlySpan<char> match)
    {
        var i = MatchUntil(values);
        match = Buffer[..i];

        return Buffer[i..];
    }

    /// <summary>
    /// Take everything before the first occurrence of any of a set of characters, or
    /// all of the input if there is none. Faster than the equivalent
    /// <c>Take(predicate)</c>
    /// </summary>
    /// <param name="values">Characters to stop at, which are not taken. Create this
    /// once, and reuse it</param>
    /// <param name="match">Characters before them</param>
    /// <returns>Remainder of input</returns>
    public Parser TakeUntil(SearchValues<char> values, out string match)
    {
        var i = MatchUntil(values);
        match = Buffer[..i].ToString();

        return Buffer[i..];
    }

    #endregion

    #region TakeWhile

    /// <summary>
    /// Take multiple items, while matching
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <param name="match">Matching items</param>
    /// <returns>Remainder of input</returns>
    public Parser TakeMany<T>(TakeManyCondition<T> predicate, out List<T> match)
    {
        var input = this;
        match     = [];

        do
        {
            var (success, value) = predicate(ref input);

            if (success)
                match.Add(value);
            else
                break;
        }
        while (true);

        return input;
    }

    #endregion

    #region Peek

    /// <summary>
    /// Peek multiple characters
    /// </summary>
    /// <param name="length">Input test</param>
    /// <param name="match">Matching span</param>
    /// <returns>True if enough characters to match; otherwise false</returns>
    public Parser Peek(int length, out ReadOnlySpan<char> match)
    {
        match = Buffer.Length < length
            ? default
            : Buffer[..length];

        return this;
    }

    /// <summary>
    /// Peek multiple characters
    /// </summary>
    /// <param name="length">Input test</param>
    /// <param name="match">Matching string</param>
    /// <returns>True if enough characters to match; otherwise false</returns>
    public Parser Peek(int length, out string? match)
    {
        match = Buffer.Length < length
            ? default
            : Buffer[..length].ToString();

        return this;
    }

    /// <summary>
    /// Peek single character
    /// </summary>
    /// <param name="match">Matching character</param>
    /// <returns>True if enough characters to match; otherwise false</returns>
    public Parser Peek(out char match)
    {
        match = Buffer.Length == 0
            ? default
            : Buffer[0];

        return this;
    }

    #endregion

    #region Skip

    /// <summary>
    /// Skip one character
    /// </summary>
    /// <returns>Remainder of input</returns>
    public Parser SkipOne() =>
        Buffer.Length > 0
        ? Buffer[1..]
        : this;

    /// <summary>
    /// Skip one character if predicate is true
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <returns>Remainder of input</returns>
    public Parser SkipOne(char predicate) =>
        Buffer.Length > 0 && Buffer[0] == predicate
        ? Buffer[1..]
        : this;

    /// <summary>
    /// Skip one character if predicate is true
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <returns>Remainder of input</returns>
    public Parser SkipOne(Predicate predicate) =>
        Buffer.Length > 0 && predicate(Buffer[0])
        ? Buffer[1..]
        : this;

    /// <summary>
    /// Test if the input starts with the input value before skipping
    /// </summary>
    /// <param name="value">Input pattern</param>
    /// <param name="skipped">Input was skipped</param>
    /// <returns>True if the input matches the pattern</returns>
    public Parser Skip(ReadOnlySpan<char> value, out bool skipped) =>
        (skipped = StartsWith(value))
        ? Skip(value)
        : this;

    /// <summary>
    /// Test if the input starts with the input value before skipping
    /// </summary>
    /// <param name="value">Input pattern</param>
    /// <param name="skipped">Input was skipped</param>
    /// <>True if the input matches the pattern</returns>
    public Parser Skip(char value, out bool skipped) =>
        (skipped = StartsWith(value))
        ? SkipOne()
        : this;

    /// <summary>
    /// Skip while predicate is true
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <returns>Remainder of input</returns>
    public Parser Skip(Predicate predicate) =>
        Buffer[MatchWhile(predicate)..];

    /// <summary>
    /// Skip while characters are in a set. Faster than the equivalent
    /// <c>Skip(predicate)</c>
    /// </summary>
    /// <param name="values">Characters to skip. Create this once, and reuse it</param>
    /// <returns>Remainder of input</returns>
    public Parser Skip(SearchValues<char> values) =>
        Buffer[MatchWhile(values)..];

    /// <summary>
    /// Skip all leading whitespace. Faster than the equivalent
    /// <c>Skip(char.IsWhiteSpace)</c>
    /// </summary>
    /// <returns>Remainder of input</returns>
    public Parser SkipWhiteSpace() =>
        Buffer.TrimStart();

    /// <summary>
    /// Skip the input value, if the input starts with it
    /// </summary>
    /// <param name="predicate">Input pattern</param>
    /// <returns>Remainder of input</returns>
    public Parser Skip(ReadOnlySpan<char> predicate) =>
        Buffer.StartsWith(predicate)
        ? Buffer[predicate.Length..]
        : this;

    /// <summary>
    /// Skip until predicate is matched
    /// </summary>
    /// <param name="predicate">Input test</param>
    /// <returns>Remainder of input</returns>
    public Parser SkipUntil(char predicate) =>
        Buffer[MatchUntil(predicate)..];

    /// <summary>
    /// Skip until any of a set of characters is matched
    /// </summary>
    /// <param name="values">Characters to stop at. Create this once, and reuse
    /// it</param>
    /// <returns>Remainder of input</returns>
    public Parser SkipUntil(SearchValues<char> values) =>
        Buffer[MatchUntil(values)..];

    /// <summary>
    /// Skip if the predicate is matched, returning true if skipped
    /// </summary>
    /// <param name="value">Input pattern</param>
    /// <param name="rest">Remaining buffer</param>
    /// <returns>True if the input matches the pattern</returns>
    public bool SkipIf(Predicate predicate, out Parser rest)
    {
        var buffer = Buffer;
        if (buffer.Length > 0 && predicate(buffer[0]))
        {
            rest = buffer[1..];
            return true;
        }
        else
        {
            rest = buffer;
            return false;
        }
    }

    /// <summary>
    /// Skip if the predicate is matched, returning true if skipped
    /// </summary>
    /// <param name="predicate">Input pattern</param>
    /// <param name="rest">Remaining buffer</param>
    /// <returns>True if the input matches the pattern</returns>
    public bool SkipIf(ReadOnlySpan<char> predicate, out Parser rest)
    {
        var buffer = Buffer;
        if (buffer.StartsWith(predicate))
        {
            rest = buffer[predicate.Length..];
            return true;
        }
        else
        {
            rest = buffer;
            return false;
        }
    }

    #endregion

    #region Let

    /// <summary>
    /// Assign and return remaining buffer
    /// </summary>
    /// <param name="id">Assignments</param>
    /// <returns>Remaining buffer</returns>
    public Parser Let(ReadOnlySpan<char> id) =>
        this;

    /// <summary>
    /// Assign and return remaining buffer
    /// </summary>
    /// <param name="id">Assignments</param>
    /// <returns>Remaining buffer</returns>
    public Parser Let(string id) =>
        this;

    /// <summary>
    /// Assign and return remaining buffer
    /// </summary>
    /// <param name="id">Assignments</param>
    /// <returns>Remaining buffer</returns>
    public Parser Let(Parser id) =>
        id;

    /// <summary>
    /// Assign and return remaining buffer
    /// </summary>
    /// <param name="id">Assignments</param>
    /// <returns>Remaining buffer</returns>
    public Parser Let<T>(T id) =>
        this;

    #endregion

    #region Declare

    /// <summary>
    /// Assign and return remaining buffer
    /// </summary>
    /// <param name="output">Newly declared output</param>
    /// <param name="input">Input</param>
    /// <returns>Remaining buffer</returns>
    public Parser Declare(out string output, string input)
    {
        output = input;
        return this;
    }

    /// <summary>
    /// Assign and return remaining buffer
    /// </summary>
    /// <param name="output">Newly declared output</param>
    /// <param name="input">Input</param>
    /// <returns>Remaining buffer</returns>
    public Parser Declare(out char output, char input)
    {
        output = input;
        return this;
    }

    /// <summary>
    /// Assign and return remaining buffer
    /// </summary>
    /// <param name="output">Newly declared output</param>
    /// <param name="input">Input</param>
    /// <returns>Remaining buffer</returns>
    public Parser Declare<T>(out T output, T input)
    {
        output = input;
        return this;
    }

    #endregion

    #region Rest

    /// <summary>
    /// Return remaining buffer as 'out'
    /// </summary>
    /// <param name="rest">Remaining buffer</param>
    /// <returns>Remaining buffer</returns>
    public Parser Rest(out Parser rest) =>
        rest = this;

    #endregion

    #region If

    /// <summary>
    /// Return true if condition is true, or false if condition is false
    /// </summary>
    /// <returns>True or false</returns>
    public bool If(bool condition) =>
        condition;

    /// <summary>
    /// Return true if condition is true, or false if condition is false
    /// </summary>
    /// <param name="rest">Remaining buffer</param>
    /// <returns>True or false</returns>
    public bool If(bool condition, out Parser rest)
    {
        rest = this;
        return condition;
    }

    #endregion

    #region Assert

    /// <summary>
    /// Create an assertion
    /// </summary>
    /// <returns>Parser</returns>
    public Parser Assert(ReadOnlySpan<char> assertion)
    {
        if (assertion.Length > 0)
            throw new ParserException(assertion.ToString(), Buffer.Length);

        return this;
    }

    /// <summary>
    /// Create an assertion
    /// </summary>
    /// <returns>Parser</returns>
    public Parser Assert([DoesNotReturnIf(false)] bool assertion, string failIfFalse)
    {
        if (!assertion)
            throw new ParserException(failIfFalse, Buffer.Length);

        return this;
    }

    /// <summary>
    /// Assertion fails
    /// </summary>
    public ParserException Fail(string assertion) =>
        new(assertion, Buffer.Length);

    #endregion

    #region Tests

    /// <summary>
    /// Check if parser has reached EOF
    /// </summary>
    /// <returns>Input buffer is 0</returns>
    public bool IsEOF() =>
        Buffer.Length == 0;

    /// <summary>
    /// Test if the input starts with the input value
    /// </summary>
    /// <param name="value">Input pattern</param>
    /// <returns>True if the input matches the pattern</returns>
    public bool StartsWith(ReadOnlySpan<char> value) => Buffer.StartsWith(value);

    /// <summary>
    /// Test if the input starts with the input value
    /// </summary>
    /// <param name="value">Input pattern</param>
    /// <returns>True if the input matches the pattern</returns>
    public bool StartsWith(char value) =>
        Buffer.Length > 0 && Buffer[0] == value;

    /// <summary>
    /// Test if the input starts with the input value
    /// </summary>
    /// <param name="predicate">Input callback</param>
    /// <returns>True if the input matches the pattern</returns>
    public bool StartsWith(Predicate predicate) =>
        Buffer.Length > 0 && predicate(Buffer[0]);

    #endregion

    #region Returns

    /// <summary>
    /// Return input value
    /// </summary>
    public T Return<T>(T value) => value;

    #endregion
}