# shellcheck shell=bash
# The write log of merge_reconcile.sh, on_event_triage.sh and decision_reconcile.sh: every write is
# printed as a WRITE= line, counted and listed in the job summary, and a dry run stops there.
# Sourced, never run; it reads the caller's DRY_RUN and reports through its say and infra.

SUMMARY_LINES=()
WRITES=0
summary() { SUMMARY_LINES+=("$1"); }

# log_write <text>: 0 when the caller should now run the write, 1 on a dry run.
log_write() {
  echo "WRITE=$1"
  summary "- \`$1\`"
  WRITES=$((WRITES + 1))
  [[ "$DRY_RUN" -eq 0 ]]
}

RETRY_SLEEP="${TRIAGE_RETRY_SLEEP:-60}"
# One retry after a minute on a rate-limited write (doc/agents/issue-tracker.md § Operations).
gh_retry() {
  local err
  if err="$("$@" 2>&1 >/dev/null)"; then return 0; fi
  if [[ "$err" == *"403"* || "$err" == *"rate limit"* ]]; then
    say "rate limited, retrying in ${RETRY_SLEEP}s: $err"
    sleep "$RETRY_SLEEP"
    "$@" >/dev/null || infra "write failed after retry: $*"
  else
    infra "write failed: $* — $err"
  fi
}
