#!/usr/bin/env bash
# Verify the proofs, then generate runnable F# from the model in generated/, for
# Tests/TestModel.cs to compare with the C#. Uses the same F* as verify.sh.
set -euo pipefail

cd "$(dirname "$0")"
./verify.sh

# Sprog.Overflow is left out. It can't be run, and it is proved equal to
# definitions that are included.
modules=(Sprog.Parser Sprog.Position Sprog.Concat Sprog.Words)
entries=()
for module in "${modules[@]}"; do
    entries+=(--custard_entry_module "$module")
done

# Without fly_deps=0, F* accepts only one file
"${FSTAR_EXE:-fstar.exe}" --ext fly_deps=0 --cache_dir obj --codegen FSharp \
    --odir generated "${entries[@]}" "${modules[@]/%/.fst}"
