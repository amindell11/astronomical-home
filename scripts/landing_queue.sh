#!/usr/bin/env bash
# Landing queue: brings one eligible auto-merge PR up to date with main per pass, then
# dispatches the hosted suites on that branch. GitHub auto-merge merges once land-check
# passes. This script never merges, never posts land-check, never resolves a conflict,
# and never edits a merge instruction.
# Run by .github/workflows/landing-queue.yml from a checkout of main. It talks to GitHub
# through gh only; it does not check out or execute a PR's code.
#
# Usage: landing_queue.sh step
#        landing_queue.sh reset <pr>
#   step   one pass over open, non-draft, same-repository PRs into main with GitHub
#          auto-merge enabled, lowest number first (at most 100 open PRs). No branch-name
#          restriction.
#          A PR carrying queue:updating is the front and nothing else is updated:
#            - its head moved: track the new head while retaining queue ownership
#            - a missing proof and no run on this head: dispatch the missing suite
#            - BEHIND or DIRTY after the proofs finish: release and pick afresh
#            - the label is older than UPDATE_TIMEOUT_MIN: queue:updating → queue:stuck,
#              one comment
#            - a proof status is failure or error, and the newest workflow run for that
#              head has completed without an automatic rerun still owed: queue:stuck.
#              A completed failure whose run_attempt is still 1 waits — the hosted suites
#              rerun a first failure once, and that wait must not become a permanent skip.
#              No run listed yet also waits.
#            - a proof status is pending: wait on its existing run.
#            - missing or stale land-check after green proofs: request a fresh verdict once.
#            - green on the current base: wait until the PR leaves the queue.
#            - land-check waits on owed-local, review or merge order: release the front.
#              A renewed instruction, resolved thread or predecessor merge can re-admit it.
#            - land-check failure: queue:stuck, one comment.
#            - otherwise wait.
#          With no front, the first BEHIND or DIRTY PR that is not queue:stuck or
#          queue:conflict, whose land-check on the current head is success, and whose
#          merge-proof/headless, merge-proof/resharper and merge-proof/scripts statuses
#          are success, is the candidate. DIRTY is labelled queue:conflict, commented
#          once, and skipped. BEHIND is update-branch with expected_head_sha. A conflict
#          response is queue:conflict and the next candidate is tried. Queue ownership
#          is recorded before update-branch. After the head moves, dispatch missing
#          headless-suite.yml and script-suite.yml runs (a GITHUB_TOKEN push starts neither).
#          An up-to-date PR is not updated and no suite is dispatched for it.
#   reset  removes queue:updating, queue:stuck and queue:conflict from <pr>. Explicit
#          re-entry; a new head clears stuck/conflict labels on the next step as well.
#   Only queue-bot markers track the head. Comments are one per distinct body. The marker is
#   `<!-- landing-queue <state> sha=<head> -->`. No state file.
# Env: GH_TOKEN, GITHUB_REPOSITORY (owner/repo), UPDATE_TIMEOUT_MIN (default 120).
# Timing: the head must move within HEAD_POLL_TRIES * HEAD_POLL_SECONDS (24 * 5s)
#   or step exits 1. The front is stuck after UPDATE_TIMEOUT_MIN from its newest
#   queue:updating label event.
# Exit: 0 pass finished · 1 infra (a gh call failed, or the head did not move) · 2 usage.
# Stdout: KEY=value trailers only, prose on stderr. The last line is the pass result:
#   QUEUE=idle | wait:<pr> | updated:<pr> | stuck:<pr> | reset:<pr>
#   Earlier lines may be QUEUE=conflict:<pr> or QUEUE=released:<pr>.
set -euo pipefail

UPDATING=queue:updating
STUCK=queue:stuck
CONFLICT=queue:conflict
UPDATE_TIMEOUT_MIN="${UPDATE_TIMEOUT_MIN:-120}"
HEAD_POLL_TRIES=24
HEAD_POLL_SECONDS=5
REPO="${GITHUB_REPOSITORY:?GITHUB_REPOSITORY is required}"
PROOFS=(merge-proof/headless merge-proof/resharper merge-proof/scripts)

usage() { echo "Usage: landing_queue.sh step | reset <pr>" >&2; exit 2; }
infra() { echo "landing_queue: $1" >&2; exit 1; }
say() { echo "landing_queue: $1" >&2; }

members() {
  gh pr list --repo "$REPO" --base main --state open --limit 100 \
    --json number,headRefName,headRefOid,isDraft,isCrossRepository,autoMergeRequest,mergeStateStatus,labels \
    --jq 'map(select(.autoMergeRequest != null and (.isDraft | not) and (.isCrossRepository | not)))
          | sort_by(.number) | .[]
          | [.number, .headRefName, .headRefOid, .mergeStateStatus, ([.labels[].name] | join(","))] | @tsv'
}

# status <sha> <context> → "<state>\t<description>" of that context, empty when none.
status() {
  local out line
  out="$(gh api "repos/$REPO/commits/$1/status" \
    --jq ".statuses[] | select(.context == \"$2\") | [.state, .description] | @tsv")" || return 1
  IFS= read -r line <<< "$out" || true
  printf '%s\n' "$line"
}

# Newest workflow run for this head: "<attempt>\t<status>\t<conclusion>", empty when none.
latest_run() {
  gh api "repos/$REPO/actions/workflows/$2/runs?head_sha=$1&per_page=20" \
    --jq 'if (.workflow_runs | length) == 0 then empty else (.workflow_runs | max_by(.created_at) | [.run_attempt, .status, .conclusion] | @tsv) end'
}

workflow_for() {
  case "$1" in
    merge-proof/scripts) printf '%s\n' script-suite.yml ;;
    *) printf '%s\n' headless-suite.yml ;;
  esac
}

# proof_gate <sha> <workflow> → "stick" or "wait" on stdout. Exit 1 when gh fails.
# A first completed failure waits: an automatic rerun is still owed. Anything completed
# that will not be rerun (second failure, cancel, timeout) is final.
proof_gate() {
  local sha="$1" wf="$2" line attempt st conc
  line="$(latest_run "$sha" "$wf")" || return 1
  [[ -n "$line" ]] || { echo wait; return 0; }
  IFS=$'\t' read -r attempt st conc <<< "$line"
  [[ "$st" == completed ]] || { echo wait; return 0; }
  case "$conc" in
    success|neutral|skipped) echo wait ;;
    failure)
      if [[ "$attempt" =~ ^[0-9]+$ && "$attempt" -lt 2 ]]; then echo wait; else echo stick; fi ;;
    *) echo stick ;;
  esac
}

has_label() { [[ ",$1," == *",$2,"* ]]; }
label() { gh pr edit "$1" --repo "$REPO" --add-label "$2" >/dev/null || infra "could not label #$1 $2"; }
unlabel() { gh pr edit "$1" --repo "$REPO" --remove-label "$2" >/dev/null || infra "could not unlabel #$1 $2"; }

queue_comment_bodies() {
  gh api --paginate "repos/$REPO/issues/$1/comments" \
    --jq '.[] | select(.user.login == "github-actions[bot]" and (.body | test("^<!-- landing-queue (updating|stuck|conflict|hold|landcheck) sha=[0-9a-f]{40} -->"))) | .body'
}

comment_once() {
  local pr="$1" body="$2" existing
  existing="$(queue_comment_bodies "$pr")" || infra "could not read #$pr's comments"
  if [[ $'\n'"$existing"$'\n' == *$'\n'"$body"$'\n'* ]]; then return 0; fi
  gh pr comment "$pr" --repo "$REPO" --body "$body" >/dev/null || infra "could not comment on #$pr"
}

# Newest queue-comment sha for this PR, empty when none.
watch_sha() {
  local existing line found="" rest
  existing="$(queue_comment_bodies "$1")" || return 1
  while IFS= read -r line; do
    case "$line" in
      *"<!-- landing-queue "*" sha="*)
        rest="${line#* sha=}"
        found="${rest%% *}" ;;
    esac
  done <<< "$existing" || true
  printf '%s\n' "$found"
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

labelled_minutes_ago() {
  local at now then
  at="$(gh api --paginate "repos/$REPO/issues/$1/events" \
    --jq ".[] | select(.event == \"labeled\" and .label.name == \"$UPDATING\") | .created_at" | tail -n 1)" \
    || infra "could not read #$1's events"
  [[ -n "$at" ]] || { echo 0; return; }
  now="$(date -u +%s)"
  then="$(date -u -d "$at" +%s)" || infra "could not parse #$1's label time"
  echo $(( (now - then) / 60 ))
}

stick() {
  local pr="$1" sha="$2" why="$3"
  unlabel "$pr" "$UPDATING"
  label "$pr" "$STUCK"
  comment_once "$pr" "<!-- landing-queue stuck sha=$sha --> Landing queue: $why. The queue skips this PR until its branch gets a new push or an explicit reset."
  echo "QUEUE=stuck:$pr"
}

mark_conflict() {
  local pr="$1" branch="$2" sha="$3"
  label "$pr" "$CONFLICT"
  comment_once "$pr" "<!-- landing-queue conflict sha=$sha --> Landing queue: \`$branch\` conflicts with main, so the queue cannot update it. Merge main into it and push; the queue picks it up again."
  echo "QUEUE=conflict:$pr"
}

# 0 when land-check and the three proof statuses on this head are success, 1 when not, 2 when gh failed.
all_green() {
  local sha="$1" c st
  st="$(status "$sha" land-check)" || return 2
  [[ "${st%%$'\t'*}" == success ]] || return 1
  for c in "${PROOFS[@]}"; do
    st="$(status "$sha" "$c")" || return 2
    [[ "${st%%$'\t'*}" == success ]] || return 1
  done
}

dispatch_missing() {
  local branch="$1" sha="$2" wf c st run missing
  for wf in headless-suite.yml script-suite.yml; do
    missing=0
    for c in "${PROOFS[@]}"; do
      [[ "$(workflow_for "$c")" == "$wf" ]] || continue
      st="$(status "$sha" "$c")" || infra "could not read $c on $sha"
      [[ -n "$st" ]] || missing=1
      if [[ "${st%%$'\t'*}" == pending ]]; then missing=0; break; fi
    done
    [[ "$missing" -eq 1 ]] || continue
    run="$(latest_run "$sha" "$wf")" || infra "could not read $wf runs on $sha"
    [[ -z "$run" ]] || continue
    gh workflow run "$wf" --repo "$REPO" --ref "$branch" >/dev/null \
      || infra "could not dispatch $wf on $branch"
  done
}

# 0 updated, 1 conflict (caller tries the next PR).
update() {
  local pr="$1" branch="$2" sha="$3" err head="" i
  label "$pr" "$UPDATING"
  if ! err="$(gh api -X PUT "repos/$REPO/pulls/$pr/update-branch" -f expected_head_sha="$sha" 2>&1)"; then
    if [[ "$err" == *conflict* ]]; then
      unlabel "$pr" "$UPDATING"
      mark_conflict "$pr" "$branch" "$sha"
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
  dispatch_missing "$branch" "$head"
  echo "QUEUE=updated:$pr"
}

refresh_land_check() {
  local pr="$1" sha="$2" existing body
  body="<!-- landing-queue landcheck sha=$sha --> Landing queue: requested a fresh land-check verdict for this head."
  existing="$(queue_comment_bodies "$pr")" || infra "could not read #$pr's comments"
  [[ $'\n'"$existing"$'\n' != *$'\n'"$body"$'\n'* ]] || return 0
  gh workflow run land-check.yml --repo "$REPO" --ref main -f pr="$pr" >/dev/null \
    || infra "could not dispatch land-check for #$pr"
  comment_once "$pr" "$body"
}

# 0 when waiting or stuck. 1 when the pass should pick.
tend_front() {
  local pr branch sha state labels decision stuck_on c st wf g land
  while IFS=$'\t' read -r pr branch sha state labels; do
    [[ -n "$pr" ]] || continue
    has_label "$labels" "$UPDATING" || continue
    if [[ "$(labelled_minutes_ago "$pr")" -ge "$UPDATE_TIMEOUT_MIN" ]]; then
      stick "$pr" "$sha" "it has not landed ${UPDATE_TIMEOUT_MIN} minutes after its branch update"
      return 0
    fi
    decision=go
    stuck_on=""
    for c in "${PROOFS[@]}"; do
      st="$(status "$sha" "$c")" || infra "could not read #$pr's statuses"
      case "${st%%$'\t'*}" in
        success) ;;
        failure|error|'')
          wf="$(workflow_for "$c")"
          g="$(proof_gate "$sha" "$wf")" || infra "could not read $wf runs for #$pr"
          if [[ "$g" == stick ]]; then
            decision=stick
            stuck_on="$c"
            break
          fi
          decision=wait ;;
        *) decision=wait ;;
      esac
    done
    if [[ "$decision" == stick ]]; then
      stick "$pr" "$sha" "the hosted proof \`$stuck_on\` is red on \`${sha:0:7}\` and its automatic rerun is done"
      return 0
    fi
    if [[ "$decision" == wait ]]; then
      dispatch_missing "$branch" "$sha"
      echo "QUEUE=wait:$pr"
      return 0
    fi
    land="$(status "$sha" land-check)" || infra "could not read #$pr's statuses"
    if [[ "$state" == BEHIND || "$state" == DIRTY ]]; then
      unlabel "$pr" "$UPDATING"
      say "#$pr is $state again; picking afresh."
      return 1
    fi
    case "${land%%$'\t'*}" in
      success)
        echo "QUEUE=wait:$pr"
        return 0 ;;
      failure)
        stick "$pr" "$sha" "land-check failed on \`${sha:0:7}\` (${land#*$'\t'})"
        return 0 ;;
      pending)
        case "${land#*$'\t'}" in
          owed-open|unresolved|after:*)
            if [[ "${land#*$'\t'}" == owed-open ]]; then
              comment_once "$pr" "<!-- landing-queue hold sha=$sha --> Landing queue: this head needs a renewed merge instruction. Other PRs may proceed."
            fi
            unlabel "$pr" "$UPDATING"
            echo "QUEUE=released:$pr"
            return 1 ;;
          hosted|facts|gh) refresh_land_check "$pr" "$sha" ;;
        esac
        echo "QUEUE=wait:$pr"
        return 0 ;;
      '')
        refresh_land_check "$pr" "$sha"
        echo "QUEUE=wait:$pr"
        return 0 ;;
      *)
        echo "QUEUE=wait:$pr"
        return 0 ;;
    esac
  done <<< "$CLEAN_ROWS"
  return 1
}

cmd_step() {
  local pr branch sha state labels watched eff l rc
  for l in "$UPDATING" "$STUCK" "$CONFLICT"; do
    gh label create "$l" --repo "$REPO" --force --color ededed \
      --description "Landing queue state (scripts/landing_queue.sh)" >/dev/null \
      || infra "could not create label $l"
  done
  QUEUE_ROWS="$(members)" || infra "could not list the queue"
  CLEAN_ROWS=""
  while IFS=$'\t' read -r pr branch sha state labels; do
    [[ -n "$pr" ]] || continue
    eff="$labels"
    if has_label "$labels" "$UPDATING" || has_label "$labels" "$STUCK" || has_label "$labels" "$CONFLICT"; then
      watched="$(watch_sha "$pr")" || infra "could not read #$pr's queue comment"
      if has_label "$labels" "$UPDATING"; then
        if [[ "$watched" != "$sha" ]]; then
          comment_once "$pr" "<!-- landing-queue updating sha=$sha --> Landing queue: tracking the branch head for hosted proofs."
        fi
      elif [[ -n "$watched" && "$watched" != "$sha" ]]; then
        say "#$pr's head moved off ${watched:0:7}; clearing queue labels."
        clear_queue_labels "$pr" "$labels"
        eff="$(without_queue_labels "$labels")"
      fi
    fi
    CLEAN_ROWS+="${pr}"$'\t'"${branch}"$'\t'"${sha}"$'\t'"${state}"$'\t'"${eff}"$'\n'
  done <<< "$QUEUE_ROWS"

  if tend_front; then return 0; fi
  while IFS=$'\t' read -r pr branch sha state labels; do
    [[ -n "$pr" ]] || continue
    [[ "$state" == BEHIND || "$state" == DIRTY ]] || continue
    if has_label "$labels" "$STUCK" || has_label "$labels" "$CONFLICT"; then continue; fi
    rc=0
    all_green "$sha" || rc=$?
    [[ "$rc" -ne 2 ]] || infra "could not read #$pr's statuses"
    [[ "$rc" -eq 0 ]] || continue
    if [[ "$state" == DIRTY ]]; then
      mark_conflict "$pr" "$branch" "$sha"
      continue
    fi
    if update "$pr" "$branch" "$sha"; then return 0; fi
  done <<< "$CLEAN_ROWS"
  echo "QUEUE=idle"
}

cmd_reset() {
  local pr="$1" labels l
  labels="$(gh pr view "$pr" --repo "$REPO" --json labels --jq '[.labels[].name] | join(",")')" \
    || infra "could not read #$pr's labels"
  for l in "$UPDATING" "$STUCK" "$CONFLICT"; do
    if has_label "$labels" "$l"; then unlabel "$pr" "$l"; fi
  done
  echo "QUEUE=reset:$pr"
}

case "${1:-}" in
  step) [[ $# -eq 1 ]] || usage; cmd_step ;;
  reset) [[ $# -eq 2 && "$2" =~ ^[1-9][0-9]*$ ]] || usage; cmd_reset "$2" ;;
  *) usage ;;
esac
