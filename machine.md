# This machine

The models Espalier may call on this machine, and how. Both orchestrations read it.
No call uses a paid API: Claude Code runs on the claude.ai sign-in, Codex on the ChatGPT
sign-in, Ollama on local models. The variables on the STRIP line are removed from the
environment of every call.

CLAUDE: claude
CODEX: C:/Users/roger/.vscode/extensions/openai.chatgpt-*/bin/windows-x86_64/codex.exe
OLLAMA: ollama
GIT: git
STRIP: ANTHROPIC_API_KEY, GEMINI_API_KEY, GOOGLE_API_KEY, OPENAI_API_KEY
PARALLEL: claude 5, codex 2, ollama 1
TOOL LIMIT: 1800
CLAUDE TOOLS: Read, Glob, Grep, Edit, Write, Bash, PowerShell, WebSearch, WebFetch, Skill
CLAUDE SAFE MODE: no
CODEX EFFORT: high
CLAUDE EFFORT: claude-fable high, framer high, architect high, decomposer high
OLLAMA CONTEXT: 32768

| name | via | id | tools | limit |
|---|---|---|---|---|
| claude-fable | claude | claude-fable-5-2 | yes | 1800 |
| claude-opus | claude | claude-opus-5-5 | yes | 900 |
| claude-sonnet | claude | sonnet | yes | 900 |
| claude-haiku | claude | haiku | yes | 900 |
| codex | codex | default | yes | 900 |
| qwen3.6-27b | ollama | qwen3.6:27b | no | 2400 |
| gemma-4-12b | ollama | hf.co/google/gemma-4-12B-it-qat-q4_0-gguf:Q4_0 | no | 2400 |
| deepseek-r1-14b | ollama | deepseek-r1:14b | no | 2400 |
| qwen3.5-9b | ollama | qwen3.5:9b | no | 2400 |

## What the lines mean

- **name** is what `roles.md` uses. **via** is the tool that runs the model: `claude`,
  `codex` or `ollama`. **id** is the model's name in that tool. **limit** is the time
  limit, in seconds, of a call without tools. A call with tools gets TOOL LIMIT.
- **tools: no** means the model can only read a message and reply. It cannot hold a role
  that must read the platform or run code. It can build a small leaf by replying with
  the code.
- **CODEX** holds a `*` because the folder's name changes when the VS Code extension
  updates. The newest match is used.
- **GIT** is used only to ask which commit a platform is at and which of its files
  changed between two commits. Nothing is written with it.
- **PARALLEL** is how many calls may run at once through each tool.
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
shell commands in that run; and a tool run may take 30 minutes where that run allowed 15.

Check every model with one line each: `espalier models --try`
