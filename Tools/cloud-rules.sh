#!/usr/bin/env bash
# Rules tests or bot matches on GitHub's machines, so that this Mac stays free. The branch has to be pushed first.
# Usage: Tools/cloud-rules.sh <branch> [--filter "..."] [--parts 4] [--set "BAL_SEEDS=30 BAL_SWAP=1"] [--out dir]
#   No filter: the whole suite, split over the parts (machines). With BAL_SEEDS or SOAK_SEEDS every part plays its own seeds.
#   Any other filter runs the same tests on every machine, so it gets one unless --parts says more. 20 machines serve everybody.
# Exits 1 when a test failed, a part is missing or the run cannot be told apart from another one.
set -euo pipefail
repo="hrozno2/age-of-villages"; ref="${1:?branch}"; shift; filter="" parts="" set="" out=""
while [ $# -gt 0 ]; do case "$1" in --filter) filter="$2" ;; --parts) parts="$2" ;; --set) set="$2" ;; --out) out="$2" ;; *) echo "unknown $1"; exit 2 ;; esac; shift 2; done
[ -n "$parts" ] || case "$filter|$set" in "|"*|*_SEEDS=*) parts=4 ;; *) parts=1 ;; esac
[ "$parts" -le 4 ] || { echo "4 machines instead of $parts: one run on 16 of the 20 made all others wait an hour"; parts=4; }
# GitHub turns calls away when many lanes ask at once: ask again, more slowly each time.
ask() { local wait=60 answer; for _ in 1 2 3 4 5 6 7 8; do answer="$("$@" 2>/dev/null)" && { printf '%s' "$answer"; return 0; }; sleep "$wait"; wait=$((wait < 300 ? wait * 2 : 300)); done; return 1; }
sha="$(git ls-remote "https://github.com/$repo.git" "$ref" | head -1 | cut -c1-40)"
# The run's own address comes back from the start; without it another lane's run could be taken for this one.
url="$(ask gh workflow run rules.yml --repo "$repo" -f ref="$ref" -f filter="$filter" -f parts="$parts" -f settings="$set" | grep -oE 'https://[^ ]+/runs/[0-9]+' || true)"
[ -n "$url" ] || { echo "GitHub did not say which run it started: nothing to report"; exit 1; }
id="${url##*/}"
out="${out:-$HOME/.cache/age-of-villages/cloud/$id}"; mkdir -p "$out"
echo "run $url for $ref ${sha:0:8} -> $out"
until [ "$(ask gh api "repos/$repo/actions/runs/$id" --jq .status)" = completed ]; do sleep $((90 + RANDOM % 60)); done
ask gh run download "$id" --repo "$repo" --dir "$out" >/dev/null || true
code=0
for ((p = 0; p < parts; p++)); do
  s="$out/part-$p/summary.txt"
  [ -f "$s" ] || { echo "== part-$p MISSING: not tested"; code=1; continue; }
  echo "== part-$p $(grep -hoE '<Counters [^>]*' "$out/part-$p/tests.trx" 2>/dev/null | grep -oE '(total|passed|failed)="[0-9]+"' | tr '\n' ' ')"; cut -c1-300 "$s" | head -60
  if grep -qE '^ *Failed ' "$s" || ! [ -f "$out/part-$p/tests.trx" ]; then code=1; fi
done
exit $code
