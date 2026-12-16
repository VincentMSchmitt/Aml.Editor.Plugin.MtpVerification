#!/bin/bash
# Stops what AI workers never do: skipping Git hooks, merging or auto-merging a pull request, pushing to main, and
# creating tags, releases or packages. Claude Code runs it before each Bash or PowerShell command (PreToolUse) and
# passes the call as JSON on stdin. The jq program below prints why the command is blocked, or nothing.

read -r -d '' guard <<'JQ'
# 1. What the command runs. Each step takes the command text and leaves out what it only writes. $escape is the
#    shell's escape character: a backslash in bash, a backtick in PowerShell.

def pattern: if . == "\\" then "\\\\" else . end;  # a character as a regex

# A line that ends in the escape character goes on in the next.
def continuations($escape): gsub(($escape | pattern) + "\\r?\\n"; " ");

# The shells whose input is a command, not text.
def shell: "(?<![\\w.-])(?:(?:ba|z|da)?sh|pwsh|powershell|cmd)(?:\\.exe)?";

# Heredoc and here-string bodies are text, unless a shell reads them (bash <<EOF).
def heredocs:
  gsub("@(?<q>['\"])\\n[\\s\\S]*?\\n\\k<q>@"; " _ ")
  | gsub("(?<![^\\n])(?<head>[^\\n]*?)(?<!<)<<(?!<)-?[ \\t]*(?<q>['\"]?)(?<tag>[^\\s'\"<>;&|()]+)\\k<q>(?<rest>[^\\n]*)"
         + "\\n(?<body>[\\s\\S]*?)\\n[ \\t]*\\k<tag>(?![^\\n])";
      .head + .rest + if .head | test(shell + "(?:\\s+-\\w+)*\\s*$") then "\n" + .body else "" end);

# Quoted text and comments are read left to right, so that an apostrophe in a comment opens no quote. The
# alternatives below are tried in this order at each place.
def double($e): "\"(?:(?!" + $e + ")[^\"]|" + $e + "[\\s\\S])*\"";         # "…", with escaped characters
def comment: "(?<![^\\s;&|(){}])#[^\\n]*";                                # # at the start of a word, to the line end

# jq's gsub gets slow on long text, so the text is cut at the line ends where no quote is open. still_open is the
# quote open at the end of a line ("" for none), given the quote open at its start.
def still_open($quote; $e):
  if $quote == "" then
    (match("^(?:" + comment + "|'[^']*'|" + double($e) + "|[^'\"])*+").length) as $n
    | if $n == length then "" else .[$n:$n + 1] end
  else
    ([match("^(?:" + if $quote == "'" then "[^']" else "(?!" + $e + ")[^\"]|" + $e + "[\\s\\S]" end + ")*+" + $quote)][0]) as $m
    | if $m then .[$m.length:] | still_open(""; $e) else $quote end
  end;
def pieces($escape):
  ($escape | pattern) as $e
  | reduce split("\n")[] as $line ({done: [], lines: [], quote: ""};
      .quote as $before
      | .lines += [$line]
      | .quote = ($line | still_open($before; $e))
      | if .quote == "" then .done += [.lines | join("\n")] | .lines = [] else . end)
  | .done + if .lines == [] then [] else [.lines | join("\n")] end;

# $(…) and, in bash, `…` run a command and leave a word. The word becomes _; the command, between the markers \u0001
# and \u0002, is moved behind the piece by hoist, so that it is checked as a command of its own.
def hoist:
  if index("\u0001") then
    [match("\u0001(?<ran>[^\u0001\u0002]*)\u0002"; "g") | .captures[0].string] as $ran
    | gsub("\u0001[^\u0001\u0002]*\u0002"; "") + "\n" + ($ran | join("\n"))
  else . end;

# In each piece, at each place, the first of these that fits:
# - what a shell is given to run (bash -c "…", eval "…") is read again as a command;
# - a command substitution becomes the word _, and its command is read as one of its own;
# - a quoted single word stays a word, and so does quoted text that sets the hooks setting or is a GraphQL mutation;
# - other quoted text, with a space in it or empty, becomes the word _ (a command substitution in "…" still runs);
# - a comment goes.
def words($escape):
  ($escape | pattern) as $e
  | ($escape == "\\") as $bash
  | ("\\$\\((?<sub>[^()]*)\\)" + if $bash then "|`(?<tick>[^`]*)`" else "" end) as $substitution
  | def quoted($name): "\"(?<" + $name + ">(?:(?!" + $e + ")[^\"]|" + $e + "[\\s\\S])*)\"";
    def unescape: if index($escape) then gsub($e + "(?<c>[\\s\\S])"; .c) else . end;
    def substitutes: index("$(") or ($bash and index("`"));
    def ran: "\u0001" + (words($escape) | hoist) + "\u0002";
    def commands: if substitutes then [match($substitution; "g") | .captures[] | select(.string) | .string | ran] | join("")
      else "" end;
    def word: if substitutes then gsub($substitution; "_") + commands else . end;
  gsub("(?<run>" + shell + "(?:\\s+-\\w+)*?\\s+[-/](?:c|lc|[Cc]ommand)\\s+|(?<![\\w.-])(?:eval|iex|Invoke-Expression)\\s+)"
         + "(?:'(?<rs>[^']*)'|" + quoted("rd") + ")"
       + "|" + $substitution
       + "|'(?<ws>[^'\\s]+)'|(?=\"(?:(?!" + $e + ")[^\"\\s]|" + $e + "\\S)+\")" + quoted("wd")
       + "|'(?<ks>(?i:core\\.hookspath|mutation)[^']*)'|(?=\"(?i:core\\.hookspath|mutation))" + quoted("kd")
       + "|'[^']*'|" + quoted("text")
       + "|(?<comment>" + comment + ")";
    if .run then .run + "\n" + (.rs // (.rd | unescape) | words($escape)) + "\n"
    elif .sub or .tick then "_" + (.sub // .tick | ran)
    elif .ws or .ks then .ws // .ks
    elif .wd or .kd then .wd // .kd | unescape | word
    elif .text then " _ " + (.text | unescape | commands)
    elif .comment then ""
    else " _ " end);

# The commands, one to a line: ; & | ( ) { } < > ` and a carriage return end a command as well.
def lines: explode | map(if IN(59, 38, 124, 40, 41, 123, 125, 60, 62, 96, 13) then 10 else . end) | implode;

# 2. The checks. A line that matches `when` and not `unless` blocks the command for the reason `why`. Case is ignored.
#    Every \s in them becomes [^\S\n] (white space but not a line end), so that no check reaches into the next command.
def start: "(?:^|[^\\w.\\n-])";  # the start of a command name
def git: start + "git(?:\\.exe)?(?:\\s+-\\S+(?:\\s+(?!-)\\S+)?)*\\s+";  # git and its own options
def gh: start + "gh(?:\\.exe)?\\s+";
def stop: "(?:\\s|=|$)";
def write: "(?=.*\\s(?:(?:-X|--method)(?:\\s|=)*(?:POST|PATCH|PUT|DELETE)|-f|--field|--raw-field|--input)" + stop + ")";
def dry_run: "\\s(?:--dry-run|-n)" + stop;

def hooks: "this would skip the Git hooks. Fix what the hook reports and commit again.";
def merge: "AI workers never merge a pull request or switch on auto-merge; the user does.";
def main: "AI workers never push to main; open a pull request.";
def release: "AI workers never create, push or delete tags or releases, or publish packages; the user does.";

# SKIP= as an assignment: at the start of a command, after other assignments (FOO=x, or FOO="a b", now FOO= _), or
# after a command that runs the rest (sudo, env -i, time …) with its options.
def assignment: "^\\s*(?:(?:sudo|env|time|nohup|nice|command|exec|export|set|declare)(?:\\s+-\\S+(?:\\s+(?!-)\\S+)?)*\\s+"
  + "|\\w+=(?:\\S*|\\s+_)\\s+)*";

# jq 1.7 needs the parentheses around a computed value in an object.
def checks: [
  {why: hooks, when: (git + "(?:-c\\s*|--config-env(?:\\s|=)*)core\\.hookspath")},
  {why: hooks, when: "GIT_CONFIG_\\w*\\s*=.*core\\.hookspath"},
  {why: hooks, when: (git + "config(?:\\s.*)?\\score\\.hookspath"),
   unless: ("\\s(?:--get(?:-all|-regexp|-urlmatch)?|--list|-l)" + stop                # git config --get …
     + "|" + git + "config(?:\\s+-\\S+)*\\s+(?:get|list)" + stop                       # git config get …
     + "|" + git + "config(?:\\s+--(?:global|local|system|worktree|show-origin|show-scope))*\\s+core\\.hookspath\\s*$")},
  {why: hooks, when: (git + "(?:commit|merge|push|pull|am|rebase)(?:\\s.*)?\\s--no-veri[a-z]*" + stop)},
  {why: hooks, when: (git + "commit(?:\\s.*)?\\s-[a-z]*n[a-z]*(?:\\s|$)")},
  {why: hooks, when: (assignment + "SKIP=|\\$env:SKIP\\s*=")},
  {why: hooks, when: "pre[-_]commit(?:\\.exe)?\\s+uninstall"},

  {why: merge, when: (gh + "pr\\s+merge")},
  {why: merge, when: (gh + "api" + write + ".*/pulls/\\d+/merge")},
  {why: merge, when: "enablePullRequestAutoMerge|mergePullRequest"},

  {why: main, when: (git + "push(?:\\s.*)?\\s\\+?(?:\\S*:)?(?:refs/heads/)?main(?:\\s|$)"), unless: dry_run},

  {why: release, when: (git + "tag(?:\\s.*)?\\s(?:-[a-z]*[adefmsu][a-z]*|--(?:annotate|sign|delete|force|local-user|message|file|edit))" + stop)},
  {why: release, when: (git + "tag(?:\\s|$)"),                                          # a name and no list option
   unless: (git + "tag(?:\\s+-\\S+)*\\s*$|\\s(?:-l|--list|--contains|--no-contains|--points-at|--merged|--no-merged|-v|--verify)" + stop)},
  {why: release, when: (git + "push(?:\\s.*)?\\s(?:--tags|--follow-tags|--mirror|tag\\s|\\S*refs/tags/)"), unless: dry_run},
  {why: release, when: (gh + "release\\s+(?:create|new|upload|edit|delete|delete-asset)(?:\\s|$)")},
  {why: release, when: (gh + "api" + write + ".*(?:/releases|/git/tags|refs/tags)")},
  {why: release, when: (start + "(?:(?:npm|pnpm|yarn|bun|cargo|poetry|uv|hatch|flit)(?:\\.exe|\\.cmd)?(?:\\s+\\S+)*\\s+publish"
     + "|nuget(?:\\.exe)?\\s+push|twine\\s+upload|gem\\s+push)(?:\\s|$)"), unless: ("\\s--dry-run" + stop)}
];

# One regex per check over all lines: from the start of a line without `unless`, on to `when`.
def regex: "(?m)^" + (if .unless then "(?!.*(?:" + .unless + "))" else "" end) + ".*?(?:" + .when + ")"
  | gsub("\\\\s"; "[^\\S\\n]");

(if .tool_name == "PowerShell" then "`" else "\\" end) as $escape
| (.tool_input.command // "" | continuations($escape) | heredocs | [pieces($escape)[] | words($escape) | hoist] | join("\n") | lines) as $commands
| first(checks[] | select(regex as $regex | $commands | test($regex; "i")) | .why) // empty
JQ

block() {
	echo "Blocked: $1 If this is really needed, stop and tell the user." >&2
	exit 2
}
if ! command -v jq >/dev/null; then
	echo "guard-ai-worker: jq is not installed, so this command was not checked." >&2
	exit 0
fi
why=$(jq -r "$guard") || block "the guard could not read the command."
why=${why%$'\r'}
[[ -z $why ]] || block "$why"
exit 0
