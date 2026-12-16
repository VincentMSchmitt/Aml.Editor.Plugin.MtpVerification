#!/bin/bash
# Stops what the user's AI workers never do (Agent Instruction Rules): skipping Git hooks,
# merging or auto-merging a pull request, pushing to main.
cmd=$(jq -r '.tool_input.command // empty')
skip='--no-verify|core\.hooksPath|(^|[[:space:];&|(])SKIP=|pre-commit[[:space:]]+uninstall'
short_n='git([[:space:]]+-[cC][[:space:]]+[^[:space:]]+)*[[:space:]]+commit([[:space:]][^;&|]*)?[[:space:]]-[a-zA-Z]*n[a-zA-Z]*([[:space:]]|$)'
merge='gh[[:space:]]+pr[[:space:]]+merge|/pulls/[0-9]+/merge|enablePullRequestAutoMerge|mergePullRequest'
push_main='git([[:space:]]+-[cC][[:space:]]+[^[:space:]]+)*[[:space:]]+push([[:space:]][^;&|]*)?[[:space:]]\+?([^[:space:];&|]*:)?(refs/heads/)?main([[:space:];&|]|$)'
block() {
	echo "Blocked: $1 If this is really needed, stop and tell the user." >&2; exit 2
}
grep -qE -- "$skip" <<<"$cmd" || grep -qE -- "$short_n" <<<"$cmd" && block "this would skip the Git hooks. Fix what the hook reports and commit again."
grep -qE -- "$merge" <<<"$cmd" && block "AI workers never merge a pull request or switch on auto-merge; the user does."
grep -qE -- "$push_main" <<<"$cmd" && block "AI workers never push to main; open a pull request."
exit 0
