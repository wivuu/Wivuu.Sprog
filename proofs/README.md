# Proofs

[F*](https://fstar-lang.org) proofs about Sprog's parsing operations.

These are proofs about a **hand-written model** of the C#, not about the C#
itself. The model follows the source method by method, but nothing checks that
the two stay in step: if you change `Sprog/*.cs`, update the model as well.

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
| All of those below | Indexing and slicing stay in bounds; the result is a suffix of the input |
| `Take(predicate)` | Match + remainder is the input, and the match is as long as possible |
| `Take(out char)`, `Take(predicate, out char)` | Takes exactly one character, or returns the input untouched |
| `Peek(length)` | Returns exactly `length` characters, or `default` if there are too few |
| `Skip(predicate)` | Same remainder as `Take`; skipping twice is the same as skipping once |
| `SkipUntil(char)` | Stops at the first occurrence, or at the end of input |
| `Skip(span)` | Removes the whole literal, or returns the input untouched |
| `Not`, `Or` | `Skip` stops where the combined predicate says it should |
| `TakeMany` | Terminates, **if** the condition consumes input whenever it succeeds |

`Sprog.Position.fst` models `ParserError.CalculateLineAndCol` and proves that it
returns the correct line and column for every position in every text, including
empty text.

## What is assumed

- Predicates and conditions are pure functions that don't throw.
- `int` is modelled as an unbounded integer. .NET's maximum string length keeps
  these values well inside the range of `int`.
- `Remaining` is between 0 and the length of the text, and `Peek` is not given a
  negative length.
- `Span<T>` indexing, slicing and `StartsWith` behave as documented.

## Not modelled

- `SpanExtensions`: copies unsafe memory, which this model doesn't represent.
- `Assert`, `Fail`, `If`, `Let`, `Declare`, `Rest`, `Return`, `IsEOF`: too simple
  for a proof to add anything.
- `SkipIf`, and the `out bool` overloads of `Skip`: not done yet.
