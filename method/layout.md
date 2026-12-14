# State layout

Version 4, 2026-12-14. Changed four times already: to fit the orchestration, to move
each application's state out of Espalier and into the application, to have the platform
cataloged part by part, and to let the owner change course. The changes are listed at
the end.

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
| builder | Builds one version of one mini-spec |
| comparer | Compares versions of a piece and sorts the differences |
| repair | Makes a requested change in the platform, at its source |

## A pack

A folder outside Espalier, named by the `PACK` line of each application that uses
it. It can live in the platform's own repository or in one of its own.

| File | Holds |
|---|---|
| `pack.md` | Labeled lines: `PACK`, `PLATFORM` (the library's folder), `MAINTAINER`, `RULES` (the library's own file on how to work in it), `BUILD`. Then notes: anything else a role should know |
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
oversee.md      only while the questions wait to be looked over together: who asked
roles.md        who holds each seat for this application
survey.md       what the platform already provides for each need
tree/           the spec tree
points/         open points, briefs, and answers with their history
flags/          guesses made instead of waiting
requests/       change requests to the platform
evidence/       comparisons, round trips and runs
calls/          the record of every role call: task, reply, logs, result, scratch
ledger.md       one line per role call and per owner action
board.md        generated: what is waiting on whom
espalier.cmd     the application's way in to Espalier on this machine
espalier.sh      the same, for a Bash shell
.gitignore      keeps each call's scratch, the tools' logs and the two files above out of git
```

Everything else here is meant to be committed with the code, so a decision and the
code built on it are in the same history.

### app.md

```
APP: graphapp
PACK: ../packs/pcgtools
CODE: code
```

PACK and CODE are folders. A path that is not absolute starts at the application's
folder. Each piece gets a folder under CODE, and each version of a piece a folder
inside that (`code/render/layout/v1`).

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
of three things:

```
1. STATED: "<the owner's words>"
2. PROPOSED (P0003): <the framer's statement>      with its least obvious consequence
3. ANSWERED (P0003): <the rule in force>           once the owner has answered that point
```

A PROPOSED statement the owner could want otherwise names the point that asks them. It
is built on until they answer. When the rule changes on a point raised on the frame, the
framer writes the frame again, and until it has, `frame-stale.md` lists those points.
It also holds, as a line that starts `OWNER SAID:`, anything the owner has said about
the whole application since the frame was written.

### roles.md

Who holds each seat here. A seat is a role, or an audience that points are sent to. A
holder is a model named in Espalier's `machine.md`, or a person.

```
owner: Roger
platform-maintainer: Roger
question-writer: claude-opus, codex
pushback: claude-sonnet, codex, qwen3.6-27b
collision: claude-sonnet, codex
builder: claude-sonnet, codex
builder small: qwen3.6-27b
small plan: 5
overseer: claude-opus
repair: claude-opus
hold: repair
database-designer: claude-opus
```

- Versions of one spec go to the builder seat's models in turn, so two versions come
  from two models. A leaf whose plan has `small plan` steps or fewer goes to the
  `builder small` seat first.
- A point marked `FOR: <seat>` waits for the people in that seat and is built on
  meanwhile. If the seat holds only models, the point is settled without anyone, by the
  briefs and a pushback. A seat that is not listed falls to the owner.
- A role listed after `hold:` is never started by an orchestration. Someone starts it.
- Where `overseer` is not listed, the framer seat's first model looks the questions over.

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
```

`spec.md`:

```
PIECE: <system>/<piece>
STATE: draft | bound | building | compared | chosen | stale
PURPOSE: <one sentence: why the application needs this>
OFFERS: <what other pieces may rely on, in words>
USES: piece <path> : <what it relies on from that piece>
USES: platform <member> : <for what>
RESTS ON: <point id> : <the rule it relies on>
LEAVES OPEN: <what versions are free to differ in>
SETS: <number> versions : <why>
CHOSEN: <version path>                   kept by Espalier
EVIDENCE: <evidence id>                  kept by Espalier
PLAN:
| step | call |
|---|---|
```

STATE, CHOSEN and EVIDENCE are kept by Espalier. A role leaves them out.

- A piece stops splitting when its PLAN is a short table of platform calls. That is a
  leaf, and a leaf is a mini-spec.
- A parent's `USES: piece` lines name its children, so assembling is the parent's job.
- `binding.md` has one entry per `USES: platform` line: bound as written, rebound to
  another member, reshaped, asked (a point id), adapter (a piece path), or requested (a
  request id). It records what was tried, in that order.

`version.md`:

```
VERSION: <system>/<piece>/v1
BUILT BY: <model>
CODE: <where this version's code is: a repository and branch, or a folder>
USED: <platform members it called>
NOT USED: <members the spec names that it did not call, and why>
ASSUMES: <point id>=<answer taken>      one line per guess or per answer built
FLAGS: <flag ids>
RAN: <what was built and run, and the result>
SUPERSEDED: <why>                       only once its spec has been written again
```

A version is never deleted. When its spec changes, it is marked superseded and new
versions take the next numbers.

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
STATE: open | answered | dropped | closed
```

- A point is of `shape` when its answer changes what the application is for, who uses
  it, what goes in or comes out, or what its main parts are. Only those are put to a
  person. Everything else is a `detail`. A detail that carries a proposal is not asked:
  its route is `decided`, the proposal is built on, and the point is listed for its
  owner, who overturns it by answering it. A point with no LEVEL line is asked.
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
BY: <version path>
ASSUMED: <what was assumed>
POINT: <the point opened for it>
STATE: held | confirmed | overturned | superseded
```

Held flags are shown to the owner with the assembled application.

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
WAITING: <piece paths that wait on it>
STATE: open | sent | merged | declined
```

A defect always becomes a request. It is never worked around in the application.

Reading an examples part can leave two more requests: one of KIND missing, for logic an
application would need that only a sample holds, and one of KIND defect, for what a
sample builds again although a library provides it. Neither holds a piece.

A request of KIND documents lists the places where a document and the source disagree,
one line each, with which of the two is believed wrong. Guides written for agents count
as documents. The cataloger writes one such request per part and the surveyor one per
survey. It holds no piece, so its WAITING line is NONE. Where repair finds that the
source is what is wrong, it leaves the source alone and adds a `SOURCE WRONG` line.

### evidence/

One folder per comparison, round trip or run. `evidence.md` says what was run, on which
versions and inputs, and lists the differences sorted three ways: a bug, a measured
trade-off, or a point for someone to settle. Raw output sits beside it. Specs and
points cite evidence by id.

### calls/

One folder per role call, numbered in order: `0007-builder-tree-render-layout-codex/`.
It holds `call.md` (role, target, model, result, seconds, and for a cataloger the
platform commit it began at), the role text and the task given, the reply, the files the role left, the tool's own log, and the role's working
folder unless it worked in the code folder.

### ledger.md

Append-only, one line per event:

```
<time> | <role or owner> | <model or person> | <inputs> | <outputs> | <seconds> | <result>
```

Owner actions are logged too: when a batch was shown and when it was answered. That
gives attended time, which the pilot could not measure.

### board.md

Generated from the other files and never edited by hand. It lists interrupts, points
waiting on each role, held flags, requests waiting on the maintainer, and pieces by
state. The Project's coordinator reads it. The scheduler's dashboard displays it.

## How a change spreads

| What changed | Search for | Then |
|---|---|---|
| An answer | `RESTS ON: <point id>` | Mark those specs stale; they are rebuilt |
| An answer to a point raised on the frame | `RAISED BY: framer` | The frame is written again |
| What the owner says about the whole application | `description.md` | The frame is written again from it, points that no longer arise are dropped, and what was understood is read back |
| A point dropped, or brought back | `RESTS ON: <point id>` | Mark those specs stale; they are rebuilt |
| What a system offers | `USES: piece <path>` | Mark stale; raise a point with `INTERRUPT: yes` |
| A platform member, or a merged request | `USES: platform <member>` | Mark stale, or release the pieces that were waiting |
| The platform, to a new commit | The FILES lines in the pack's `parts.md` | Read again the parts whose files changed |

## What is deliberately not here

- No pass or fail file per task. Evidence comes from comparing versions and from running
  the assembled application.
- No state that only a conversation knows.

## Choices made in this layout

Correct these by number.

1. Labeled lines in markdown, not JSON or YAML. The tested roles already write this
   form, and the local models produced it reliably.
2. An application keeps its state and its code together, in its own folder. Espalier
   is a separate folder that holds the method and the program. It is cloned
   once, any number of applications point at it, and no run writes to it.
3. Ids are `P` for points, `F` for flags, `R` for requests and `E` for evidence. Pieces
   are named by path.
4. STATE is stored in each spec and point, not worked out from other files.
5. `board.md` is generated.
6. The tree has no depth limit. A branch ends at the stop rule: a plan that is a short
   table of platform calls.
7. Owner actions are logged in the ledger.

## Changed from version 0

8. `app.md` and `description.md` are new. `app.md` is where an application says where
   its code goes.
9. The application has a spec of its own at the root of the tree, so assembling the
   systems is a build like any other.
10. Roles read the state and do not write into it. They leave their files where they
    work, and Espalier moves them into place, sets every STATE, and gives
    every id.
11. `roles.md` has a fixed form, with seats for audiences, a `builder small` seat, and a
    `hold` line.
12. A point carries its route and the rule in force. An answer carries a status.
13. Every role call leaves a folder under `calls/`.
14. `machine.md`, `run/` and `project/` are new at the top level.

## Changed from version 1

15. State moved out of Espalier and into each application, under `.espalier/`.
    Version 1 kept every application's state in `apps/` inside Espalier, so a run
    left Espalier changed.
16. Packs moved out of Espalier too, because the surveyor writes to them.
17. A command no longer names the application. It is the folder the command is run in.

## Changed from version 2

18. A pack lists the platform's parts, and its purpose index and vocabulary have one
    section per part. A new role, the cataloger, fills them before any application is
    framed. In version 2 the pack held only what some application's survey had found.
19. A role hands in a section or lines for the pack, and Espalier puts them in place, as
    it does for the state. Version 2 had the surveyor write each file again whole.
20. A part records the platform commit it was read at.
21. A request has a third kind, documents.
22. A part has a kind, library or examples. Added after the first run on a real platform
    read twelve parts of samples member by member, as if an application could call them.
23. A frame statement names the point that asks the owner about it, and a point can carry
    what is built on until it is answered. Added after the first framer run proposed 23
    statements and raised 2 points, so that nothing asked the owner about the other 21.
24. The frame is written again when an answer changes a point raised on it.
25. A collision is a point of its own. Before, each collision put a line on every point
    it named and opened them all again: the first run on real answers left 32 such
    lines across 10 points.
26. Only an objection sends an answer back. Before, one question from any pushback
    model did, and 7 of the first 10 real answers were sent back.
27. An answer can leave the choice open, and then what was proposed stands.
28. Every collision found is a point of its own, unless it repeats a raised question
    word for word. Before, a second finding between the same points became an `ALSO`
    line on the first. The first check under that rule made five findings: two were
    folded into another's point, and lost their case and choices. Points raised then
    may still carry `ALSO` lines, and the answering page shows them.
29. An answer can carry replies. Added after the first use of the answering page, which
    put an earlier answer back in its box: four of five were sent again unchanged, and
    what the models had asked about them went unanswered.

## Changed from version 3

After the second day of the first real run. Ten questions had become 33: 16 came from
collision checks and 7 from rewrites of the frame. The frame had grown to 10,949 words
from a description of about 80. Of 25 objections, 22 were to what a read-back had
added and not to the answer, and 10 of the owner's 24 replies were one word of
agreement. Four points went five or six rounds. When the owner wrote, in answer to one
point, that it had gone on too long and what they wanted instead, it was read as
leaving that point's choice open, and the rest was lost.

30. The description grows. What the owner says later about the whole application is
    added to it, and the frame is written again from it.
31. A point can be dropped, and brought back.
32. A point has a level. A detail is decided at what was proposed, and listed. It is
    not asked.
33. The frame has a length to aim for.
34. An objection says what it is against. One against the read-back goes to the answer
    writer and not to the person.
35. A person is asked once about an answer. After their reply, what the models still
    ask or object to is a doubt, listed beside the rule.
36. A question from a pushback model carries lettered choices, and a collision carries
    the choice its finder takes.
37. `oversee.md`, while the questions wait to be looked over together, and an
    `overseer` seat. In the first full run the collision check and a rewriting of the
    frame started in the same second and raised the same question twice, twice over.
38. A point the overseer decides carries `DECIDED`, and may have an owner's answer. A
    wider question carries `REPLACES`. A second kind of `READS BACK` point.
39. `SET ASIDE`, for what the owner answered before a change of course and the new
    frame does not rest on. After the first real change of course 15 earlier answers
    were still rules. The new frame named 6 of them. They held about 1,200 words of
    rules beside a frame of 685, and 8 of the next 10 collision questions arose from
    at least one of them.
