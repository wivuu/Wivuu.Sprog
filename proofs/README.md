# Proofs

[F*](https://fstar-lang.org) proofs about Sprog's parsing operations.

These are proofs about a **hand-written model** of the C#, not about the C#
itself. The model follows the source method by method, but nothing checks that
the two stay in step: if you change `Sprog/*.cs`, update the model as well.
`Tests/TestOperations.cs` and `Tests/TestParserError.cs` run the real code on
small inputs and check for the same behavior.

## Running

Install [F*](https://github.com/FStarLang/FStar/releases) (checked with
v2026.12.20, which bundles the Z3 solver), then:

```bash
./proofs/verify.sh                               # fstar.exe on PATH
FSTAR_EXE=/path/to/fstar.exe ./proofs/verify.sh  # or anywhere else
```

The script checks everything from scratch and rejects `admit` and `assume`.

## What is proved

`Sprog.Parser.fst` models `Parser.cs`, `Parser.Operations.cs` and
`ParserUtilities.cs`:

| Operation | Property |
|---|---|
| All of those below | Indexing and slicing stay in bounds; any parser returned is a suffix of the input |
| `Take(predicate)` | Match + remainder is the input, and the match is as long as possible |
| `Take(out char)`, `Take(predicate, out char)` | Takes exactly one character, or returns the input untouched |
| `Peek(length)` | Returns exactly `length` characters, or `default` if there are too few |
| `Peek(out char)` | Returns the character that `Take(out char)` would |
| `IsEOF` | True only for empty input |
| `StartsWith` | True exactly when the input is the value followed by something |
| `Skip(predicate)`, `SkipOne` | Same remainder as `Take`; `Skip` twice is the same as once |
| `SkipUntil(char)` | Stops at the first occurrence, or at the end of input |
| `Skip(span)` | Removes the whole literal, or returns the input untouched |
| `Skip(..., out bool)`, `SkipIf` | The result says whether anything matched, and all the variants agree |
| `Not`, `Or` | `Skip` stops where the combined predicate says it should |
| `TakeMany` | Collects every item in order and terminates, **if** the condition consumes input whenever it succeeds |
| `Assert`, `Fail` | Throw exactly when they should, with `Remaining` set to the input left |

If a `TakeMany` condition succeeds without consuming anything, `take_many_stuck`
proves that there is no result: the C# loops until it runs out of memory.

`Sprog.Position.fst` models `ParserError.CalculateLineAndCol` and proves that it
returns the correct line and column for every position in every text, including
empty text. A failure in any parser derived from `new Parser(text)` is therefore
reported where that parser starts.

`Sprog.Concat.fst` models the `Concat` extensions with a `char` in
`SpanExtensions.cs`, and proves that every character ends up in the right place.

## What is assumed

- Predicates and conditions are pure functions that don't throw.
- `int` is modelled as an unbounded integer. .NET's maximum string length keeps
  these values well inside the range of `int`.
- `CalculateLineAndCol` is given the text that was parsed, and `Peek` is not
  given a negative length.
- `Span<T>` indexing, slicing, `StartsWith` and `CopyTo` behave as documented.
- The unsafe pointers in `Concat` are valid. Only the characters are modelled,
  not memory.

## Not modelled

- `Concat(span, span)`: only calls `string.Concat`.
- `If`, `Let`, `Declare`, `Rest`, `Return`, `Length`, the indexer and `ToString`:
  they only pass a value through.
- The constructors of `Parser`, `ParserError` and `ParserException`: they only
  store values.
