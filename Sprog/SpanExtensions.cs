using System;
using System.Runtime.CompilerServices;

namespace Wivuu.Sprog;

public static class SpanExtensions
{
    #region Concat

    /// <summary>
    /// Concatenate a char to a span
    /// </summary>
    /// <param name="value">Input char</param>
    /// <returns>New string containing input characters</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string Concat(
        this ReadOnlySpan<char> input,
        char value) =>
        string.Concat(input, new ReadOnlySpan<char>(in value));

    /// <summary>
    /// Concatenate a span to a char
    /// </summary>
    /// <param name="value">Input span</param>
    /// <returns>New string containing input characters</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string Concat(
        this char input,
        ReadOnlySpan<char> value) =>
        string.Concat(new ReadOnlySpan<char>(in input), value);

    /// <summary>
    /// Concatenate two spans
    /// </summary>
    /// <param name="rhs">Input span</param>
    /// <returns>New string containing input characters</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string Concat(
        this ReadOnlySpan<char> lhs,
        ReadOnlySpan<char> rhs) => 
        string.Concat(lhs, rhs);

    #endregion
}