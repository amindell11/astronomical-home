#!/usr/bin/env bash
set -euo pipefail
# covers: scripts/agent_worktree_pool.sh scripts/drain_pick.sh .github/workflows/land-check.yml

# Regression for 'land-check <pr>': the verdict GitHub auto-merge waits on. A green head with
# nothing owed passes whatever its paths and whether or not it contains main; an unticked owed
# item waits unless a recorded instruction covers the head; a red proof, an unresolved thread and
# a draft each get the right STATE and CHECK; a head that moved under the check gives no verdict.
# A merged or closed PR is STATE=skip CHECK=not-open, exit 1, and the workflow posts no status.
# Draft, fork, another base and malformed facts still refuse. The real drain_pick.sh reads
# the PR's facts; gh is a stub that fails closed on any call it does not model and never merges.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
POOL="$SCRIPT_DIR/../agent_worktree_pool.sh"
WORKFLOW="$SCRIPT_DIR/../../.github/workflows/land-check.yml"

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP" 2>/dev/null || true' EXIT
fail() { echo "FAIL: $1" >&2; exit 1; }

export FIX="$TMP/fix" ORIGIN="$TMP/origin.git" PRIMARY="$TMP/primary" GH_LOG="$TMP/gh.log"
export GIT_AUTHOR_NAME="Pool Test" GIT_AUTHOR_EMAIL=pool-test@example.test
export GIT_COMMITTER_NAME="Pool Test" GIT_COMMITTER_EMAIL=pool-test@example.test
mkdir -p "$FIX" "$TMP/bin"
: > "$GH_LOG"

# PR <n>'s head branch is task/p<n>; $FIX/head-<n> overrides the head GitHub reports.
# $FIX/hosted is the headless verdict for any commit: green or failure.
cat > "$TMP/bin/gh" <<'EOF2'
#!/usr/bin/env bash
URL=https://github.com/pool-test/repo/actions/runs
args="$*"
case "$1 $2" in
  "pr view")
    if [[ "$args" == *headRefOid* ]]; then
      cat "$FIX/head-$3" 2>/dev/null || git --git-dir="$ORIGIN" rev-parse "refs/heads/task/p$3"
    else
      cat "$FIX/view-$3" 2>/dev/null || printf 'OPEN\tmain\ttask/p%s\tfalse\tfalse\n' "$3"
    fi ;;
  "pr edit") echo "$args" >> "$GH_LOG" ;;
  "api graphql")
    [[ "$args" == *"pullRequest(number"* ]] || { echo "gh stub: unmodelled call: $args" >&2; exit 97; }
    n="${args#*number=}"; cat "$FIX/facts-${n%% *}.json" ;;
  "api repos/pool-test/repo/commits/"*)
    sha="${2#repos/pool-test/repo/commits/}"; sha="${sha%%/*}"
    tree="$(git --git-dir="$ORIGIN" rev-parse "$sha^{tree}")"
    if [[ "$args" == *merge-proof/resharper* ]]; then
      printf 'success\037tree=%s baseTree=%s files=1 unity=0 blocking=0\037%s/98\n' "$tree" "$(git --git-dir="$ORIGIN" rev-parse 'main^{tree}')" "$URL"
    elif [[ "$(cat "$FIX/hosted")" == green ]]; then
      printf 'success\037tree=%s total=5 passed=5 skipped=0\037%s/98\n' "$tree" "$URL"
    else
      printf 'failure\037headless suite failed - see run\037%s/97\n' "$URL"
    fi ;;
  "api --silent") printf '%s\n' "$args" >> "${STATUS_LOG:-$GH_LOG}" ;;
  *) echo "gh stub: unmodelled call: $args" >&2; exit 97 ;;
esac
EOF2
# No real normalizer: a C# delta reads as code, as it would with powershell missing.
printf '#!/usr/bin/env bash\nexit 1\n' > "$TMP/bin/powershell.exe"
chmod +x "$TMP/bin/gh" "$TMP/bin/powershell.exe"
export PATH="$TMP/bin:$PATH"
export WORKTREE_POOL_LOCK_ROOT="$TMP/locks"

git init -q --bare -b main "$ORIGIN"
git clone -q "$ORIGIN" "$PRIMARY"
git -C "$PRIMARY" config remote.origin.url "https://github.com/pool-test/repo.git"
git -C "$PRIMARY" config "url.$ORIGIN.insteadOf" "https://github.com/pool-test/repo.git"
echo base > "$PRIMARY/README.md"
git -C "$PRIMARY" add -A
git -C "$PRIMARY" commit -qm init
git -C "$PRIMARY" push -q origin main
git clone -q "$ORIGIN" "$FIX/mover"
cd "$PRIMARY"

source "$SCRIPT_DIR/fixtures/land_prs.sh"

move_main() {
  git -C "$FIX/mover" fetch -q origin && git -C "$FIX/mover" reset -q --hard origin/main
  echo "$RANDOM" > "$FIX/mover/moved-$RANDOM.txt"
  git -C "$FIX/mover" add -A && git -C "$FIX/mover" commit -qm "main moves" && git -C "$FIX/mover" push -q origin HEAD:main
}
# check <n>: leaves the PR in $n, the output in $TMP/out and the exit code in $rc.
check() {
  n="$1" rc=0
  bash "$POOL" land-check "$1" > "$TMP/out" 2> "$TMP/err" || rc=$?
}
show() { echo "--- stdout:"; cat "$TMP/out"; echo "--- stderr:"; cat "$TMP/err"; } >&2
field() { sed -n "s/^$1=//p" "$TMP/out"; }
expect() {
  local state="$1" reason="$2" why="$3" want_rc=1
  [[ "$state" == success ]] && want_rc=0
  [[ "$rc" -eq "$want_rc" && "$(field STATE)" == "$state" && "$(field CHECK)" == "$reason" ]] \
    || { show; fail "$why: STATE=$state CHECK=$reason, exit $want_rc (rc=$rc)"; }
  [[ "$(field SHA)" == "$(cat "$FIX/head-$n" 2>/dev/null || git --git-dir="$ORIGIN" rev-parse "refs/heads/task/p$n")" ]] \
    || { show; fail "$why: SHA names the head GitHub reports"; }
}
# Runs the workflow's own publish tail on the captured verdict.
# Status writes land in the status log; skip and no verdict write none.
publish() {
  local dir="$TMP/publish"
  rm -rf "$dir"
  mkdir -p "$dir"
  cp "$TMP/out" "$dir/out.txt"
  : > "$TMP/status.log"
  : > "$dir/summary"
  python3 - "$WORKFLOW" "$dir/post.sh" <<'PY'
import pathlib, sys
text = pathlib.Path(sys.argv[1]).read_text()
marker = 'sha="$(sed -n'
start = text.find(marker)
if start < 0:
    raise SystemExit("workflow publish tail not found")
line = text.rfind("\n", 0, start) + 1
indent = start - line
body = []
for raw in text[line:].splitlines():
    if raw.strip() == "":
        body.append("")
        continue
    if len(raw) - len(raw.lstrip(" ")) < indent:
        break
    body.append(raw[indent:])
with open(sys.argv[2], "w", newline="\n") as out:
    out.write("\n".join(body) + "\n")
PY
  PUB_RC=0
  (
    cd "$dir"
    STATUS_LOG="$TMP/status.log" \
      GITHUB_REPOSITORY=pool-test/repo \
      GITHUB_STEP_SUMMARY="$dir/summary" \
      RUN_URL=https://example.test/run \
      bash ./post.sh > "$dir/pub.out" 2> "$dir/pub.err"
  ) || PUB_RC=$?
}
show_pub() {
  echo "--- publish stdout:"; cat "$TMP/publish/pub.out" 2>/dev/null || true
  echo "--- publish stderr:"; cat "$TMP/publish/pub.err" 2>/dev/null || true
  echo "--- status log:"; cat "$TMP/status.log" 2>/dev/null || true
} >&2
assert_posted() {
  local state="$1" check="$2" why="$3"
  publish
  [[ "$PUB_RC" -eq 0 && -s "$TMP/status.log" ]] \
    || { show_pub; fail "$why: workflow posts $state"; }
  grep -F -q -- "-f state=$state" "$TMP/status.log" \
    || { show_pub; fail "$why: status state is $state"; }
  grep -F -q -- "-f description=$check" "$TMP/status.log" \
    || { show_pub; fail "$why: status description is $check"; }
}
assert_skipped() {
  publish
  [[ "$PUB_RC" -eq 0 && ! -s "$TMP/status.log" ]] \
    || { show_pub; fail "$1: workflow posts no status"; }
  grep -F -q "skip (not-open); no status posted" "$TMP/publish/pub.out" \
    || { show_pub; fail "$1: workflow records the skip"; }
}
assert_no_verdict() {
  publish
  [[ "$PUB_RC" -eq 1 && ! -s "$TMP/status.log" ]] \
    || { show_pub; fail "$1: a missing verdict posts nothing and fails"; }
}
echo green > "$FIX/hosted"
OWED=$'## Test status\n\n### Owed local\n\n- [ ] eyes: the hangar looks right\n'

pr_branch 1 'a.txt=one\n'
facts 1 - - "$NONE"
check 1
expect success green "a green head with nothing owed, no instruction and no review"
assert_posted success green "a pass"

echo failure > "$FIX/hosted"
check 1
echo green > "$FIX/hosted"
expect pending hosted "a red proof status"

# view_says <view row>: checks PR 1 while GitHub describes it so
view_says() {
  printf "$1\n" > "$FIX/view-1"
  check 1
  rm -f "$FIX/view-1"
}
view_says 'OPEN\tmain\ttask/p1\ttrue\tfalse'
expect failure draft "a draft"
assert_posted failure draft "a draft"
view_says 'OPEN\tmain\ttask/p1\tfalse\ttrue'
expect failure fork "a head from a fork"
assert_posted failure fork "a head from a fork"
view_says 'OPEN\tdev\ttask/p1\tfalse\tfalse'
expect failure base "a PR against another base"
assert_posted failure base "a PR against another base"
view_says 'MERGED\tmain\ttask/p1\tfalse\tfalse'
expect skip not-open "a merged PR admits no verdict"
assert_skipped "a merged PR"
view_says 'CLOSED\tmain\ttask/p1\tfalse\tfalse'
expect skip not-open "a closed PR admits no verdict"
assert_skipped "a closed PR"

git -C "$PRIMARY" rev-parse origin/main > "$FIX/head-1"
check 1
rm -f "$FIX/head-1"
[[ "$rc" -eq 1 && -z "$(field STATE)" ]] || { show; fail "a head that moved under the check gives no verdict"; }
assert_no_verdict "a head that moved under the check"

move_main
check 1
expect success green "a head that does not contain main"

facts 1 - - "$NONE" 1
check 1
expect pending unresolved "an unresolved review thread"

facts 1 - - "$OWED"
check 1
expect pending owed-open "an unticked owed item with no instruction"
assert_posted pending owed-open "a pending verdict"

facts 1 "$(head_of 1)" - "$OWED"
check 1
expect success instruction "an unticked owed item with an instruction on the head"

printf 'not-json\n' > "$FIX/facts-1.json"
check 1
expect pending facts "malformed facts stay a refusal"
assert_posted pending facts "malformed facts"

pr_branch 2 'b.txt=two\n' 'README.md=reworded\n'
facts 2 "$(head_of 2 "~1")" - "$OWED"
check 2
expect success instruction "an instruction covering through a doc-only delta"

pr_branch 3 'c.txt=three\n' 'c.txt=changed\n'
facts 3 "$(head_of 3 "~1")" - "$OWED"
check 3
expect pending owed-open "an instruction behind a code delta does not cover the head"

pr_branch 4 '.github/workflows/x.yml=on: push\n' 'scripts/x.sh=echo\n' '.githooks/pre-push=echo\n'
facts 4 - - "$NONE"
check 4
expect success green "a landing diff touching .github/, scripts/ and .githooks/"

[[ ! -s "$GH_LOG" ]] || { cat "$GH_LOG" >&2; fail "land-check edits no PR"; }

echo "PASS test_pool_land_check.sh"
