# This machine

The models Espalier may call on this machine, and how. Both orchestrations read it.
No call uses a paid API: Claude Code runs on the claude.ai sign-in, Codex on the ChatGPT
sign-in, the Antigravity CLI on the Google sign-in, Ollama on local models. The variables
on the STRIP line are removed from the environment of every call.

CLAUDE: claude
CODEX: C:/Users/roger/.vscode/extensions/openai.chatgpt-*/bin/windows-x86_64/codex.exe
AGY: agy
OLLAMA: ollama
GIT: git
STRIP: ANTHROPIC_API_KEY, GEMINI_API_KEY, GOOGLE_API_KEY, OPENAI_API_KEY
PARALLEL: claude 10, codex 2, agy 2, ollama 1
TOOL LIMIT: 3600
CLAUDE TOOLS: Read, Glob, Grep, Edit, Write, Bash, PowerShell, WebSearch, WebFetch, Skill
CLAUDE SAFE MODE: no
CODEX EFFORT: high
AGY MODE: auto
CLAUDE EFFORT: claude-fable high, framer high, architect high, decomposer high
OLLAMA CONTEXT: 32768
NOTIFY: pwsh -NoProfile -File C:/Tools/espalier-notify.ps1

| name | via | id | tools | limit |
|---|---|---|---|---|
| claude-fable | claude | claude-fable-5-2 | yes | 1800 |
| claude-opus | claude | claude-opus-5-6 | yes | 900 |
| claude-sonnet | claude | sonnet | yes | 900 |
| claude-haiku | claude | haiku | yes | 900 |
| codex | codex | default | yes | 900 |
| gemini | agy | default | yes | 900 |

## What the lines mean

- **name** is what `roles.md` uses. **via** is the tool that runs the model: `claude`,
  `codex`, `agy` or `ollama`. **id** is the model's name in that tool. **limit** is the
  time limit, in seconds, of a call without tools. A call with tools gets TOOL LIMIT.
- **tools: no** means the model can only read a message and reply. It cannot hold a role
  that must read the platform or run code. It can build a small leaf by replying with
  the code.
- **CODEX** holds a `*` because the folder's name changes when the VS Code extension
  updates. The newest match is used.
- **AGY** is the Antigravity CLI, which runs Google's models on a personal Google
  sign-in. Gemini CLI is not used: since June 2026 it serves a personal account only
  through an API key. Sign in once with `agy login`. `agy login --status` says whether
  the sign-in is there, `agy models` lists the ids a row may name, and `agy usage` shows
  what is left of the quota. The id `default` leaves the model to the tool.
- **AGY MODE** is how much an Antigravity call with tools may do, since nobody is there
  to approve it. `auto` lets it edit files in its working folder, read outside it, and
  run commands in the tool's sandbox. `accept-edits` lets it edit there and run nothing.
  In both, what would need approval is refused, and the call may then end with no
  reply: the tool says what it refused in the call's `stderr.txt`, and the call's
  record repeats it. What `auto` may run outside the sandbox without asking is set in
  the tool's own settings, `~/.gemini/antigravity-cli/settings.json`, as rules under
  `permissions.allow`. On Windows a rule has to match the whole command line, so it is
  written as a pattern. `skip-permissions` approves everything, and nothing then keeps
  a call off the platform or the state but its own instructions. `default` leaves the
  mode to the tool's own settings. A call without tools is given no mode.
- **GIT** is used only to ask which commit a platform is at and which of its files
  changed between two commits. Nothing is written with it.
- **NOTIFY** is a command line that a persistent run starts when something begins to wait
  for you, when a build is kept, when nothing can run, or when the run ends on an error.
  It is started in the application's folder and given one line of plain text as its last
  argument. A path with a space goes in double quotes. The script named here adds each
  notice, with the time it came, to `notices.log` in the application's folder, and tells
  you nothing by itself. Without the line, Espalier tells you only on the board and the
  page.
- **PARALLEL** is how many calls may run at once through each tool. A run has no more than
  10 at once over all of them, unless `--max` says otherwise.
- **CLAUDE SAFE MODE: no** lets a Claude Code role call load what any session of yours
  loads: your own `CLAUDE.md`, skills, hooks, plugins and MCP servers. A call that is
  given the platform's folder also loads the platform's skills and its `CLAUDE.md`.
  It does not load the platform's MCP servers or hooks: Claude Code reads those only
  from the folder a session starts in, and a role call starts in its own working
  folder. `yes` starts each call with `--safe-mode`, which loads none of the above.
  The replay runs used it to keep your setup out of a comparison between models. A
  repair always runs in the platform's folder, with everything of the platform's.
- **OLLAMA CONTEXT** is used when the scheduler starts the Ollama server itself. If a
  server is already running, its own setting stands, and a long message may be cut
  short without an error. Stop a running server before a run that uses local models.

## Where these came from

The command lines and models are the ones in `C:\setrun\replay2\MODELS.md`, which ran 106
calls on this machine on 2026-12-13. Four things differ and have not been run here:
safe mode is off; `PowerShell` and `Skill` are on the tool list, the first because every
brief in that run had a PowerShell call refused; a tool run is kept off the platform and
the state by an edit rule in place of the read-confinement setting, which refused 13
shell commands in that run; and a tool run may take 60 minutes where that run allowed 15.
It was 30 until 2026-12-16: in the run of 2026-12-15 and 16, four calls were stopped
at 30 minutes, each of them building or driving a browser. A command that never ends
now holds its call for 60.

The `agy` lines were written on 2026-12-16 from the tool's documentation, and run
against a stand-in that writes what the documentation shows. On the tool itself, on
this machine, calls without tools have been answered and six builds have run in
`auto`, all on 2026-12-16. `RUNS.md` says what they showed.

This machine had six local rows, run through `ollama`, until 2026-12-21. They were taken
out after the runs `RUNS.md` gives for that day: on a 16 GB card no local build was ever
chosen, with tools or without, and on the pushback seat a local reader was the last
verdict in on most answers. A machine with a larger card or better local models can add
rows with `via` set to `ollama`: OLLAMA, OLLAMA CONTEXT and the `ollama` part of PARALLEL
are kept for that. A local model that has not been downloaded is downloaded by
`espalier models --try`, so `ollama pull` a new one first.

`claude-opus` was Claude Opus 5.5 until 2026-12-22 and is 5.6 from then: every run that
`RUNS.md` gives before that day, on that name, was on 5.5. The `NOTIFY` line was added
the same day, for the first persistent run on a model.

Check every model with one line each: `espalier models --try`
