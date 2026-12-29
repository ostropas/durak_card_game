#!/usr/bin/env bash
set -euo pipefail

usage() {
  cat <<'EOF'
Checks the client in the Unity Editor that has it open: imports changed files, compiles them,
prints compile errors and the console errors that appeared since. Returns when all of it is done.

Usage: tools/unity-check.sh [--tests [filter]]
  --tests [filter]   then run the EditMode tests: all, or those whose name contains the filter

Env:  UNITY_PROJECT_PATH   the project to check (default: client/ of this checkout)
Exit: 0 compiled and no test failed (console errors are only printed), 1 compile errors or
      failed tests, 2 bad arguments, 3 the check could not run
EOF
}

could_not_run() {
  echo "could not run: $*" >&2
  exit 3
}

failure_message() {
  jq -er '.errors[0].message // empty' "$1" 2>/dev/null || cat "$work/stderr"
}

# Unlike --format json, --result-only waits out an Editor that is busy reloading scripts.
query_editor() {
  unity command "$@" --result-only 2>"$work/stderr" >"$work/answer.json" ||
    could_not_run "$(failure_message "$work/answer.json")"
  cat "$work/answer.json"
}

require_edit_mode() {
  local state play_mode
  state=$(query_editor editor status) || exit $?
  play_mode=$(jq -r '.playMode' <<<"$state")
  [ "$play_mode" = stopped ] || could_not_run "the Editor is $play_mode; stop Play Mode and release Pause first"
}

compile() {
  unity recompile --timeout 300 --format json >"$work/compile.json" 2>"$work/stderr" || true
  if jq -e '.data.failed == true' "$work/compile.json" >/dev/null 2>&1; then
    jq -r '"compile: \(.data.errors | length) errors", (.data.errors[] | "  " + .raw)' "$work/compile.json"
    exit 1
  fi
  jq -e '.success' "$work/compile.json" >/dev/null 2>&1 ||
    could_not_run "$(failure_message "$work/compile.json")"
  jq -r '"compile: ok, \(.data.warnings | length) warnings"' "$work/compile.json"
}

print_console_errors_since() {
  local entries
  entries=$(query_editor console get --level error --tail "$console_capacity" \
    --since "$(jq -r '.cursor' <<<"$1")" --since-session "$(jq -r '.session' <<<"$1")") || exit $?
  jq -r "$first_project_frame"'
    "console: \(.entries | length) new errors",
    (.entries[:20][] | "  " + (.message | split("\n")[0]), project_frame),
    (.entries | length - 20 | select(. > 0) | "  and \(.) later ones")' <<<"$entries"
}

print_test_results() {
  jq -rs "$first_project_frame"'
    "tests: " + (group_by(.status) | map("\(length) \(.[0].status | ascii_downcase)") | join(", ")),
    (.[] | select(.status == "Failed") | "  " + .fullName, (.message | rtrimstr("\n") | split("\n")[] | "    " + .), project_frame)
  ' "$work/tests.jsonl"
}

run_tests() {
  local arguments=(--mode editor --timeout 600)
  [ -z "$1" ] || arguments+=(--filter "$1")
  local exit_code=0
  unity command test run "${arguments[@]}" --format json >"$work/tests.jsonl" 2>"$work/stderr" || exit_code=$?

  if jq -es 'length > 0 and all(has("status"))' "$work/tests.jsonl" >/dev/null 2>&1; then
    print_test_results
  elif [ "$exit_code" -eq 0 ]; then
    could_not_run "tests: the Editor returned no results"
  fi
  if jq -es 'any(.status == "Failed")' "$work/tests.jsonl" >/dev/null 2>&1; then
    exit 1
  fi
  [ "$exit_code" -ne 0 ] || return 0

  if grep -E '[0-9]+ of [0-9]+ tests failed' "$work/stderr"; then
    exit 1
  fi
  could_not_run "tests: $(failure_message "$work/tests.jsonl")"
}

with_tests=false
filter=''
case "${1:-}" in
  '') [ $# -eq 0 ] || { usage >&2; exit 2; } ;;
  --tests) with_tests=true; filter="${2:-}"; [ $# -le 2 ] || { usage >&2; exit 2; } ;;
  -h | --help) usage; exit 0 ;;
  *) usage >&2; exit 2 ;;
esac

for tool in unity jq; do
  command -v "$tool" >/dev/null || could_not_run "$tool is not installed"
done

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
export UNITY_PROJECT_PATH="${UNITY_PROJECT_PATH:-$root/client}"
export UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_AGENT_HINTS=1

console_capacity=2000
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

first_project_frame='def project_frame:
  [(.stackTrace // "") | split("\n")[] | select(contains("Assets/_Project/"))][0] // empty
  | "    " + (capture("(?<at>Assets/_Project/[^ )]+)").at);'

require_edit_mode
console_before=$(query_editor console status) || exit $?
compile
print_console_errors_since "$console_before"
if $with_tests; then
  run_tests "$filter"
fi
