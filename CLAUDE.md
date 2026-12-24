# Espalier

This repository is a tool: a method for building applications on a platform library,
and the program that runs it. The method is set-based structured design: a breakdown
into systems, pieces and mini-specs, with several versions of each piece built and
narrowed by evidence. An application lives in its own folder and points here.
Nothing in this folder is written when an application runs.

When someone wants to use Espalier, and not to change it: everything is done from its
page, by the person. Read the first two parts of `START.md`, check what they list, and open
the page in a console window of its own (`Start-Process .\espalier.cmd` in PowerShell).
Do not set an application up, answer its questions or start its roles for them unless
they ask for that.

- `README.md`: what it is and its tenets. Short on purpose. Read it first.
- `START.md`: how to set it up and use it, step by step, for a person. Open the part
  you need.
- `RUNS.md`: what has been run so far, on what, and what it showed. Read it when a
  change needs evidence, and add to it after a run that shows something.
- `archive/`: kept for the record, and not needed to use or change Espalier. It has
  how the state layout changed, version by version.
- `method/`: where an application's state lives (`layout.md`), how the work is run
  (`orchestration.md`), and one file per role (`roles/`).
- `run/`: the program, in C#, with no packages. `espalier.cmd` and `espalier.sh` build it
  on first use into `run/out`, which git ignores. After changing `run/*.cs`, delete
  `run/out`. Until then the program says, on every command, that it is older than its
  source.
- `machine.md`: the models on this machine and how each is called.
- `project/instructions.md`: the instructions for running an application on a Claude
  Project.

When changing Espalier itself:

- Run `espalier selfcheck` after a change to `run/` or `method/`. It takes a made-up
  application from a description to an assembled build with scripted replies, and
  calls no model.
- The program works out what is ready from an application's state. It does not judge
  work: nothing in it passes or fails a piece.
- `method/layout.md` is opened by every role call. Keep it to how things are laid out
  now. Record a change to the layout, and why, in `archive/layout-changes.md`.
- Nothing here may assume a particular platform. What is specific to a platform goes
  in its pack, which lives outside this repository.
