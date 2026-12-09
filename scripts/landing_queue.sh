#!/usr/bin/env bash
# Landing queue: brings one eligible auto-merge PR up to date with main per pass, then
# dispatches the hosted suites on that branch. GitHub auto-merge merges once land-check
# passes. This script never merges, never posts land-check, never resolves a conflict,
# and never edits a merge instruction.
# Run by .github/workflows/landing-queue.yml from a checkout of main. It talks to GitHub
# through gh only; it does not check out or execute a PR's code. Each pass recomputes
# what is owed from GitHub's current state, so a lost or repeated wake is harmless.
#
# Usage: landing_queue.sh step
#        landing_queue.sh reset <pr>
#   step   one pass over open, non-draft, same-repository PRs into main with GitHub
#          auto-merge enabled, lowest number first (at most 100 open PRs). No branch-name
#          restriction. A head is behind when compare/main...<head> reports behind_by > 0;
#          mergeStateStatus is never read, and a failed compare is infra, never current.
#          1. Reconcile labels. A head that moved off its queue:stuck or queue:conflict
#             marker loses its queue labels. queue:updating beside a terminal label comes
#             off. When several PRs carry queue:updating the lowest keeps it.
#          2. Sweep every member that is not the front, stuck or conflicted: request a
#             land-check verdict when it is pending after:N and #N is MERGED or CLOSED, or
#             when its three proofs are success and land-check is missing or pending
#             hosted|facts|gh.
#          3. Tend the front (queue:updating); nothing else is updated while one exists.
#             - Hosted proofs, judged once per suite workflow against its newest run on the
#               head. All success: go on. Otherwise, by that run: active, or none listed
#               but a status posted → wait; none and no status → dispatch the suite;
#               completed failure at attempt 1 → request the one rerun via rerun-failed.yml
#               (at once for github-actions[bot] runs, RERUN_GRACE_SEC after completion for
#               others); any other completed run → queue:stuck naming the run.
#             - land-check success: behind → release and pick afresh; current → wait for
#               auto-merge. failure → queue:stuck. pending owed-open → hold comment, release;
#               unresolved → release; after:N → request a verdict if #N is MERGED or CLOSED,
#               else release; hosted|facts|gh or missing → request a verdict and wait.
#             - A front that would wait is queue:stuck instead once its newest
#               queue:updating label is UPDATE_TIMEOUT_MIN old.
#          4. With no front, the first member that is not stuck or conflicted, whose
#             land-check and three proofs on its head are success, and which is behind, is
#             updated: queue:updating, then update-branch with expected_head_sha. On error
#             the head is re-read. Moved: keep ownership and track it (QUEUE=wait). Same
#             head and a conflict: queue:conflict, try the next. No longer behind: release,
#             try the next. Otherwise release and exit 1. An unreadable head keeps
#             ownership and exits 1. After the head moves, missing suites are dispatched
#             (a GITHUB_TOKEN push starts neither).
#   reset  removes queue:updating, queue:stuck and queue:conflict from <pr>, records a
#          reset marker that starts a fresh request budget for its head, and dispatches
#          land-check for it. A new head clears stuck/conflict on the next step as well.
#   Requests (land-check verdicts, suite reruns) go out at most once per
#   REQUEST_COOLDOWN_SEC and REQUEST_MAX_ATTEMPTS times per (kind, head, key); cooldown is
#   honoured before exhaustion so an in-flight final attempt is not stuck early. When the
#   attempts are used up the PR is queue:stuck with a comment.
#   Markers, trusted from github-actions[bot] only, one comment per distinct body:
#     <!-- landing-queue updating|stuck|conflict|hold sha=<head> -->
#     <!-- landing-queue reset sha=<head> at=<epoch> -->
#     <!-- landing-queue landcheck|rerun sha=<head> on=<key> at=<epoch> -->
#   key: missing|hosted|facts|gh|after:<n> for landcheck, the run id for rerun. A labelled
#   PR's watched head comes from its own state's marker only. No state file.
# Env: GH_TOKEN, GITHUB_REPOSITORY (owner/repo). Non-negative integers, defaults in
#   parentheses: UPDATE_TIMEOUT_MIN (120), REQUEST_COOLDOWN_SEC (300),
#   REQUEST_MAX_ATTEMPTS (3), RERUN_GRACE_SEC (120), WAIT_RUN_TRIES (12),
#   WAIT_RUN_SECONDS (5). WAIT_RUN_ID with WAIT_RUN_ATTEMPT (optional, set together):
#   before the pass, poll that run attempt until completed, at most WAIT_RUN_TRIES times
#   WAIT_RUN_SECONDS apart, then pass anyway.
# Timing: the head must move within HEAD_POLL_TRIES * HEAD_POLL_SECONDS (24 * 5s) of
#   update-branch or step exits 1 with ownership kept.
# Exit: 0 pass finished · 1 infra (a gh call failed, compare gave no count, update-branch
#   was rejected, or the head did not move) · 2 usage (arguments or env values).
# Stdout: KEY=value trailers only, prose on stderr. The last line is the pass result:
#   QUEUE=idle | wait:<pr> | updated:<pr> | stuck:<pr> | reset:<pr>
#   Earlier lines may be QUEUE=conflict:<pr> or QUEUE=released:<pr>.
set -euo pipefail

UPDATING=queue:updating
STUCK=queue:stuck
CONFLICT=queue:conflict
UPDATE_TIMEOUT_MIN="${UPDATE_TIMEOUT_MIN:-120}"
REQUEST_COOLDOWN_SEC="${REQUEST_COOLDOWN_SEC:-300}"
REQUEST_MAX_ATTEMPTS="${REQUEST_MAX_ATTEMPTS:-3}"
RERUN_GRACE_SEC="${RERUN_GRACE_SEC:-120}"
WAIT_RUN_ID="${WAIT_RUN_ID:-}"
WAIT_RUN_ATTEMPT="${WAIT_RUN_ATTEMPT:-}"
WAIT_RUN_TRIES="${WAIT_RUN_TRIES:-12}"
WAIT_RUN_SECONDS="${WAIT_RUN_SECONDS:-5}"
HEAD_POLL_TRIES=24
HEAD_POLL_SECONDS=5
REPO="${GITHUB_REPOSITORY:?GITHUB_REPOSITORY is required}"
BOT='github-actions[bot]'
PROOFS=(merge-proof/headless merge-proof/resharper merge-proof/scripts)
SUITES=(headless-suite.yml script-suite.yml)
TIMEOUT_WHY="it has not landed ${UPDATE_TIMEOUT_MIN} minutes after its branch update"
declare -A STATUS_TSV=()
ST_STATE="" ST_DESC="" PV="" PV_ARG=""

usage() { echo "Usage: landing_queue.sh step | reset <pr>" >&2; exit 2; }
infra() { echo "landing_queue: $1" >&2; exit 1; }
say() { echo "landing_queue: $1" >&2; }

check_env() {
  local v
  for v in UPDATE_TIMEOUT_MIN REQUEST_COOLDOWN_SEC REQUEST_MAX_ATTEMPTS RERUN_GRACE_SEC WAIT_RUN_TRIES WAIT_RUN_SECONDS; do
    [[ "${!v}" =~ ^[0-9]+$ ]] || { echo "landing_queue: $v must be a non-negative integer" >&2; exit 2; }
  done
  [[ -z "$WAIT_RUN_ID$WAIT_RUN_ATTEMPT" || ( "$WAIT_RUN_ID" =~ ^[1-9][0-9]*$ && "$WAIT_RUN_ATTEMPT" =~ ^[1-9][0-9]*$ ) ]] \
    || { echo "landing_queue: WAIT_RUN_ID and WAIT_RUN_ATTEMPT must both be positive integers" >&2; exit 2; }
}

suite_contexts() {
  case "$1" in
    headless-suite.yml) printf '%s\n' merge-proof/headless merge-proof/resharper ;;
    script-suite.yml) printf '%s\n' merge-proof/scripts ;;
  esac
}

members() {
  gh pr list --repo "$REPO" --base main --state open --limit 100 \
    --json number,headRefName,headRefOid,isDraft,isCrossRepository,autoMergeRequest,labels \
    --jq 'map(select(.autoMergeRequest != null and (.isDraft | not) and (.isCrossRepository | not)))
          | sort_by(.number) | .[]
          | [.number, .headRefName, .headRefOid, ([.labels[].name] | join(","))] | @tsv'
}

# Parent shell only: a cache filled inside $(...) is lost when the subshell exits.
load_statuses() {
  local out
  [[ -z "${STATUS_TSV[$1]+x}" ]] || return 0
  out="$(gh api "repos/$REPO/commits/$1/status?per_page=100" \
    --jq '.statuses[] | [.context, .state, .description] | @tsv')" || return 1
  STATUS_TSV[$1]="$out"
}

# read_status <sha> <context> sets ST_STATE and ST_DESC, both empty when the context has no status.
read_status() {
  local c s d
  [[ -n "${STATUS_TSV[$1]+x}" ]] || infra "statuses for $1 read before load_statuses"
  ST_STATE="" ST_DESC=""
  while IFS=$'\t' read -r c s d; do
    if [[ "$c" == "$2" ]]; then ST_STATE="$s" ST_DESC="$d"; return 0; fi
  done <<< "${STATUS_TSV[$1]}"
  return 0
}

proofs_green() {
  local c
  for c in "${PROOFS[@]}"; do
    read_status "$1" "$c"
    [[ "$ST_STATE" == success ]] || return 1
  done
}

all_green() {
  read_status "$1" land-check
  [[ "$ST_STATE" == success ]] || return 1
  proofs_green "$1"
}

# Conclusion is last: @tsv leaves it empty while a run is active, and IFS tabs collapse.
latest_run() {
  gh api "repos/$REPO/actions/workflows/$2/runs?head_sha=$1&per_page=20" \
    --jq 'if (.workflow_runs | length) == 0 then empty else (.workflow_runs | max_by(.created_at) | [.id, .run_attempt, .status, .actor.login, .updated_at, (.conclusion // "")] | @tsv) end'
}

behind_by() {
  local out
  out="$(gh api "repos/$REPO/compare/main...$1?per_page=1" --jq .behind_by)" || return 1
  [[ "$out" =~ ^[0-9]+$ ]] || return 1
  printf '%s\n' "$out"
}

pr_state() { gh pr view "$1" --repo "$REPO" --json state --jq .state; }

# proof_verdict <sha> <workflow> sets PV to ok|wait|dispatch|rerun|stick and PV_ARG to the
# run id (rerun) or the reason (stick). Returns 1 when gh fails. Statuses must be loaded.
proof_verdict() {
  local sha="$1" wf="$2" c bad="" posted=0 line id attempt rs actor updated conc upd
  PV=ok PV_ARG=""
  for c in $(suite_contexts "$wf"); do
    read_status "$sha" "$c"
    [[ -z "$ST_STATE" ]] || posted=1
    [[ "$ST_STATE" == success || -n "$bad" ]] || bad="$c is ${ST_STATE:-missing}"
  done
  [[ -n "$bad" ]] || return 0
  line="$(latest_run "$sha" "$wf")" || return 1
  if [[ -z "$line" ]]; then
    if [[ "$posted" -eq 1 ]]; then PV=wait; else PV=dispatch; fi
    return 0
  fi
  IFS=$'\t' read -r id attempt rs actor updated conc <<< "$line"
  if [[ "$rs" != completed ]]; then PV=wait; return 0; fi
  case "$conc" in
    failure)
      if [[ "$attempt" != 1 ]]; then
        PV=stick PV_ARG="\`$wf\` run $id failed on \`${sha:0:7}\` ($bad) and its automatic rerun is done"
        return 0
      fi
      upd="$(date -u -d "$updated" +%s)" || return 1
      if [[ "$actor" == "$BOT" ]] || (( $(date -u +%s) - upd >= RERUN_GRACE_SEC )); then
        PV=rerun PV_ARG="$id"
      else
        PV=wait
      fi ;;
    success|neutral|skipped)
      PV=stick PV_ARG="\`$wf\` run $id finished $conc on \`${sha:0:7}\` but $bad" ;;
    *)
      PV=stick PV_ARG="\`$wf\` run $id ended ${conc:-without a conclusion} on \`${sha:0:7}\` ($bad)" ;;
  esac
}

has_label() { [[ ",$1," == *",$2,"* ]]; }
label() { gh pr edit "$1" --repo "$REPO" --add-label "$2" >/dev/null || infra "could not label #$1 $2"; }
unlabel() { gh pr edit "$1" --repo "$REPO" --remove-label "$2" >/dev/null || infra "could not unlabel #$1 $2"; }

drop_label() {
  local out="" part IFS=','
  for part in $1; do
    [[ "$part" == "$2" || -z "$part" ]] || out="${out:+$out,}$part"
  done
  printf '%s\n' "$out"
}

without_queue_labels() {
  local labels="$1" out="" part
  [[ -n "$labels" ]] || return 0
  local IFS=','
  for part in $labels; do
    case "$part" in
      "$UPDATING"|"$STUCK"|"$CONFLICT"|"") ;;
      *) out="${out:+$out,}$part" ;;
    esac
  done
  printf '%s\n' "$out"
}

clear_queue_labels() {
  local pr="$1" labels="$2" l
  for l in "$UPDATING" "$STUCK" "$CONFLICT"; do
    if has_label "$labels" "$l"; then unlabel "$pr" "$l"; fi
  done
}

queue_comment_bodies() {
  gh api --paginate "repos/$REPO/issues/$1/comments" \
    --jq '.[] | select(.user.login == "github-actions[bot]" and (.body | test("^<!-- landing-queue (updating|stuck|conflict|hold|landcheck|rerun|reset) sha=[0-9a-f]{40}( on=[a-z0-9:]+)?( at=[0-9]+)? -->"))) | .body'
}

comment_once() {
  local pr="$1" body="$2" existing
  existing="$(queue_comment_bodies "$pr")" || infra "could not read #$pr's comments"
  if [[ $'\n'"$existing"$'\n' == *$'\n'"$body"$'\n'* ]]; then return 0; fi
  gh pr comment "$pr" --repo "$REPO" --body "$body" >/dev/null || infra "could not comment on #$pr"
}

# watch_sha <pr> <state>: the newest head that state's marker names, empty when none.
watch_sha() {
  local existing line found="" rest
  existing="$(queue_comment_bodies "$1")" || return 1
  while IFS= read -r line; do
    case "$line" in
      "<!-- landing-queue $2 sha="*)
        rest="${line#* sha=}"
        found="${rest%% *}" ;;
    esac
  done <<< "$existing"
  printf '%s\n' "$found"
}

labelled_minutes_ago() {
  local at since
  at="$(gh api --paginate "repos/$REPO/issues/$1/events" \
    --jq ".[] | select(.event == \"labeled\" and .label.name == \"$UPDATING\") | .created_at" | tail -n 1)" || return 1
  [[ -n "$at" ]] || { echo 0; return 0; }
  since="$(date -u -d "$at" +%s)" || return 1
  echo $(( ($(date -u +%s) - since) / 60 ))
}

timed_out() {
  local m
  m="$(labelled_minutes_ago "$1")" || infra "could not read #$1's events"
  [[ "$m" -ge "$UPDATE_TIMEOUT_MIN" ]]
}

park() {
  label "$1" "$STUCK"
  comment_once "$1" "<!-- landing-queue stuck sha=$2 --> Landing queue: $3. The queue skips this PR until its branch gets a new push or an explicit reset."
}

stick() {
  unlabel "$1" "$UPDATING"
  park "$1" "$2" "$3"
  echo "QUEUE=stuck:$1"
}

mark_conflict() {
  local pr="$1" branch="$2" sha="$3"
  label "$pr" "$CONFLICT"
  comment_once "$pr" "<!-- landing-queue conflict sha=$sha --> Landing queue: \`$branch\` conflicts with main, so the queue cannot update it. Merge main into it and push; the queue picks it up again."
  echo "QUEUE=conflict:$pr"
}

# request_gate <pr> <kind> <sha> <key>: 0 send now, 1 cooling down, 2 attempts used up.
request_gate() {
  local pr="$1" kind="$2" sha="$3" key="$4" bodies line n=0 newest=0 at re=' at=([0-9]+) -->'
  bodies="$(queue_comment_bodies "$pr")" || infra "could not read #$pr's comments"
  while IFS= read -r line; do
    if [[ "$line" == "<!-- landing-queue reset sha=$sha "* ]]; then
      n=0
      newest=0
      if [[ "$kind" == landcheck && "$line" =~ $re ]]; then newest="${BASH_REMATCH[1]}"; fi
      continue
    fi
    [[ "$line" == "<!-- landing-queue $kind sha=$sha on=$key "* ]] || continue
    n=$((n + 1))
    at=0
    if [[ "$line" =~ $re ]]; then at="${BASH_REMATCH[1]}"; fi
    if [[ "$at" -gt "$newest" ]]; then newest="$at"; fi
  done <<< "$bodies"
  if [[ "$newest" -gt 0 && $(( $(date -u +%s) - newest )) -lt "$REQUEST_COOLDOWN_SEC" ]]; then return 1; fi
  [[ "$n" -lt "$REQUEST_MAX_ATTEMPTS" ]] || return 2
  return 0
}

# 0 requested or cooling down, 2 attempts used up.
refresh_land_check() {
  local pr="$1" sha="$2" key="$3" rc=0
  request_gate "$pr" landcheck "$sha" "$key" || rc=$?
  [[ "$rc" -ne 1 ]] || return 0
  [[ "$rc" -ne 2 ]] || return 2
  gh workflow run land-check.yml --repo "$REPO" --ref main -f pr="$pr" >/dev/null \
    || infra "could not dispatch land-check for #$pr"
  gh pr comment "$pr" --repo "$REPO" --body "<!-- landing-queue landcheck sha=$sha on=$key at=$(date -u +%s) --> Landing queue: requested a fresh land-check verdict for this head (\`$key\`)." >/dev/null \
    || infra "could not comment on #$pr"
}

# 0 requested or cooling down, 2 attempts used up.
request_rerun() {
  local pr="$1" sha="$2" wf="$3" id="$4" rc=0
  request_gate "$pr" rerun "$sha" "$id" || rc=$?
  [[ "$rc" -ne 1 ]] || return 0
  [[ "$rc" -ne 2 ]] || return 2
  gh workflow run rerun-failed.yml --repo "$REPO" --ref main -f run_id="$id" >/dev/null \
    || infra "could not request the rerun of $wf run $id for #$pr"
  gh pr comment "$pr" --repo "$REPO" --body "<!-- landing-queue rerun sha=$sha on=$id at=$(date -u +%s) --> Landing queue: requested the one automatic rerun of \`$wf\` run $id." >/dev/null \
    || infra "could not comment on #$pr"
}

dispatch_owed() {
  local branch="$1" sha="$2" wf
  for wf in "${SUITES[@]}"; do
    proof_verdict "$sha" "$wf" || infra "could not read $wf runs on $sha"
    [[ "$PV" == dispatch ]] || continue
    gh workflow run "$wf" --repo "$REPO" --ref "$branch" >/dev/null \
      || infra "could not dispatch $wf on $branch"
  done
}

# 0 when the pass ends here, 1 when the caller should try the next candidate.
update() {
  local pr="$1" branch="$2" sha="$3" err head="" n i
  label "$pr" "$UPDATING"
  if ! err="$(gh api -X PUT "repos/$REPO/pulls/$pr/update-branch" -f expected_head_sha="$sha" 2>&1)"; then
    head="$(gh api "repos/$REPO/pulls/$pr" --jq .head.sha)" && [[ "$head" =~ ^[0-9a-f]{40}$ ]] \
      || infra "update-branch on #$pr failed ($err) and its head could not be re-read; it keeps $UPDATING"
    if [[ "$head" != "$sha" ]]; then
      say "#$pr's head moved to ${head:0:7} during update-branch ($err); tracking it."
      comment_once "$pr" "<!-- landing-queue updating sha=$head --> Landing queue: tracking the branch head for hosted proofs."
      echo "QUEUE=wait:$pr"
      return 0
    fi
    if [[ "${err,,}" == *conflict* ]]; then
      unlabel "$pr" "$UPDATING"
      mark_conflict "$pr" "$branch" "$sha"
      return 1
    fi
    n="$(behind_by "$sha")" || infra "update-branch on #$pr failed ($err) and compare failed; it keeps $UPDATING"
    unlabel "$pr" "$UPDATING"
    if [[ "$n" -eq 0 ]]; then
      say "#$pr is already current with main ($err)."
      return 1
    fi
    infra "update-branch on #$pr failed: $err"
  fi
  for i in $(seq 1 "$HEAD_POLL_TRIES"); do
    head="$(gh api "repos/$REPO/pulls/$pr" --jq .head.sha)" || infra "could not read #$pr's head"
    if [[ "$head" == "$sha" ]]; then
      sleep "$HEAD_POLL_SECONDS"
      continue
    fi
    break
  done
  [[ -n "$head" && "$head" != "$sha" ]] || infra "#$pr's head did not move within $((HEAD_POLL_TRIES * HEAD_POLL_SECONDS))s of update-branch"
  comment_once "$pr" "<!-- landing-queue updating sha=$head --> Landing queue: tracking the branch head for hosted proofs."
  load_statuses "$head" || infra "could not read #$pr's statuses"
  dispatch_owed "$branch" "$head"
  echo "QUEUE=updated:$pr"
}

release_front() { unlabel "$1" "$UPDATING"; echo "QUEUE=released:$1"; }

wait_front() {
  if timed_out "$1"; then stick "$1" "$2" "$TIMEOUT_WHY"; else echo "QUEUE=wait:$1"; fi
}

refresh_front() {
  local pr="$1" sha="$2" key="$3" rc=0
  if timed_out "$pr"; then stick "$pr" "$sha" "$TIMEOUT_WHY"; return 0; fi
  refresh_land_check "$pr" "$sha" "$key" || rc=$?
  if [[ "$rc" -eq 2 ]]; then
    stick "$pr" "$sha" "land-check gave no verdict past \`$key\` on \`${sha:0:7}\` after $REQUEST_MAX_ATTEMPTS requests"
  else
    echo "QUEUE=wait:$pr"
  fi
}

# 0 when the pass ends at the front, 1 when the pass should pick.
tend_front() {
  local pr="" branch="" sha="" labels="" wf o kind id n s rc
  local -a owed=()
  while IFS=$'\t' read -r pr branch sha labels; do
    if [[ -n "$pr" ]] && has_label "$labels" "$UPDATING"; then break; fi
    pr=""
  done <<< "$CLEAN_ROWS"
  [[ -n "$pr" ]] || return 1
  load_statuses "$sha" || infra "could not read #$pr's statuses"
  for wf in "${SUITES[@]}"; do
    proof_verdict "$sha" "$wf" || infra "could not read $wf runs for #$pr"
    case "$PV" in
      ok) ;;
      stick) stick "$pr" "$sha" "$PV_ARG"; return 0 ;;
      *) owed+=("$PV $wf $PV_ARG") ;;
    esac
  done
  if [[ ${#owed[@]} -gt 0 ]]; then
    if timed_out "$pr"; then stick "$pr" "$sha" "$TIMEOUT_WHY"; return 0; fi
    for o in "${owed[@]}"; do
      read -r kind wf id <<< "$o"
      case "$kind" in
        dispatch)
          gh workflow run "$wf" --repo "$REPO" --ref "$branch" >/dev/null \
            || infra "could not dispatch $wf on $branch" ;;
        rerun)
          rc=0
          request_rerun "$pr" "$sha" "$wf" "$id" || rc=$?
          if [[ "$rc" -eq 2 ]]; then
            stick "$pr" "$sha" "the rerun of \`$wf\` run $id was requested $REQUEST_MAX_ATTEMPTS times and never started"
            return 0
          fi ;;
      esac
    done
    echo "QUEUE=wait:$pr"
    return 0
  fi
  read_status "$sha" land-check
  case "$ST_STATE" in
    success)
      n="$(behind_by "$sha")" || infra "could not compare #$pr's head ${sha:0:7} with main"
      if [[ "$n" -gt 0 ]]; then
        unlabel "$pr" "$UPDATING"
        say "#$pr is behind main again with a green verdict; picking afresh."
        return 1
      fi
      wait_front "$pr" "$sha" ;;
    failure)
      stick "$pr" "$sha" "land-check failed on \`${sha:0:7}\` ($ST_DESC)" ;;
    pending)
      case "$ST_DESC" in
        owed-open)
          comment_once "$pr" "<!-- landing-queue hold sha=$sha --> Landing queue: this head needs a renewed merge instruction. Other PRs may proceed."
          release_front "$pr"
          return 1 ;;
        after:*)
          n="${ST_DESC#after:}"
          if [[ "$n" =~ ^[1-9][0-9]*$ ]]; then
            s="$(pr_state "$n")" || infra "could not read #$n's state"
            if [[ "$s" == MERGED || "$s" == CLOSED ]]; then refresh_front "$pr" "$sha" "after:$n"; return 0; fi
          fi
          release_front "$pr"
          return 1 ;;
        unresolved)
          release_front "$pr"
          return 1 ;;
        hosted|facts|gh) refresh_front "$pr" "$sha" "$ST_DESC" ;;
        *) wait_front "$pr" "$sha" ;;
      esac ;;
    '') refresh_front "$pr" "$sha" missing ;;
    *) wait_front "$pr" "$sha" ;;
  esac
  return 0
}

sweep() {
  local pr branch sha labels key n s rc
  while IFS=$'\t' read -r pr branch sha labels; do
    [[ -n "$pr" ]] || continue
    if has_label "$labels" "$UPDATING" || has_label "$labels" "$STUCK" || has_label "$labels" "$CONFLICT"; then continue; fi
    load_statuses "$sha" || infra "could not read #$pr's statuses"
    read_status "$sha" land-check
    key=""
    if [[ "$ST_STATE" == pending && "$ST_DESC" =~ ^after:([1-9][0-9]*)$ ]]; then
      n="${BASH_REMATCH[1]}"
      s="$(pr_state "$n")" || infra "could not read #$n's state"
      if [[ "$s" == MERGED || "$s" == CLOSED ]]; then key="after:$n"; fi
    elif [[ -z "$ST_STATE" ]]; then
      key=missing
    elif [[ "$ST_STATE" == pending && "$ST_DESC" =~ ^(hosted|facts|gh)$ ]]; then
      key="$ST_DESC"
    fi
    if [[ -n "$key" && "$key" != after:* ]] && ! proofs_green "$sha"; then key=""; fi
    [[ -n "$key" ]] || continue
    rc=0
    refresh_land_check "$pr" "$sha" "$key" || rc=$?
    if [[ "$rc" -eq 2 ]]; then
      park "$pr" "$sha" "land-check gave no verdict past \`$key\` on \`${sha:0:7}\` after $REQUEST_MAX_ATTEMPTS requests"
    fi
  done <<< "$CLEAN_ROWS"
}

# A latency aid for wake-queue dispatches: the pass is correct without it, so it never fails the pass.
wait_for_run() {
  local i st=""
  [[ -n "$WAIT_RUN_ID" ]] || return 0
  for ((i = 1; i <= WAIT_RUN_TRIES; i++)); do
    if ! st="$(gh api "repos/$REPO/actions/runs/$WAIT_RUN_ID/attempts/$WAIT_RUN_ATTEMPT" --jq .status)"; then
      say "could not read run $WAIT_RUN_ID attempt $WAIT_RUN_ATTEMPT; passing without waiting."
      return 0
    fi
    [[ "$st" != completed ]] || return 0
    [[ "$i" -eq "$WAIT_RUN_TRIES" ]] || sleep "$WAIT_RUN_SECONDS"
  done
  say "run $WAIT_RUN_ID attempt $WAIT_RUN_ATTEMPT is still ${st:-unknown}; passing anyway."
}

cmd_step() {
  local pr branch sha labels eff watched term owner="" l n rc
  wait_for_run
  for l in "$UPDATING" "$STUCK" "$CONFLICT"; do
    gh label create "$l" --repo "$REPO" --force --color ededed \
      --description "Landing queue state (scripts/landing_queue.sh)" >/dev/null \
      || infra "could not create label $l"
  done
  QUEUE_ROWS="$(members)" || infra "could not list the queue"
  CLEAN_ROWS=""
  while IFS=$'\t' read -r pr branch sha labels; do
    [[ -n "$pr" ]] || continue
    eff="$labels"
    if has_label "$eff" "$STUCK" || has_label "$eff" "$CONFLICT"; then
      term=conflict
      if has_label "$eff" "$STUCK"; then term=stuck; fi
      watched="$(watch_sha "$pr" "$term")" || infra "could not read #$pr's queue comments"
      if [[ -n "$watched" && "$watched" != "$sha" ]]; then
        say "#$pr's head moved off ${watched:0:7}; clearing queue labels."
        clear_queue_labels "$pr" "$eff"
        eff="$(without_queue_labels "$eff")"
      elif has_label "$eff" "$UPDATING"; then
        say "#$pr carries $UPDATING beside queue:$term; dropping $UPDATING."
        unlabel "$pr" "$UPDATING"
        eff="$(drop_label "$eff" "$UPDATING")"
      fi
    fi
    if has_label "$eff" "$UPDATING"; then
      if [[ -n "$owner" ]]; then
        say "#$pr also carries $UPDATING; #$owner keeps the front."
        unlabel "$pr" "$UPDATING"
        eff="$(drop_label "$eff" "$UPDATING")"
      else
        owner="$pr"
        watched="$(watch_sha "$pr" updating)" || infra "could not read #$pr's queue comments"
        if [[ "$watched" != "$sha" ]]; then
          comment_once "$pr" "<!-- landing-queue updating sha=$sha --> Landing queue: tracking the branch head for hosted proofs."
        fi
      fi
    fi
    CLEAN_ROWS+="${pr}"$'\t'"${branch}"$'\t'"${sha}"$'\t'"${eff}"$'\n'
  done <<< "$QUEUE_ROWS"

  sweep
  if tend_front; then return 0; fi
  while IFS=$'\t' read -r pr branch sha labels; do
    [[ -n "$pr" ]] || continue
    if has_label "$labels" "$STUCK" || has_label "$labels" "$CONFLICT"; then continue; fi
    load_statuses "$sha" || infra "could not read #$pr's statuses"
    all_green "$sha" || continue
    n="$(behind_by "$sha")" || infra "could not compare #$pr's head ${sha:0:7} with main"
    [[ "$n" -gt 0 ]] || continue
    rc=0
    update "$pr" "$branch" "$sha" || rc=$?
    [[ "$rc" -ne 0 ]] || return 0
  done <<< "$CLEAN_ROWS"
  echo "QUEUE=idle"
}

cmd_reset() {
  local pr="$1" labels sha l
  labels="$(gh pr view "$pr" --repo "$REPO" --json labels --jq '[.labels[].name] | join(",")')" \
    || infra "could not read #$pr's labels"
  sha="$(gh api "repos/$REPO/pulls/$pr" --jq .head.sha)" && [[ "$sha" =~ ^[0-9a-f]{40}$ ]] \
    || infra "could not read #$pr's head"
  for l in "$UPDATING" "$STUCK" "$CONFLICT"; do
    if has_label "$labels" "$l"; then unlabel "$pr" "$l"; fi
  done
  gh pr comment "$pr" --repo "$REPO" --body "<!-- landing-queue reset sha=$sha at=$(date -u +%s) --> Landing queue: reset queue labels and request budget for this head." >/dev/null \
    || infra "could not comment on #$pr"
  gh workflow run land-check.yml --repo "$REPO" --ref main -f pr="$pr" >/dev/null \
    || infra "could not dispatch land-check for #$pr"
  echo "QUEUE=reset:$pr"
}

case "${1:-}" in
  step) [[ $# -eq 1 ]] || usage; check_env; cmd_step ;;
  reset) [[ $# -eq 2 && "$2" =~ ^[1-9][0-9]*$ ]] || usage; cmd_reset "$2" ;;
  *) usage ;;
esac
