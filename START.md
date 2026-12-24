# Using Espalier

How to set Espalier up and take an application through it. `README.md` says what Espalier
is and what it rests on. Read the first two parts, then open the others when you need
them.

## What you need

- Windows, where it has been used. The program also builds and passes its self-check on
  Linux. There the page cannot open a console window, and gives you the line to type
  instead.
- The .NET SDK, version 8 or later. The program uses no packages.
- git.
- Claude Code, signed in with a claude.ai plan.
- A browser.
- Better with: the Codex CLI, signed in with ChatGPT, the Antigravity CLI, signed in
  with a personal Google account, and Ollama with local models. The questioning of your
  answers is meant to come from more than one company's models. `machine.md` says what has
  been run on each.
- The library, framework or engine your application is to be built on, in a folder on
  this computer. This is called the *platform*.

No call uses a paid API. The variables named on the STRIP line of `machine.md`, such as
`ANTHROPIC_API_KEY`, are removed from the environment of every call.

## Start

### By hand

1. **Clone it** into a folder of its own:
   `git clone https://github.com/crawfis/Espalier-ai-dev C:\Repos\Github\Espalier-ai-dev`.
   Below, `<espalier>` is that folder.
2. **Open the page.** Run `<espalier>\espalier.cmd`, or double-click it. The first time, it
   builds the program. The page then opens in your browser. Leave the console window
   open: closing it closes the page. Ctrl+C in it ends it.
3. **Set up an application.** The page asks for its folder, what it is built on, and your
   name, and says which models it found on this computer. No model is called yet.
4. **Say what you want built,** in your own words. What it is for and who will use it
   matter most.
5. **Answer what it asks you.** The first questions come after several minutes. While you
   answer, press **Start building**, at the top right of every page, and say who decides
   while you are away. It then reads the platform and goes on to the building, whether or
   not the page is open. **Pause**, in the same place, ends that.
6. **Try the build** under **Try it**, when the page tells you that one is ready.

After that, start the page in the same way from anywhere. It lists the applications you
have. In an application's own folder, `.espalier\espalier` opens its page at once.

### With Claude Code

Open Claude Code in Espalier's folder and paste this, for a new application:

> I want to build a new application with Espalier, which is this folder. Read README.md
> and the first two parts of START.md. Check that this computer has what they list, run
> `espalier selfcheck`, and tell me what is missing. Then open Espalier's page in a console
> window of its own, so that it stays open when you are done. I will set up the application
> and answer its questions on that page, so do neither for me, and change no files here.

For a project you already have, open Claude Code in that project's folder and paste this,
with Espalier's folder filled in:

> I want to use Espalier, which is in `<espalier>`, with this project. Read its README.md,
> and in its START.md the first two parts and "In a project you already have". Look at
> this project and tell me which of the two cases there fits, and why. Check that this
> computer has what START.md lists, and run Espalier's self-check. Then open Espalier's
> page in a console window of its own, started in the folder that the case calls for, so
> that it stays open when you are done. I will set up the application and answer its
> questions on that page, so do neither for me, and change nothing in this project.

The window of its own matters. A page that Claude Code runs itself ends with that
session. In PowerShell it is:

```
Start-Process <espalier>\espalier.cmd -WorkingDirectory <the folder to start in>
```

### In a project you already have

Espalier writes new code. It does not take over code that is there: it has no way to read
an existing application into its description, its pieces and its questions. An existing
project can come into it in two ways:

| The project is | Set it up like this | What happens to its code |
|---|---|---|
| What the new application is built **on**: a library, a framework, an engine, or code whose parts you want to use | Give the project's folder as the platform, and a new folder for the application | It is read. It is changed only by a repair that you start yourself |
| Only where the new application is **kept** | Start the page in the project's folder, and leave that folder as the application's | It is left alone. Espalier adds `.espalier\`, a folder for the code it writes (`code\`, or `espalier-code\` where there is a `code\` already), and a part at the end of `CLAUDE.md` |

In the second case, where the project is in git, the work goes on a branch of its own,
`espalier`, and each build that is kept is committed there (see
[Keeping it in git](#keeping-it-in-git)). Only Espalier's own files go in: what you have
changed or staged yourself is left as it is. Not tried yet: an application kept in the same repository
as the platform it is built on. Give that one a repository of its own.

### Once on a machine

- **Say which models this machine has.** Edit `machine.md`: the command for each tool, the
  models and the names the roles know them by, how many calls may run at once through
  each tool, and the time limits. The file explains each of its lines.
- **Check the program.** `<espalier>\espalier selfcheck` runs a made-up application from a
  description to an assembled build, with scripted replies in place of models. Its last
  lines say how many checks passed; all should. It takes about a minute.
- **Check the models.** `<espalier>\espalier models --try` sends each model in
  `machine.md` one line and shows whether it answered. Where one does not, the line
  names a folder with the command that was run and what came back. Correct
  `machine.md` and try again. For a local model it starts the Ollama server as a run
  does, with the context length `machine.md` gives, and stops it when the check ends.

In Git Bash, and in Claude Code's Bash tool, the program is `<espalier>/espalier.sh`.

## What lives where

| Thing | Holds | Written by a run |
|---|---|---|
| Espalier | The method and the program. This repository | Never |
| An application | Its state under `.espalier\`, and its code under `code\`. A folder of its own | Yes: everything a run produces |
| A pack | What one platform provides: where it is, how to work on it, its parts, an index of them by purpose, and its vocabulary. A folder of its own, shared by the applications built on that platform | By the cataloger and the surveyor |
| The platform | The library the applications are built on | Only by a repair you start |

Clone Espalier once. Any number of applications point at it, and no run writes to
it, so there is nothing in it to clean up and `git pull` brings it up to date. The one
thing made inside it is the built program, in `run\out`, which git ignores. The page
keeps its list of your applications in `%LOCALAPPDATA%\Espalier\applications.txt`.

Scratch stays with the application. Each role call works in a folder of its own,
`.espalier\calls\<call>\work\`, which git ignores. A builder works in the folder of the
version it is building, under `code\`. A build you try is copied to a folder beside
`code\`, such as `code-try-v3\`, which git ignores too. The copy before it is removed.

## The page, view by view

The page is served from this computer only. It keeps the same address for each
application, so a bookmark to it holds. When something changes, the page changes in place:
a section you opened stays open, what you are writing stays, and the lists stay where you
scrolled them.

- **Start.** A box for what you want built. It is there while nothing is written yet. What
  you write is the description, as if you had written it in `.espalier\description.md`, and
  the framer starts from it.
- **Now.** What waits on you, the build to try, what is running, the issues, and the
  last things that happened. The page opens on it when nothing waits to be answered.
- **Decisions.** Each question and what was decided, one at a time. See below.
- **Try it.** The build to try, started from here. See "Trying a build".
- **Running.** Each call that is running, and how long it has taken against the usual
  for its role on its model. What is ready next, why the rest waits, and the last
  calls. A call opens on a page of its own: what its log says it has done so far, the
  task it was given, and its files.
- **Files.** The description, the frame, the survey, the architecture, the outfit, the
  seats, the requests and the board. A point named in one is a link. A file that waits
  to be written again says why, and says so while it is being written. Who holds each
  **seat**, and how much reaches you, is changed here too, under **Roles**.
- **Pieces.** Every piece under its layer, and where each stands. A piece shows its
  versions, what it uses and what uses it, its evidence, the issues in it, and what
  holds it back if it is not built. From there you can choose another version, have the
  piece built again, or report an issue in it.
- **History.** Everything that happened, newest first, for everyone, for people, or for
  one role, piece or id. By each day is about how long people spent.

**Other applications**, at the top, opens another one you have in a window of its own, or
sets up a new one.

**When something is ready**, such as a build to try, or something new waits on you, a
notice appears at the bottom of the page. It is a link to the thing itself, and it stays
until you open it or put it away. On **Now** is a button to be told by the browser as
well, while you are looking at something else. That notice stays too, and a click on it
opens the page at the right place.

The **search** box is beside the views. An id, such as `P0012` or just `p12`, or the name of
a piece, goes straight to its page. Other words find the questions, rules, issues, requests,
guesses and pieces that have all of them. The `/` key goes to the box. Wherever a text
names a point, an issue, a piece, a call or a piece of evidence, the name is a link.

### Decisions

On the left is a list of everything, grouped by what is needed from you. Within a group
it is divided by **seat**: what is asked of the owner, of the technical lead, of the
platform's maintainer, and so on, with who holds it. The buttons above the list show
one seat's questions only, for when the person at the page answers for that seat. After
an answer, the page goes on to the next question for the same seat.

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
- **To check.** What was decided without you: details that were not asked, questions
  decided when they were looked over together, the stand-in's answers, and guesses a
  builder made. Each is built on as listed, and nothing waits on it. Its own page lists
  them by how much rests on each. **Leave as is** takes one off the list, and it comes
  back if its rule changes; from the console, `.espalier\espalier leave P0009`. To
  overturn one, answer it. A guess is right, or wrong and its piece is built again.
- **Issues waiting on you.** A fault that is serious and has no good fix, or an aim of
  yours that was missed. It shows what was found, the evidence and the fix that was
  proposed, if there is one. Press **Fix it now**, **Keep it for later** or **Drop it**,
  with your own words in the box if you have any.
- **Issues to be dealt with**, and **Issues kept for later.** Nothing here waits on you.
  Any of them can be opened and decided otherwise.
- **Requests to the platform.** The ones that are open. Each can be started, marked
  merged or declined, or given a word on how it is to be met.
- **Looked over and left as is.** What you took off the list to check.
- **Set aside.** What you answered, or were asked, before you changed course, where
  what you now want does not rest on it. It is kept and is no longer a rule. Any of it
  can be brought back, and it is used to settle the same question if it comes up again.
- **Dropped.** Questions that no longer arise. Any of them can be brought back.

The first time, the framer writes the frame from your description, which takes several
minutes, and its questions then appear. A strip under the header says what is running.
What the application is delivered as, and what it is built with, are chosen later, by
the architect and then the outfitter, and the choices that are yours to make appear as
questions too.

### Changing course

At the top of every page is **Say something about the whole thing**. Use it when the
questions are going the wrong way or are too detailed, or when what you want has
changed. Your words go into the description, the frame is written again from it,
questions that no longer arise are dropped, and what your words were taken to mean is
read back to you as the first question. Your earlier answers stay as rules only where
what you now want rests on them. The read-back lists the ones that still stand and the
ones that were set aside. Saying the same in the middle of an answer works too.

### Having the questions looked over

Beside it, when two or more questions wait, is **Have the questions looked over
together**. Questions are raised one at a time and can overlap. One model then reads
every answer you have given and every open question at once. A question that asks what
another asks is dropped, one that an answer of yours already settles is decided at that
answer, a detail is decided, and several narrow questions can become one wider one.
What was done is read back to you as the first question, a few minutes later. Tick
"That is fine", or say what is wrong and the questions are looked over again with your
words. Everything it dropped is under Dropped and everything it decided is under
To check, so each can be undone on its own.

### Who decides while you are away

**Start building** asks this, and **Running** changes it later, under **Change who
decides**. The choice is kept on the `ask:` line of `roles.md`:

| On the page | `ask:` | What reaches you |
|---|---|---|
| **Decide for me** | `nothing` | Nothing has to be answered. A model answers in your place, and nothing waits for you |
| **Ask me only about the big things** | `critical` | The frame, the targets and architecture, the kind of program and its language, what a collision check or the look-over raises, and a change to what one system offers another |
| **Wait for me** | `shape` | Every question that changes what the application is |

Until you have chosen, the page has **Decide for me** ticked, and a new application's
`roles.md` says `shape`. A detail is never put to you.

The questions not put to you are answered by the stand-in, a model that answers as you
would. It is given your description, `owner.md` if you wrote one, and your record:
every answer you gave here, and in the other applications `owner.md` names on its
`RECORD:` lines. Its answer is read back and pushed back on as yours would be, and is
built on. A question it was unsure of, or whose answer a model still objects to after
the stand-in replied, is put to you as well, with the stand-in's answer shown as what
is built on until you answer. Every answer it gave is on the list To check, with where
it came from and how sure it was. To overturn one, answer the question yourself. To
leave one as it is, press **Leave as is**, or `.espalier\espalier confirm P0012`.

With `wait: 2h` in `roles.md`, a question that waits for you two hours is answered by the
stand-in as well, and listed the same way. Without it, a question waits as long as it
takes, and is built on meanwhile.

The same two lines cover two other things that wait for you. An issue with no good fix
goes to the stand-in at `nothing`. A piece that was built again twice, with no version
good enough to go forward, goes to it at `nothing` and `critical`. What it decided is
listed on the board, the ones it was unsure of first, each with the command to decide
otherwise. A few things come to you even at `nothing`: a fault that is still there after the
stand-in had it fixed once and would fix it again, a piece it had built again once and
would build again, an issue you raised that it would drop, and a rule of yours that it
would change. An issue the stand-in is deciding is under Issues to be dealt with, and you
can still decide it yourself.

At every setting, the stand-in also looks over the details that were decided and the
guesses builders made. It overturns only one that goes against something you said, and it
must name what. This takes a call now and then, and none until you have answered something.

A system is not broken down while a walk-through in the frame that passes through it
waits for your answer. The other systems are.

### While it is working

While the frame is being written again from something you said, or the questions are
being looked over, a band at the top of the page says so, with how long it has been
running and how long it took the last time. The questions in the list are dimmed, each
is folded away on its own page, and the front page asks for nothing. Nothing needs an
answer then. When it has finished, the page goes to the read-back by itself. At any
other time, a strip under the header names each call that is running and for how long.
A read-back that waits for you is answered before the questions are looked over.
The Running view has the whole of it.

After each one the page moves to the next of the same kind. While the page is open, an
answer is read back within about a minute, and the page shows what each model asks as
it comes in. Leave the console window open. Ctrl+C closes it. `ask --run none` opens a
page that only records.

### Stopping

To stop, press Ctrl+C in the console. That is safe at any time. No new call starts,
and the calls that are running are ended, marked as stopped, and started again at the
next run, so what is lost is the time they had run. A result that is being written is
written in full first. Your answers were recorded when you gave them. The console then
asks whether to terminate the batch job. Espalier has ended by then, and either answer
is fine. Closing the browser tab stops nothing: the roles go on, and the same address
opens the page again. Do not close the console window itself while a call is running.
That ends the program without warning, possibly in the middle of writing a result. The
top of the page shows what is running.

## Going on to the building

Nothing here waits for the last question to be answered. The top right of every page says
whether the application is being built, with one button:

| It says | What goes on | The button |
|---|---|---|
| Not building | Your questions and answers are worked on while the page is open, and nothing else | **Start building** |
| Building | Everything that is ready: reading the platform, planning, building, trying | **Pause** |
| Building waits for you | Nothing, and no model is used, until you answer what it names under **Running** | **Pause** |
| Building, with nothing ready now | Nothing, and no model is used, until a tool is back or something else becomes ready. Your questions hold nothing up | **Pause** |
| Building is stuck | Nothing. Work came to nothing twice and was given up, and the rest waits on it | **Pause**, and **Try it all again** below |

**Start building** opens on two questions: who decides while you are away
([above](#who-decides-while-you-are-away)), and whether to go on until you pause it, until
a time, or until there is a build to try.

When work gives up, a band under the header says how much and why, on every page. Put right
what it names, if anything, and press **Try it all again**. Starting to build tries it again
as well.

Something is said to be worked on only while a call is running on it. What is next in line
is "not started yet", "to be weighed" or "to be fixed".

Building does not depend on the page. On Windows it goes on in a console window of its
own, which opens minimized: close the page whenever you like, and leave that window. The
next page you open shows how it stands. **Pause** starts nothing new and lets the running
calls finish, and your answers are taken up again after that. On other systems building
goes on until you pause it or close the page.

**Running** says more: since when, what it waits on, what is ready and what gave up. While
it is not building, **Start now** beside a call that is ready starts that one call and nothing else.

The same can be done from the console:

```
.espalier\espalier ready                  what is ready now, without starting anything
.espalier\espalier call surveyor app      run one role call. The page may stay open
.espalier\espalier run --only surveyor    run every call of one role. Close the page first
.espalier\espalier run                    run everything that is ready, until nothing is
.espalier\espalier run --persist          the same, but rest when nothing is, and go on later
```

`run` reads what is ready from the state, starts those role calls side by side, turns each
reply into state, and goes round again. It prints one line when a call starts and one
when it ends, and stops when nothing is ready. It never stops to wait for you. One run
at a time works on an application, and the open page counts as one. While a run goes, the
page records what you say and that run takes it up. **Pause** on the page stops it.

A single `call` is not a run, so it can go beside one, and several can go at once from
separate consoles. Whatever one console has running, no other starts again: a run leaves
it to finish there, and a second `call` for it says so and starts nothing.

**Leaving it to run.** With `--persist` the run does not end when nothing is ready. It
rests: it makes no call and uses no model, and goes on when you answer something, a tool
is back from its limit, or anything else becomes ready. This is what **Start building**
starts.

```
.espalier\espalier run --persist                  until it is stopped
.espalier\espalier run --persist --until 07:00    until the next 7:00
.espalier\espalier run --persist --until kept     until a build is kept
.espalier\espalier stop                           from another console: end it cleanly
.espalier\espalier retry                          try again everything that gave up
```

At a time, or at a kept build, it starts no new call and lets the running ones finish. The
first lines of `.espalier\board.md` say whether it is working or resting, since when, and
what it waits on. What it prints is also in `.espalier\run.log`, with times.

Before you leave it, set how much is to wait for you, with the `ask` and `wait` lines of
`.espalier\roles.md` (see [Who decides while you are away](#who-decides-while-you-are-away)). You can change them while it runs. To be told
when something waits for you, name a command on a `NOTIFY` line in `machine.md`, which
says how. Keep the computer from going to sleep: a run does nothing while it sleeps. If
the computer restarts, start the run again, and it goes on from the state. Once a first
build has been kept, add `--publish` to have the whole application assembled again.

To run one role over everything that is ready for it: `.espalier\espalier run --only
decomposer`. How many go at once through each tool is the `PARALLEL` line of `machine.md`.
The run goes on until nothing is ready for that role, which for the decomposer means down
to the smallest pieces, not one level. `Ctrl+C` stops it.

To look at each step before the next is taken, go one role at a time, in this order: surveyor, architect,
outfitter, decomposer, binder, then builder, comparer, examiner and triage together.
Those four go together because a system is tried on its own before anything is built on
it: `.espalier\espalier run --only builder,comparer,examiner,triage`. Read what each one
wrote before the next goes:

| After | Read |
|---|---|
| surveyor | `.espalier\survey.md` |
| architect | `.espalier\architecture.html` in a browser: the architecture in short, a diagram of the shape proposed and of each other shape it could take, and the questions on it. For the detail, `.espalier\architecture.md`: the layers, the systems, what each offers the others, and the questions it raised on interfaces that could take more than one form |
| outfitter | `.espalier\outfit.md`: the language, what each target is written with, how it is built and tested, and which needs the survey marks missing are met by a library from outside the platform |
| decomposer | The specs under `.espalier\tree\`: one `spec.md` for the application, one per system, one per piece |
| binder | The `binding.md` beside each spec |
| builder | The code under `code\`, one folder per version of a piece, each with its `version.md` |
| comparer | The comparisons under `.espalier\evidence\`, and the CHOSEN line of each spec |
| examiner | The EXAMINED line of `.espalier\tree\spec.md`, which names the evidence folder: what was tried of the frame, what broke, and what could not be tried. Each system has a TRIED line in its own spec, from being tried on its own before anything was built on it |
| triage | The files under `.espalier\issues\`, and the board, which lists each issue with its weight and what is being done with it |

How the application is delivered is chosen first, by the architect: which targets, and
which known architecture for each. Which targets is a question for you. What it is built
with is chosen next, before anything is broken down or built. The outfitter starts from
the targets and from what the pack says an application on the platform is written in,
and raises each choice as a question. Those questions go to the `tech-lead` seat in
`roles.md`. It is you until you put another name there, and it can be a model: then such
a question is settled without a person. A choice the platform settles is not asked. It
is built on and listed, and you overturn it by answering it. The breakdown waits for the
outfit, and when an answer replaces a language, a tool or a library, everything that was
built is built again.

When the platform moves to a new commit, a run first reads again the parts whose files
changed. Then each piece whose `binding.md` names a file that changed goes back to the
binder, which is shown its binding and those files, and the piece is built again. A
piece whose binding names no changed file keeps its binding and its code.

Pieces are built in order. A piece is built after the pieces it uses, against their
code, so at first only the pieces that use no other are ready, and the board says how
many come after. A piece that waits on a request holds back the pieces that use it. A
version from a model without tools was never run by its builder, so the comparer builds
and runs it before it can be chosen. Each system is tried on its own by the examiner as
soon as it is built, and nothing is built on a system until that is done and what was
found there has been weighed.

A piece that is built again is mended: its builder starts from the version it replaces
and changes what the reason touches. A rule you change under a piece that is already
built waits until the work in hand is done, and is then taken with the other changes,
so the piece is read and built again once. The rule itself is in force at once.

**Each piece's code is in one folder.** Under `code\`, each piece has a `src` folder
that holds the version chosen now, and a piece refers to the pieces it uses there. The
first build of a piece, and a build after its spec was written again, compares several
versions in numbered folders beside `src`. The one chosen is copied into `src`, and the
numbered folders are removed. Every other build changes `src` in place. When the code in
`src` changes, its system is tried again on its own, and nothing that uses it is built
again. Where its builder said that a piece using it would see something different, each
piece in another system that uses it gets an issue, which triage weighs. This needs a
`BUILD OUTPUT` line in the pack's `pack.md` that names the folders a build writes inside
a piece's folder, such as `BUILD OUTPUT: bin, obj`, or says `NONE`. Add any folder your
builders make to try their code. Without the line nothing goes in `src`, the numbered
folders stay, and a piece is built again whenever a piece it uses is.

**Publishing.** The whole application is assembled and examined once, for a first build
to try. After that a run works on the systems and leaves the application as it was, and
the board says how much has been chosen since. To assemble it again from what is chosen
now, and examine it:

```
.espalier\espalier run --publish
```

A piece that holds copies of other pieces' code, such as a package, is built again first
if any of that code has changed. The board says when one is behind.

It goes through the issues kept for later first, so it can take hours, and suits a run
overnight. To start one at 1:00 each night from Windows Task Scheduler, in a console in
the application's folder:

```
schtasks /Create /TN "Espalier publish" /SC DAILY /ST 01:00 /TR "cmd /c cd /d %CD% && .espalier\espalier run --publish > .espalier\publish.log 2>&1"
```

It runs as you, with your tools signed in, while you are signed in to Windows. Where
the application's folder is a git repository, a build that is kept, because it was
examined and nothing is left to fix in it, or that you accept, is committed: the state,
each `src` folder, and a `code\.gitignore` that leaves out what `BUILD OUTPUT` names and
what the examiner and the comparer write to try the code. The build's record names the
commit, so what later runs change does not lose it.

**What is found wrong is an issue.** The examiner names every promise it sees broken,
and each becomes a file under `.espalier\issues\`. Triage weighs them before anything is
built again:

| Weight | What it means | What happens |
|---|---|---|
| blocking | Something asked for does not work, or the application cannot be used | Fixed now |
| serious | A wrong result or lost work in a case that will be met | Fixed now |
| minor | It works, but is rough | Kept for later |
| nice to have | Polish, or something nobody asked for | Kept for later, last |

A blocking or serious issue with no good fix waits for you, and the rest of the work
goes on. When nothing more pressing is left, the run goes through the issues kept for
later, most serious first, about ten at a time.

**A degree is not a promise.** How fast, how big and how many are degrees. You are not
asked how fast something must be, and no role sets a time or a size. You are asked what
a person sees and can do while something takes long. A degree you give is an aim, kept
as softly as you said it, unless your own words make it a limit, such as "must" or
"never more than". A degree nobody gave is left open, and "I do not care yet" is an
answer: nothing is built for it and nothing is measured against it. The examiner
measures each aim, and writes down what it saw where a degree is left open. The board
lists both beside the build to try, and none of it is a fault.

An aim that is missed is one issue, and it keeps no build from being kept. With each aim
are kept the options for when it cannot be met: what the application would do instead,
or what could be tried. What is tried next is one of those, and not the same degree
again. Triage takes one where the aim is not yours. Where it is yours, the issue waits
for you with the options and the one triage would take:
`.espalier\espalier issue I0007 fix "<the option, in your words>"`, `later` or `drop`.
To change the aim itself, or to say you do not care about it yet, answer its point.

## Trying a build

When every system is built, the application is assembled and examined. When nothing is
left to fix in it, that version is *kept*: the page tells you, the run prints `KEPT`, the
board leads with it, and the work goes on. Open **Try it** whenever you like.

- **Start it** runs the build in a console window of its own. **Run its checks** runs its
  tests there. Where the build is used in a browser, a link to it appears once it is up.
- **It is started from a copy,** made from the git commit of that build, so that what runs
  meanwhile does not change it under you. A build that was not committed is copied from
  the pieces as they are now, and the page says so.
- **The commands come from its builder,** which says how the application is built, started
  and checked. They are shown before you press anything, and are run on this computer as
  you. Where one is wrong or missing, as in a build from before builders were asked,
  give it once under the buttons and it is used from then on.
- **Go through it.** The walk-throughs of the frame are listed: what you can do with the
  application and what you then see. Say of each whether it works. One that does not
  becomes an issue, in your words.
- **Accept this build** marks one you are content with. Nothing stops, and nothing is
  frozen.
- **Report an issue you found** takes anything else. It is weighed like what the examiner
  finds.

From the console:

- What you find: `.espalier\espalier issue "<what you saw>"`. Add `--on <piece>` if you
  know where, and `--weight "nice to have"` (or `blocking`, `serious`, `minor`) to give
  its weight yourself.
- To decide an issue: `.espalier\espalier issue I0007 fix`, `later` or `drop`, with your
  words after it in quotes if you have any.
- To mark a build: `.espalier\espalier accept "<your words>"`, or
  `accept v12 "<your words>"` for one that is not the latest.

## What else comes back to you

Three kinds of thing can come back to you while pieces are built:

- **A question.** It appears on the page like the others.
- **A guess.** A builder that could not wait made one and flagged it. It is built on,
  and the page lists it under To check. From the console:
  `.espalier\espalier flag F0001 confirmed` or `overturned`, and the piece is built again.
- To choose a version yourself, where the comparer chose another or chose none:
  `.espalier\espalier choose grid/cells v2`. What was built on the other is built again.
- **A request to change the platform.** It is for whoever maintains the platform, and
  nothing is changed until they start it: `.espalier\espalier call repair R0001`. When
  the change is merged or turned down: `.espalier\espalier request R0001 merged` or
  `declined`. Where a request can be met in more than one way, the maintainer says which
  before starting it: `.espalier\espalier request R0001 say "<their words>"`. Repair is
  given those words, and they come before its own rule, which is to change the member
  that is wrong and add none beside it. When the platform changes, an open request that
  names a file that changed is looked at again without being asked, by `follow-up`,
  which only reads, and it is closed if the platform now meets it. To start those
  yourself instead, put `follow-up` on the `hold:` line of `roles.md`.

  Reading the platform usually leaves many requests at once, most of them places where a
  document and the source disagree. The board gives each one line. `.espalier\requests.md`
  holds them all in full, each item with its number, its files and its lines, and is the
  file to give to a session working in the platform in place of one repair call per
  request. It is written again whenever the board is, and by `.espalier\espalier requests`.

To have a piece specified and built again: `.espalier\espalier stale <piece>`. Rebuilding
is the normal way to change something.

## A platform that is new to Espalier

What is known of a platform is kept in its pack. When you set up an application on a
platform that has none, one is started beside the packs you have, or in a folder `packs`
beside Espalier's. It cannot be inside Espalier's folder.

It is filled in first, once you press **Start building**, or with
`.espalier\espalier run --only cataloger`. One call lists the platform's parts, and then
one call reads each part, several at a time. It needs no description, so it can go on
while you write one. On a platform of 43 parts it took 24 minutes. The catalog is made
once: later applications on the same pack start from it. When the platform is under git
and moves to a new commit, the next run reads again only the parts whose files changed.

It also drafts what the pack's `pack.md` lacks: the platform's rule file, its build
command and notes on its guides. Read that draft, correct it, and delete its `DRAFTED BY`
line. Check that the notes say, under "Building on it", how an application on the platform
is written and built: its language, what it targets, how it refers to the platform's
libraries, and how one piece is laid out so that it builds alone. That is the platform's
half of the choice, and the same for every application on it. What this application is
built with is chosen from it later, and written in `.espalier\outfit.md`.

## The same from the console

Everything the page does can be done from the console, in the application's folder or
anywhere under it. `.espalier\espalier help` lists every command.

```
<espalier>\espalier init --pack <its folder>   set the folder you are in up as an application
                                             add --platform <folder> to start a new pack there
.espalier\espalier ask                       open the page. So does .espalier\espalier alone
.espalier\espalier board                     what is waiting on whom, and the framer's questions
.espalier\espalier answer P0003 your answer  it is read back, never taken as final
.espalier\espalier run                       reads it back, pushes back, rebuilds what rests on it
.espalier\espalier reply P0003 your reply    to what was asked about it; the answer is kept
.espalier\espalier confirm P0003             the read-back is right
.espalier\espalier say your words            about the whole application, to change course
.espalier\espalier restore P0003             bring back a question that was dropped
.espalier\espalier oversee                   have all the questions looked over together
```

### Useful to know

- `ready` says what would run and starts nothing.
- `run --only framer` runs one role and stops. Read what it wrote, then let the next
  role go.
- After moving Espalier, or on another machine, run `init` in the application again. It
  leaves the state alone and writes the two way-in files again.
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

## Keep Espalier up to date

Run `git pull` in Espalier's folder. An application needs nothing done to it.

The program is built once, into `run\out`. After a change to its source in `run\`,
delete the folder `run\out`, and the next command builds it again. That includes a
`git pull` that changes `run\`. Until then every command, and the answering page, says
that the build is older than its source. Close the page before deleting the folder: an
open page holds the program. Then run `<espalier>\espalier selfcheck`.

## When something looks wrong

| You see | It means | Do |
|---|---|---|
| The page says a build's folder is in use | The window the build was started in is still open | Close that window, and start it again |
| "This is an older build of Espalier" on a command, or a banner on the page | The source under `run\` has changed since the program was built, and the roles already use their newer texts | Close the page, delete `<espalier>\run\out`, run the command again |
| "A run is already going in this application" | One run at a time works on an application. Another `run` is going, or the page is open | Stop that one, or use `call` for a single role call, or open the page with `ask --run none` |
| "Building is stuck", or "Stopped after two tries" | A call's reply could not be used twice, it ran out of time twice, or it was not allowed to write its files | Read why, on the page or in the call's folder under `.espalier\calls\`: `task.md`, `reply.md` and the tool's log. Then press **Try it all again**, or run `.espalier\espalier retry` |
| "git would not make a branch for the work" | The application is on `main`, and git refused to leave it. The work goes on there | `git switch -c espalier` in the application's folder, and read what git says |
| "The application here is kept on the branch espalier" | `main` was checked out, and the application's files are on its own branch | Nothing, where it says that branch was checked out again. Otherwise commit or set aside what it names, then `git switch espalier` |
| "Calls through claude cannot run", or codex, agy or ollama | The tool is signed out, over its limit or not found. The run goes on without it: another model in the same seat takes its builds, and its brief or pushback is not waited for. It is tried again after 30 minutes | Nothing, for a usage limit. Otherwise fix the tool and check it with `espalier models --try` |
| "Stopped early: what is left needs ..." | Everything still ready needs a tool that cannot be called, and no other model holds those seats | Run again when the tool is back, or put another model in the seat |
| "No model holds the ... seat in roles.md" | A role has nobody to run it | Add the seat to `.espalier\roles.md` with a model named in `machine.md` |
| "... has no tools and ... needs them" | A model that can only reply holds a role that must read the platform or run code | Give that seat a model with tools |
| "The pack names no platform folder that exists" | The PLATFORM line of the pack's `pack.md` is wrong on this machine | Correct it |
| "The survey starts when the platform's parts have been read" | The catalog is not finished | `run --only cataloger`, or put `hold: cataloger` in `roles.md` to go on without it |
| A band saying the questions are being rethought, and the list dimmed | The frame is being written again from what you said, or the questions are being looked over | Nothing. The page moves on by itself |
| A call recorded as "stopped" | The run that launched it was closed before it finished | Nothing. It is ready again at the next run |
| A local model answers as if it had not read its whole task | An Ollama server was already running, with its own shorter context, and the task was cut short without an error | Quit that server. The run starts its own |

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
- **The work goes on a branch of its own.** Where the application's folder has `main`,
  `master` or the repository's default branch checked out, Espalier makes the branch
  `espalier` and goes on there, before it starts a call. You do nothing for it. It is a
  branch in the same folder, so no file moves. On any other branch it stays where it is.
  - To take the work into `main`: `git switch main`, `git merge espalier`. Go back with
    `git switch espalier`, or leave it: Espalier goes back by itself when it next starts.
    The branch keeps its name, and goes on from `main`. After a squashed merge the work
    goes on in a new one, `espalier-2`, and the old one can be deleted.
    Pause the building first, because switching changes the files that calls are reading.
  - In a new repository with no commit yet there is no `main` to merge into. Once a build
    has been kept, `git branch main` makes one from the work so far.
  - `BRANCH:` in `.espalier\app.md` names the branch. Write `BRANCH: main` there to have
    the work stay on `main`.
- **A pack** goes with its platform, or in a repository of its own.

Sources for the Project steps and the folder rules: the Claude Code pages
[Let Claude coordinate ongoing work with Projects](https://code.claude.com/docs/en/claude-projects.md)
and [Configure permissions](https://code.claude.com/docs/en/permissions.md), read on 2026-12-13.
