# State layout

Version 4, 2026-12-14. Every role call opens this file, so it holds only how things
are laid out now. How the layout came to be this way, change by change, is in
`archive/layout-changes.md`.

## What this is

An application's state is plain files, kept in the application's own folder under
`.espalier/`, beside its code. Two orchestrations work from the same files: a Claude
Project, and a scheduler program with no Project. A role never keeps state in its
conversation. It reads these files, and never writes here itself: it leaves its files
where it works, and Espalier moves them into place.
`method/orchestration.md` says how.

Three rules hold everywhere:

1. **One thing per file, one folder per id.** A file is text: labeled lines at the top,
   free text below.
2. **A recorded decision is never overwritten.** A new answer is appended and the older
   one is marked superseded. Git keeps everything else.
3. **A spec names what it uses and which answers it rests on.** Those lines are the only
   dependency record. When a named thing changes, every file that names it is stale, and
   finding those files is a text search.

## What lives where

Four things, in four places:

| Thing | Holds | Written by a run |
|---|---|---|
| Espalier | The method and the program. Cloned once | Never |
| An application | Its state under `.espalier/`, and its code | Yes: everything a run produces |
| A pack | What one platform provides, for every application built on it | By the cataloger and the surveyor, through Espalier |
| The platform | The library | Only by a repair someone starts |

Espalier's own folder:

```
README.md   what Espalier is and its tenets. Short, to be read first
START.md    how to set it up and use it, step by step, with either orchestration
RUNS.md     what has been run so far, and what it showed
archive/    what is kept for the record and not needed to use Espalier: how this
            layout has changed, version by version
machine.md  the models on this machine and how each is called
method/     the role texts, this file, and the orchestration rules
run/        the program: the scheduler, and the one writer of state
project/    the instructions for the orchestration on a Claude Project
```

An application points at Espalier with two small files that `espalier init` writes,
`.espalier/espalier.cmd` and `.espalier/espalier.sh`. They are the application's own way
in, and the only place Espalier's location on this machine is written down.

## method/

`roles/<role>.md`, one file per role. Each says what the role is given, which files in
this layout it writes, and the labeled lines its output must end with.

| Role | Job |
|---|---|
| cataloger | Lists the platform's parts and records what each provides, before any application is framed |
| framer | Proposes the frame for the owner to correct |
| surveyor | Surveys the platform by purpose, for one application's needs, before any point is raised |
| decomposer | Breaks a system into pieces, down to mini-specs |
| binder | Checks each named use against the platform; fixes the spec first |
| question-writer | Prepares a point for whoever must answer it. Always run twice, on models from two vendors |
| pushback | Restates an answer as a rule and decides whether it can be built |
| collision | Reads all current answers together and finds where they collide |
| answer-writer | Reads an answer back as exact wording with its least obvious consequence |
| overseer | Reads every answer and every open question together, when the owner asks, and leaves the owner the few only they can settle |
| architect | Sets the layers, the systems in each, and what each system offers the others |
| builder | Builds one version of one mini-spec |
| comparer | Compares versions of a piece and sorts the differences |
| examiner | Tries the assembled application against the frame, and says which piece a fault is in |
| follow-up | Looks at an open request again after the platform changed, and says which items it now meets |
| repair | Makes a requested change in the platform, at its source |

## A pack

A folder outside Espalier, named by the `PACK` line of each application that uses
it. It can live in the platform's own repository or in one of its own.

| File | Holds |
|---|---|
| `pack.md` | Labeled lines: `PACK`, `PLATFORM` (the library's folder), `MAINTAINER`, `RULES` (the library's own file on how to work in it), `BUILD`, `BUILD OUTPUT` (the folders a build writes inside a piece's folder, such as `bin, obj`, or `NONE`; without it no `src` folder is kept). Then notes: anything else a role should know. Under "Building on it" they say how an application on the platform is written and built: its language, what it targets, how it refers to the platform, and how a piece is laid out. The builder and the comparer are given the file |
| `parts.md` | The platform's parts, one block each, and what was left out |
| `purpose-index.md` | Each capability as a purpose in plain words, then the member and where it is documented. One `## <part>` section per part |
| `vocabulary.md` | The library's word for a thing and what it means, our word for it where an application has one, and words that collide. One `## <part>` section per part |

`parts.md`:

```
PARTS AT: <commit>                       kept by Espalier
LEFT OUT: <folders and files that hold nothing an application would call>

PART: <name, one word>
KIND: library | examples
FILES: <its folders and files, relative to the platform's folder>
FOR: <what an application would use it for>
READ AT: <commit>                        kept by Espalier
```

- The cataloger lists the parts, then reads each one and writes its section of the
  purpose index and the vocabulary. A survey adds lines to a section.
- A `library` part is code an application calls, so every member it offers is opened and
  listed. An `examples` part is samples: each is listed once, for what it shows and
  which library members it calls, and none of its own types is listed as something to
  call. Its heading in the purpose index says so. A part with no KIND line is a library.
- A name in FILES or LEFT OUT that is not a folder or file of the platform is dropped
  when the list is taken in, and the call's result says which.
- No role writes a file of the pack. A role hands in one section, or the lines it adds,
  and Espalier puts them in place. A line that is there changes only when the cataloger
  reads that part again.
- READ AT is the platform commit a part was read at, from git. PARTS AT is the commit the
  list was made at. When the platform is at a new commit, a part is read again only if
  one of its FILES changed, and the list is made again only if a changed file belongs to
  no part and was not left out. Work that is not committed is not seen. A platform that
  is not under git is cataloged once, and `espalier stale pack` has it read again.
- `pack.md` belongs to the maintainer. The cataloger fills in RULES, BUILD and the notes
  where they are blank, and nothing else. It then adds a `DRAFTED BY` line, and the
  board shows the draft as unread until someone deletes that line.
- Nothing in `method/` may assume a particular platform.

## An application: .espalier/

```
app.md          which pack it is built on, and where its code goes
description.md  what the owner wants, in the owner's words, with what they have said since
frame.md        what is being built and why
frame-stale.md  only while the frame waits to be written again: why it must be
outfit.md       what the application is built with: language, tools, libraries
outfit-stale.md only while the outfit waits to be written again: why it must be
architecture.md the layers, the systems in each, and what each system offers the others
architecture-stale.md only while the architecture waits to be written again: why it must be
architecture.html written by Espalier from architecture.md, for a person: in short, with a diagram of each shape
oversee.md      only while the questions wait to be looked over together: who asked
roles.md        who holds each seat for this application, and what still reaches a person
start.md        only where a person gave them: how the application is built, started and checked, in place of what its builder said
owner.md        written by the owner, where they want: who they are, how they decide, and other applications whose answers count
survey.md       what the platform already provides for each need
tree/           the spec tree
points/         open points, briefs, and answers with their history
flags/          guesses made instead of waiting
issues/         what was found wrong with what was built, weighed, and what is done with each
requests/       change requests to the platform
requests.md     generated: every open request in full, to hand to whoever changes the platform
evidence/       comparisons, round trips and runs
calls/          the record of every role call: task, reply, logs, result, scratch
ledger.md       one line per role call and per owner action
board.md        generated: what is waiting on whom
run.md          while a persistent run goes: what it is doing, and what it waits on
run.log         what persistent runs printed, each line with its time
tries.md        only where everything that gave up was to be tried again: from when tries are counted
espalier.cmd     the application's way in to Espalier on this machine
espalier.sh      the same, for a Bash shell
.gitignore      keeps each call's scratch, the tools' logs and the two files above out of git
.stop           only while a run has been asked to stop and has not ended yet
```

Everything else here is meant to be committed with the code, so a decision and the
code built on it are in the same history.

### app.md

```
APP: graphapp
PACK: ../packs/pcgtools
CODE: code
BRANCH: espalier
```

BRANCH is the branch of the application's repository that the work is on. Espalier writes
it when it finds the default branch checked out and makes one. With the default branch
named there, the work stays on that. PACK and CODE are folders. A path that is not absolute starts at the application's
folder. Each piece gets a folder under CODE, and each version of a piece a folder
inside that (`code/render/layout/v1`) while it is built and compared. A different spec
for the piece builds beside them (`code/render/layout/alt-2-v1`). Once a version is
chosen, Espalier puts its code in the piece's `src` folder (`code/render/layout/src`),
without the folders `BUILD OUTPUT` names, and removes the folders the piece's versions
were built in. The application's own code is in `code/_app/src`. A piece's code refers to
the pieces it uses in their `src` folders. A piece built again is changed in its `src`
folder, in place. What `src` held before is in git, once it was committed.

### description.md

What the owner wants, in their own words. Lines that start with `>` are ignored. What
the owner says later about the whole application, or about how the questions are going,
is added under it word for word, and nothing in the file is ever edited:

```
Said later by roger about the whole application (2026-12-14, in answer to P0032):
What I want is to expand a designer graph to a larger level ...
```

Those words get there from the box on the answering page, from `espalier say`, or from
an answer to a point that says more than the point asks: the answer writer hands them
on. A later statement outweighs an earlier one, and every answer given before it. The
frame is then written again from the description.

### frame.md

Purpose, who uses it, inputs, outputs, and what is out of scope, as numbered
statements, in about 600 words. It says what the application is for and what its
main parts are. A detail lives in its point and not in the frame. Each statement is one
of these:

```
1. STATED: "<the owner's words>"
2. PROPOSED (P0003): <the framer's statement>      with its least obvious consequence
3. ANSWERED (P0003): <the rule in force>           once the owner has answered that point
4. AIM, ANSWERED (P0007): <a degree to strive for> or AIM, STATED
5. LEFT OPEN (P0009): <a degree nobody has asked for yet>
```

A statement is a promise unless it is marked `AIM` or `LEFT OPEN`. A degree is how
fast, how large or how many. A degree the owner gave is an aim, written as softly as
they said it, and is a promise only where their own words make it a limit. A degree
nobody gave is left open: nothing is built for it and nothing is measured against it.
No role sets one. The examiner measures an aim and names no fault for it, and writes
down what it saw where a degree is left open.

A PROPOSED statement the owner could want otherwise names the point that asks them. It
is built on until they answer. When the rule changes on a point raised on the frame, the
framer writes the frame again, and until it has, `frame-stale.md` lists those points.
It also holds, as a line that starts `OWNER SAID:`, anything the owner has said about
the whole application since the frame was written.

### outfit.md

What the application is built with: its language and what it runs on, what each target
the architecture names is written with, how it is built and run, how a version is shown
to work, and each library that comes from outside the platform, with the need it meets. One line per choice, each naming the point it
rests on:

```
OUTFIT: <application>
AFTER SURVEY: yes                        kept by Espalier, once it was written with the survey in hand

- Language: <the choice>. <why> (P0012)
- From outside the platform: <a library, the need it meets, what was checked>, or nothing
- Left open: <what a piece may choose, or be built both ways>, or nothing
```

It starts from what the pack says an application on the platform is built with. It is
written once the architecture says how the application is delivered, with the survey in
hand, so it says from its first writing what comes from outside the platform. An outfit
written before there was a survey is written again once there is one. The breakdown
starts after that, and nothing is built before it. Every choice in it is a
point for the `tech-lead` seat. When the rule changes on one of them, the outfit is
written again, and until it has, `outfit-stale.md` lists those points. It is given to
the decomposer, the binder, the builder and the comparer, and where it and the pack
differ it is the one a builder follows.

### architecture.md

```
ARCHITECTURE: <application>

## In short
<150 words or fewer, in plain language, for a person who reads nothing else>

## Flows
EXTERNAL: <name> : <who or what it is, outside the application>
STORE: <name> : <what is kept>
FLOW: <from> -> <to> : <what passes, in two or three words>

## Parts                                        only where more than one part runs separately
PART: <name> : <what it is, and where it runs>  each target is one, and so is what they share that runs on its own
LAYER: <name> : <what belongs in it>            a part's layers under its PART line, lowest first

## Layers                                       where the application is one program
LAYER: <name> : <what belongs in it>            lowest first

## Systems
SYSTEM: <name> : LAYER <layer> : <what it is for>
USES: <the systems it uses, or nothing>
MODEL: <the types it works on, and whose each is: the platform's or the application's own>
NAMESPACE: <its root namespace, or what the language has in its place>
OFFERS:
<in words, with no code: what another system can ask of it, what it gets back, what is promised and refused>
FORMS: <point> : (a) <one line> (b) <one line>   only where the interface is given in more than one form

## Traces
<walk-through number>: <the parts it passes through, in order>

## Words
<word> : <the one thing it names>

## Other shapes
SHAPE: <name> : <how it differs from the one proposed>
<a line or two: what it is better at, and worse>
LAYER, SYSTEM and FLOW lines of its own, with no interfaces

## Options kept open                            only where a point holds `IF NOT MET` lines
- <point id>, option <number>: open | ruled out by <what in this shape>
```

Espalier draws `architecture.html` from the PART, LAYER, SYSTEM, EXTERNAL, STORE and FLOW
lines, for the shape proposed and for each other shape: a circle for a system, a box for
what is outside, an open box for what is kept, an arrow for what passes, a band for a
layer, and a dashed outline round the layers of a part that runs on its own. A flow at
the top level names the application itself, or one of its parts.
`espalier architecture` writes it again. The choice between shapes is a point.

Written once the survey is made, before the outfit and the breakdown, which both work
inside it: the outfit takes the targets from it, and the systems of the first level are
the ones it names. The point on which targets the application is delivered to is the
owner's. Its other points are for the `tech-lead` seat. An interface in it is what the first versions are built to, and is not final.
An interface given in more than one form is a point for the `tech-lead` seat, and the
system is built once for each form and compared. When the rule changes on one of its
points, it is written again, and until it has, `architecture-stale.md` lists those
points. It is given to the decomposer, the builder and the examiner. An application
broken down before it had one is not given one unasked: `espalier call architect app`
writes it, and the application's spec and each system's are then read again.

### roles.md

Who holds each seat here. A seat is a role, or an audience that points are sent to. A
holder is a model named in Espalier's `machine.md`, or a person.

```
owner: Roger
platform-maintainer: Roger
question-writer: claude-opus, codex
pushback: claude-sonnet, codex
collision: claude-sonnet, codex
builder: claude-sonnet, codex
builder small: claude-haiku
small plan: 5
overseer: claude-opus
outfitter: claude-opus
repair: claude-opus
hold: repair
tech-lead: Roger
database-designer: claude-opus
ask: critical
wait: 2h
stand-in: claude-opus
```

- Versions of one spec go to the builder seat's models in turn, starting at a different
  model for each piece, so two versions come from two models. A leaf whose plan has `small plan` steps or fewer goes to the
  `builder small` seat first.
- A point marked `FOR: <seat>` waits for the people in that seat and is built on
  meanwhile. If the seat holds only models, the point is settled without anyone, by the
  briefs and a pushback. A seat that is not listed falls to the owner.
- A role listed after `hold:` is never started by an orchestration. Someone starts it.
- Where `overseer` is not listed, the framer seat's first model looks the questions over.
  The same holds for `outfitter`.
- Where `examiner` is not listed, the comparer seat's first model tries the assembled
  application. Where `architect` is not listed, the decomposer seat's first model sets
  the architecture. Where `follow-up` is not listed, the cataloger seat's first model
  looks at requests again.
- `tech-lead` answers how the application is built: its language, its tools and its
  libraries. Give it a model in place of a person where the owner should not be asked
  such things.
- `ask` says which points still reach a person in a seat. `shape`, the default: every
  point of shape. `critical`: a point of shape from the framer or the architect, from
  the outfitter for the owner, from a collision check or the overseer, and one with
  `INTERRUPT: yes`. `nothing`: none. A detail never reaches a person. The stand-in
  answers every point that waits for a person and that the line does not put to them.
  An issue that waits for the owner reaches them at `shape` and `critical`. A piece whose
  comparisons ran out reaches them at `shape` only.
- `wait`, where it is given, is how long a point waits for a person before the stand-in
  answers it, such as `2h` or `90m`. With no line, it waits as long as it takes. It holds
  for an issue and for a piece whose comparisons ran out as well.
- `stand-in` is the model that answers as the owner would. Where it is not listed, the
  framer seat's first model does. What reads back the owner's own words, or what the
  overseer did, stays theirs.

### owner.md

Written by the owner, and only read. The stand-in is given it, with the owner's record:
every answer a person gave in this application, and in each application a `RECORD` line
names.

```
WHO: <who the owner is, and how they decide, in their own words>
RECORD: <another application's folder>        words after two spaces are a note
STANDING: <a rule they hold to on every point, in their own words>
```

### survey.md

Per need: EXISTS, PARTIAL or MISSING; the member; the types it takes; its limits. It is
written before the first point is raised.

### tree/

The spec tree. Its root is the application. The first level is systems. Below a system
are pieces, as many levels deep as the work needs. Depth has no limit: a branch ends
where the stop rule below is met. Every node is a folder holding `spec.md`.

```
tree/spec.md                             the application: it uses each system
tree/<system>/spec.md
tree/<system>/<piece>/spec.md
tree/<system>/<piece>/binding.md         the binder's result for each named use
tree/<system>/<piece>/alt-2/spec.md      a different mini-spec for the same piece
tree/<system>/<piece>/versions/v1/version.md
tree/<system>/<piece>/versions/v1/surface.md      what the version has to be called, as its builder listed it
```

`spec.md`:

```
PIECE: <system>/<piece>
STATE: draft | bound | building | compared | chosen | stale
PURPOSE: <one sentence: why the application needs this>
LAYER: <the layer the architecture puts it in>      on a system's spec
OFFERS: <what other pieces may rely on, in words>
USES: piece <path> : <what it relies on from that piece>
GATHERS: piece <path> : <what it takes>      in place of USES, where that piece's code is copied into what this one puts out
USES: platform <member> : <for what>
USES: outside <library> : <for what>     only a library that outfit.md names
RESTS ON: <point id> : <the rule it relies on>
LEAVES OPEN: <what versions are free to differ in>
SETS: <number> versions : <why>
CHOSEN: <version path>                   kept by Espalier
CHOSEN BY: <who>, <date>                 kept by Espalier, only where the owner chose it by hand, or the stand-in for them
ASKED: <time>                            kept by Espalier: when its comparisons ran out and it began to wait for a person
PUT TO OWNER: <why>                      the stand-in left it to the owner
STAND-IN SAID: <choose <version>, or build again> | <why> | <from> | <sure> | <who>, <date>
STAND-IN HAD SAID: <the same>            once the owner has chosen themselves
BUILD AGAIN: <what to do differently>    from the stand-in, for the next builder, until a version is chosen
IN SRC: <version path>                   kept by Espalier: the version whose code is in the piece's src folder
COMPARE AGAIN: <why>                     kept by Espalier: the spec was written again since, so the next build compares several versions
EVIDENCE: <evidence id>                  kept by Espalier
STALE BECAUSE: <what changed>            kept by Espalier, while the spec is stale; reasons that came one after another are set apart by "; "
STATE BEFORE: <its state before that>    kept by Espalier, while the spec is stale
REVISED: <times it was written again>    kept by Espalier
STALE FOR: <piece> : <times>             kept by Espalier, one line per piece it uses: how often that piece's changed offer has sent it back
WRITTEN IN: <call folder>                kept by Espalier: the call whose reply last wrote the spec
BOUND AT: <the platform's commit>        kept by Espalier, from the binder's call
FAULTS: <evidence id>                    kept by Espalier: what a comparer or the examiner found wrong in the versions set aside
QUESTIONED: <version> : <by which version> : <what>   kept by Espalier: a fault a builder reported in the chosen version, until the comparer has looked
STOOD: <version>                         kept by Espalier: a chosen version the comparer looked at after such a report, and sent forward again
EXAMINED: <version> <evidence id> faults <count>   kept by Espalier, on the application's spec: the assembled version the examiner tried
TRIED: <version> <evidence id> faults <count>      kept by Espalier, on a system's spec: the version of it the examiner tried on its own
WAITING CHANGE: <what its versions are set aside for> | <why it is read again>   kept by Espalier, one line per change that waits on a built and chosen piece
PLATFORM CHANGED: <files>                kept by Espalier, while the piece waits to be bound again
PLAN:
| step | call |
|---|---|
```

STATE, CHOSEN and EVIDENCE are kept by Espalier. A role leaves them out.

- A piece stops splitting when its PLAN is a short table of platform calls, or of calls
  to a library that `outfit.md` names. That is a leaf, and a leaf is a mini-spec.
- The binder checks the `USES: platform` lines. A `USES: outside` line is not checked
  against anything: the builder finds out whether the library does what the line says.
- A parent's `USES: piece` lines name its children, so assembling is the parent's job.
- A `GATHERS: piece` line counts as a `USES: piece` line for the order of building and for
  the code a builder is given. It differs when the named piece changes: this one is not
  given an issue or specified again, and is built again when the application is published.
- `binding.md` has one entry per `USES: platform` line: bound as written, rebound to
  another member, reshaped, asked (a point id), adapter (a piece path), or requested (a
  request id). It records what was tried, in that order. Each entry names the file of
  the platform it was checked against, by its path from the platform's root, with the
  line. Those paths are how a later change to the platform finds the binding.

`version.md`:

```
VERSION: <system>/<piece>/v1
BUILT BY: <model>
CODE: <where this version's code is: a repository and branch, or a folder>
USED: <platform members it called>
NOT USED: <members the spec names that it did not call, and why>
ASSUMES: <point id>=<answer taken>      one line per guess or per answer built
FLAGS: <flag ids>
RAN: <what was built and run, and the result>      or NOT RUN : <what stopped the builder>
CALLERS SEE: <what a piece that uses it sees differently from the version it replaces>      or NOTHING, with or without why, or not said
REFERS TO: src                          kept by Espalier: its code refers to the src folders of the pieces it uses. Without it, to numbered versions
MADE OF: <version path>                 kept by Espalier, on the application and on a piece that gathers others: one line per piece whose code went into it, with the version
COMMIT: <commit>                        kept by Espalier, on the application: the git commit made when this build was kept
TO BUILD: <command>                     on the application, from its builder: how a person builds it, in the folder of its code
TO START: <command>                     the same, to start it
TO TEST: <command>                      the same, to run its checks
OPENS: <address>                        the same: where it is used in a browser, on this machine
OWNER TRIED: <frame statement> | works or does not | <time> by <who>     kept by Espalier: how a walk-through went when a person tried it. One that does not work names its issue
SUPERSEDED: <why>                       once its spec has been written again, or a fault was found in it
WAS CHOSEN: yes                         kept by Espalier: it was the chosen version when it was set aside
BUILT AT: <time>                        kept by Espalier: when the version was built. Where it is missing, the time of this file stands in
KEPT: <time> : <why>                    kept by Espalier, on an assembled version: it was examined and nothing was left to fix
ACCEPTED: <time> : by <who> : <words>   on an assembled version the owner accepted
MEASURED: <frame statement> | met, missed or measured in part | <what was measured> | <evidence id>     kept by Espalier, on a version that was tried: one line per aim
SAW: <frame statement> | <what was seen> | <evidence id>                             the same, where a degree is left open
```

Beside a version's record, `surface.md` is what the version has to be called, as its
builder listed it: one line for each type another piece may use, and under it one line
for each member, with its name, what it takes and what it gives back as the code writes
them. A builder that is given text and opens no files gets this in place of the code of
a piece it uses. A version built before this was kept has none, and then the code is
given.

A version is never deleted. When its spec changes, it is marked superseded and new
versions take the next numbers. A version built from a spec that another call wrote again
while it was being built is marked superseded as soon as it is recorded.

A piece that is built again is mended. Its builder is given the version it replaces:
the last one that was chosen, marked `WAS CHOSEN`, or else the last one set aside. It is
told where that code is and why it was set aside, and it changes what that reason
touches. A first build has no such version and is written from the spec.

A piece is built after the pieces its `USES: piece` lines name have a chosen version,
and its builder is given their code. A piece that could not come first, because it uses
this one in turn or holds it as a part, is not waited for. It is also built after every
system below it is settled: chosen, tried on its own by the examiner, and with nothing
found there still unweighed. Below means reached through what it uses and what it holds,
in another system, however many steps away. The application's own assembly is below
nothing, so it waits for every system. A trial or a weighing that cannot run is not
waited for. A version built by a model
without tools was never run by its builder, and neither was one whose RAN line begins
NOT RUN or is empty: the comparer builds and runs it, and it is chosen only if the
comparer sends it forward.

### points/

A point is anything open that someone must settle. One folder per point.

`points/P0012/point.md`:

```
POINT: P0012
RAISED BY: <role> on <piece path>
ABOUT: <one sentence>
FOR: owner | <seat name>
INTERRUPT: yes | no
PROPOSED: <what the role that raised it builds on until it is answered>      where it has one
IF NOT MET: <an option>                       on a point about a degree, one line each: what to do, or what could be tried, when the degree cannot be met
LEVEL: shape | detail                         from the role that raised it
KIND: <writer> defect | settled | choice      one line per question writer
ROUTE: settle | ask | decided                 kept by Espalier
RULE NOW: <the rule being built on>           kept by Espalier
TOUCHES: <point ids>                          on a question the collision check raised
FOUND BY: <model>, <model>                    the same: each model that reported it
READS BACK: <what>                            on a point that reads back what the owner said, or what the overseer did
REPLACES: <point ids>                         on a wider question the overseer asked in place of these
DECIDED: <why> (<model>, <date>)              on a point the overseer decided
DROPPED: <why> (<date>)                       on a dropped point
SET ASIDE: <date>                             on a dropped point that was set aside at a change of course
ASKED: <time>                                 kept by Espalier: when it began to wait for a person
PUT TO OWNER: <why>                           on a point the stand-in answered that goes to the person all the same
LOOKED OVER: <rule> <time>                    on a decided detail the stand-in has looked over, with a name for the rule it saw
STATE: open | answered | dropped | closed
```

- A point is of `shape` when its answer changes what the application is for, who uses
  it, what goes in or comes out, or what its main parts are. Only those are put to a
  person. Everything else is a `detail`. A detail that carries a proposal is not asked:
  its route is `decided`, the proposal is built on, and the point is listed for its
  owner, who overturns it by answering it. A point with no LEVEL line is asked.
- The `IF NOT MET` lines are options that are kept. None is chosen when the point is
  written, and nothing is built for them. When an aim is measured and missed, triage is
  shown them, and what is tried next is one of them and not the same degree again. The
  architect says which of them its shape would rule out.
- A point is `dropped` when its question no longer arises. The framer drops a point
  only when the owner has said something about the whole application. The overseer
  drops one that asks what another asks, one that no longer arises, and the narrower
  ones a wider question replaces. Nothing is built on a dropped point, and every spec
  that rested on it is written again. `espalier restore`, or the page, brings it back.
- A point is `set aside` when the owner has changed course and the new frame does not
  rest on it. What was answered before was answered about the application as it was
  then, so it stays a rule only where the framer names it in the new frame or on its
  KEEP line. Every other point raised on the frame, answered or not, is set aside: it
  is a dropped point with a `SET ASIDE` line. It keeps its answers, it is no rule, the
  owner is shown the list, and restoring it makes it a rule again. The framer, the
  collision check and the overseer are shown what was set aside, with what the owner
  had answered, so that the same question is settled at that answer and not asked
  twice.
- The overseer can also decide a point: at the rule an answer already settles, or as a
  detail. Its route becomes `decided`, as for a detail raised with a proposal, and it
  keeps any answer the owner gave it. Answering it makes it the owner's again.
- What the overseer did is read back to the owner as a point of its own, which Espalier
  writes from the overseer's lines. Answering it takes no model. Yes settles it. Anything
  else starts another look with those words, and `oversee.md` then names the point
  (`AFTER:`) and holds the words. That point states no rule of the application.
- What the owner said about the whole application is read back to them as a point of
  its own, which Espalier writes from the framer's NOW line: what their words were
  taken to mean, which points were dropped, which were set aside, and which answers
  still stand. Answering it takes no model. Yes settles it. Anything else is taken as
  said about the whole application again. A newer one replaces an older one, even
  where the owner had said yes to the older.

- `INTERRUPT: yes` only when a system's OFFERS must change and another system uses it.
- If the two writers give the same KIND and it is defect or settled, the route is
  `settle`: their rule is pushed back on by a model that wrote neither brief, and if it
  holds, the point is answered and listed for its owner. If they differ, or either says
  choice, the route is `ask`: it goes to its seat as a question.
- RULE NOW is what pieces are built on. Until there is an answer it is what the point's
  PROPOSED line says, or the first writer's rule where the point has no such line. Then
  it is the answer as read back.
- Below the labeled lines is the text of the role that raised the point. For a point on
  the frame it is the question for the owner, with lettered choices, and the board shows
  it before any brief is written.

`points/P0012/brief-<writer>.md`: that writer's brief, as the role wrote it.

`points/P0012/answers.md` is append-only. Example, from the pilot:

```
ANSWER 1
BY: Roger    ON: 2026-12-12
AS TYPED: throw
RULE AS READ: A source that is not a node of the graph throws.
PUSHBACK: none recorded
STATUS: superseded by 2

ANSWER 2
BY: Roger    ON: 2026-12-12
AS TYPED: Ok, skip
RULE AS READ: A source outside the id range throws. A source that Restrict removed is skipped.
WHY IT CHANGED: nine real inputs failed after the build.
STATUS: superseded by 3

ANSWER 3
BY: Roger    ON: 2026-12-13
AS TYPED: R5 should throw
RULE AS READ: A source that is not a node throws, removed or out of range. Callers that pass one are corrected.
WHY IT CHANGED: answer 2 argued from keeping old results.
PUSHBACK: opus NOTICE | changes: ...          one line per model
STATUS: current
```

STATUS runs: `new` (just typed), then `read back` (restated, pushed back on, and being
built on) or `sent back`, then `current` once confirmed. A PUSHBACK line holds one
model's verdict and what came with it:

```
PUSHBACK: codex CLARIFY | changes: ... | follow-up: Which grey? | choices: (a) The floor's grey. (b) A lighter grey.
PUSHBACK: codex OBJECT | objects to: read-back | changes: ...
```

- A question is shown to the person beside the read-back, with its choices as boxes to
  tick. It does not send the answer back.
- An objection to the read-back says that it added, left out or made firmer something
  the person did not say. That is between the models. The answer writer writes the
  read-back again, once, and the answer is marked `REREAD: yes`. What was said of the
  first read-back is kept as an `EARLIER PUSHBACK` line, and the model that objected
  judges the second. What it still objects to is listed beside the rule as a doubt.
- An objection to the answer itself sends it back to the person.
- A person is asked once about an answer. An answer that carries their replies is not
  sent back, and puts nothing more to them. What a model asks or objects to it is
  listed beside the rule as a doubt, and the rule is built on.
- `BEYOND:` holds what the answer said about more than its point. Those words are in
  the description.

The person replies to what was asked, or to what a read-back added, without giving the
answer again. A reply makes a new answer. Its AS TYPED is carried over word for word,
and under it is one line for each reply, the earlier ones included, so that every
answer can be read by itself:

```
REPLY: codex asked: Which grey, for example the grey of the floor? | (a) The floor's grey.
REPLY: the read-back added: (1) Doors are grey too. (2) ... | Strike (1).
REPLY: in their own words | Corners are drawn once.
```

An answer the stand-in gave says so on its BY line, `BY: stand-in (claude-opus)`, and
carries `FROM:` (where it came from: a point in the owner's record, the description, a
tenet, or its own judgment), `SURE:` (high, medium or low) and `WHY:`. It is read back
and pushed back on as a person's is. An objection to it goes back to the stand-in once,
and its reply is a `REPLY` line, `<models> objected | <its words>`. Once read back it is
built on and listed for the owner as decided for them. Where a model still objects after
its reply, or it said `SURE: low`, the point carries `PUT TO OWNER` and is a question for
them as well, unless `roles.md` says `ask: nothing`. The owner's own answer replaces it,
and confirming it leaves it as theirs.

An answer with `DEFERS: yes` left the
choice open: what was proposed stands, it is `current` at once, and nobody pushes back
on it. A rule taken from the briefs is `proposed`, then `current`. An older answer is
`superseded by <n>`.

`points/collisions/<batch>-<model>.md`: one collision model's reply over all the rules
in force. Each collision it finds becomes a point of its own, raised by `collision`,
with the question, one concrete case, lettered choices, its level, and the choice its
finder would build on, which becomes the point's PROPOSED line. A collision that is a
detail is decided at that choice and not asked. Its TOUCHES line names the points
whose answers collide. Those answers stay in force, and when the point is answered
every spec that rests on any of them is written again. `covered.txt` lists the
answers a collision check has already read.

### flags/

A flag is a guess a builder made instead of waiting.

```
FLAG: F0031
BY: <version path>                       or Espalier, for a spec it left as it was
ON: <piece>                              only on one by Espalier: the piece it left as it was
ASSUMED: <what was assumed>
POINT: <the point opened for it>
LOOKED OVER: <time>                      the stand-in looked at it and left it
STAND-IN SAID: overturned: <what it should be> | <why> | <from> | <sure> | <who>, <date>
STATE: held | confirmed | overturned | superseded
```

Held flags are shown to the owner with the assembled application. One the stand-in
overturned can still be confirmed by the owner.

### issues/

An issue is something found wrong with what was built. Every fault the examiner names
becomes one, and so does what the owner writes down with `espalier issue`. Nothing is
built again from an issue until triage has weighed it.

```
ISSUE: I0007
ABOUT: <what is wrong, in one sentence>
FOUND BY: examiner on <piece>            or owner (<who>, <date>), or Espalier, when <version path> was chosen
NAMED: <what its finder named: a piece, BETWEEN two pieces, or UNKNOWN>
ON: <pieces>                             the pieces whose code or spec must change: its finder's at first, then triage's
SEEN ON: <version>                       the version that was tried
EVIDENCE: <evidence id>
STATE: found | fix | later | asked | gone | merged | dropped
WEIGHT: blocking | serious | minor | nice to have      from triage, or from the owner
OWNER WEIGHS: <weight>                   only where the owner gave the weight. It stands
TO FIX: <what to change>                 from triage
BECAUSE: <why this weight, or why it waits>
RANK: <its place among those kept for later>           from triage's LATER ORDER line
ROUNDS: <times it was sent to be fixed>
CHECKED: <version> <evidence id> still so | gone       what the next trial said of it
ALSO SEEN: <version> <evidence id> : <words> (<issue>) one line per finding merged into it
MERGED INTO: <issue>                     on one that an open issue already covered
NEW RULE: <point id> : <wording>         where triage says the rule is wrong and the rule is the owner's
AIM: <frame statement>                   where it is an aim that was missed, and not a broken promise
OPTION: <which kept option>              on such an issue: the option triage takes, or would take where the aim is the owner's
WAITS ON: <request>                      from triage: the open request to the platform whose change must come first
WAITED ON: <request> declined            kept by Espalier, on one whose request was declined
OWNER SAID: <words> (<who>, <date>)
OWNER DECIDED: fix | later | drop (<who>, <date>)
OWNER WANTS: fixed now                   until triage has said where the change goes
STAND-IN SAID: <fix, later, drop or rule <point>> | <why> | <from> | <sure> | <who>, <date>
STAND-IN HAD SAID: <the same>            once the owner has decided it themselves
ASKED: <time>                            kept by Espalier: when it began to wait for a person
PUT TO OWNER: <why>                      the stand-in left it to the owner
```

- `found`: not weighed yet. Triage weighs every such issue in one call.
- `fix`: blocking or serious, with a piece and a fix, or taken up from those kept for
  later. A piece with no parts is mended, and its builder is given every issue being
  fixed in it together. A piece with parts has its spec read again with the issue in
  hand. An issue is sent twice at most.
- `later`: minor or nice to have. Nothing is built on it and no builder is shown it.
  When the work in hand is done, a run takes up every issue kept for later in the
  system that holds the most serious one, then the next system. One with a `WAITS ON`
  line is passed over while its request is open or sent: nothing built can mend it
  before the platform changes. Once the request is merged it is taken up like the rest.
  Once it is declined, the issue waits for the owner.
- `asked`: it waits for the owner. It is blocking or serious and no good fix is known,
  or it names no piece, or it was sent twice and is still so, or triage could not weigh
  it, or it is an aim the owner set that was missed. Or it is blocking or serious and
  waits on a request to the platform, or the request it waited on was declined. Where the
  `ask` line does not put it to the owner, the stand-in decides it.
- An issue with an `AIM` line is an aim that was missed. There is one for each aim,
  however often it is measured: a later measure is an `ALSO SEEN` line. It never keeps
  a build from being kept. It is `gone` when the aim is measured again and met. A trial
  that measured only part of what the aim speaks of adds an `ALSO SEEN` line and leaves
  the issue as it is.
- `gone`: it was sent to be fixed, and the next trial that covered it did not say it
  was still so. Or a trial said that one kept for later is gone.
- `merged`: an open issue already covered it. `dropped`: it was no issue, the rule was
  changed instead, or the owner dropped it.

### requests/

A change request to the platform.

```
REQUEST: R0004
KIND: defect | missing | documents
WHAT: <the change, in one or two sentences>
WHERE: <file and member>
WHY: <which piece needs it, and for what>
TRIED FIRST: <the rebind and reshape that did not work>
BREAKS: <existing callers or results that change>
WAITING: <the pieces that wait on it, each by its path, such as label/apply; or NONE>
STATE: open | sent | merged | declined
RAISED BY: <role> on <its target>
PLATFORM AT: <the commit the platform was at when its files and lines were read>
MAINTAINER SAID: <their words> (<who>, <date>)      one line each time; repair is given them
PLATFORM CHANGED: <files it names that changed>     kept by Espalier, while the request waits to be looked at again
CHECKED AT: <the commit it was last looked at, or left standing at>     kept by Espalier
MET IN PART: <count> of <count> at <commit>         kept by Espalier: items the platform now meets were taken off it
MET AT: <commit>                                    kept by Espalier, with MET BECAUSE, on a request the platform now meets in full
```

Espalier writes the last three lines. What the maintainer says about how a request is to
be met decides nothing: the request stays open until it is merged or declined. A piece on the WAITING line is not built until the
request is merged or declined. It is named by its path below `tree/`; `tree/label/apply`
is read as `label/apply`. Below the labeled lines a request holds a list, one
item for each thing asked. Each item names every file by its full path from the
platform's folder, with the line and the member, every time: an item is read on its own
by someone who has not seen the rest. No path is shortened, and no letter stands in for
a folder.

A defect always becomes a request. It is never worked around in the application.

Reading an examples part can leave two more requests: one of KIND missing, for logic an
application would need that only a sample holds, and one of KIND defect, for what a
sample builds again although a library provides it. Neither holds a piece.

A request of KIND documents lists the places where a document and the source disagree,
one line each, with which of the two is believed wrong. Guides written for agents count
as documents. The cataloger writes one such request per part and the surveyor one per
survey. It holds no piece, so its WAITING line is NONE. Where repair finds that the
source is what is wrong, it leaves the source alone and adds a `SOURCE WRONG` line.

### requests.md

Generated from `requests/` and never edited by hand: every open request in full, in one
file that can be handed to whoever makes the changes in the platform. Requests a piece
waits on come first, then those only an issue waits on, each with the issues named.
Then what documents and source disagree on, grouped by which of
the two is believed wrong. Last, the defects and missing things that were found while
the platform was read and that nothing waits on. Each item has a number,
`R0004.2` for the second item of `R0004`. Where an item shortened a file's name and only
one file the platform tracks fits, the full path is written in its place; where several
fit, a line under the item says which it was taken to be, or that it is not clear.

### evidence/

One folder per comparison, round trip or run. `evidence.md` says what was run, on which
versions and inputs, and lists the differences sorted three ways: a bug, a measured
trade-off, or a point for someone to settle. Raw output sits beside it. Specs and
points cite evidence by id. Beside the evidence of a trial, Espalier keeps
`tried-with.txt`: the platform's commit, the sentences of the frame, and the version of
each piece the trial could reach.

### calls/

One folder per role call, numbered in order: `0007-builder-tree-render-layout-codex/`.
It holds `call.md` (role, target, model, result, seconds, and for a cataloger the
platform commit it began at), the role text and the task given, the reply, the files the role left, the tool's own log, and the role's working
folder unless it worked in the code folder. A call on a piece also holds
`spec-given.txt`: which writing of the spec it was given, and why the spec was stale
then. `REFUSED` in `call.md` says how many edits the tool did not allow, and why. Calls run side by side, so a reply made from a writing that another call has since
replaced is set aside.

### ledger.md

Append-only, one line per event:

```
<time> | <role or owner> | <model or person> | <inputs> | <outputs> | <seconds> | <result>
```

Owner actions are logged too: when a batch was shown and when it was answered. That
gives attended time, which the pilot could not measure.

A point decided for the owner that they looked over and left as it is has a line of its
own, with the rule as it stood. Nothing is written on the point, and it is put on their
list to check again once its rule changes:

```
<time> | owner | <person> | P0009 |  | 0 | left as the overseer decided it: One unit.
```

The role that proposed a detail is named in place of the overseer. On an answer the
stand-in gave, leaving it as it is confirms it, and the line reads `left as the stand-in
answered it`.

A version the owner chose by hand, and a piece they had built again, have a line each,
with the piece in the place of the inputs: `chose walls/v1 by hand`, and `to be built
again: <their words>`.

### run.md and run.log

`run.md` is written by a persistent run, and is there only while it goes. A run that was
cut off leaves it behind: a reader checks that the process is still there.

```
RUN: going since <time>, until <a time, a build is kept, or it is stopped>
PROCESS: <its number>
STATE: working | resting since <time>
WHY: <why it rests>
WAITING ON: <a tool that cannot be called, a call in another console, or what is held up until the owner answers>
BESIDES: <what is the owner's to look at and holds nothing up>
GAVE UP: <role> <target> [<model>] | <why its last try came to nothing>
```

`run.log` is added to by each persistent run.

### tries.md

`COUNTED FROM: <time>`, `AFTER CALL: <number>` and `BECAUSE: <why>`. A call that came to
nothing twice is not started again by itself. Tries up to the call of that number are not
counted. It is written when a person asks for everything that gave up to be tried again,
and when the work goes to a branch of its own.

### board.md

Generated from the other files and never edited by hand. It leads with the build to
try: the assembled version that was kept or accepted last. Then it lists interrupts, the
issues that wait for the owner, the issues being weighed, fixed and kept for later,
points waiting on each role, held flags, requests waiting on the maintainer, and pieces
by state. A request has one line here, with where it applies; its items are in
`requests.md`. The Project's coordinator reads it. The scheduler's dashboard displays it.

## How a change spreads

| What changed | Search for | Then |
|---|---|---|
| An answer | `RESTS ON: <point id>` | Mark those specs stale; they are rebuilt |
| An answer to a point raised on a piece by its builder, its binder or its comparer | `RAISED BY: <role> on <piece>` | Mark that piece's spec stale. No RESTS ON line names such a point, since the spec was written first. Its rule is given to the piece's builders from the time it is raised. A point the decomposer raised is named in the specs it wrote, and reaches those |
| An answer to a point raised with `INTERRUPT: yes` | `RAISED BY: decomposer on <piece>` | Mark the spec above that piece stale as well. What a piece beside it offers must change, and only the spec above can write that piece's spec again |
| An answer to a point the examiner raised | `RAISED BY: examiner on <application>` | Mark the application's spec stale, also when the answer is what was proposed: what was examined does not do it yet |
| A point settled as proposed, on a piece whose comparison put nothing forward | `RAISED BY: comparer on <piece>` | Mark that piece's spec stale: it waited for this |
| A spec with pieces of its own, written again by the reading of the spec above it | The specs a reading wrote besides its own | Mark it stale in turn, so the change is carried down one level at a time |
| An answer to a point raised on the frame | `RAISED BY: framer` | The frame is written again |
| What the owner says about the whole application | `description.md` | The frame is written again from it, points that no longer arise are dropped, and what was understood is read back |
| A point dropped, or brought back | `RESTS ON: <point id>` | Mark those specs stale; they are rebuilt |
| What a system offers | `USES: piece <path>` | Mark stale; raise a point with `INTERRUPT: yes`. After the same piece has sent a spec back three times the spec is left as it is and Espalier holds a guess that it still fits; overturning the guess writes it again |
| A rule, under a piece that is built and chosen | `WAITING CHANGE` on its spec | The change waits there. When the work in hand is done, or as soon as the piece is set aside for another reason, the spec is read again once for every change that waited. A piece that is not chosen is read again at once |
| A fault the examiner names | `FAULT` in its reply | An issue, `found`. Nothing is built again until triage has weighed it |
| An issue weighed blocking or serious, with a piece and a fix | `ON` in the issue | A piece with no parts: its versions are set aside and its builder is given the issue. A piece with parts: its spec is read again with the issue in hand. Issues kept for later on the same pieces go with it |
| An issue triage says is the rule's fault | `NEW RULE` in its reply | A rule a role decided is changed, and what rests on it is read again. A rule the owner stated or answered is left, and the issue waits for them |
| A fault a comparer pins on a piece below the one it compared | `FAULT IN` in its reply | That piece's versions are set aside and it is built again with the evidence, twice at most |
| A fault a builder reports in a piece it uses | `FAULT IN` in its reply | The comparer builds and runs the chosen version of that piece, with the report. The version stays chosen meanwhile |
| A merged request | `WAITING: <piece>` in the request, `WAITS ON: <request>` in an issue | Release the pieces that were waiting. An issue kept for later that waited on it is taken up again like the rest |
| A declined request | `WAITS ON: <request>` in an issue | An issue kept for later that waited on it waits for the owner |
| The platform, to a new commit | The FILES lines in the pack's `parts.md` | Read again the parts whose files changed |
| The same, once those parts are read | The platform's files named in each `binding.md` | A piece whose binding names a changed file is bound again by the binder, which is told which files; what was built from it is built again. Any other binding is marked good for the new commit |
| A point raised on the outfit | `RAISED BY: outfitter` | The outfit is written again. If it no longer names something it named, everything built is built again |
| Another version chosen | `CHOSEN` against `IN SRC` on each spec | Once no running call can reach the piece, its code is copied into its `src` folder, its references to numbered versions are pointed at `src` folders, the versions not chosen are set aside, and the folders its versions were built in are removed. The system that holds it is tried again. Each piece in another system whose `USES: piece` names it, or an assembly it is part of, has an issue `found`, unless the version's `CALLERS SEE` is `NOTHING`. Nothing is built again |
| Something chosen since the published build | `MADE OF` on the application's chosen version | Nothing, until a run with `--publish`: then that version is set aside and the application is assembled again, in place |
| Code that a piece gathers, or that such code is built from | `MADE OF` on the gathering piece's chosen version | The board says how many pieces it is behind. Before the application is next assembled, the gathering piece is set aside, built again and its system tried |
| A build of the application kept, in a folder in git | No `COMMIT` on its record | The state, each `src` folder and `code/.gitignore` are committed, and the commit is written on the record |

A stale spec is read again by the decomposer, after any stale spec above it, which is
shown what changed: for each piece the spec uses, what that piece offered when the spec
was last written or read, and what it offers now. A spec that goes stale for one more
reason while it is being read is read again for that reason. If nothing in the spec depends on the change, the spec is left
standing: it is not written again, it keeps its binding, and no spec that uses it is
touched. What was built from it is built again. Only a spec that is written again with a
different OFFERS line makes the specs that use it stale in turn.

## What is deliberately not here

- No pass or fail file per task. Evidence comes from comparing versions and from running
  the assembled application.
- No state that only a conversation knows.

## Choices made in this layout

Correct these by number. The changes made since are numbered on from these, in
`archive/layout-changes.md`.

1. Labeled lines in markdown, not JSON or YAML. The tested roles already write this
   form, and the local models produced it reliably.
2. An application keeps its state and its code together, in its own folder. Espalier
   is a separate folder that holds the method and the program. It is cloned
   once, any number of applications point at it, and no run writes to it.
3. Ids are `P` for points, `F` for flags, `R` for requests, `E` for evidence and `I` for
   issues. Pieces
   are named by path. A role writes a new one as `NEW-1`, `NEW-2`, and Espalier gives it
   its id. A flag and a point that were given the same number are two things, and each
   gets an id of its own kind.
4. STATE is stored in each spec and point, not worked out from other files.
5. `board.md` is generated.
6. The tree has no depth limit. A branch ends at the stop rule: a plan that is a short
   table of platform calls.
7. Owner actions are logged in the ledger.
