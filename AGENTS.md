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
3. Run `./proofs/generate.sh` to regenerate the runnable model in
   `proofs/generated/`, and compare the function with it in `Tests/TestModel.cs`.
   Never edit the generated code by hand.
4. Update the function's entry in `proofs/sync.json`, or add one. It holds a hash
   of the C# and of its F* model, and `dotnet test` fails if either has changed.
   The failure message gives the new hash.
5. Run both checks. The work is not finished until both pass, and CI requires
   both:

   ```bash
   dotnet test
   ./proofs/verify.sh
   ```

A hash in `sync.json` says that someone compared the C# with its model. Never
update one just to make the test pass: read both versions first, and tell the
user what you compared.

Proofs are in addition to xUnit tests, not a replacement for them.

If a function can't be modelled usefully (for example, it only passes a value
through), give the reason as `"notModelled"` in `sync.json`, and tell the user. If
you can't run F* or can't finish a proof, say so. Never use `admit` or `assume`,
and never weaken a specification to make it pass.

If a proof fails because the C# is wrong, that is a bug in the library. Report
it with an input that shows it.
