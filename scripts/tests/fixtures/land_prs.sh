# Pull requests for test_pool_land.sh and test_pool_land_check.sh. The caller sets FIX and PRIMARY, and
# its gh stub answers drain_pick's land-facts read with $FIX/facts-<n>.json.
NONE=$'## Test status\n\n### Owed local\n\nNone.\n'
# pr_branch <n> <path>=<content>…: commits each edit on task/p<n> off origin/main and pushes it.
pr_branch() {
  local n="$1" edit
  shift
  git -C "$PRIMARY" fetch -q origin
  git -C "$PRIMARY" checkout -q -B "task/p$n" origin/main
  for edit in "$@"; do
    mkdir -p "$(dirname "$PRIMARY/${edit%%=*}")"
    printf '%b' "${edit#*=}" > "$PRIMARY/${edit%%=*}"
    git -C "$PRIMARY" add -A
    git -C "$PRIMARY" commit -qm "p$n: ${edit%%=*}"
  done
  git -C "$PRIMARY" push -q origin "task/p$n"
  git -C "$PRIMARY" checkout -q --detach
}
head_of() { git -C "$PRIMARY" rev-parse "task/p$1${2:-}"; }
# facts <n> <instruction sha|-> <reviewed sha|-> [body] [unresolved threads] [other open PRs, csv]
facts() {
  python3 - "$FIX/facts-$1.json" "$1" "$2" "$3" "${4-}" "${5:-0}" "${6:-}" \
    $(git -C "$PRIMARY" rev-list "origin/main..task/p$1") <<'PY'
import json, sys
out, n, instruction, reviewed, body, unresolved, live = sys.argv[1:8]
commits = sys.argv[8:]
comments = []
if instruction != "-":
    comments.append({"author": {"login": "amindell11"}, "body": f"Merge instruction 2026-10-03: `{instruction}`"})
if reviewed != "-":
    comments.append({"author": {"login": "chatgpt-codex-connector"}, "body":
        "<!-- codex-pull-request-review-summary -->\n| Review | Status | Commit | Review trigger |\n| --- | --- | --- | --- |\n"
        f"| **Code Review** | **Completed** | `{reviewed[:7]}` | PR opened |\n"})
threads = [{"isResolved": False}] * int(unresolved or 0)
pr = {"number": int(n), "headRefOid": commits[0], "body": body,
      "history": {"nodes": [{"commit": {"oid": c}} for c in reversed(commits)]},
      "comments": {"nodes": comments}, "reviewThreads": {"totalCount": len(threads), "nodes": threads},
      "reactions": {"nodes": []}}
live = [int(x) for x in [n] + live.split(",") if x]
json.dump({"data": {"repository": {"pullRequest": pr, "pullRequests": {"nodes": [{"number": x} for x in live]}}}},
          open(out, "w"))
PY
}
