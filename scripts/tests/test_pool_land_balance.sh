#!/usr/bin/env bash
set -euo pipefail
# covers: scripts/agent_worktree_pool.sh

# A formerly exempt prefab-only change must not contact GitHub.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
POOL="$SCRIPT_DIR/../agent_worktree_pool.sh"

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
fail() { echo "FAIL: $1" >&2; [[ ! -f "$TMP/out" ]] || cat "$TMP/out" "$TMP/err" >&2; exit 1; }

export WORKTREE_POOL_LOCK_ROOT="$TMP/locks"
export GH_LOG="$TMP/gh.log"
export GIT_AUTHOR_NAME="Pool Test" GIT_AUTHOR_EMAIL=pool-test@example.test
export GIT_COMMITTER_NAME="Pool Test" GIT_COMMITTER_EMAIL=pool-test@example.test
: > "$GH_LOG"
mkdir -p "$TMP/bin" "$WORKTREE_POOL_LOCK_ROOT"

cat > "$TMP/bin/gh" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$GH_LOG"
echo "gh stub: land-balance must not call gh: $*" >&2
exit 1
EOF
chmod +x "$TMP/bin/gh"
export PATH="$TMP/bin:$PATH"

REPO="$TMP/repo"
PREF=src/Game/Assets/Prefabs/Gun.prefab
git init -q -b main "$REPO"
git -C "$REPO" config user.email pool-test@example.test
git -C "$REPO" config user.name "Pool Test"
mkdir -p "$REPO/src/Game/Assets/Prefabs"
printf 'rate: 1\n' > "$REPO/$PREF"
git -C "$REPO" add -A
git -C "$REPO" commit -qm base
git -C "$REPO" checkout -q -b pr-1
printf 'rate: 2\n' > "$REPO/$PREF"
git -C "$REPO" commit -qam "tune gun"
git -C "$REPO" update-ref refs/pull/1/head HEAD
git -C "$REPO" checkout -q main

[[ "$(git -C "$REPO" diff --no-renames --name-status main refs/pull/1/head)" == $'M\t'"$PREF" ]] \
  || fail "fixture: the PR is not a prefab-only edit"
[[ "$(command -v gh)" == "$TMP/bin/gh" ]] || fail "fixture: gh is not the stub"

refs_before="$(git -C "$REPO" show-ref)"
head_before="$(git -C "$REPO" rev-parse HEAD)"
prefab_before="$(git -C "$REPO" show "main:$PREF")"
[[ -z "$(git -C "$REPO" status --porcelain)" ]] || fail "fixture: the repo is dirty before the call"

rc=0
(cd "$REPO" && bash "$POOL" land-balance 1) > "$TMP/out" 2> "$TMP/err" || rc=$?

[[ "$rc" -ne 0 ]] || fail "a prefab-only PR is refused (exit $rc)"
[[ "$(cat "$TMP/out")" == "LAND_BALANCE=refused:retired" ]] || fail "stdout trailer is LAND_BALANCE=refused:retired"
[[ "$(wc -l < "$TMP/out")" -eq 1 ]] || fail "stdout is one trailer line"
grep -q 'gh pr merge --auto --squash 1' "$TMP/err" || fail "stderr names GitHub auto-merge for PR 1"
grep -q 'required hosted proof' "$TMP/err" || fail "stderr names the required hosted proof"
if grep -q 'LAND_BALANCE=' "$TMP/err"; then fail "the trailer stays on stdout"; fi
[[ ! -s "$GH_LOG" ]] || fail "gh was invoked: $(cat "$GH_LOG")"
[[ "$(git -C "$REPO" show-ref)" == "$refs_before" ]] || fail "git refs changed"
[[ "$(git -C "$REPO" rev-parse HEAD)" == "$head_before" ]] || fail "HEAD moved"
[[ "$(git -C "$REPO" show "main:$PREF")" == "$prefab_before" ]] || fail "main took the prefab edit"
[[ -z "$(git -C "$REPO" status --porcelain)" ]] || fail "the worktree changed"
[[ ! -e "$WORKTREE_POOL_LOCK_ROOT/merge-turn.lock" ]] || fail "land-balance took the merge turn"

echo "PASS test_pool_land_balance.sh"
