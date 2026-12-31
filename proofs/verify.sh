#!/usr/bin/env bash
# Check the proofs. Uses $FSTAR_EXE if set, otherwise fstar.exe from PATH.
set -euo pipefail

cd "$(dirname "$0")"
fstar="${FSTAR_EXE:-fstar.exe}"

if ! command -v "$fstar" > /dev/null; then
    echo "F* not found. Install it (see README.md) or set FSTAR_EXE." >&2
    exit 1
fi

# Always check from scratch
rm -rf obj && mkdir obj

# --report_assumes error rejects admit() and assume
for module in Sprog.Parser.fst Sprog.Position.fst Sprog.Concat.fst; do
    "$fstar" --report_assumes error --cache_checked_modules --cache_dir obj "$module"
done
