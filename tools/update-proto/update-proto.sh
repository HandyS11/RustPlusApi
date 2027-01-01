#!/usr/bin/env bash
#
# Orchestrates the authoritative proto refresh (§6, Method A), end to end:
#   1. fetch the Rust dedicated server   (SteamCMD, app 258550)
#   2. decompile the contract assembly   (ilspycmd -> Rust.Data.decompiled.cs)
#   3. regenerate RustPlusContracts.proto (ProtoGen: parse SilentOrbit C# -> proto)
#   4. diff against the committed proto and surface any changes
#
# The diff is the deliverable: review it, then apply the genuine wire changes to the
# committed proto and open a PR (see proto-refresh-plan.md / README.md).
#
# Exit status:
#   0   no changes
#   1   changes found (review out/proto.diff)
#   3   changes found, and committed fields are gone (out/lost-fields.txt): either the server
#       removed them or ProtoGen could not read them — see "Field-loss guard" in README.md
#   any other code: the pipeline itself failed
#
# Env toggles (handy when iterating — the fetch is multi-GB and the decompile is slow):
#   SKIP_FETCH=1       reuse the server already under ./rds
#   SKIP_DECOMPILE=1   reuse ./decompiled/Rust.Data.decompiled.cs

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
COMMITTED="${SCRIPT_DIR}/../../src/RustPlusApi/Protobuf/RustPlusContracts.proto"
DECOMPILED="${SCRIPT_DIR}/decompiled/Rust.Data.decompiled.cs"
OUT_DIR="${SCRIPT_DIR}/out"
OUT_PROTO="${OUT_DIR}/RustPlusContracts.proto"
OUT_DIFF="${OUT_DIR}/proto.diff"
OUT_LOG="${OUT_DIR}/protogen.log"
OUT_LOST="${OUT_DIR}/lost-fields.txt"

EXIT_PIPELINE=2
EXIT_FIELD_LOSS=3

# A failing stage must not leak its own exit code: 1 and 3 mean something to our callers.
if [[ "${SKIP_FETCH:-0}" != "1" ]]; then
    "${SCRIPT_DIR}/1-fetch-server.sh" || exit "${EXIT_PIPELINE}"
fi
if [[ "${SKIP_DECOMPILE:-0}" != "1" || ! -f "${DECOMPILED}" ]]; then
    "${SCRIPT_DIR}/2-decompile.sh" || exit "${EXIT_PIPELINE}"
fi

mkdir -p "${OUT_DIR}"
rm -f "${OUT_DIFF}" "${OUT_LOST}"
echo ">> regenerating proto from decompiled contracts"
PROTOGEN=0
dotnet run --project "${SCRIPT_DIR}/ProtoGen" -- "${DECOMPILED}" "${COMMITTED}" "${OUT_PROTO}" 2>&1 \
    | tee "${OUT_LOG}" || PROTOGEN="${PIPESTATUS[0]}"

case "${PROTOGEN}" in
    0) ;;
    "${EXIT_FIELD_LOSS}")
        # ProtoGen wrote the proto before refusing, so the diff below still shows everything.
        sed -n 's/^  - //p' "${OUT_LOG}" > "${OUT_LOST}"
        ;;
    1) exit "${EXIT_PIPELINE}" ;; # `dotnet run` exits 1 when ProtoGen does not build
    *) exit "${PROTOGEN}" ;;
esac

# Compare, ignoring trailing-whitespace differences.
if diff -u -Z "${COMMITTED}" "${OUT_PROTO}" > "${OUT_DIFF}"; then
    echo ">> ✅ no changes — the committed proto matches the current server."
    rm -f "${OUT_DIFF}"
    exit 0
fi

CHANGES="$(grep -cE '^[+-][^+-]' "${OUT_DIFF}" || true)"
echo ">> ⚠️  ${CHANGES} changed line(s) vs the committed proto — review ${OUT_DIFF}:"
echo
cat "${OUT_DIFF}"
echo
echo ">> Not all changes are necessarily desired (e.g. deliberate library refinements such as"
echo ">> richer enum typing). Review, apply the genuine wire changes, and open a PR."

if [[ "${PROTOGEN}" == "${EXIT_FIELD_LOSS}" ]]; then
    echo ">> ⚠️  committed fields are gone (see the error above) — confirm the server really removed them."
    exit "${EXIT_FIELD_LOSS}"
fi
exit 1
