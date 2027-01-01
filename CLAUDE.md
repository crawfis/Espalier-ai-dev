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
- `START.md`: how to set it up and use it, for a person. Short on purpose.
- `REFERENCE.md`: what `START.md` leaves out. Open the part you need.
- `RUNS.md`: the main results of what has been run.
- `method/`: how the work is run (`orchestration.md`), where an application's state lives
  (`layout.md`), and one file per role (`roles/`).
- `run/`: the program, in C#, with no packages. `espalier.cmd` and `espalier.sh` build it
  on first use into `run/out`, which git ignores. After changing `run/*.cs`, delete
  `run/out`. Until then the program says, on every command, that it is older than its
  source.
- `machine.md`: the models and how each is called, for a computer that has no file of its
  own. Where one was saved under **This computer** on the page, in
  `%LOCALAPPDATA%\Espalier\machine.md`, that one is read and this one is not.
- `project/`: running an application on a Claude Project.
- `archive/`: why things are as they are. Nobody needs it to use Espalier. Search it before
  you change a rule, and do not read it whole: `choices.md` has every choice by number, with
  its reason, `runs.md` every run in full, `layout-changes.md` how the state layout changed,
  and `role-notes.md` what was seen when the roles first ran.

When changing Espalier itself:

- Run `espalier selfcheck` after a change to `run/` or `method/`. It takes a made-up
  application from a description to an assembled build with scripted replies, and
  calls no model.
- The program works out what is ready from an application's state. It does not judge
  work: nothing in it passes or fails a piece.
- Say how things are now in `method/`, and why in `archive/choices.md`, as a new choice at the
  end. `method/orchestration.md` lists the choices by subject.
- After a run that shows something, add it to `archive/runs.md`, and to `RUNS.md` only where
  the picture changes.
- `method/layout.md` is opened by every role call. Keep it to how things are laid out
  now. Record a change to the layout, and why, in `archive/layout-changes.md`.
- Nothing here may assume a particular platform, and nothing in `run/` or `method/` names
  one. What a person writes for a platform goes in a kit, and what is learned of it in
  its pack. Both live outside this repository. The self-check uses a made-up platform.
