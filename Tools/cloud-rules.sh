#!/usr/bin/env bash
# Rules tests or bot matches on GitHub's machines, so that this Mac stays free. The branch has to be pushed first.
# Usage: Tools/cloud-rules.sh <branch> [--filter "..."] [--parts 8] [--set "BAL_SEEDS=30 BAL_SWAP=1"] [--out dir]
#   No filter: the whole suite, split over the parts. With BAL_SEEDS or SOAK_SEEDS every part plays its own seeds.
set -euo pipefail
repo="hrozno2/age-of-villages"; ref="${1:?branch}"; shift; filter="" parts=8 set="" out=""
while [ $# -gt 0 ]; do case "$1" in --filter) filter="$2" ;; --parts) parts="$2" ;; --set) set="$2" ;; --out) out="$2" ;; *) echo "unknown $1"; exit 2 ;; esac; shift 2; done
sha="$(gh api "repos/$repo/commits/$ref" --jq .sha)" || { echo "no branch $ref on GitHub"; exit 1; } # the commit as it is now: the run may wait while the branch moves on
said="$(gh workflow run rules.yml --repo "$repo" -f ref="$sha" -f filter="$filter" -f parts="$parts" -f settings="$set" 2>&1)" || { echo "not started: $said"; exit 1; }
id="$(grep -oE 'runs/[0-9]+' <<<"$said" | head -1 | tr -dc 0-9 || true)"
[ -n "$id" ] || { echo "started, but gh did not say which run it is (needs gh 2.87 or newer): $said"; exit 1; } # never guess: it may be another lane's
out="${out:-$HOME/.cache/age-of-villages/cloud/$id}"; mkdir -p "$out"
echo "$ref at ${sha:0:8}: run https://github.com/$repo/actions/runs/$id -> $out"
# Asked once a minute: several lanes share GitHub's hourly allowance. An answer that does not come is asked for again.
while state="$(gh run view "$id" --repo "$repo" --json status,conclusion --jq '.status + " " + .conclusion' 2>/dev/null || true)"; [[ "$state" != completed* ]]; do sleep 60; done
for try in 1 2 3; do gh run download "$id" --repo "$repo" --dir "$out" >/dev/null 2>&1 && break; sleep 60; done
code=0; [ "$state" = "completed success" ] || code=1
for ((p = 0; p < parts; p++)); do
  s="$out/part-$p"; echo "== part-$p"
  cut -c1-300 "$s/summary.txt" 2>/dev/null | head -60
  grep -E "^Total tests:|^ +(Passed|Failed|Skipped): [0-9]" "$s/log.txt" 2>/dev/null | tr -s ' \n' ' ' && echo || true
  grep -q "^Test Run Successful" "$s/log.txt" 2>/dev/null || { echo "part-$p did not pass"; code=1; } # failed, did not compile, matched no test or never ran
done
[ $code = 0 ] && echo "run $id: passed" || echo "run $id: FAILED ($state)"
exit $code
