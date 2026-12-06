#!/usr/bin/env bash
set -euo pipefail
# covers: scripts/landing_queue.sh .github/workflows/landing-queue.yml

# Regression for the landing queue: who it updates, the front it waits on, both suite
# dispatches, conflict, a first failure versus a final one, and a new head.
# gh is a stub over fixture files. It answers each read in the shape the script's --jq
# asks for, logs every write, and fails closed on any call it does not model.
# The stub applies the member filter the script's jq describes, and refuses a jq that
# brings the task/ restriction back or drops same-repo / non-draft / auto-merge.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
QUEUE="$SCRIPT_DIR/../landing_queue.sh"

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP" 2>/dev/null || true' EXIT
fail() { echo "FAIL: $1" >&2; exit 1; }

export FIX="$TMP/fix" GH_LOG="$TMP/gh.log" GITHUB_REPOSITORY=o/r
mkdir -p "$FIX" "$TMP/bin"

cat > "$TMP/bin/gh" <<'EOF'
#!/usr/bin/env bash
jqf="" args=()
while [[ $# -gt 0 ]]; do
  case "$1" in --jq) jqf="$2"; shift 2 ;; --paginate) shift ;; *) args+=("$1"); shift ;; esac
done
set -- "${args[@]}"
out() { python3 "$(dirname "$0")/shape.py" "$1" "$2" "$jqf"; }
case "$1 $2" in
  "label create") echo "$*" >> "$GH_LOG" ;;
  "pr list") out members "$FIX/prs.json" ;;
  "pr view") out labels "$FIX/view-$3.json" ;;
  "pr edit"|"workflow run") echo "$*" >> "$GH_LOG" ;;
  "pr comment")
    echo "$*" >> "$GH_LOG"
    prn="" body="" prev=""
    for a in "$@"; do
      if [[ "$prev" == "--body" ]]; then body="$a"; fi
      if [[ "$a" =~ ^[0-9]+$ && -z "$prn" ]]; then prn="$a"; fi
      prev="$a"
    done
    printf '%s\n' "$body" >> "$FIX/comments-$prn" ;;
  "api repos/o/r/commits/"*)
    url="$2"
    [[ "$url" == */status ]] || { echo "gh stub: unmodelled call: $*" >&2; exit 97; }
    sha="${url#repos/o/r/commits/}"; sha="${sha%%/*}"
    if [[ -f "$FIX/status-$sha.json" ]]; then out status "$FIX/status-$sha.json"; else exit 0; fi ;;
  "api repos/o/r/actions/workflows/"*)
    url="$2"
    wf="${url#repos/o/r/actions/workflows/}"; wf="${wf%%/*}"
    sha="${url#*head_sha=}"; sha="${sha%%&*}"
    if [[ -f "$FIX/runs-$sha-$wf" ]]; then out runs "$FIX/runs-$sha-$wf"; else exit 0; fi ;;
  "api repos/o/r/issues/"*)
    url="$2"
    n="${url#repos/o/r/issues/}"; n="${n%%/*}"
    if [[ "$url" == *"/events" ]]; then
      out events "$FIX/events.json"
    elif [[ "$url" == *"/comments" ]]; then
      [[ "$jqf" == *'github-actions[bot]'* && "$jqf" == *'sha=[0-9a-f]{40}'* ]] || { echo "gh stub: missing trusted marker filter: $jqf" >&2; exit 97; }
      if [[ -f "$FIX/comments-$n" ]]; then cat "$FIX/comments-$n"; fi
      exit 0
    else
      echo "gh stub: unmodelled call: $*" >&2; exit 97
    fi ;;
  "api -X")
    echo "$*" >> "$GH_LOG"
    n="${4#repos/o/r/pulls/}"; n="${n%%/*}"
    if [[ -f "$FIX/conflict-$n" ]]; then echo "gh: merge conflict between base and head (HTTP 422)" >&2; exit 1; fi
    echo "moved" > "$FIX/moved-$n" ;;
  "api repos/o/r/pulls/"*)
    n="${2#repos/o/r/pulls/}"
    if [[ -f "$FIX/moved-$n" ]]; then printf '%040x\n' "$((n+1000))"; else printf '%040x\n' "$n"; fi ;;
  *) echo "gh stub: unmodelled call: $*" >&2; exit 97 ;;
esac
EOF
cat > "$TMP/bin/shape.py" <<'EOF'
import json, re, sys
sys.stdout.reconfigure(newline="\n")
kind, path, jqf = sys.argv[1:4]
data = json.load(open(path))
if kind == "members":
    assert "autoMergeRequest != null" in jqf, jqf
    assert "(.isDraft | not)" in jqf, jqf
    assert "(.isCrossRepository | not)" in jqf, jqf
    assert "sort_by(.number)" in jqf, jqf
    assert "task/" not in jqf, jqf
    for pr in sorted(data, key=lambda p: p["number"]):
        if pr["autoMergeRequest"] and not pr["isDraft"] and not pr["isCrossRepository"]:
            print("\t".join([str(pr["number"]), pr["headRefName"], pr["headRefOid"], pr["mergeStateStatus"],
                             ",".join(l["name"] for l in pr["labels"])]))
elif kind == "labels":
    assert "join" in jqf, jqf
    print(",".join(l["name"] for l in data["labels"]))
elif kind == "status":
    context = re.fullmatch(r'\.statuses\[\] \| select\(\.context == "([^"]+)"\) \| \[\.state, \.description\] \| @tsv', jqf).group(1)
    for st in data["statuses"]:
        if st["context"] == context:
            print(f'{st["state"]}\t{st["description"]}')
elif kind == "events":
    label = re.search(r'\.label\.name == "([^"]+)"', jqf).group(1)
    for ev in data:
        if ev["event"] == "labeled" and ev["label"]["name"] == label:
            print(ev["created_at"])
elif kind == "runs":
    assert "workflow_runs" in jqf and "run_attempt" in jqf, jqf
    runs = data["workflow_runs"]
    if not runs:
        sys.exit(0)
    assert "max_by(.created_at)" in jqf, jqf
    best = max(runs, key=lambda r: r["created_at"])
    conclusion = best["conclusion"] if best["conclusion"] is not None else ""
    print(f'{best["run_attempt"]}\t{best["status"]}\t{conclusion}')
EOF
chmod +x "$TMP/bin/gh"
export PATH="$TMP/bin:$PATH"

# pr <n> <mergeStateStatus> <labels> [auto|noauto] [draft] [branch] [cross]
PRS=()
pr() { PRS+=("$1|$2|${3:-}|${4:-auto}|${5:-}|${6:-task/p$1}|${7:-}"); }
write_prs() {
  python3 - "$FIX/prs.json" "${PRS[@]}" <<'PY'
import json, sys
rows = []
for spec in sys.argv[2:]:
    n, state, labels, auto, draft, branch, cross = spec.split("|")
    rows.append({"number": int(n), "headRefName": branch, "headRefOid": f"{int(n):040x}", "isDraft": draft == "draft",
                 "isCrossRepository": cross == "cross", "autoMergeRequest": {"mergeMethod": "SQUASH"} if auto == "auto" else None,
                 "mergeStateStatus": state, "labels": [{"name": l} for l in labels.split(",") if l]})
json.dump(rows, open(sys.argv[1], "w"))
PY
}
# st <sha> <context>=<state>:<description> ...
st() {
  local sha="$1"; shift
  python3 - "$FIX/status-$sha.json" "$@" <<'PY'
import json, sys
out = [{"context": c.split("=", 1)[0], "state": c.split("=", 1)[1].split(":", 1)[0],
        "description": c.split(":", 1)[1] if ":" in c.split("=", 1)[1] else ""} for c in sys.argv[2:]]
json.dump({"statuses": out}, open(sys.argv[1], "w"))
PY
}
green() {
  st "$1" "land-check=success:green" \
    "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
}
# runs <sha> <workflow.yml> <attempt> <status> <conclusion>
runs() {
  python3 - "$FIX/runs-$1-$2" "$3" "$4" "$5" <<'PY'
import json, sys
path, attempt, status, conclusion = sys.argv[1:]
json.dump({"workflow_runs": [{"created_at": "2026-12-06T00:00:00Z", "run_attempt": int(attempt), "status": status, "conclusion": conclusion}]}, open(path, "w"))
PY
}
events() { printf '[{"event":"labeled","label":{"name":"queue:updating"},"created_at":"%s"}]' "$1" > "$FIX/events.json"; }
note() { printf '%s\n' "$2" > "$FIX/comments-$1"; }
reset_fix() { rm -f "$FIX"/*; : > "$GH_LOG"; PRS=(); events "$(date -u +%FT%TZ)"; }
run() { rc=0; bash "$QUEUE" "$@" > "$TMP/out" 2> "$TMP/err" || rc=$?; }
show() { echo "--- out:"; cat "$TMP/out"; echo "--- err:"; cat "$TMP/err"; echo "--- gh:"; grep -v '^label create' "$GH_LOG" || true; } >&2
last() { tail -n 1 "$TMP/out"; }
writes() { grep -v '^label create' "$GH_LOG" || true; }
comments() { grep -c '^pr comment ' "$GH_LOG" || true; }
mech() { writes | grep -v '^pr comment ' || true; }

# Nothing queued.
reset_fix; write_prs; run step
[[ "$rc" -eq 0 && "$(last)" == QUEUE=idle && -z "$(writes)" ]] || { show; fail "an empty queue is idle and writes nothing"; }

# Selection: same-repo, non-draft, auto-merge, current land-check success, three green proofs, behind.
# A feature branch qualifies. pending:behind does not. A clean PR is not updated.
reset_fix
pr 3 BEHIND "" noauto
pr 4 BEHIND "" auto draft
pr 5 BEHIND "" auto "" feature/p5 cross
pr 6 BEHIND "" auto "" feature/p6
pr 7 BEHIND "" auto "" feature/p7
pr 8 BEHIND queue:stuck auto "" task/p8
pr 9 CLEAN "" auto "" feature/p9
pr 10 BEHIND "" auto "" feature/p10
write_prs
green 0000000000000000000000000000000000000005; green 0000000000000000000000000000000000000008; green 0000000000000000000000000000000000000009; green 000000000000000000000000000000000000000a
st 0000000000000000000000000000000000000006 "land-check=pending:behind" \
  "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
st 0000000000000000000000000000000000000007 "land-check=success:green" \
  "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree"
run step
[[ "$rc" -eq 0 && "$(last)" == QUEUE=updated:10 ]] || { show; fail "picks the lowest behind PR with current land-check and three green proofs"; }
want="pr edit 10 --repo o/r --add-label queue:updating
api -X PUT repos/o/r/pulls/10/update-branch -f expected_head_sha=000000000000000000000000000000000000000a
workflow run headless-suite.yml --repo o/r --ref feature/p10
workflow run script-suite.yml --repo o/r --ref feature/p10"
[[ "$(mech)" == "$want" ]] || { show; fail "records ownership, updates with expected_head_sha, then dispatches both suites"; }
grep -q "landing-queue updating sha=00000000000000000000000000000000000003f2" "$GH_LOG" || { show; fail "records the new head on the update comment"; }

# A conflict labels and comments once, and the next candidate is updated.
reset_fix; pr 9 BEHIND; pr 10 BEHIND; write_prs; green 0000000000000000000000000000000000000009; green 000000000000000000000000000000000000000a; touch "$FIX/conflict-9"
run step
[[ "$rc" -eq 0 && "$(head -n 1 "$TMP/out")" == QUEUE=conflict:9 && "$(last)" == QUEUE=updated:10 ]] \
  || { show; fail "a conflicting update moves on to the next PR"; }
grep -q "^pr edit 9 --repo o/r --add-label queue:conflict$" "$GH_LOG" || { show; fail "a conflict is labelled"; }
grep -q "expected_head_sha=000000000000000000000000000000000000000a" "$GH_LOG" || { show; fail "the next update still sends expected_head_sha"; }
grep -q "workflow run script-suite.yml --repo o/r --ref task/p10" "$GH_LOG" || { show; fail "the next update dispatches script-suite too"; }
c0="$(comments)"
run step
[[ "$(comments)" == "$c0" ]] || { show; fail "a second pass does not repeat the conflict comment"; }

# DIRTY is conflict without update-branch; the next behind PR is updated.
reset_fix; pr 8 DIRTY; pr 9 BEHIND; write_prs; green 0000000000000000000000000000000000000008; green 0000000000000000000000000000000000000009
run step
[[ "$(head -n 1 "$TMP/out")" == QUEUE=conflict:8 && "$(last)" == QUEUE=updated:9 ]] \
  || { show; fail "a DIRTY PR is labelled conflict and the next is updated"; }
! grep -q "pulls/8/update-branch" "$GH_LOG" || { show; fail "a DIRTY PR gets no update-branch call"; }

# The front waits while a proof is pending, and a later behind PR is not touched.
reset_fix; pr 9 BLOCKED queue:updating; pr 10 BEHIND; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=pending:running" "merge-proof/resharper=pending:running" "merge-proof/scripts=pending:running"
green 000000000000000000000000000000000000000a
run step
[[ "$(last)" == QUEUE=wait:9 && -z "$(mech)" ]] || { show; fail "a front with a suite in flight waits, and nothing else moves"; }

# No suite is dispatched when nothing is behind.
reset_fix; pr 4 CLEAN; pr 5 BLOCKED; write_prs; green 0000000000000000000000000000000000000004; green 0000000000000000000000000000000000000005
run step
[[ "$rc" -eq 0 && "$(last)" == QUEUE=idle && -z "$(writes)" ]] || { show; fail "an up-to-date queue does not update or dispatch"; }

# A first completed failure waits. The automatic rerun has not finished, so the PR is not stuck.
reset_fix; pr 9 BLOCKED queue:updating; pr 10 BEHIND; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=failure:failed" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
green 000000000000000000000000000000000000000a
runs 0000000000000000000000000000000000000009 headless-suite.yml 1 completed failure
run step
[[ "$(last)" == QUEUE=wait:9 && -z "$(mech)" ]] || { show; fail "attempt 1 failure waits and does not stick or skip to the next PR"; }

# No run listed yet is also not a final red.
reset_fix; pr 9 BLOCKED queue:updating; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/scripts=failure:failed" "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree"
run step
[[ "$(last)" == QUEUE=wait:9 && -z "$(mech)" ]] || { show; fail "a failure with no run listed yet waits"; }

# The second failure is final: stick, one comment, and do not start the next PR.
reset_fix; pr 9 BLOCKED queue:updating; pr 10 BEHIND; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree" "merge-proof/scripts=failure:failed"
green 000000000000000000000000000000000000000a
runs 0000000000000000000000000000000000000009 script-suite.yml 2 completed failure
run step
[[ "$(last)" == QUEUE=stuck:9 ]] || { show; fail "a second script-suite failure sticks the front"; }
want="pr edit 9 --repo o/r --remove-label queue:updating
pr edit 9 --repo o/r --add-label queue:stuck"
[[ "$(mech)" == "$want" ]] || { show; fail "stuck swaps the labels and does not update the next PR"; }
grep -q "landing-queue stuck sha=0000000000000000000000000000000000000009" "$GH_LOG" || { show; fail "the stuck comment names the head"; }
c0="$(comments)"
run step
[[ "$(comments)" == "$c0" && "$(last)" == QUEUE=stuck:9 ]] || { show; fail "a second pass does not repeat the stuck comment"; }

# A cancelled run is final (no automatic rerun) and sticks.
reset_fix; pr 9 BLOCKED queue:updating; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=error:run cancelled or timed out" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
runs 0000000000000000000000000000000000000009 headless-suite.yml 1 completed cancelled
run step
[[ "$(last)" == QUEUE=stuck:9 ]] || { show; fail "a cancelled headless run sticks the front"; }

# A green open front waits for the actual merge; the next PR is not updated early.
reset_fix; pr 8 BLOCKED queue:updating; pr 9 CLEAN; pr 10 BEHIND; write_prs
green 0000000000000000000000000000000000000008; green 0000000000000000000000000000000000000009; green 000000000000000000000000000000000000000a
run step
[[ "$rc" -eq 0 && "$(last)" == QUEUE=wait:8 && -z "$(mech)" ]] \
  || { show; fail "green front stays owned until it leaves the queue"; }

# External admission waits release the front. The queue never writes an instruction.
for reason in owed-open unresolved after:5; do
  reset_fix; pr 9 BLOCKED queue:updating; pr 10 BEHIND; write_prs
  st 0000000000000000000000000000000000000009 "land-check=pending:$reason" \
    "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
  green 000000000000000000000000000000000000000a
  run step
  [[ "$(head -n 1 "$TMP/out")" == QUEUE=released:9 && "$(last)" == QUEUE=updated:10 ]] \
    || { show; fail "external wait $reason releases the front"; }
  grep -q "^pr edit 9 --repo o/r --remove-label queue:updating$" "$GH_LOG" || { show; fail "external wait removes ownership"; }
  if [[ "$reason" == owed-open ]]; then
    grep -q "landing-queue hold sha=0000000000000000000000000000000000000009" "$GH_LOG" || { show; fail "owed-open reports renewal requirement"; }
  fi
done

# Interrupted dispatch: a marked, updated head with an existing headless run and no script run
# receives only the missing script run. The next behind PR is not touched.
reset_fix; pr 9 BLOCKED queue:updating; pr 10 BEHIND; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=pending:running"
green 000000000000000000000000000000000000000a
runs 0000000000000000000000000000000000000009 headless-suite.yml 1 in_progress ""
run step
[[ "$(last)" == QUEUE=wait:9 && "$(mech)" == "workflow run script-suite.yml --repo o/r --ref task/p9" ]] \
  || { show; fail "recover only a missing suite on a marked front"; }

# A base move while proof is pending must not start another branch update.
reset_fix; pr 9 BEHIND queue:updating; pr 10 BEHIND; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=pending:running" "merge-proof/resharper=pending:running" "merge-proof/scripts=pending:running"
green 000000000000000000000000000000000000000a
run step
[[ "$(last)" == QUEUE=wait:9 && -z "$(mech)" ]] || { show; fail "stale front waits for existing proofs"; }

# A newer run takes precedence over an older run with more retry attempts.
reset_fix; pr 9 BLOCKED queue:updating; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=failure:failed" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
printf '%s\n' '{"workflow_runs":[{"created_at":"2026-12-06T01:00:00Z","run_attempt":1,"status":"in_progress","conclusion":null},{"created_at":"2026-12-06T00:00:00Z","run_attempt":2,"status":"completed","conclusion":"failure"}]}' > "$FIX/runs-0000000000000000000000000000000000000009-headless-suite.yml"
run step
[[ "$(last)" == QUEUE=wait:9 && -z "$(mech)" ]] || { show; fail "latest run means latest creation time, not maximum retry count"; }

# A missed land-check completion gets a single dispatch after the three proofs are green.
reset_fix; pr 9 BLOCKED queue:updating; write_prs
st 0000000000000000000000000000000000000009 "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
run step
[[ "$(last)" == QUEUE=wait:9 && "$(mech)" == "workflow run land-check.yml --repo o/r --ref main -f pr=9" ]] \
  || { show; fail "missing land-check gets one dispatch"; }
: > "$GH_LOG"; run step
[[ "$(last)" == QUEUE=wait:9 && -z "$(writes)" ]] || { show; fail "no recursive land-check dispatch for this head"; }

# Land-check failure sticks. The queue does not post a status of its own.
reset_fix; pr 9 BLOCKED queue:updating; write_prs
st 0000000000000000000000000000000000000009 "land-check=failure:owed-malformed" \
  "merge-proof/headless=success:tree" "merge-proof/resharper=success:tree" "merge-proof/scripts=success:tree"
run step
[[ "$(last)" == QUEUE=stuck:9 ]] || { show; fail "a land-check failure sticks the front"; }
! grep -q "statuses/" "$GH_LOG" || { show; fail "the queue posts no commit status"; }

# Timeout sticks a front that is not behind, and a second pass does not comment again.
reset_fix; pr 9 BLOCKED queue:updating; write_prs; events "2000-01-01T00:00:00Z"
run step
[[ "$(last)" == QUEUE=stuck:9 ]] || { show; fail "a front past the timeout sticks"; }
c0="$(comments)"
run step
[[ "$(comments)" == "$c0" ]] || { show; fail "the timeout comment is not repeated"; }

# A main move: the front is BEHIND again, so the label comes off and it is updated if still eligible.
reset_fix; pr 9 BEHIND queue:updating; write_prs; green 0000000000000000000000000000000000000009
run step
[[ "$(last)" == QUEUE=updated:9 ]] || { show; fail "a front behind again is picked afresh"; }
first="$(mech)"; first="${first%%$'\n'*}"
[[ "$first" == "pr edit 9 --repo o/r --remove-label queue:updating" ]] \
  || { show; fail "its updating label comes off before the new update"; }
grep -q "workflow run script-suite.yml --repo o/r --ref task/p9" "$GH_LOG" || { show; fail "the fresh update dispatches both suites"; }

# A new head clears stuck and the PR can be updated again. The same sha stays skipped.
reset_fix; pr 9 BEHIND queue:stuck; write_prs; green 0000000000000000000000000000000000000009
note 9 "<!-- landing-queue stuck sha=00000000000000000000000000000000000007d9 --> Landing queue: red."
run step
[[ "$(last)" == QUEUE=updated:9 ]] || { show; fail "a new head clears stuck and re-enters"; }
first="$(mech)"; first="${first%%$'\n'*}"
[[ "$first" == "pr edit 9 --repo o/r --remove-label queue:stuck" ]] \
  || { show; fail "the stuck label comes off when the head moves"; }

reset_fix; pr 9 BEHIND queue:stuck; write_prs; green 0000000000000000000000000000000000000009
note 9 "<!-- landing-queue stuck sha=0000000000000000000000000000000000000009 --> Landing queue: red."
run step
[[ "$(last)" == QUEUE=idle && -z "$(mech)" ]] || { show; fail "stuck on the current head is skipped"; }

# reset takes off only the queue's labels.
reset_fix; echo '{"labels":[{"name":"queue:stuck"},{"name":"queue:conflict"},{"name":"bug"}]}' > "$FIX/view-9.json"
run reset 9
[[ "$(last)" == QUEUE=reset:9 ]] || { show; fail "reset reports the PR"; }
want="pr edit 9 --repo o/r --remove-label queue:stuck
pr edit 9 --repo o/r --remove-label queue:conflict"
[[ "$(writes)" == "$want" ]] || { show; fail "reset removes queue labels only"; }

run step extra
[[ "$rc" -eq 2 ]] || fail "usage error exits 2"

echo "PASS test_landing_queue.sh"
