# Proofs

[F*](https://fstar-lang.org) proofs about Sprog's parsing operations.

These are proofs about a **hand-written model** of the C#, not about the C#
itself. The model follows the source method by method. Three things keep them
together, all part of `dotnet test`:

- **`sync.json`** pairs every function in `Sprog/` with its model, or with the
  reason it has none, and holds a hash of each. A test fails when either one
  changes, so that someone compares them again. Comments and whitespace don't
  count. A hash shows that the pair was compared, not that it means the same.
- **`Tests/TestModel.cs`** runs the C# next to F# code generated from the model,
  and compares the results for every string of up to 5 characters over a
  four-character alphabet, with every predicate on that alphabet. The
  operations that use a vectorized search are also compared on longer inputs, and
  the model of `char.IsWhiteSpace` for every `char`.
- **`Tests/TestOperations.cs`** and **`Tests/TestParserError.cs`** run the real
  code on small inputs and check for the behavior that was proved.

## Running

Install [F*](https://github.com/FStarLang/FStar/releases) (checked with
v2026.12.20, which bundles the Z3 solver), then:

```bash
./proofs/verify.sh                               # fstar.exe on PATH
FSTAR_EXE=/path/to/fstar.exe ./proofs/verify.sh  # or anywhere else
```

The script checks everything from scratch and rejects `admit` and `assume`.

After changing a model, run `./proofs/generate.sh` to update the generated code in
`generated/`. CI fails if it is out of date. The tests need only .NET, not F*.

## What is proved

`Sprog.Parser.fst` models `Parser.cs`, `Parser.Operations.cs` and
`ParserUtilities.cs`:

| Operation | Property |
|---|---|
| All of those below | Indexing and slicing stay in bounds; any parser returned is a suffix of the input |
| `Take(predicate)` | Match + remainder is the input, and the match is as long as possible |
| `Take`, `Skip` with a stateful predicate | Calls it once per character, in order, stopping after the first that fails |
| `Take(out char)`, `Take(predicate, out char)` | Takes exactly one character, or returns the input untouched |
| `Peek(length)` | Returns exactly `length` characters, or `default` if there are too few; throws only for a negative length |
| `Peek(out char)` | Returns the character that `Take(out char)` would |
| `IsEOF` | True only for empty input |
| `StartsWith` | True exactly when the input is the value followed by something |
| `Skip(predicate)`, `SkipOne` | Same remainder as `Take`; `Skip` twice is the same as once |
| `Take` and `Skip` with a set | The same as with a predicate for being in the set |
| `SkipWhiteSpace` | The same as `Skip(char.IsWhiteSpace)` |
| `TakeUntil`, `SkipUntil` | Stop at the first occurrence of the character, or of any in the set, or at the end of input; the same as `Take` and `Skip` with `Not(predicate)` |
| `Skip(span)` | Removes the whole literal, or returns the input untouched; skipping a literal in two parts is the same as skipping it whole |
| `Skip(..., out bool)`, `SkipIf` | The result says whether anything matched, and all the variants agree |
| `Not`, `Or` | `Skip` stops where the combined predicate says it should |
| `TakeMany` | Collects every item in order and terminates, **if** the condition consumes input whenever it succeeds |
| `Assert`, `Fail` | Throw exactly when they should, with `Remaining` set to the input left |

If a `TakeMany` condition succeeds without consuming anything, `take_many_stuck`
proves that there is no result: the C# loops until it runs out of memory.

`Sprog.Position.fst` models `ParserError.CalculateLineAndCol` and proves that it
returns the correct line and column for every position in every text, including
empty text. A failure in any parser derived from `new Parser(text)` is therefore
reported where that parser starts. No two positions in a text share a line and
column.

It also covers a `Remaining` that doesn't fit the text, which the public
`ParserError` constructor allows. Nothing throws, but the column is wrong: zero or
negative if `Remaining` is too large, and past the end of the last line if it is
negative.

`Sprog.Concat.fst` models the `Concat` extensions with a `char` in
`SpanExtensions.cs`, and proves that every character ends up in the right place.

`Sprog.Overflow.fst` repeats the loops with 32-bit integers and proves that
nothing overflows for texts of up to 2,147,483,646 characters. .NET strings can't
be that long.

`Sprog.Words.fst` proves a complete parser correct, using only the properties
above: one that splits text into words with `Skip`, `Take` and `TakeMany`. Use it
as an example for proving other parsers.

## What is assumed

- Predicates and conditions don't throw. Apart from the stateful predicates
  above, they are also pure functions.
- F*'s F# generator is correct, for the comparison in `TestModel.cs`. The proofs
  don't depend on it.
- `Concat` is given fewer than `int.MaxValue` characters.
- `Span<T>` indexing, slicing, `StartsWith`, `IndexOf`, `IndexOfAny`,
  `IndexOfAnyExcept` and `TrimStart`, and `string.Concat`, behave as documented.

## Not modelled

Functions that only store, format or pass on a value. `sync.json` lists them with
the reason for each.
