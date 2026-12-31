---
name: fstar-proofs
description: Write, update and check the F* proofs in proofs/ for Sprog's C# functions. Use when adding or changing any function in Sprog/, when proofs/verify.sh fails, or when asked to prove, verify or model something.
---

# F* proofs for Sprog

Start with the F* project's guide for coding agents, which links to the tutorial,
examples and current installation instructions:
<https://fstar-lang.org/agent-guide.txt>

Then read `proofs/README.md` for what is proved and assumed, and
`proofs/Sprog.Parser.fst` for the vocabulary to reuse (`is_suffix`,
`is_longest_match`, `starts_with`).

## Setup

Check for F* with `fstar.exe --version`, or `"$FSTAR_EXE" --version`. If it is
missing, ask the user before installing it. Use the release named in
`proofs/README.md`, from <https://github.com/FStarLang/FStar/releases>. It
includes Z3. Unpack it outside this repository and set `FSTAR_EXE` to its
`bin/fstar.exe`.

## Workflow

1. **Write the specification first**, from what the function is meant to do (its
   doc comment, name and callers), not from what the code happens to do.
2. **Model the C# as written**: same branches, same order, same loop bounds. A
   loop becomes a recursive function with a `decreases` measure. Don't tidy it
   up, or the proof will miss the bugs.
3. **Prove the model meets the specification**, in the function's `ensures` or in
   a separate lemma.
4. **Run `./proofs/verify.sh`** and work from its actual errors. A new module must
   be added to the list in that script, after the modules it depends on.
5. **Check the proof can fail.** Break the model in a scratch copy (an off-by-one,
   `<` for `<=`) and confirm that verification rejects it. If it still passes, the
   specification is too weak.
6. **Compare the model with the real C#.** Run `./proofs/generate.sh` to turn the
   model into F# in `proofs/generated/`, then call both from
   `Tests/TestModel.cs`, which covers every short input and every predicate on a
   small alphabet. If they differ, one of them is wrong: find out which before
   changing either. A new module must be added to the list in `generate.sh`. If it
   can't be extracted, prove it equal to a definition that can.
7. **Update `proofs/sync.json`**: list the definitions that model the function, and
   run `dotnet test` to get the hashes. Compare the C# and the model line by line
   before entering them: that comparison is what the hashes stand for.
8. **Update `proofs/README.md`**: the property proved, plus any new assumption.

## What to prove

- Indexing and slicing stay in bounds. `Seq.index` and `Seq.slice` require this.
- Loops terminate.
- The returned parser is a suffix of the input: `is_suffix rest b`.
- The result is the right one, not just a possible one. "Returns a prefix that
  matches" also holds for a function that always returns nothing; "returns the
  longest prefix that matches" does not.
- What happens at the end of input, and when nothing matches.

## Rules

- No `admit` or `assume`. `verify.sh` rejects them.
- Don't weaken a specification to make it pass. If the C# doesn't meet it, find
  the input that shows this, run the real C# on it, and report the bug.
- State preconditions the C# doesn't check, as `well_behaved` does for
  `TakeMany`, and list them in the README.
- Say that the *model* is proved, not that the C# is.

## When a proof gets stuck

- **Equality of sequences** usually needs `lemma_eq_intro a b`, which proves
  `a == b` from equal lengths and elements.
- **Predicates passed to functions** should be named at the top level, like
  `not_newline`. The solver treats two identical lambdas as different functions.
- **Recursive definitions** are only unfolded a few steps. State the step you need
  with `assert`, or prove it by induction in its own lemma.
- **"The SMT query timed out"** doesn't mean the statement is false. Add `assert`s
  to find the first fact that fails before raising `--z3rlimit`.
- **`introduce ... with`** no longer names its hypothesis: write `with e`, not
  `with h. e`. Older examples and tutorials may use the old form.
