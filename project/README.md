# Run it on a Claude Project

The Project does not replace the program. Its threads ask the program what is ready, do
the role work as Claude Code sessions, and hand their work to the program. You talk to
the project conversation in place of reading the board.

It needs Projects on your account, and this computer awake with the Claude desktop app
open or `claude remote-control` running. Every thread runs on this computer, in the
application's folder, because the state, Codex and the local models are here.

1. **Let Projects start sessions here.** In the Claude desktop app, open Settings, then
   Code or Claude Code. Turn on "Let your phone and claude.ai start sessions here" and
   add the application's folder. Add the platform's folder too if you want repairs to
   run. From a terminal, the same thing is `claude remote-control`, run in the
   application's folder and left running.
2. **Create the project.** At claude.ai/code or in the desktop app's Code tab, choose
   Projects, then New project. Give it a name and a one-line goal. Add no repository.
   Leave "Project coordinator" on. On your first project Claude takes a turn of its own
   as soon as the project exists, unless you write first. Ignore what it recommends.
3. **Give it the instructions.** Open Project settings from the gear, then General, then
   Project instructions. Paste `<espalier>\project\instructions.md`, with APP filled in.
4. **Allow the folder.** In Project settings, under Environment, add the application's
   folder to "Folders Claude can use without asking".
5. **Pick models.** In Project settings, under General, set the model for Threads and
   for the Coordinator. A thread only directs subagents and runs commands, so it does
   not need the largest model. Each subagent runs on the model its role's seat names.
6. **Start.** Write "Start." in the project conversation. Answer its questions there.
   If a thread is under "Waiting on you" in the Overview pane, it has a permission
   prompt that can only be answered inside that thread.

A project uses your plan faster than the scheduler does. Each thread is a full session,
and the coordinator spends tokens on every report.

This way of running Espalier has not been tried yet.

Source: [Let Claude coordinate ongoing work with Projects](https://code.claude.com/docs/en/claude-projects.md),
read on 2026-12-13.
