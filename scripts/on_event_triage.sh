#!/usr/bin/env bash
set -euo pipefail

# On-event triage of one issue (arc #617 Slice-2): board add + Status Triage, the one-priority
# rule and `needs-triage` run here deterministically; the retry / premise / dead-pointer checks
# and the board-kind sort run in a read-only `claude -p` whose structured verdict this script
# renders into the issue's one marked note and, for a confident kind, into the Status of an item
# still in Triage. Claude holds Read/Grep/Glob only; every tracker write is a `gh` call below.
#
# Usage: on_event_triage.sh --event <event-json-path> [--dry-run]
#   <event-json-path>  the Actions payload ($GITHUB_EVENT_PATH): an `issues` event carries
#                      .action, .issue and (edited) .changes; a workflow_dispatch carries
#                      .inputs.issue_number and is triaged like `opened`.
#   --dry-run          reads only: every write is printed as a WRITE= line and run nowhere.
# Env:  GH_TOKEN (issue reads, labels, comment) · PROJECTS_TOKEN (board reads + mutations;
#       classic PAT, `project` scope only — GITHUB_TOKEN cannot mutate a user-owned project) ·
#       CLAUDE_CODE_OAUTH_TOKEN (claude -p) · GITHUB_REPOSITORY (owner/repo; default `gh repo
#       view`) · GITHUB_STEP_SUMMARY (optional: the closing report is appended there) ·
#       TRIAGE_RETRY_SLEEP (seconds before the one retry of a rate-limited write; default 60).
# Exit: 0 done — including every early exit (closed issue, non-allowlisted author, edit gate
#       skipped) · 1 infra (gh or claude failed, verdict unparsable, PROJECTS_TOKEN absent on a
#       live run) · 2 usage.
# Stdout trailers, one per line, stable:
#   ISSUE=<n>  GATE=<closed|non-allowlisted|edit-skipped|run>  VERDICT=<none|clean|findings>
#   WRITE=<gh command>  (one per write, applied or — dry run — printed)  WRITES=<count>
#   DRY_RUN=<0|1>  TOKENS_IN=  TOKENS_OUT=  TOKENS_CACHE=  COST_USD=
# Prose to stderr.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=lib/board.sh
. "$SCRIPT_DIR/lib/board.sh"
# shellcheck source=lib/tracker_writes.sh
. "$SCRIPT_DIR/lib/tracker_writes.sh"
PROMPT_FILE="$SCRIPT_DIR/../.claude/skills/issue-triage/on-event.md"

ALLOWLIST="amindell11"
BOT_LOGIN="github-actions[bot]"
MARKER="<!-- on-event-triage -->"
CLAUDE_MODEL="claude-opus-5-5"
CLAUDE_MAX_TURNS=12

VERDICT_SCHEMA='{"type":"object","additionalProperties":false,"properties":{"retry_of":{"type":["integer","null"]},"retry_evidence":{"type":"string"},"premise_holds":{"type":"boolean"},"premise_evidence":{"type":"string"},"dead_pointers":{"type":"array","items":{"type":"object","additionalProperties":false,"properties":{"path":{"type":"string"},"replacement":{"type":["string","null"]}},"required":["path","replacement"]}},"kind":{"type":"string","enum":["mechanical","complex","judgement","visual","bugs"]},"kind_confident":{"type":"boolean"},"kind_reason":{"type":"string"}},"required":["retry_of","retry_evidence","premise_holds","premise_evidence","dead_pointers","kind","kind_confident","kind_reason"]}'

usage() { echo "Usage: on_event_triage.sh --event <event-json-path> [--dry-run]" >&2; exit 2; }
infra() { echo "on_event_triage: $1" >&2; exit 1; }
say() { echo "on_event_triage: $1" >&2; }

EVENT="" DRY_RUN=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --event) [[ $# -ge 2 ]] || usage; EVENT="$2"; shift 2 ;;
    --dry-run) DRY_RUN=1; shift ;;
    *) usage ;;
  esac
done
[[ -n "$EVENT" && -f "$EVENT" ]] || usage

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
DATE="$(date -u +%F)"
REPO="${GITHUB_REPOSITORY:-$(gh repo view --json nameWithOwner --jq .nameWithOwner)}"

# One Python per run: a process spawn is costly on Git Bash.
coproc python3 "$SCRIPT_DIR/on_event_triage_helper.py" "$TMP" "$EVENT" "$PROMPT_FILE"
PY_OUT="${COPROC[0]}" PY_IN="${COPROC[1]}"
ask() {
  local IFS=$'\t' ack
  printf '%s\n' "$*" >&"$PY_IN"
  read -r ack <&"$PY_OUT" || infra "triage helper failed on: $1"
  . "$TMP/reply.sh"
}

run_write() { if log_write "$*"; then gh_retry "$@"; fi; }
board_write() { if log_write "$*  (PROJECTS_TOKEN)"; then GH_TOKEN="$PROJECTS_TOKEN" gh_retry "$@"; fi; }

finish() {
  local gate="$1" verdict="$2"
  echo "GATE=$gate"
  echo "VERDICT=$verdict"
  echo "WRITES=$WRITES"
  echo "DRY_RUN=$DRY_RUN"
  echo "TOKENS_IN=${TOKENS_IN:-0}"
  echo "TOKENS_OUT=${TOKENS_OUT:-0}"
  echo "TOKENS_CACHE=${TOKENS_CACHE:-0}"
  echo "COST_USD=${COST_USD:-0}"
  if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
    {
      echo "## On-event triage #$NUMBER"
      echo "- Gate: \`$gate\` · Verdict: \`$verdict\` · Dry run: $DRY_RUN"
      echo "- Writes ($WRITES):"
      printf '%s\n' "${SUMMARY_LINES[@]:-- none}"
      echo "- Usage: in=${TOKENS_IN:-0} out=${TOKENS_OUT:-0} cache=${TOKENS_CACHE:-0} cost_usd=${COST_USD:-0}"
    } >> "$GITHUB_STEP_SUMMARY"
  fi
  exit 0
}

# ---- Event ------------------------------------------------------------------------------------
ask event
echo "ISSUE=$NUMBER"
say "issue #$NUMBER, action=$ACTION, dry_run=$DRY_RUN"

gh issue view "$NUMBER" --repo "$REPO" --json number,title,body,state,author,labels,assignees,id \
  > "$TMP/issue.json" || infra "gh issue view $NUMBER failed"

ask issue

[[ "$STATE" != CLOSED ]] || { say "closed issue, nothing to do"; finish closed none; }

# ---- Labels -----------------------------------------------------------------------------------
needs_triage() {
  [[ " $LABELS " == *" needs-triage "* ]] || run_write gh issue edit "$NUMBER" --repo "$REPO" --add-label needs-triage
}

if [[ "$AUTHOR" != "$ALLOWLIST" ]]; then
  say "author '$AUTHOR' is not allowlisted: board add, Status Triage, needs-triage only"
  needs_triage
else
  pris=()
  for l in $LABELS; do [[ "$l" != pri:* ]] || pris+=("$l"); done
  if [[ ${#pris[@]} -gt 1 ]]; then
    gh api "repos/$REPO/issues/$NUMBER/events" --paginate --slurp > "$TMP/events.json" || infra "gh api issue events failed"
    ask keep "${pris[@]}"
    say "one-priority rule: keeping $keep (added last)"
    for p in "${pris[@]}"; do
      [[ "$p" == "$keep" ]] || run_write gh issue edit "$NUMBER" --repo "$REPO" --remove-label "$p"
    done
  elif [[ ${#pris[@]} -eq 0 ]]; then
    needs_triage
  fi
fi

# ---- Board ------------------------------------------------------------------------------------
ITEM_ID="" CURRENT_OPTION=""
board_lookup() {
  GH_TOKEN="$PROJECTS_TOKEN" gh api graphql -F id="$NODE_ID" -f query='query($id: ID!) { node(id: $id) { ... on Issue { projectItems(first: 50) { nodes { id project { id } fieldValueByName(name: "Status") { ... on ProjectV2ItemFieldSingleSelectValue { optionId } } } } } } }' \
    > "$TMP/board.json" || infra "board query failed"
  ask board "$BOARD_PROJECT_ID"
}
# Any other Status is the owner's placement, which automation never moves.
sortable() { [[ -z "$CURRENT_OPTION" || "$CURRENT_OPTION" == "$BOARD_STATUS_TRIAGE" ]]; }
set_status() {
  board_write gh api graphql -f query="mutation { updateProjectV2ItemFieldValue(input: {projectId: \"$BOARD_PROJECT_ID\", itemId: \"$ITEM_ID\", fieldId: \"$BOARD_STATUS_FIELD_ID\", value: {singleSelectOptionId: \"$1\"}}) { projectV2Item { id } } }"
}
if [[ -n "${PROJECTS_TOKEN:-}" ]]; then
  board_lookup
else
  [[ "$DRY_RUN" -eq 1 ]] || infra "PROJECTS_TOKEN is not set (board reads and writes need it)"
  say "PROJECTS_TOKEN absent: board membership unknown, printing the add + Triage mutations"
fi
if [[ -z "$ITEM_ID" ]]; then
  board_write gh api graphql -f query="mutation { addProjectV2ItemById(input: {projectId: \"$BOARD_PROJECT_ID\", contentId: \"$NODE_ID\"}) { item { id } } }"
  [[ "$DRY_RUN" -eq 1 ]] || board_lookup
  ITEM_ID="${ITEM_ID:-<item-id>}"
fi
[[ -n "$CURRENT_OPTION" ]] || set_status "$BOARD_STATUS_TRIAGE"

[[ "$AUTHOR" == "$ALLOWLIST" ]] || finish non-allowlisted none

# ---- Edit gate --------------------------------------------------------------------------------
if [[ "$ACTION" == edited && "$TITLE_CHANGED" -eq 0 ]]; then
  gate_open=0
  [[ "$HAS_OLD_BODY" -eq 0 ]] || ask gate
  if [[ "$gate_open" -eq 0 ]]; then
    say "edit gate: no title change and no new path-like token — checks wait for the sweep"
    finish edit-skipped none
  fi
fi

# ---- Claude -----------------------------------------------------------------------------------
gh issue list --repo "$REPO" --state closed --limit 1000 --json number,title,closedAt > "$TMP/closed.json" \
  || infra "gh issue list --state closed failed"
ask prompt

say "running claude -p ($CLAUDE_MODEL, read-only tools, max $CLAUDE_MAX_TURNS turns)"
claude -p --tools Read,Grep,Glob --json-schema "$VERDICT_SCHEMA" --output-format json \
  --max-turns "$CLAUDE_MAX_TURNS" --model "$CLAUDE_MODEL" < "$TMP/prompt.md" > "$TMP/claude.json" \
  || infra "claude -p exited non-zero: $(head -c 2000 "$TMP/claude.json")"

ask verdict "$DATE" "$ASSIGNED" "$MARKER"
[[ -z "${CLAUDE_ERROR:-}" ]] || infra "$CLAUDE_ERROR"
say "verdict: $FINDINGS finding(s): $VERDICT_JSON"
summary "- Verdict fields: \`$VERDICT_JSON\`"

# ---- Kind -------------------------------------------------------------------------------------
# Claude takes minutes, so a live run re-reads the board: the owner may have moved the item.
if [[ "$KIND_CONFIDENT" -eq 1 ]]; then
  if [[ "$DRY_RUN" -eq 0 ]] && sortable; then board_lookup; fi
  if sortable; then
    set_status "${BOARD_KIND_OPTIONS[$KIND]}"
  else
    say "kind $KIND not written: #$NUMBER is out of Triage, left where the owner put it"
  fi
fi

# ---- Note -------------------------------------------------------------------------------------
gh api "repos/$REPO/issues/$NUMBER/comments" --paginate --slurp > "$TMP/comments.json" || infra "gh api issue comments failed"
ask prior "$BOT_LOGIN" "$MARKER"
if [[ "$FINDINGS" -gt 0 ]]; then
  if [[ -n "$PRIOR_ID" ]]; then
    run_write gh api -X PATCH "repos/$REPO/issues/comments/$PRIOR_ID" -F "body=@$TMP/note.md"
  else
    run_write gh issue comment "$NUMBER" --repo "$REPO" --body-file "$TMP/note.md"
  fi
  [[ "$DRY_RUN" -eq 0 ]] || { say "note (dry run):"; sed 's/^/    /' "$TMP/note.md" >&2; }
  finish run findings
fi
if [[ -n "$PRIOR_ID" ]]; then
  printf '%s\nOn-event triage %s — earlier findings resolved.\n' "$MARKER" "$DATE" > "$TMP/note.md"
  run_write gh api -X PATCH "repos/$REPO/issues/comments/$PRIOR_ID" -F "body=@$TMP/note.md"
fi
finish run clean
