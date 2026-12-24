# Orchestration

Version 3, 2026-12-14. The program has been run end to end with scripted replies in
place of models, and its calls to Claude Code, Codex, the Antigravity CLI and Ollama
have been run against stand-ins. Five roles have run on models under the program, on
one platform: the cataloger, the framer, the answer writer, pushback and collision.
Version 3 follows
the first full run of questions: only what changes the shape of the application is
asked, the owner can change course, and the models settle what is between them. It has
not been run on a model.

## What it is

Orchestration is deciding which role runs next and on what, and turning its reply into
state. All of that follows from the state files, so a program does it: `espalier`, in
`run/`. A conversation does not. The program is run in the application's folder, works
on the state in its `.espalier/`, and writes nothing to Espalier's own folder. Two
things drive it:

- **The scheduler**, `espalier run`. It starts every role call itself, each as its own
  process, through Claude Code, Codex, the Antigravity CLI or Ollama.
- **A Claude Project.** Its threads do the role work, and call the same program to learn
  what is ready and to hand in replies.

Both share three things: the rules for what is ready, the way a role call is put
together, and one writer of state.

## A role call

Every call has a folder under `calls/`, and everything passes through files in it.

1. **The task.** `espalier begin <role> <target>` makes the folder and writes
   `role.md` (`common.md` and the role's file) and `task.md`. The task names the files
   to read, by path, with a line on what each is. The first is always the method's
   `layout.md`, so a role does not go looking for the form of what it writes. The role opens them itself and may
   read anything else in the state and the pack. Only short things worked out for this
   call are written into the task: the rules in force, and what to write.
2. **The work.** The role writes its files under `_out/` in its working folder, at the
   paths its role names. It never writes into the state, and never chooses an id: it
   writes `NEW-1` where an id would go. Its reply is only its labeled lines.
3. **The state.** `espalier apply --call <folder>` gives the real ids, moves each
   file the role is allowed to write into place, sets every STATE line, and adds a line
   to the ledger. A file the role may not write stays in the call folder, unused.

The scheduler does all three for each call. A Project's thread runs the two commands,
and a subagent does step 2.

A model with no file tools cannot work this way. Its task holds the files in full, and
its reply holds the files it writes, as blocks. The three roles that read one point and
reply with a few lines (pushback, collision, answer-writer) are always run like that.

A call ends one of six ways:

| Result | Means | What happens |
|---|---|---|
| ok | The state the role should produce is there | The next thing becomes ready |
| unusable | The reply lacked what the role must produce, or the call broke off after it was started, such as on a file it left that could not be read | Tried once more. After two, it stops and the board says how to try again |
| unfinished | The time limit ran out | The same |
| did not fit | The message is longer than a local model's context | Not tried again on that model. A build goes to the next model in the seat. Any other call is dropped, and the board says so |
| failed | The tool could not run at all: signed out, over its limit, not found | Not counted against the call. The scheduler stops using that tool for the rest of the run and says why |
| stopped | The run that launched the call ended before the call did: the page or the console was closed | Not counted against the call. It is ready again at the next run. A run that starts marks what an earlier one left as running |

## What is ready

Read from the state alone, every time. Nothing is remembered between runs.

| When the state shows | This runs | And leaves |
|---|---|---|
| A pack with no list of the platform's parts | cataloger on `pack` | `parts.md`, and a draft of what `pack.md` lacks |
| A part that has not been read | cataloger on that part | Its section of the purpose index and the vocabulary; one request for the documents that disagree with the source |
| The platform at a new commit, and a file of a part changed | cataloger on that part, as a refresh | Its section, written again |
| The platform at a new commit, and a changed file that belongs to no part | cataloger on `pack`, as a refresh | The list of parts, made again if it no longer holds |
| `description.md` written, no `frame.md` | framer | The frame, in about 600 words, and a point for each proposal the owner could want otherwise. A point of shape is asked. A detail is decided at what was proposed |
| The owner said something about the whole application, and no answer is still being read back | framer, to write the frame again from the description, before any collision check | The frame; the points that no longer arise, dropped; the earlier points the new frame does not rest on, set aside; and a point that reads back to the owner what their words were taken to mean |
| A point raised on the frame, or between answers, has a new rule, no answer is still being read back, and the collision check has read every answer so far | framer, to write the frame again | The frame with the answer in it, and any point the answer opens |
| A frame that is not waiting to be written again, no `survey.md`, and no part still to be read | surveyor | The survey; lines added to the pack's purpose index and vocabulary; one request for the documents that disagree with the source |
| A frame that is not waiting to be written again, a survey, and no `architecture.md`, on an application not yet broken down | architect, on the architect seat's first model or else the decomposer's | The architecture: the targets and the architecture of each, what is outside, the parts that run separately, the layers and systems, and a trace of each walk-through. A point for the targets, for the owner, and one for the architecture of each, for the `tech-lead` seat. `architecture.html` beside it |
| A point raised on the architecture has a new rule | architect, to write the architecture again | The architecture with the answer in it |
| An architecture, and no `outfit.md` | outfitter, on the outfitter seat's first model or else the framer's | The outfit: what the application is built with, starting from what the pack says and from the targets the architecture names, with the survey in hand, and a point for each choice, for the `tech-lead` seat |
| An outfit written before there was a survey, and now a survey | outfitter, with the survey | The outfit again, saying which needs the survey marks missing are met from outside the platform |
| A point raised on the outfit has a new rule | outfitter, to write the outfit again | The outfit with the answer in it. If it no longer names something it named, every piece that was built goes back to `bound` |
| A frame, a survey, an architecture, and an outfit written with the survey in hand, no tree | decomposer, first level | The application's spec and one per system, all `draft` |
| A `draft` node with no plan and no pieces | decomposer on that node | Its pieces, or its plan |
| A `draft` node that names platform members | binder | `binding.md`; the node is `bound`, and its spec records the platform's commit |
| The platform at a new commit, every part read again, and a binding that names a file that changed | no call | The node is `draft` again and its versions superseded. The binder is next, and is given the binding as it was made and the files that changed |
| A `draft` node that names none | no call | `bound` |
| A `bound` node, its pieces all `chosen`, every system below it settled, with fewer versions than SETS asks, and an outfit that is not waiting to be written again. Once a build of the application has been kept, not the application, except in a run with `--publish` | builder, one call per missing version. A piece whose code is in its `src` folder, and whose spec was not written again since, asks for one, which changes `src` in place, and not while a call that can reach the piece runs. It is given the version it replaces, where there is one, every issue being fixed in the piece, and the `src` folder of each piece it uses | The code, and `version.md`; the node is `building` |
| Every version in, and more than one | comparer | Evidence. Its first FORWARD version is `chosen`. A fault it pins on a piece below sends that piece back to its builders, twice at most, and this one is built again after it. Where nothing goes forward and it asked nobody, its versions are set aside and it is built again with the evidence, twice at most |
| Every version in, and only one, which its builder ran | no call | That version is `chosen` |
| Every version in, and only one, which its builder did not run: a model without tools, or a RAN line that begins NOT RUN or is empty | comparer | It builds and runs the version, which is chosen only if it is sent forward |
| A `chosen` node, and a builder of a piece that uses it has reported a fault in the chosen version | comparer, with the report | Evidence on whether the report holds. The version stays chosen meanwhile, and is not looked at again for a later report if it stood |
| A `stale` node, with no stale node above it | decomposer, to read it again | `draft`, or left standing; what was built from it is superseded. A piece of its own that it wrote again, and that has pieces, is `stale` in turn |
| A system `chosen` that has not been tried on its own, or whose own spec was written again since, or in which an issue was sent to be fixed | examiner, on that system | Evidence of what was tried of the promises the system has a part in. `TRIED` on its spec. Each fault is an issue, `found`. An issue that was sent to be fixed there is `gone` unless the examiner says it is still so |
| The application `chosen`, and that version not yet tried | examiner, on the examiner seat's first model or else the comparer's | Evidence of what was tried of the frame, and `EXAMINED`. Each fault is an issue, `found`, and the issues it was shown are still so or gone. What it measured of an aim, and what it saw where a degree is left open, is kept on the version's record. An aim that was missed is an issue too, with `AIM` |
| An issue that is `found` | triage, once for all that are, on the triage seat's first model or else the framer's | A weight for each. Blocking or serious, with a piece and a fix: `fix`, and the piece is built again or its spec read again. Minor or nice to have: `later`. The same as an open one: `merged`. No issue: `dropped`. The rule's fault: the rule is changed, or the issue waits for the owner where the rule is theirs. Anything else: `asked` |
| The application `chosen` and examined, and no issue `found`, `fix` or `asked` | no call | That assembled version is kept. The run says so and goes on |
| A `chosen` piece whose chosen code is not in its `src` folder, no running call that can reach it, and a `BUILD OUTPUT` line in `pack.md` | no call | The code is copied in, and its references to numbered versions are pointed at `src` folders. The versions not chosen are set aside, and the folders the piece's versions were built in are removed. Where another version was there: the system that holds the piece is to be tried again, and each piece in another system that uses it, or uses a piece it is part of, has an issue, `found`, unless its builder said a piece that uses it sees `NOTHING` |
| A kept build of the application with no `COMMIT` line, in a folder in git, and a `BUILD OUTPUT` line | no call | `code/.gitignore` is written where there is none: the folders `BUILD OUTPUT` names, `examine/` and `compare/`. The state, each `src` folder and `code/.gitignore` are committed, and the commit is written on the build's record |
| Nothing ready and nothing running, in a full run | no call | The changes that waited on built pieces are taken, all together. Where there are none, every issue kept for later in the system that holds the most serious one is sent to be fixed, and with them those of the next systems, each whole, up to 10 issues in all, but for one that waits on an open request to the platform. Where there are none either, in a run with `--publish`, and something was chosen since the published build: that build is set aside, and the application is assembled again, in place |
| An open request that names a file the platform has changed since | follow-up, on the follow-up seat's first model or else the cataloger's | The items the platform now meets are taken off the request, which is closed when none is left |
| An open point with a brief missing | question-writer, once per model in the seat | A brief and its KIND |
| Every brief in | no call | The route: `settle` if the KINDs agree on defect or settled, or if only models hold the point's seat. Otherwise `ask` |
| Route `settle` | pushback, by a model that wrote no brief on it | ACCEPT or NOTICE: answered, and listed for its owner. CLARIFY or OBJECT: the route becomes `ask` |
| A point waiting for a person that the `ask` line in `roles.md` does not put to them, or that has waited longer than its `wait` line | stand-in, on the stand-in seat's first model or else the framer's | An answer as the owner would give it, with where it came from and how sure it is. It goes through the rows below as a person's answer does |
| The stand-in's answer, sent back | stand-in, once more, with the objections | Its reply. Where a model still objects after it, or the stand-in was unsure, the point is put to the owner as well, unless `ask: nothing`. The answer is built on meanwhile |
| An issue that is `asked`, that the `ask` line does not put to the owner or that has waited longer than the `wait` line | stand-in | `fix`, `later` or `drop`, done as when the owner says it, or a new wording of a rule the owner did not give. What it may not decide is put to the owner |
| A piece no version of which went forward after it was built again twice, by the same two lines | stand-in | One of its versions, chosen as if by hand, or the piece built again, once, with what to do differently |
| Ten or more decided details and guesses the stand-in has not looked over, or any where nothing else is ready or running, and something on the owner's record | stand-in, one look at a time | Each one that goes against the record is overturned: a detail gets the stand-in's answer, and the piece a guess was made in has its spec read again. The rest are marked as looked over |
| A person's answer, just typed | answer-writer | The rule as read, what was added, and whether the person left the choice open. What the answer said about more than its point goes into the description |
| That answer, read back | pushback, by every model in the seat, on the rule as read | A verdict from each, and for an objection, whether it is against the answer or against the read-back |
| Every verdict in, and an objection to the read-back only | answer-writer, once more | The read-back, written again. The models that objected judge it again |
| Every verdict in, otherwise | no call | `sent back` if a model objected to the answer and the person has not replied about it yet. Otherwise `read back`, and built on: a question is shown beside it, and what the person is not asked is listed as a doubt |
| An answer that left the choice open | no call | What was proposed stands, and the point is answered |
| Rules in force that no collision check has read, when there are two or more and no answer is still being read back | collision, by the seat's models one after another | A point for each collision, with its case, its choices and the one its finder takes. One of shape is asked. A detail is decided at that choice. The answers it arises between stay in force |
| The owner asked for the questions to be looked over, and no answer is being read back, no collision check is still to run and the frame is not waiting to be written again | overseer, on the overseer seat's first model or else the framer's | Each open question dropped as the same as another, decided at what an answer already settles, decided as a detail, dropped as no longer arising, or kept; a wider question in place of several; and a point that reads back to the owner what was done |
| An open request | repair, unless `hold: repair` | The request is `sent` |

Models come from the seats in `roles.md`. Versions of one spec go to the builder seat's
models in turn. A leaf with a short plan goes to the `builder small` seat first. A
model whose tool cannot be called just now, because it is over its limit, signed out or
missing, holds nothing up: a version whose turn was its own goes to the next model in
the seat, and a brief or a pushback that only it could give is not waited for. The tool
is tried again after 30 minutes, in the same run. The
platform's parts are shared out among the cataloger seat's models, so they are read
side by side on more than one tool. An application with no cataloger seat uses its
surveyor's.

The cataloger needs no frame. It starts with the first run, beside the framer, and
before a description is written if `run` is started that early. Its commands treat
the pack as a part of the work of its own: `run --under pack`.

`espalier call cataloger pack --variant list` has the parts listed again when the
platform has not changed, for instance after the role's text has. A part that comes
back with the same name, kind and files is not read again.

## What waits, and what never does

Nothing waits on a person. A point with no answer is built on at what was proposed when
it was raised, or else at the first writer's rule. An answer is built on as soon as it
has been read back and no pushback sent it back. Confirming it comes after, and
overturning it later costs a rebuild.

A person is asked little, and once. Only a point of shape is put to them: one whose
answer changes what the application is for, who uses it, what goes in or comes out, or
its main parts. A detail is decided and listed, and they can overturn it. About an
answer they are asked one round of questions. After their reply it is read back a last
time and stands, with what the models still doubt listed beside it. What two models
disagree on about a read-back is settled between those models.

Questions are raised one at a time, by roles that do not see each other's, so the same
thing can be asked twice and a question can ask what an answer has already settled.
Two things work against that. The collision check and the rewriting of the frame run
one after the other, never side by side, and each is shown the questions that are open.
And the owner can have every question looked over together, with the button on the
answering page or `espalier oversee`: the overseer reads every answer and every open
question at once and leaves the owner the few that only they can settle. What it did is
read back to them, and they can say it is wrong.

The owner can change course at any time, by saying so in their own words: in the box
on the answering page, with `espalier say`, or in the middle of an answer. The words
go into the description, the frame is written again from it, the points that no
longer arise are dropped, and what was understood is read back to them. What they
answered before was answered about the application as it was then. It stays a rule
only where the new frame rests on it. The rest is set aside: kept, listed for them,
brought back by a click, and used to settle the same question if it comes up again.

A point raised on the frame can be answered before its briefs are written. The board
shows the framer's own question and choices as soon as the framer has finished, and the
two briefs add to it when they come.

Some things do wait, and none of them on an answer:

- The survey waits until the platform's parts have been read, because it starts from
  what they found. With `hold: cataloger` in `roles.md` nothing of the platform is read
  unless someone starts it, and the survey does not wait.
- An assembly waits for its parts to be built.
- A piece waits until every system below it has been tried on its own and what was
  found there has been weighed. The application's own assembly waits for every system.
  A trial or a weighing that cannot run, because its model has no tools, its tool is
  down or it has failed twice, is not waited for.
- A rule that changes under a piece that is built and chosen waits on that piece's
  spec until the work in hand is done. The person who changed it is not waiting: the
  rule is in force at once, and every piece built from then on is given it.
- An issue kept for later waits until nothing more pressing is left. One that waits on
  a request to the platform waits until the request is decided.
- A piece named on a request's WAITING line waits for the maintainer to say `merged`
  or `declined`. Its siblings go on.
- A system is not broken down while a walk-through in the frame that its trace in
  the architecture passes through waits for a person unanswered. The other systems are.
- A role on the `hold` line waits for someone to start it. Repair is held by default,
  because it changes the platform.

## How a change spreads

| What changed | What becomes stale |
|---|---|
| An answer, once read back | Every spec with `RESTS ON` that point. On a piece that is built and chosen the change waits, and is taken with the others when the work in hand is done |
| An answer to a point raised on the frame | The frame as well. The framer writes it again |
| What the owner says about the whole application | The frame, which is written again from the description |
| A point dropped, or brought back | Every spec with `RESTS ON` that point |
| What a piece OFFERS, when its spec is written again | Every spec that `USES` that piece |
| A spec written again | Any different spec for the same piece. The next build of the piece compares several versions |
| A piece that is no longer `chosen` | Every assembly above it whose versions refer to numbered versions: they are superseded, and it is built again when its parts are chosen. One that refers to `src` folders uses what is there, and the application waits to be published |
| A piece's chosen code, where another piece `GATHERS` it | No spec and no issue. The gathering piece is built again once, before the application is next assembled |
| A piece's chosen code, put in its `src` folder | No spec. The system that holds it is tried again. A piece in another system that uses it has an issue to weigh, unless its builder said it sees nothing different |
| A request, merged or declined | Nothing. The pieces that waited are released |
| A guess, overturned | The piece that made it, in the same way |
| An issue sent to be fixed | The pieces it names. One with no parts is built again by a builder that is given the issue. One with parts has its spec read again with the issue in hand |
| The platform, at a new commit | No spec. The parts whose files changed are read again, and the pack is brought up to date. Then each piece whose `binding.md` names a file that changed is bound again, and built again |
| An answer to a point raised on the outfit | The outfit. If it no longer names something it named, everything that was built |

A stale spec is written again by the decomposer, then bound and built as if new. Its
old versions are kept and marked superseded. A spec that has been written again three
times is not made stale by a changed offer a fourth time. A held guess records that
instead, so two pieces cannot keep changing each other for ever.

## The two orchestrations

| | Scheduler | Claude Project |
|---|---|---|
| Decides what runs next | The program | The program: threads ask it |
| Does the role work | A process per call: Claude Code, Codex, the Antigravity CLI or Ollama | A subagent in a thread for a Claude model. The program's own call for any other model |
| Works in parallel | Up to the PARALLEL line in `machine.md` | One thread per system, several subagents in each |
| Talks to the owner | The answering page, `espalier ask`. Also `board.md`, and the `answer`, `reply`, `confirm`, `say` and `restore` commands | The project conversation; a desk thread runs those commands |
| Role calls load your Claude Code setup | Yes, unless `machine.md` turns safe mode on | Yes: a thread is a full session in the application's folder |
| Role calls load the application's `CLAUDE.md` | Yes | Yes |
| Role calls load the platform's skills and `CLAUDE.md` | Yes, when the call is given the platform's folder | No. A folder listed in settings gives a thread its files and nothing else |
| Runs when your computer is off | No | No. Its threads run on your computer, because Codex, Ollama and the state are there |
| Cost | One call per role, sized to the role | A full session per thread, plus the coordinator's turns |
| Has been run | With scripted replies | Not at all |

## Choices made here

Correct these by number.

1. A role writes its files where it works, and the program moves them into the state.
   The program alone gives ids, sets STATE lines and decides what a role may write.
2. A point with no answer is built on at what the role that raised it proposed. Where it
   proposed nothing, it is built on at the first question writer's rule, and the order of
   the question-writer seat decides which is first.
3. An owner's answer is built on once read back, before it is confirmed.
4. A rule the two writers agree on needs one pushback, from a model that wrote neither
   brief. An owner's answer gets a pushback from every model in the seat, after it has
   been read back, on the rule as read. Only an objection sends it back.
5. The collision check reads rules that are only being built on, not just answers.
6. Two tries, then the call stops and waits for someone to start it again.
7. When there is one version, it is chosen with no comparison. When there are several,
   the comparer's first FORWARD is chosen and nobody is asked.
8. Repair is held by default.
9. A Claude Code role call loads your setup, and the skills and `CLAUDE.md` of the
   platform. It still has no Serena: PCGTools starts Serena from its own folder, and a
   role call does not start there.
10. A tool run is kept off the platform and the state by an edit rule only. A shell
    command could still write there. Native Windows has no sandbox for Claude Code to
    use.
11. On a Project, every thread starts in the application's folder, except a repair.
12. Each role call works in a folder of its own inside the application,
    `.espalier/calls/<call>/work/`, which git ignores. A builder works in the version's
    folder under the code. Neither is in Espalier or in the platform.
13. The cataloger runs from whichever application is run first on a pack, and the record
    of its calls is kept in that application. A pack keeps no call records of its own.
14. One request about documents per part read and per survey, not one per disagreement.
    It is kept in the application that found it. A second application on the same pack
    can find the same disagreement again until the first request is merged.
15. When the platform changes, the pack is brought up to date and nothing else. A spec
    that uses a member that changed is not marked stale.
16. The survey waits for the catalog. `hold: cataloger` turns that off.
17. A pack's `pack.md` is drafted by a model where it is blank, and built on at once.
    The board shows the draft as unread until someone deletes its `DRAFTED BY` line.
18. Samples are listed for what they show and are never offered as members to call.
    Logic that only a sample holds becomes a request to move it into a library.
19. What a list of parts leaves undone is said in the call's result: names that are not
    paths, and how many tracked files it placed nowhere. Nothing is held up for it.
20. The framer raises a point for each proposal the owner could want otherwise. Its
    proposal stays the rule when the briefs come in, and gives way only to an answer.
21. A frame that is written again does not have the survey made again. The board says
    the frame is the newer of the two, and someone starts the surveyor.
22. Every task for a role with file tools names `method/layout.md`.
23. The collision check and the rewriting of the frame wait until every answer given so
    far has been read back, so that each runs once for a batch of answers.
24. The collision models run one after another, not side by side, so that the second
    is shown what the first raised.
25. One scheduler at a time in an application. The answering page runs the roles that
    deal with an answer while it is open, and a second `espalier run` is refused. A page
    opened while a run is going records only, and the run takes up what it records.
26. The answering page shows one point at a time and leads with what is asked of the
    person now. Once they have answered, that is what a model asked about the answer,
    with a box for each reply; the question and the read-back are beside it or folded
    away. No box is filled in beforehand.
27. A reply is kept with the answer it is about, and the two are read back together.
    The person can reply as soon as a model has asked, before the others are done.
28. Only a point of shape is asked. The role that raises a point says which it is, and
    a detail is decided at what that role proposed. The first real run asked
    everything: 10 questions became 33, and by the fourth round the owner could not
    follow them.
29. The owner can say something about the whole application at any time, and that
    outweighs the frame and the answers before it. Only then may the framer drop a
    point. Before, there was no way to change course short of a new application.
30. An objection to a read-back goes to the answer writer, once, and not to the
    person. 22 of the first 25 objections were of that kind.
31. A person is asked once about an answer. What the models still ask or object to
    after the reply is listed as a doubt and built on.
32. Answering the read-back of what the owner said takes no model: yes settles it, and
    anything else is taken as said again.
33. On the page, a choice is a box to tick and a strike is a button, so the two cannot
    be mistaken for each other. There is one box to type in.
34. The collision check and the rewriting of the frame run one after the other. In the
    first full run they started in the same second on the same answers, and raised two
    pairs of questions that asked the same thing. The collision check goes first,
    except when the owner has said something about the whole application: then the
    frame goes first, because it may drop the answers a check would read. Nothing waits
    for a check whose tool cannot run.
35. The overseer runs when the owner asks, not on its own. It may drop a question or
    decide one, including one the owner has answered and a model sent back. It does
    not ask the owner anything except by one wider question in place of several.
36. What the overseer did is read back as one point. Yes takes no model. Anything else
    starts a second look with the owner's words, which can undo the first. The words
    are not taken as said about the whole application: there is a box for that.
37. A rule the overseer changes makes the frame stale like any other change of rule,
    so a look can be followed by a rewriting of the frame.
38. While the frame is written again for what the owner said, or the questions are
    looked over, the page asks for no answers. The questions that wait are on hold:
    dimmed, folded away, and not led to. So is a read-back that the same work will
    replace. An answer given anyway is kept. In the first run of a change of course
    the page went on showing the open questions for the eight minutes it took.
39. A read-back that waits for the owner comes before a look over the questions. The
    page offers the look once it is answered.
40. On a change of course the default is turned round. Before, an earlier answer stayed
    a rule unless the framer dropped it. Now it is set aside unless the framer keeps
    it, by naming it in the new frame or on its KEEP line. A point the framer forgets
    is then one rule fewer, shown to the owner in the read-back, and not one rule more
    that nobody sees.
41. What was set aside is not thrown away and is not asked again. The framer may bring
    it back in any rewriting, the collision check takes it as its choice, and the
    overseer settles an open question at it.
42. What the owner now wants replaces what they wanted before, even where they had
    said yes to the earlier read-back. Two such statements were otherwise both rules.
43. An answer the framer brings back does not make the frame stale: the frame was just
    written with it.
44. While calls are running, the scheduler looks every two seconds for what has become
    ready. It used to look only when a call ended, so two answers given during a
    twelve-minute rewriting of the frame were not read back until it was over.
45. A call that its run left as running is marked as stopped by the next run. Without
    that the record said "running" for good, and the page would have gone on counting
    its minutes. A call opened with `espalier begin` for someone else to hand in is
    not a call a run launched, and is left as it is.
46. The program says when it is older than its own source, on every command and on
    the page. The launcher builds it once, and the role texts are read at each call,
    so after a change to both an open page ran the newer roles on the older program:
    the framer was told of a line of its reply that the program did not read.
47. A length given in a role's text is a goal, not a limit. Nothing checks it, and a
    role is not to spend effort cutting to it. In one rewriting of the frame, which ran
    for twelve minutes, the framer had a draft of 1,036 words and was cutting it to fit
    600.
48. What is read first is kept short. `README.md` holds what Espalier is and its tenets.
    The steps for using it are in `START.md` and the record of runs in `RUNS.md`, each
    opened when it is needed, so that neither a person nor a model has to take in all
    of it to begin. For the same reason `method/layout.md`, which every role call
    opens, holds only the layout as it is, and the record of its changes is in
    `archive/layout-changes.md`.
49. Requests are handed over in one file. The board gives each request one line, and
    `requests.md` holds every open one in full, ordered by what is waited on. The
    program does not judge a request. It only writes a shortened file name in full
    where one tracked file fits, and says so where that is not clear. Sixty-three
    requests would otherwise have been sixty-three repair calls, each started by hand.
50. A call that another process has running is not started a second time. Its record
    names the process that launched it, so a run, the page and a call by hand can each
    see it, and the check is made under the application's lock when the call is opened.
    A run used to know only its own calls: with one system's breakdown started by hand,
    a run started beside it would have started that system again.
51. A piece waits on a request however the request names it: by its path, or with
    `tree/` before it. The first binder to raise a request that a piece waits on wrote
    the second form, the program read only the first, and the piece's builder was
    listed as ready.
52. A stale spec is read before it is written. Its task shows, for each piece it uses,
    what that piece offered when the spec was last written and what it offers now, taken
    from the record of calls. If nothing in the spec depends on the change the
    decomposer says that it stands, and the spec keeps its text and its binding. The
    task used to say only that an offer had changed and to write the spec again, so
    every change of a sentence in one offer cost a rewriting of each spec that used it,
    and each rewriting was likely to change another offer. The cap of three rewritings
    was the only thing that would have ended it.
53. The pack says how an application on the platform is written and built, and the
    builder and the comparer are given it. The first piece built on a model came back in
    a language the platform does not use: nothing the builder was given named one.
54. A piece is built after the pieces it uses, against their code. A builder without
    tools is given that code in its task. The first piece built made up its own form for
    what a piece it used would hand it, because that piece was not built, and half the
    pieces use that one. Building is mostly one layer at a time as a result. Writing
    each piece's signatures first, so that everything could be built side by side, was
    the other way, and was left for when the order proves too slow.
55. A version from a model without tools is built and run by the comparer before it can
    be chosen. Such a model writes code it cannot run, and a piece that asked for one
    version was marked chosen with code nobody had run.
56. A flag and a point may be given the same number. The builder's text showed `NEW-1`
    for both, a model did as it showed, and the point was refused.
57. What the application is built with is chosen at framing, by a role of its own, and
    written in `outfit.md`: its language, its tools and what it takes from outside the
    platform. It starts from what the pack says and is written again once the survey
    shows what the platform lacks. The pack can only say what the platform's own
    samples use. It cannot say what this application should use, and it was the only
    place a language was named.
58. Each choice in the outfit is a point for a `tech-lead` seat, which falls to the
    owner where nobody holds it and can be given to a model. An owner who is not a
    programmer is then not asked which test tool to use. A choice the platform settles
    is a detail, built on as proposed.
59. The breakdown waits for the outfit to be written with the survey in hand, and
    nothing is built before it. A piece that a library from outside will meet is
    specified as using it, and is not planned as something to write.
60. A rewritten outfit rebuilds what was built only when it no longer names something it
    named, and the role says so on a `REPLACED` line. Comparing the two texts would
    rebuild everything whenever a sentence was reworded.
61. A binding records the commit it was checked at and names the platform's files it
    read. When the platform moves and the catalog has caught up, a piece is bound again
    only if its binding names a file that changed, and the binder is told which. The
    catalog was brought up to date at a new commit and no spec was touched, so a piece
    could stay bound to a member that had since changed under it.
62. The outfit adds nothing to the pack and the frame without asking. What it proposes
    beyond them is a question, never a detail, and it proposes no test tool the pack
    does not name. On its first run the role added a test project to every version of
    every piece, where the pack asks for an example that is run, and decided it as a
    detail because the platform settles which test tool is used. Its form for the
    outfit had a line for a test tool, which asked for one.
63. The maintainer can say how a request is to be met, and repair is given their words:
    `espalier request <request> say "<words>"`. A request could only be merged or
    declined. One request asked for a new member beside a faulty one, because changing
    the faulty one would change every seeded result that rests on it. The maintainer
    agreed, and repair's own text says to change the existing member and add none.
64. A task that names the platform says that the platform is what its version control
    tracks, and that a folder it ignores is not. The first repair kept its branch in a
    checkout inside the platform's folder, as the platform's rules have it, so the
    folder held a second copy of the source with a member not yet in the platform.
65. Repair stops at a commit on its branch where the platform's rules let it push only
    when asked, and says what is left for the maintainer. Its text had told it to open
    the change for review, and the platform's rules had told it not to without asking.
66. When the comparer sends no version forward and raises no question, every version
    had a fault: they are set aside and the piece is built again by the next model in
    turn, which is given the evidence. After two such rounds it waits for the owner. A
    piece whose only version did not compile had been left compared, with nothing chosen
    and nothing to do next, and everything that used it waited.
67. A FORWARD line is read whether it names a version or the folder its code is in, and
    a comparison left with nothing chosen is read again from its reply. The first real
    comparison named the folder, and its choice was lost.
68. A version that a model twice gives nothing usable for goes to the next model in the
    seat. The local model returned an empty reply twice for one leaf, after nine minutes
    each time, and the leaf stopped there.
69. A reply that lacks what its role must end with is not applied in part: no file it
    wrote is kept. A comparison came back without its last lines after a command it ran
    never ended. The question it had written stayed in the state, and the second try
    wrote the same question again.
70. A point written without its `ABOUT` line is given its first sentence as the
    question. Both of those points had none, so the page had a question to show for
    neither.
71. The models of the builder seat take turns from a different place for each piece.
    A piece that asks for one version always went to the model the seat lists first: in
    the first build on models that was 31 builds to 2.
72. Once the application is assembled, an examiner tries it as a whole against the
    frame, once for each assembled version, and says which piece a fault is in. Nothing
    is built again from what it finds and nothing waits on it: the evidence and the
    questions it raises are for the owner. In the first build on models every piece was
    chosen, each on its own example, and nothing had run the whole against what was
    asked for.
73. When the pack's notes are newer than the outfit, a note says the two may disagree
    and how to choose again. A line added to the pack on how an example is run
    contradicted the outfit written before it, and a builder was given both.
74. An architect sets the layers, the systems in each and what each system offers the
    others, after the survey and the outfit and before the breakdown, which then works
    inside them. In the first build on models the decomposer named the systems in one
    call and was told to keep what they offer loose, in words. No layer was named, no
    interface was written down before the builders wrote one, and the builders'
    guesses about each other's pieces were 73 held flags.
75. An interface that could take more than one form is a question, and the system is
    built once for each form and the versions compared, as versions of a leaf are. What
    uses the system is built once one is chosen. No new mechanism: the system's spec
    asks for a version of each form. Alternative specs for a whole system were not
    used, because an alternative spec has only ever been a different mini-spec for one
    piece.
76. An application broken down before it had an architecture is not given one unasked,
    since every spec at its top would be read again. Someone starts it, and then they
    are.
77. When the platform moves, an open request that names a file that changed is looked at
    again, by a role that only reads. Items the platform now meets are taken off it, and
    a request met in full is closed as a merged one is, with the commit. A request none
    of whose files changed is left standing, with no call. One with no commit on record
    is looked at once. In the first build on models 100 requests stayed open while the
    platform was changed twice to meet them, and reading the catalog again raised 33
    more and closed none.
78. The owner can choose a version by hand: `espalier choose <piece> <version>`. The
    piece above it and every piece that uses it are built again, since they were built
    on the other. A piece the comparer had left with nothing chosen could only wait.
79. The comparer is given the versions from a different place for each piece, and is
    told the order means nothing. Where two versions both went forward it had named the
    first one first, five times of five.
80. A note says when a model on a builder seat has been given three builds or more and
    none of them is in use. Taking it off the seat is the owner's to do. A local model
    was given four builds in one run, and nothing it wrote was kept.
81. A task for a model with tools says that nothing is typed to a command it runs. A
    comparison ran a command that waited for input, and waited 771 seconds.
82. The architecture is also written for a person, as one page: what it says in short,
    and a diagram drawn by the program from the architecture's own lines, in the manner
    of a data flow diagram. The first architecture written was 5,465 words of signatures,
    which the roles need and a person will not read.
83. The architect gives the other shapes the application could take, each with its own
    diagram, and the choice between them is a question. The first architecture gave one
    shape and no interface in more than one form.
84. A version is built again when a piece it uses, or a piece under it, has a chosen
    version written after it. Its spec and its binding are left as they are. After an
    architecture was written for an application already built, the pieces whose specs
    changed were rebuilt and the pieces that used them were left standing, with code
    that still referred to the versions set aside. All 40 pieces were chosen and the
    application did not build, which the examiner found. The rule goes by the time
    each version's file was written. Since rule 127 it holds only for a version that
    refers to numbered versions, as every version built before then does, until its
    piece's code is put in `src`.
85. A Claude model is asked for an effort where `machine.md` gives one, for all of them
    or by name. With none given, two models at the same default effort did very
    different amounts of work on the same framing: one thought nine times as long.
86. Choices a model letters A. and B., or a) and b), are written (a) and (b). One model
    lettered every choice of ten questions that way, and the answering page would have
    shown no boxes to tick.
87. The diagram is leveled. From outside, the application is one circle with what
    stands around it. Inside, only what passes between systems is drawn, one arrow for
    each pair and direction, and what crosses the edge is listed under it. With 31
    flows on one picture nothing could be read.
88. An effort may also be given for a role, and what is given for a role comes before
    what is given for its model. The roles that plan, the framer, the architect and the
    decomposer, are asked for more than the model's default on this machine.
89. A layer, a system, a piece and a main thing are each named in two or three whole
    words that say what it is in this application, and a word that would fit any
    application is not a name by itself. The first architectures named their layers
    form and tools, and an earlier breakdown named a piece form, which its owner read
    as a kind of window. A system or piece already built is not renamed without asking,
    since its folder would move.
90. A fault the examiner pins on a piece goes back to that piece's builders: its
    versions are set aside and it is built again with the evidence, for two
    examinations at most. A fault between two pieces, or with no piece named, is built
    again by no one and is for a person. Nothing waits on the examiner: this is what a
    builder is told, not a condition a piece must meet. In three examinations every
    fault it named was real and was placed, and with only a report nothing would have
    built the four pieces of a screen whose buttons did nothing.
91. The architect writes no code. What a system offers is said in words, and its exact
    form is whatever its chosen version has: the systems that use it are built on that
    version. The first architectures gave each interface as signatures, 42 to 92 lines
    for a system, which fixed first what the method says is loosely designed, and which
    the owner did not expect to find there.
92. The kind of program is never a detail. The outfitter gives each kind the platform
    has examples of as a choice for the owner. The first outfit made the application a
    page in a browser as a detail nobody was asked about, on a line of the pack.
93. Requirements are gathered in two steps before anything else: what the application
    must do, as walk-throughs the owner reads back, and then what it must be like, as
    six qualities. The first application was framed, broken down and built with no
    question about how work is saved. This replaces 92.
94. How the application is delivered and which architecture it follows are chosen
    after the requirements, from candidates named by their recognized names, which are
    a vocabulary and not a catalog kept here. The parts at the top come from the
    architecture chosen, and every walk-through is traced through them. The first
    outfit made the application a page in a browser as a detail. This replaces the ten
    steps of the architect, and with them 89 and 91. The same pass below the systems,
    and drawing parts that run separately, are designed and not built.
95. Tenet 7 now says that nothing waits on a person once the first requirements are
    gathered. The program does not yet hold the breakdown back for the owner's reading
    of the frame.

After the first run with nobody answering: one application taken from its description
to four examinations in a night, by a model standing in for the owner (RUNS.md).

96. A settled point reaches the spec it was raised on. A spec was read again only where
    its RESTS ON line named the point, and no spec names a point raised after it was
    written. Four examinations found the same answers unbuilt, and the stand-in marked
    pieces stale by hand 21 times. A point raised on a piece is now among the rules its
    builders are given, its spec is read again when the rule changes, and what the
    examiner raised is read in from the application's spec and carried down one level
    at a time. A settled interrupt has the spec above the piece that raised it read
    again, since only that spec can write the piece whose offer must change. A detail
    decided where it was raised, and never answered, moves nothing. On that run's state,
    66 rules in force on 26 pieces were named by no spec of the piece they were raised
    on.
97. A reply is applied only if what it was given still stands. Two calls wrote one
    spec at once and a version built from the older writing was chosen; an answer read
    back while its piece was being read again was lost. A stale spec now waits for the
    stale spec above it, a version or a binding made from a spec another call has
    written since is set aside, and a reason that arrives during a reading is kept.
98. A fault found from above goes back to the piece. A comparer named a piece below as
    the one at fault and the run stopped to wait for the owner; builders reported four
    chosen pieces as broken and built round them, and one failed the first examination.
    The comparer ran the code, so its finding sends the piece back, as the examiner's
    does. A builder did not run the other piece alone, so its report sets nothing
    aside: the comparer looks at the chosen version with the report in hand.
99. The limit of three rewrites is counted for each piece that sends a spec back, not
    for the life of the spec, and overturning the guess Espalier holds writes the spec
    again. Counted for life, the limit kept a confirmed answer out of the system a
    level generator calls, and overturning its guess did nothing.
100. A version its builder did not run is not chosen unchecked. A builder that could not
     build or run says NOT RUN, and the comparer runs the version first, as it does for
     a model without tools. Of one tool's 101 versions, 29 were never built, and the
     program counted them as run because the tool has file tools.
101. A tool that cannot be called holds nothing up, and is tried again after 30
     minutes. A usage limit stopped two runs, which stood idle 4.8 of 12.2 hours.
102. The architect runs before the outfitter, which takes the targets from the
     architecture. The outfitter ran first and asked what the application is delivered
     as, so the choice of targets and of architecture did not reach anyone as the
     architect's text intends. A point the architect names the owner on stays the
     owner's. This replaces the order given in 57 and in 74.
103. A piece that is built again is mended. Its builder is given the version it
     replaces, where that code is and why it was set aside, and changes what the
     reason touches. Until now a builder was given the spec and the rules and nothing
     of what stood before, so every rebuild was a rewrite: in the first whole build
     with nobody answering, a version shared 30% of its lines with the one before it,
     and 187 of 415 replaced versions were replaced only because a piece below was
     built again with the same offer. A first build is still written from the spec, so
     the versions a spec asks for still differ. This is not run on a model yet.
104. A fault the examiner names is an issue, and sends no piece back by itself. This
     replaces 90. In that build the examiner named 22 faults. At least 9 were against
     one promise that a role had proposed and nobody had asked for, and those sent
     back the five pieces that were built most often.
105. Triage weighs every issue before anything is built again from it, on four levels:
     blocking, serious, minor, nice to have. The first two are fixed now, where a piece
     and a fix are named. The other two are kept for later. It is the place where
     issues are brought together: a finding an open issue covers is merged into it,
     issues on one piece go to its builder together, and an issue that names a piece
     with parts has that piece's spec read again. The program does not weigh anything.
     It reads what triage said. Not run on a model.
106. A blocking or serious issue with no good fix, or with no piece, waits for the
     owner, and so does one that was sent twice and is still so. The rest of the work
     goes on. This is the one thing a broken rule asks of a person, and it is asked
     with three answers: fix, later, drop. Where triage says the rule is wrong and the
     rule is the owner's, changing the rule is the fourth.
107. An assembled version is kept when it has been examined and nothing is left to fix.
     The run says so, the board leads with it, and the work goes on. The owner can
     accept a version in their own words, which marks it and stops nothing. In that
     build the first examination with no fault came at hour 27.6 of 38.1, and nothing
     said so.
108. When the work in hand is done, a run goes on through the issues kept for later,
     most serious first, a system at a time. It ends when none is left that names a
     piece and has been sent fewer than two times.
109. Each system is tried on its own by the examiner before anything is built on it,
     and a piece is built only when every system below it is settled. In that build 11
     versions in the layer of the two steps were replaced on the examiner's word, each
     after the layers above had been built on them. A system is tried again on its own
     only after its own spec is written again or an issue in it was sent to be fixed.
     What changes in it for any other reason is tried with the whole application.
110. A rule that changes under a piece that is built and chosen waits, and the changes
     that wait are taken together when the work in hand is done. In that build a spec
     was written more than once between two assemblies in 52 cases, one of them nine
     times, and 179 of 474 builds were replaced before any assembly used them.
111. `espalier stop` ends a run cleanly: it starts no new call and ends when the calls
     that are running have finished and been taken. Ctrl+C still ends the running
     calls at once.
112. A call that cannot be started at all counts as a try. Its result began "failed",
     which is how a tool that cannot be called is told, so it was started again at
     once and for ever. Found while this was built, when a role had no text yet.
113. What a pushback names on its CHANGES line is shown to the owner whatever its
     verdict, and the verdict stays as the model gave it. In that build 11 of the 70
     pushbacks that accepted an answer named a change, and the board and the page
     showed none of them.
114. A piece that triage names by the path of its spec is that piece. In the triage
     replay one issue named two specs that way, the program took neither as a piece,
     and the issue was left waiting for the owner with six faults merged into it.
115. A degree is not a promise. How fast, how large and how many are degrees. The framer
     no longer asks how fast something must be. It asks what a person sees and can do
     while something takes long, and what is done with an input larger than works
     well, which can be built and tried without a stopwatch. No role sets a time, a
     size or a count. In the two-day build the framer wrote "within a few seconds" on a
     point nobody was asked, and 9 of the 22 faults were against that sentence.
116. A degree nobody gave is left open, and "I do not care yet" is an answer. Nothing is
     built for it and nothing is measured against it. The examiner writes down what it
     saw, so the owner learns it without anyone having promised otherwise.
117. A degree the owner gave is an aim, as soft as they said it, unless their own words
     make it a limit. The examiner measures an aim and names no fault for it. A missed
     aim is one issue however often it is measured, and it keeps no build from being
     kept.
118. A point about a degree keeps its options for when the degree cannot be met, and
     none is chosen until a measure says so. Then what is tried is an option, and not
     the same degree again: triage takes one for an aim a role set, and an aim the
     owner set waits for the owner with the option triage would take beside it. Where
     two are each worth a version, the spec that decides between them is read again
     and can ask for a version of each, as in rule 75.
119. The architect is shown the options that are kept and says which ones its shape
     would rule out. Nothing is built for them. In that build, progress and a stop for
     long jobs ran through five systems, so a first build can close an option unseen.
120. When a version was built is a line on its record, and not the time of the record's
     file. Espalier writes on a record again when the version is set aside, kept,
     accepted or tried, and none of that is the version being built again. In the first
     run of rules 115 to 119 on a model, one line of what a trial saw was written on a
     system's record, and the 53 versions built on that system were set aside and
     built again for nothing.
121. When nothing more pressing is left, the most serious issue kept for later is taken
     up whatever it names, and with it the others whose pieces lie in the systems it
     names. In that run the most serious one named pieces in three systems, so it was
     never taken, and the two behind it were held back with it.
122. A builder that is given text and opens no files gets the part of the architecture
     its piece needs: its own system, the systems it may use, the layers and the
     words. 21 of the 22 builds offered to a local model in the trial application were
     longer than its context, and the whole architecture was 29 KB of a limit of 64.
123. Every builder lists what its version has to be called: its types and members, as
     the code writes them. A builder that opens no files is given that list in place
     of the code of a piece it uses, and one with tools is told where it is. A version
     with no list is given as code, as before. In those 21 builds the code of the
     pieces used was 15 to 133 KB.
124. The page has views beside the decisions: what waits on the person and what is
     going on now, what is running and what is ready, and the application's files. They
     only read. The page opens on what waits to be answered, and on what is going on when
     nothing does. In the trial application the board was 848 lines, and what came
     after the questions could be seen only there or in the files (tenet 3). While
     nothing is written of what the application is to be, the page opens on a box for
     it, and what is written there is the description, as if written in the file. Before
     this, the page of an application with no description said that nothing waited on
     the person, and why nothing ran was only on Running.
125. The page can start work. A switch has it run every role, as `espalier run` would,
     and it is off each time the page opens, so no model is called until the person
     turns it on. One ready call can be started from it, as `espalier call` starts it,
     and a run in another console can be asked to stop. Before this, going from the
     questions to the build meant closing the page, since only one scheduler runs in an
     application (rule 25).
126. Triage is shown the open requests to the platform, and an issue that nothing built
     can mend until the platform changes waits on the request that asks for the
     change. No run takes it up until the request is decided. A blocking or serious one
     waits for the owner, and so does one whose request is declined. In the first run of
     rule 121 on a model, an issue whose fix said the platform had to change first was
     sent twice: 23 calls and 160 minutes, and it was still so.
127. Each piece's chosen code is in its `src` folder, and a piece refers to the `src`
     folder of each piece it uses, not to a numbered version. When a version built beside
     `src` is chosen, Espalier copies it in once no running call can reach the piece, and
     points its references to numbered versions at `src` folders. The versions not chosen
     are set aside and the folders the piece's versions were built in are removed: git
     keeps what was committed. Rule 84 is kept for versions that refer to numbered
     versions. In the trial application one issue took 23 calls and 160 minutes: its
     piece was built twice, and then four assemblies above it were built again, which
     changed little but the versions they referred to. Its code folder held about 2,000
     numbered folders.
128. Several versions of a piece are built and compared on its first build, after its
     spec was written again, and where `src` holds a version of a different spec for it.
     Every other build is one builder changing `src` in place, which starts only when no
     running call can reach the piece, and no call that can reach it starts until it is
     done. The owner's word: overwrite the code, since git keeps it, and keep working
     until all the fixes and changes are in.
129. When a new version is put in `src`, nothing that uses it is built again. The system
     that holds it is tried again, and a piece in another system that uses it, or uses
     an assembly it is part of, is given an issue that triage weighs as any other. The
     builder says on its `CALLERS SEE` line what a piece that uses it would see
     differently. `NOTHING` raises no issue. A change raises issues in the layer above
     it in place of building that layer again.
130. Once a build of the whole application has been kept, a run does not assemble it
     again. A run with `--publish` does, after the issues kept for later, in place from
     what is in each `src` then, and examines it. Its record lists the version in each
     `src` it was made of. The board says how much has been chosen since. Where the
     application's folder is in git, a kept build is committed: the state, each `src`
     folder and `code/.gitignore`, which leaves out what a build writes and what the
     examiner and the comparer write to try the code. Tenet 23.
131. Nothing goes in `src` until `pack.md` says on its `BUILD OUTPUT` line what a build
     writes inside a piece's folder, or says `NONE`. Without it, versions stay in their
     numbered folders and pieces are built again as rule 84 says. A copy of the trial
     application that left out only `bin`, `obj` and `artifacts` filled the disk: its
     version folders held 9 GB besides those, nearly all of it written by builders
     checking their code, against tens of megabytes of source.
132. The `ask` line in `roles.md` says what still reaches a person: every point of
     shape (`shape`, the default), only the critical ones (`critical`), or none
     (`nothing`). A detail never does. Critical means a point of shape on the frame, the
     architecture, or the kind of program and its language, one a collision check or the
     overseer raised, and one with `INTERRUPT: yes`. In the trial application's overnight
     run, a session stood in for the owner on 58 points: 17 were of shape, and about 14
     would be critical.
133. The stand-in answers every point that waits for a person and that the `ask` line
     does not put to them, as the owner would. It is given `owner.md` and the owner's
     record: every answer a person gave here and in the applications `owner.md` names,
     and what they did with its own earlier answers. It says where its answer came from
     and how sure it is.
134. The stand-in's answer is read back and pushed back on as a person's is. An objection
     to it goes back to it once. Where a model still objects after its reply, or it was
     unsure, the point is put to the owner as well, unless `ask: nothing`. Its answer is
     built on meanwhile. Tenet 18: disagreement between models is what is worth a person's
     time.
135. What the stand-in says about more than its point is not taken into the description.
     Only the owner's own words are.
136. The owner's own answer replaces the stand-in's, and the point is no longer put to
     them. Confirming the stand-in's answer leaves it as theirs. Both go into the record
     the stand-in is given next time. They cannot reply to its answer, since it is not
     their own.
137. A point that waits for a person is stamped `ASKED` when it begins to. With a `wait`
     line, the stand-in answers it once it has waited that long. Without one, it waits as
     long as it takes, and is built on meanwhile.
138. A system's own breakdown waits while a walk-through traced through it waits for a
     person unanswered. The other systems go on. The owner's words: "System A shouldn't
     block System B in waiting for an answer about System A."
139. What was decided without the owner is a list for them to check: a detail decided at
     what was proposed, what the overseer decided, the stand-in's answers, and the
     guesses held. Nothing on it waits, a guess included, and it is in order of how much
     rests on each: the specs and versions that name a point, and the pieces that use
     the piece a guess was made on. Leaving one as it is is a line in the ledger with the
     rule as it stood. It decides nothing, and the point is on the list again once its
     rule changes. On the stand-in's answer it is confirming it (rule 136). In the trial
     application 220 points had been decided without the owner and 73 guesses were held.
     Specs rested on 140 of those points, and on 80 nothing did (tenets 3 and 7).
140. The stand-in decides an issue that waits for the owner where `ask: nothing` is set, or
     once it has waited longer than the `wait` line. An issue that stops work is among what
     is critical, so at `critical` and `shape` it is the owner's. A piece whose comparisons
     ran out is the owner's only at `shape`.
141. Three things are put to the owner at every setting, `nothing` too: an issue the stand-in
     had fixed once, that is still so, and that it would have fixed again; an issue the owner
     found that it would drop; and a rule the owner gave that it would change. So is a piece
     it had built again once and would build again. Without this, a fault no builder can mend
     would go round for ever with nobody told.
142. The stand-in looks over what was decided with nobody asked, at every setting: the decided
     details, and the guesses no point was opened for. It overturns one only where it goes
     against something on the owner's record, and the program checks that its FROM line names
     an entry that is there. Its own judgment overturns nothing. In the trial application's
     overnight run, a session standing in for the owner overturned about 25 details, some on
     its own judgment, and that is a choice for the owner.
143. A look is given at most 60 at a time, and none is made while nothing is on the owner's
     record. What was looked over is not looked over again until its rule changes. What the
     owner looked over and left as it is (rule 139) is theirs, and is not looked over.
144. A question the comparer raised holds its piece only until someone has answered it, and
     the stand-in's answer counts, since it is built on.
145. What the owner decides about an issue, a guess or a piece goes into the record the
     stand-in is given, beside what the stand-in had said.
     Rules 140 to 145 have been run with scripted replies only, not on a model.
146. A persistent run (`run --persist`) rests when nothing is ready, in place of ending. A
     rest makes no call and uses no model. It ends when it is asked to stop, or at the time
     or the kept build that `--until` names. In the trial application's overnight run, a
     session had started the run again nine times.
147. While it rests, a run looks every two seconds at the times of the few files that change
     when a person says something, and reads the whole state every thirty seconds, or at
     once when one of them changed. Reading a state the size of the trial application's
     every two seconds kept nearly half a processor core busy.
148. Every run reads `roles.md` again when it is saved, so that a change to who holds a
     role, or to the `ask` or `wait` line, holds from its next look. Before this it held
     from the next run, and a persistent run may go on for days.
149. A state file that cannot be read for a moment, because another program holds it, does
     not end a persistent run. It says so once and looks again.
150. A persistent run sends a notice, through the command on the `NOTIFY` line of
     `machine.md`, when something begins to wait for a person, when a build is kept, when
     nothing can run because a tool cannot be called, and when it ends on an error. Notices
     of what waits are a minute apart at the least, and what waited when it began sends
     none. The text is cut to letters, digits and plain marks, since a model wrote part of
     it and it goes on a command line. With no such line, nothing is sent.
     Rules 146 and 150 have been run on a model: a rest, an end at a time, and the notices
     of what waits and of a kept build. The rest of rules 146 to 150 has been run with
     scripted replies only.

151. The page has the pieces, the history and a search beside its other views, and whatever
     a text names that has a page is a link. They only read. A piece says where it stands
     and what holds it back, in words, and nothing there passes or fails it. The trial
     application had 64 specs, 175 folders of evidence, 1,639 calls and a ledger of 1,789
     lines, and a person could follow one from another only by opening files (tenet 3).
152. An issue that waits for the owner is on the page like a question: it is counted, led
     to, and shown with its evidence and the fix proposed. One that the stand-in decides
     (rule 140) is not counted, and the owner can still decide it. The build to try, a
     request to the platform, and the choice of a version are decided there too. Each
     button does what the command does and nothing more, and the page after it says what
     the command would have printed. Before this an issue that waited was only on the
     board, with the command to type.
153. A persistent run can be started from the page, and goes on after the page is closed.
     One run goes in an application, so the page's own run makes way: it starts no new
     call, waits for the ones it has running, and ends. When the other does not begin, the
     page says so and goes on as before. The page says what a persistent run is doing, in
     the words the board has. It has been tried on Windows with an application that had
     nothing ready, not on a model.
154. A spec written again keeps the line that says which version is in its `src` folder,
     so the version built from it is chosen in place of that one and rule 129 holds for
     it. In the first run on `src` folders the line was lost with the old spec, the next
     version passed for a first build, and three changes that callers could see raised no
     issue. A builder that says `NOTHING` and adds why has said nothing changed: one that
     did so raised three issues, which triage closed.
155. An issue that names pieces in more than one system is seen to be gone only when the
     whole application is tried, which after rule 130 is when it is published. Once its
     pieces are built, the board says that it waits for that, and not that it is being
     fixed.
156. A role leaves git alone in the application's folder: no branch, commit, stash or
     reset. Several roles work in one checkout, and Espalier commits a kept build on the
     branch it finds. In the same run a hook on the machine refused edits on the main
     branch and said to make one, and a builder did, and switched back when it was done.
     The branch is Espalier's to see to (rule 177).
157. A piece whose output holds copies of other pieces' code, such as a package or an
     installer, names them on `GATHERS: piece` lines in place of `USES`. A change in one
     of them raises no issue on it, since what to do is always the same: take the code
     again. That is done once, when the application is published. Each such piece that is
     behind is built again, those that gather it after it, and its system is tried;
     then the application is assembled. Until then the board says how many pieces it is
     behind. The parts of what it names count, and so does a change its builder said no
     caller sees, because a copy is out of date either way. The cost: a change that cannot
     be gathered is found out at publishing, not on the day.
158. An issue that waits for the whole application's trial (rule 155) does not hold back
     publishing, or the issues kept for later. Before this it did both: it counted as
     being fixed, so the trial that could close it never came.
159. A call that breaks off after it was started says so on its own record, as
     `unusable`, and is tried again. A file a role left that another program still holds
     is waited for, ten seconds at the most, before reading it is given up. In the first
     persistent run on a model, a file an examiner left was held for a moment when it was
     taken up. The call's record stayed as running, and a run counts its own running
     calls for as long as it goes on. The piece that call read was to be written in
     place, which waits for every call that reads it, so the run rested for nearly two
     hours with that fix left to do, until it was stopped and started again.
160. A point that the stand-in takes once its question is written does not wait for a
     person while the question is being written, and sends no notice. A person may still
     answer it then, and the board lists it for that. In the first persistent run on a
     model, under `ask: critical`, two notices said a point waited for the owner, and the
     stand-in answered both points within ten minutes. Under `ask: nothing` every such
     point would have sent one.
161. A repair running in another console does not hold up a run. It works in the
     platform's folder and changes nothing in the application. Before this, any call
     running elsewhere kept the run from the changes that waited and the issues kept for
     later, and a plain run then ended without a word: in the trial application, with two
     changes and ten issues waiting, beside a repair that took an hour. Another call
     still does, and a run that ends because of one now says so.
162. When the application's spec is read again for a rule and stands, and nothing it is
     made of has changed since its last build, that build is chosen again and is not
     tried again. In the trial application a change to one sentence of the architecture
     had it built and tried again, 45 minutes, for a build with no line of code changed.
     It is built again as before where the spec rests on the rule, where the examiner
     raised the point on the build, where a piece has changed, and where a person marked
     it. A piece below the application is still built again.
163. An aim that speaks of more than one thing is met only when each was measured. A trial
     that measured some of them, and saw those met, says `PART`, and an issue of that aim
     stays open. In the trial application one aim covers both simplifying a maze and
     growing a level. Trials of a system that only grows closed the issue about
     simplifying three times, and each later trial raised it again.
164. A run takes up issues kept for later in several systems at once, up to 10 issues,
     and has up to 10 calls going. This replaces the single system of 108. In the trial
     application one call ran alone for 13 of 19 hours, since a run sent one system's
     issues and waited for all of them before the next. A system's issues are still sent
     together, and a piece still waits for the systems below it to be tried.
165. A system tried before is tried again only for what changed. The examiner is told
     which pieces have other code and which sentences of the frame are different, tries
     what those can reach, and says what stands from an earlier trial. Everything is
     tried where the platform or the system's own spec has changed. The whole
     application, tried when it is published, still goes through every promise, which is
     where a fault that a short trial missed is found. An issue whose code is as it was is not
     tried again. Before this each trial went through everything, 14 minutes on average.
166. Speed is measured apart from what was promised, and seldom: an aim on the whole
     application the first time, then once in 5 assembled versions, and on any trial once
     a miss was sent to be fixed. The cost: a build that became slower may not be noticed
     for four more. A comparer times versions only where cost is what is in question. In
     the trial application runs on large inputs and timings took 3.5 of the 11.5 hours
     that examiners' and comparers' commands ran.
167. A role with tools is told to start commands that do not need each other together, not
     to wait on one while there is other work, and to build only what has changed. A
     call through Claude Code records how much of its time was the model.
168. A repair tests what its change can break. Where only documents or comments changed
     it shows that from the diff, builds once if a source file was touched, and runs only
     tests that read documents. Where code changed it runs what the platform asks for,
     once. It names a slow or unrelated failing test and does not look into it. Two
     repairs of comments and documents, in another application, had each run the
     platform's whole suite, and the slow part of it again in pieces, and were still
     testing half an hour after they started, with the change itself long committed.
169. The page is where everything starts, and `espalier` with no command opens it. Outside
     an application it sets one up, or opens one from a list this machine keeps. Before
     this a person had to run `init` with the folder of a pack, edit two files and know
     four commands before the page was of any use.
170. The page changes in place. It asks whether anything is new, and puts in only what
     differs: an opened section stays open, typed words stay, and a list stays where it
     was scrolled to. Before this the whole page was loaded again, and a person who was
     reading a section had it closed on them.
171. What a person is told of stays until they open it or put it away, and is a link to
     the thing itself. A notice of a finished build used to go away by itself, and
     could not be clicked.
172. Points, guesses and issues are listed by the seat they are for, and the next one
     shown after an answer is for the same seat (tenet 4). In one list, a person had to
     open a question to see whom it was for.
173. A person starts a build from the page. The builder of the whole application says
     how it is built, started and checked, since it has just done all three. The page
     shows those commands, and runs one only when the person presses its button. They are run
     in a copy made from the build's own commit, because the pieces are changed in place
     while the person is trying it (rule 127). A person's own commands stand before the
     builder's.
174. The frame's walk-throughs are the list a person goes through with a build. Their word
     on each is kept on the build, and one that does not work is an issue in their words
     and is weighed like any other. Nothing is decided by it: the program judges nothing.
175. The commit of a kept build holds only the application's state and code. In a project
     that was there before, whatever its owner had staged used to go into it too. Found
     by reading the program, not in a run.
176. Whether an application is being built is one switch, at the same place on every page:
     Start building, and Pause. It belongs to the application and not to the page, so
     opening or closing a page changes nothing. While nothing builds, the page works on
     the person's questions and answers, and it takes them up again by itself after a
     pause. Before this a person chose between the roles for answers, every role until the
     page is closed, and a run that outlives the page, each with a rule of its own (125,
     153), and the owner found that line confusing.
177. An application's work is never on the default branch of its repository, and the person
     has nothing to do for that. Before a call is started, a run or the page that finds the
     default branch checked out makes a branch, `espalier`, and goes on there. A branch a
     person chose is left. In one application a rule on the machine refused writes on
     `main`: 223 of 564 calls had writes refused, 92 of them produced nothing, 18 pieces of
     work gave up, and 29 more waited on those, while nothing said why. It is a branch in
     the same folder and not a worktree: most of the state is not committed until a build is
     kept, so a new worktree would be without it, and folders are recorded with their whole
     paths.
178. Work that gave up says so where the person looks, with why, and one button tries all of
     it again. That a tool did not allow a call to write is on the call's record and is
     given as the reason, since the reply seldom names it. When a run has nothing left but
     such work it says that it is stuck, and sends one notice.
179. Starting to build asks who decides while the person is away, and it can be changed while
     it goes. Letting it build by itself had been taken to mean that it also decides, and it
     did not: the setting was a line in `roles.md` that nothing on the page named.
180. A thing is said to be worked on only while a call is running on it, and to wait for a
     person only where something is held up until they answer. What is next in line is said
     to be not started. Before this the page listed seven issues as being fixed while
     nothing ran, and said that it waited for nine answers that were built on already.
181. The first commit of an application takes in the record of every call as one pack. git
     writes each new file by itself otherwise, which took a tenth of a second for each on
     one machine: 6,800 files there, against a limit of two minutes, after which the
     repository would have been left locked. The commit now has half an hour. The folders
     are still written one by one, so a first commit can take some minutes.
