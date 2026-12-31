# What has been run

The main results, up to 2026-12-31. Every run in full, with its counts and its faults, is in
`archive/runs.md`. After a run that shows something, add the full entry there, and change
this page only where the picture changes.

All of it was on one Windows computer, with one owner. Numbers are from the records each
application keeps.

## Whole applications

| Application | When | Who answered | What came of it |
|---|---|---|---|
| A graph tool: simplify a game map, and grow a small one | 2026-12-15 | The owner | All 40 pieces built in 51 calls and 43 minutes, after a first start that stopped at ten calls. Its screen was never opened |
| The same description again | 2026-12-15 to 17 | A model, for the owner | Assembled at hour 3, and done at hour 38, after 1,433 calls. The owner tried it: it does what was asked |
| That application, worked on further | 2026-12-18 to 23 | The owner and the stand-in | Three more builds published. Later changes were made in place, in place of building everything above them again |
| A console program that makes a maze and rates it | 2026-12-22 to 23 | The owner on 8 critical points, the stand-in on 2 | A build was kept after two and a half hours. The run rested eleven hours and ended by itself at 7:00. The owner accepted the build |
| The same, asking nobody | 2026-12-23 | The stand-in, from the record of the run before | A build was kept after 2 hours 40 minutes |
| Games for two people in a web page, on a second platform | From 2026-12-23 | The owner and the stand-in | Still being built after 950 calls. It is the first on a platform whose samples are all console programs, and that misled it |

## What held up

- **Pieces built on the platform use it.** In the first build no library file had a search
  written by hand where the platform had one, in 130 files.
- **Comparing finds what reading does not.** Two versions run on 600 generated inputs each
  showed a fault in one of them.
- **A first build comes early.** About three hours, with or without a person answering.
- **Nothing is lost when a tool meets its limit** or the program is stopped. The work goes to
  another model in the seat, or goes on later.
- **The stand-in answers from the record.** It took seven of eight answers from what the owner
  had said in the run before, and was less sure of the eighth.

## What went wrong, and what was changed

Each of these is a rule now. The number is its place in `archive/choices.md`.

| What was seen | Now |
|---|---|
| A build again was a rewrite: a version shared about a third of its lines with the one before | It is mended from the version it replaces (103) |
| Most versions were replaced only because something below them changed | Pieces refer to each other's current code, and nothing above is built again (127 to 129) |
| One guessed time limit was behind 9 of 22 faults | How fast and how big are aims, or are left open (115 to 118) |
| Faults were first found when the whole was assembled | Each system is tried by itself first (109) |
| Every fault was sent back at once, however small | Faults are weighed, and small ones wait (104 to 106) |
| Writes were refused on `main`, and nothing said why | The work has a branch of its own, and the page says what is stuck (177, 178) |
| Pieces were laid out as programs, so a web page could not use them | They are laid out as the platform's libraries are (182) |
| Code that did what was asked was hard to maintain: the same type in several pieces, names the platform already has, a project for every piece, and no document for a programmer | Builders are told how the whole is to read, a model can read the code before it is built on, and each kept build is given a README (211 to 213) |

## What is known to be weak

- **Half or more of the call time comes after the first kept build,** mostly on issues that
  are not serious. Trying what was built takes about a third to a half of all call time.
- **Local models.** On a computer with a 16 GB graphics card, none of their builds was ever
  chosen. Most tasks did not fit what they can read at once.
- **Two programs from one description differ** wherever nothing was decided, such as in names
  and labels.

## What has not been run

- An application taken all the way from the page's **Start** to a build tried there, by
  someone other than its author.
- An application kept in the same repository as its platform.
- Espalier on a Claude Project.
- Any platform that is not C#.
- The latest rules (182 to 188) on a model.
- What builders are now told about how code reads, the reviewer seat and the documenter
  (211 to 213) on a model.
