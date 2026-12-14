# Espalier

An espalier is a fruit tree trained to grow in flat tiers along a frame, and pruned as
it grows. Espalier builds software the same way. An application grows tier by tier, as
systems and then pieces, on the frame of a platform library that already exists. It is
cut back and regrown whenever an answer changes, because rebuilding is cheap.

The method is set-based structured design. The breakdown into systems, pieces and
mini-specs comes from Yourdon and DeMarco's structured analysis. Building several
versions of a piece and narrowing them by evidence comes from Toyota's set-based
concurrent engineering. It is not waterfall, since nothing is frozen and nothing waits
on an answer, and it is not agile, since it works breadth-first across systems and
does not cut vertical slices.

`method\orchestration.md` says how it runs, and `method\layout.md` where everything is
kept. This file says how to start.

## What lives where

| Thing | Holds | Written by a run |
|---|---|---|
| Espalier | The method and the program. This repository | Never |
| An application | Its state under `.espalier\`, and its code under `code\`. A folder of its own | Yes: everything a run produces |
| A pack | What one platform provides: where it is, how to work on it, its parts, its purpose index and vocabulary. A folder of its own, shared by the applications built on that platform | By the cataloger and the surveyor |
| The platform | The library the applications are built on | Only by a repair you start |

Clone Espalier once. Any number of applications point at it, and no run writes to
it, so there is nothing in it to clean up and `git pull` brings it up to date. The one
thing made inside it is the built program, in `run\out`, which git ignores.

Scratch stays with the application. Each role call works in a folder of its own,
`.espalier\calls\<call>\work\`, which git ignores. A builder works in the folder of the
version it is building, under `code\`.

Below, `<espalier>` is the folder this repository is in, for example
`C:\Repos\Github\Espalier-ai-dev`.

## Once on this machine

1. **Check the program.** `<espalier>\espalier selfcheck` builds the program on first
   use, then runs a made-up application from a description to an assembled build, with
   scripted replies in place of models. Its last lines say how many checks passed; all
   should. It calls no model.
2. **Check the models.** `<espalier>\espalier models --try` sends each model in
   `machine.md` one line and shows whether it answered. Where one does not, the line
   names a folder with the command that was run and what came back. Correct
   `machine.md` and try again.

In Git Bash, and in Claude Code's Bash tool, the program is `<espalier>/espalier.sh`.
After a change to the program's source in `run\`, delete the folder `run\out`. The next
command builds it again. That includes a `git pull` that changes `run\`. Until then
every command, and the answering page, says that the build is older than its source.
Close the page before deleting the folder: an open page holds the program.

## Start an application

Make a folder for the application, or use an existing repository, and run this in it:

```
<espalier>\espalier init --pack <the pack's folder>
```

It writes `.espalier\` with the application's state, a section in `CLAUDE.md`, and
`.claude\settings.local.json`. Two of the files in `.espalier\` are the application's
own way in to Espalier: `espalier.cmd`, and `espalier.sh` for a Bash shell. From then
on every command is run in the application's folder, or anywhere under it, as
`.espalier\espalier <command>`. `.espalier\espalier help` lists them.

Then:

1. Write what you want built in `.espalier\description.md`, in your own words. What it
   is for and who will use it matter most.
2. Read `.espalier\roles.md`. It says which model holds each role and who answers which
   kind of question. `method\layout.md` explains its lines.

For a platform with no pack yet, add `--platform <its folder>`. A pack is started at the
`--pack` folder. The first run lists the platform's parts in the pack's `parts.md`,
reads each part, and drafts what `pack.md` lacks: the platform's rule file, its build
command and notes on its guides. Read that draft, correct it, and delete its
`DRAFTED BY` line. A pack cannot be inside Espalier's folder.

The catalog is made once for a platform. Later applications on the same pack start
from it. When the platform is under git and moves to a new commit, the next run reads
again only the parts whose files changed.

After moving Espalier, or on another machine, run `init` in the application again.
It leaves the state alone and writes the two way-in files again.

## Run it without a Project

```
.espalier\espalier run
```

It reads what is ready from the state, starts those role calls side by side, turns each
reply into state, and goes round again. It prints one line when a call starts and one
when it ends, and stops when nothing is ready. It never stops to wait for you.

To answer its questions, open the answering page:

```
.espalier\espalier ask
```

It opens in your browser and is served from this machine only. It shows one point at a
time, with a list of all of them on the left, grouped by what is needed from you:

- **Questions for you.** A box to tick for every choice, and one box for your own
  words. You are asked only what changes the shape of the application: what it is for,
  who uses it, what goes in and comes out, and its main parts.
- **Asked about your answers.** Your answer has been read back, and a model asked
  something about it or objected to it. A question comes with choices to tick, and an
  objection can be agreed with by a tick. Where the read-back added something you did
  not say, each part has a Strike button. There is one box for anything else. You are
  asked once: after your reply the answer is read back a last time, and then it stands.
- **Read back to confirm.** Confirm it or correct it. What the models still doubt is
  listed there, and you are not asked about it.
- **Decided for you.** Details that were not asked, and questions settled when they
  were looked over together, each built on as listed. Answer one to overturn it.
- **Set aside.** What you answered, or were asked, before you changed course, where
  what you now want does not rest on it. It is kept and is no longer a rule. Any of it
  can be brought back, and it is used to settle the same question if it comes up again.
- **Dropped.** Questions that no longer arise. Any of them can be brought back.

At the top of every page is **Say something about the whole thing**. Use it when the
questions are going the wrong way or are too detailed, or when what you want has
changed. Your words go into the description, the frame is written again from it,
questions that no longer arise are dropped, and what your words were taken to mean is
read back to you as the first question. Your earlier answers stay as rules only where
what you now want rests on them. The read-back lists the ones that still stand and the
ones that were set aside. Saying the same in the middle of an answer works too.

Beside it, when two or more questions wait, is **Have the questions looked over
together**. Questions are raised one at a time and can overlap. One model then reads
every answer you have given and every open question at once. A question that asks what
another asks is dropped, one that an answer of yours already settles is decided at that
answer, a detail is decided, and several narrow questions can become one wider one.
What was done is read back to you as the first question, a few minutes later. Tick
"That is fine", or say what is wrong and the questions are looked over again with your
words. Everything it dropped is under Dropped and everything it decided is under
Decided for you, so each can be undone on its own.

While the frame is being written again from something you said, or the questions are
being looked over, a band at the top of the page says so, with how long it has been
running and how long it took the last time. The questions in the list are dimmed, each
is folded away on its own page, and the front page asks for nothing. Nothing needs an
answer then. When it has finished, the page goes to the read-back by itself. At any
other time, a strip under the header names each call that is running and for how long.
A read-back that waits for you is answered before the questions are looked over.

After each one the page moves to the next of the same kind. While the page is open, an
answer is read back within about a minute, and the page shows what each model asks as
it comes in. Leave the console window open. Ctrl+C closes it. `ask --run all` runs
every role while the page is open, and `ask --run none` only records.

To stop, press Ctrl+C in the console. That is safe at any time. No new call starts,
and the calls that are running are ended, marked as stopped, and started again at the
next run, so what is lost is the time they had run. A result that is being written is
written in full first. Your answers were recorded when you gave them. The console then
asks whether to terminate the batch job. Espalier has ended by then, and either answer
is fine. Closing the browser tab stops nothing: the roles go on, and the same address
opens the page again. Do not close the console window itself while a call is running.
That ends the program without warning, possibly in the middle of writing a result. The
top of the page shows what is running.

The same can be done from the console:

```
.espalier\espalier board                     what is waiting on whom, and the framer's questions
.espalier\espalier answer P0003 your answer  it is read back, never taken as final
.espalier\espalier run                       reads it back, pushes back, rebuilds what rests on it
.espalier\espalier reply P0003 your reply    to what was asked about it; the answer is kept
.espalier\espalier confirm P0003             the read-back is right
.espalier\espalier say your words            about the whole application, to change course
.espalier\espalier restore P0003             bring back a question that was dropped
.espalier\espalier oversee                   have all the questions looked over together
```

Useful while this is new:

- `ready` says what would run and starts nothing.
- `run --only cataloger` reads the platform and does nothing else. It needs no
  description, so it can run while you write one.
- `run --only framer` runs one role and stops. Read what it wrote, then let the next
  role go. Seven of the thirteen roles have never run on a model, so the first
  application is best taken one role at a time.
- `call framer app` writes the frame again by hand. It keeps the points already raised.
- A call's log, `log.jsonl` in its folder under `.espalier\calls\`, can be read while
  the call is still running.
- `run --under tree/render` works one system only, and `run --under pack` only the
  reading of the platform.
- Ctrl+C ends the calls that are running. Nothing from them is applied, and the next
  run offers them again.
- Every call leaves a folder under `.espalier\calls\` with the task given, the reply,
  the files the role left, the command line and the tool's own log.

Local models: the run starts the Ollama server itself, with the context length in
`machine.md`, and stops it at the end. If a server is already running, quit it first.

## Run it on a Claude Project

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

## Where to start Claude Code

The folder a session starts in decides which `CLAUDE.md`, hooks, MCP servers and
permission rules apply. A folder that is added afterward gives access to its files and
nothing else. So start in the folder whose own rules must hold.

| What you are doing | Start in | Why |
|---|---|---|
| Anything on an application: its state, its code, running Espalier | The application's folder | Its `CLAUDE.md` says how Espalier is used there. Its settings let the session read the platform, the pack and the method |
| Changing the platform | The platform's folder | Its own rules, hooks and MCP servers apply only to a session started there |
| Changing Espalier itself | Espalier's folder | Its `CLAUDE.md` says how |
| A role call the scheduler makes | You do not start it | It starts in its own working folder inside the application, and is given the folders it may read |

## Keeping it in git

- **Espalier** is one repository, and stays clean.
- **An application** is one repository. Commit `.espalier\` with the code: a decision
  and the code built on it then share a history. The `.gitignore` that `init` writes
  inside `.espalier\` leaves out each call's scratch, the tools' own logs, and the two
  way-in files, which name a folder on this machine.
- **A pack** goes with its platform, or in a repository of its own.

## What has been run

- **The program:** the self-check, 117 checks, on Linux with .NET 8. An earlier version
  of it, with 59 checks, passed on this machine, on Windows with the .NET 11 SDK.
- **The answering page, on this machine:** in two layouts, 2026-12-13 and 14. The first
  listed every point on one page and put an earlier answer back in its box: four of
  five answers were sent again unchanged. The second showed one point at a time, with
  a box for each reply. 63 answers, replies and confirmations were recorded from it in
  three sittings, and the roles it runs made 196 calls, none of which failed. The
  layout since, with ticks to agree, a Strike button, one box, and the lists of decided
  and dropped points, has been served and drawn on Linux from a copy of that run. It
  has not been opened on this machine.
- **The first full run of questions, on this machine:** two sentences of description,
  over about 2 hours 20 minutes of the owner's time. Ten questions became 33: 16 came
  from collision checks, every one of which raised at least one, and 7 from seven
  rewrites of the frame, which grew to 10,949 words. The read-back added something the
  owner had not said in 43 of 61 answers. Of 25 objections, 22 were to the read-back
  and not to the answer, and 10 of the owner's 24 replies were one word of agreement.
  Four points went five or six rounds. Nothing was surveyed, broken down or built.
  When the owner wrote, in answer to the 32nd point, that it had gone on too long and
  what they wanted instead, that was read as leaving the choice open, and the rest was
  lost. The method was changed after this run, and the changes have not been run on a
  model: who is asked what, the dropping of points, and what an objection is against.
- **Changing course:** on Linux, on a copy of that run, with a reply typed in place of
  the framer. The owner's words went into the description, the framer's task carried
  them with all 33 points, three points were dropped, a detail was decided, and what
  was understood came back as the first question.
- **Changing course, on this machine:** 2026-12-14, on that run. The answer writer, on
  Claude Sonnet, read the 32nd answer again and handed all of it on as said about the
  whole application. The framer, on Claude Opus, wrote the frame again in 481 seconds:
  600 words where there had been 10,949, 15 of the 33 questions dropped with a reason
  each, one detail decided, and what the owner's words were taken to mean read back as
  the first question. No collision check started beside it. The owner said more while
  it ran, which a second rewriting took up. During both the page still showed the open
  questions as if they wanted answers, with one line at the top right to say a call was
  running. The band and the hold described above were added for that, and have been
  drawn on Linux from a copy of the run at that moment. They have not been opened on
  this machine.
- **Earlier answers after a change of course, on this machine:** the same day. The
  framer had been told to drop what no longer arose and keep the rest. 15 answers from
  before still stood. The new frame named 6 of them, and the other 9 were rules that
  the frame did not mention. Together they held about 1,200 words of rules, most of it
  read-back wording, beside a frame of 685. Of the next 10 collision questions, 8
  arose from at least one of them, and one answer the frame did not name was behind 5.
  Setting aside what the new frame does not rest on was added for that. It has been
  run with scripted replies, and on Linux on a copy of that run with a reply typed in
  place of the framer. No model has run it.
- **A long call, and a page closed during it, on this machine:** the same day. A
  rewriting of the frame ran for twelve minutes. Two answers given meanwhile were not
  read back, because the scheduler looked for new work only when a call ended. The page
  was then closed, and the call's record went on saying it was running. And the page
  was still the build of that morning while the role texts had changed twice since, so
  the framer was told to write a KEEP line that the program did not read. All three are
  changed: new work is taken up every two seconds, a call that a run left behind is
  marked as stopped, and an older build says so. Each has been run with scripted
  replies, and the last also from a build made as the launcher makes it, on Linux.
- **Looking the questions over together:** on Linux, on a copy of that run, with a
  reply typed in place of the overseer. Its task held the 21 answers in force, what
  the owner typed for each, and the 12 open questions with what had been put to the
  owner about them, in about 8,000 words. Five questions were dropped or decided as
  the typed reply said, what was done came back as the first question, and answering
  that it was wrong left a second look with those words. No model has run it. In that
  run a collision check and a rewriting of the frame had started in the same second
  and raised two pairs of questions that asked the same thing.
- **The cataloger, on this machine:** once, on PCGTools, 2026-12-13. One call listed 43
  parts and 43 calls read them, 22 on Claude Sonnet and 21 on Codex, five at a time, in
  24 minutes. No call failed. Nothing was written into the platform. In nine Claude
  calls the edit rule refused a shell command, most of them `sed -n` reading a platform
  file, and the role went on another way. That run read samples as if they were
  libraries. A second listing under the changed text gave 40 parts, 8 of them examples,
  kept every library part as it was, and had the 8 read: 9 more calls, none failed.
- **The framer, on this machine:** first on three sentences, where it proposed 23
  statements and raised 2 points. Then under a text that raised a point for each
  proposal the owner could want otherwise: 10 points at first, and the run above.
- **The cataloger's use of git:** by hand, on Linux, with replies typed in place of a
  model: a first listing, a commit that changes one part, a commit that adds a folder,
  and a platform that is not under git.
- **The other model calls:** against stand-in programs, on Linux. The command lines are
  the ones the second replay ran here, with the four changes `machine.md` lists.
- **The answer roles, on this machine:** once, on ten answers: 10 read-backs, 30
  pushbacks on Claude Sonnet, Codex and a local model through Ollama, and 6 collision
  calls. None failed. How answers are checked has changed since, and the changed way
  has not been run.
- **Not run:** the surveyor, decomposer, binder, builder, comparer and repair; the
  question writer under the program; the Project.

`method\orchestration.md` has the rules the program follows and the choices made in it.

Sources for the Project steps and the folder rules: the Claude Code pages
[Let Claude coordinate ongoing work with Projects](https://code.claude.com/docs/en/claude-projects.md)
and [Configure permissions](https://code.claude.com/docs/en/permissions.md), read on 2026-12-13.
