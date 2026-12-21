#!/usr/bin/env bash
# Rules tests or bot matches on GitHub's machines, so that this Mac stays free. The branch has to be pushed first.
# Usage: Tools/cloud-rules.sh <branch> [--filter "..."] [--parts 8] [--set "BAL_SEEDS=30 BAL_SWAP=1"] [--out dir]
#   No filter: the whole suite, split over the parts. With BAL_SEEDS or SOAK_SEEDS every part plays its own seeds.
set -euo pipefail
repo="hrozno2/age-of-villages"; ref="${1:?branch}"; shift; filter="" parts=8 set="" out=""
while [ $# -gt 0 ]; do case "$1" in --filter) filter="$2" ;; --parts) parts="$2" ;; --set) set="$2" ;; --out) out="$2" ;; *) echo "unknown $1"; exit 2 ;; esac; shift 2; done
url="$(gh workflow run rules.yml --repo "$repo" -f ref="$ref" -f filter="$filter" -f parts="$parts" -f settings="$set" 2>&1 | grep -oE 'https://[^ ]+/runs/[0-9]+' || true)"
if [ -n "$url" ]; then id="${url##*/}"; else sleep 6; id="$(gh run list --repo "$repo" --workflow rules.yml --limit 1 --json databaseId --jq '.[0].databaseId')"; fi
out="${out:-$HOME/.cache/age-of-villages/cloud/$id}"; mkdir -p "$out"
echo "run https://github.com/$repo/actions/runs/$id -> $out"
code=0; gh run watch "$id" --repo "$repo" --interval 20 --exit-status >/dev/null 2>&1 || code=1
gh run download "$id" --repo "$repo" --dir "$out" >/dev/null 2>&1 || echo "no files"
for s in "$out"/*/summary.txt; do echo "== $(basename "$(dirname "$s")")"; cut -c1-300 "$s" | head -60; done
exit $code
