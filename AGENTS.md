# Sprog

A small parser library for .NET. `Sprog/` is the published package, `Tests/` the
xUnit tests, `Benchmarks/` the benchmarks and `proofs/` the F* proofs.

## Every function needs a proof

When you add or change a function in `Sprog/`, prove it correct in F* as part of
the same change:

1. Follow the `fstar-proofs` skill in `.claude/skills/fstar-proofs/SKILL.md`.
2. Update the function's model and proof in `proofs/`, or add them. A change to
   the C# with no matching change to its model leaves the proof describing code
   that no longer exists.
3. Run both checks. The work is not finished until both pass:

   ```bash
   dotnet test
   ./proofs/verify.sh
   ```

Proofs are in addition to xUnit tests, not a replacement for them.

CI runs both checks. It also fails a pull request that changes `Sprog/*.cs` but
nothing in `proofs/`. The `no-proof-change` label turns that off for changes that
don't affect behavior, such as comments. Ask the user before using it.

If a function can't be modelled usefully (for example, it only wraps unsafe
memory access), add it and the reason to "Not modelled" in `proofs/README.md`,
and tell the user. If you can't run F* or can't finish a proof, say so. Never
use `admit` or `assume`, and never weaken a specification to make it pass.

If a proof fails because the C# is wrong, that is a bug in the library. Report
it with an input that shows it.
