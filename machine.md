# This machine

The models Espalier may call on this machine, and how. Both orchestrations read it. This
file goes to everyone who has Espalier. What is so on one computer only belongs in that
computer's own, which **This computer** on the page writes and which is then read in place
of this one.

No call uses a paid API: Claude Code runs on the claude.ai sign-in, Codex on the ChatGPT
sign-in, the Antigravity CLI on the Google sign-in, Ollama on local models. The variables
on the STRIP line are removed from the environment of every call.

CLAUDE: claude
CODEX: ~/.vscode/extensions/openai.chatgpt-*/bin/windows-x86_64/codex.exe
AGY: agy
OLLAMA: ollama
GIT: git
GH: gh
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
- **A local model** is a row with `via` set to `ollama`. No row here has one: on a 16 GB
  card no build by a local model was ever chosen. Get the model with `ollama pull` first.
- **CLAUDE, CODEX, AGY, OLLAMA, GIT and GH** say how each tool is started: a name to look for
  on the PATH, or a path. `~` at the start of a path is your own folder. A `*` stands for
  what changes, such as a version in a folder's name, and the newest match is used. Where
  the path is not on this computer, the tool is looked for by its usual name.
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
- **GIT** asks which commit a platform is at and which of its files changed between
  two commits, and writes nothing there. In an application's own repository it makes
  the commits, the tags and the branch, and sends them to where the repository came
  from.
- **GH** is the tool of the host an application's repository is kept on. Only GitHub's,
  `gh`, is known. With it a kept build is offered as a pull request, a repository is
  made for an application that has none, and a change to the platform is put up for
  review when you ask. Sign in once with `gh auth login`.
  Espalier holds no password of yours. Without the tool, what is committed is still
  sent, and no pull request is made.
- **NOTIFY** is a command line that a persistent run starts when something begins to wait
  for you, when a build is kept, when nothing can run, or when the run ends on an error.
  It is started in the application's folder and given one line of plain text as its last
  argument. A path with a space goes in double quotes. The script named here adds each
  notice, with the time it came, to `notices.log` in the application's folder, and tells
  you nothing by itself. It is on the computer Espalier is developed on and not in this
  repository. This computer's own file leaves the line out where what it starts is not
  there: name one of your own in it. Without it, Espalier tells you
  only on the board and the page.
- **PARALLEL** is how many calls may run at once through each tool. A run has no more than
  10 at once over all of them, unless `--max` says otherwise.
- **CLAUDE TOOLS** is what a Claude Code call with tools is allowed. An application's
  kit may add to it, on a `CLAUDE TOOLS` line of its `kit.md`, and can take nothing
  from it.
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

Check every model with one line each: `espalier models --try`
