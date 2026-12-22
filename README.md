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

**Where it stands.** The catalog of a platform, the whole question phase, the survey, the
breakdown and binding have run on real models, on one application. One piece has been
built, by a local model, and what that showed changed how building is done. What an
application is built with has been chosen once on a model, bindings have been checked
again after the platform changed, and one repair has been made in the platform. One
application has been built through on models, all 40 of its pieces, and `RUNS.md` lists
what that build showed the method lacks. First among them was a step that sets the
layers and the interfaces between systems before the breakdown: there is now an
architect. It and the examiner, which tries the assembled application as a whole,
have each run once on a model, on an application already built. A second application
has since been built through with nobody answering, in 38 hours. What that showed is in
`RUNS.md`, and four things came from it that have not yet run on a model: a piece built
again is mended, what the examiner finds is weighed by triage before anything is built
from it, each system is tried on its own before anything is built on it, and a build
with nothing left to fix is kept while the work goes on. `RUNS.md` says what has been
run, on what, and what it showed.

## Tenets

The method rests on these. `method\orchestration.md` lists the choices that were made from
them, by number.

**The person**

1. **No answer is authoritative or final.** The owner need not be an expert, and an
   expert's answer is treated the same way: read back, pushed back on, and open to being
   overturned.
2. **A question arrives with almost no context.** So each one must stand alone: plain
   words, a concrete case, and lettered choices with what follows from each.
3. **The owner's attention is the scarce resource.** Only questions that change the shape
   of the application are asked. Details are decided and listed for the owner to overturn.
4. **Different questions belong to different people.** A stakeholder, a domain expert, a
   database designer and a UX designer each get the questions that are theirs.
5. **The owner may change course at any time.** An earlier answer then holds only where
   the new direction rests on it. The rest is set aside, not deleted.

**Cost**

6. **Coding is free, or nearly.** This is a goal that is arriving fast, not a measurement.
   It follows that rebuilding is free, and that nothing is kept only because it was
   already built.
7. **Once the first requirements are gathered, nothing waits on a person.** The owner
   reads back who uses the application, what passes in and out of it, and a few
   walk-throughs. After that, work proceeds on a proposal or a flagged guess, and is
   rebuilt when an answer changes it.
8. **A small model can build a small piece.** The frontier model is for framing and
   decomposition. Once a piece is small enough, a local model builds it.

**Decomposition**

9. **Break down by systems and layers first, then hierarchically.** The result is
   mini-specs, each naming the platform members it uses.
10. **Vertical slicing leads to early commitment.** One path through every layer fixes
    each interface around the first feature, before the alternatives are seen.
11. **An MVP is a vertical slice of the whole product.** It saves building, which is no
    longer the cost, and it fixes the architecture around the first thing that works. A
    finished build has every system.
12. **Choices are made late, and from sets.** Options for an interface come first, then
    several implementations under it, narrowed by evidence.
13. **Interfaces are loosely designed, not fixed first.** Versions of a piece must satisfy
    the interface. They need not behave alike: an approximate algorithm and an exact one
    are both valid.

**The platform**

14. **This is a new application on existing platform code.** The platform is cataloged
    before any application is framed, and surveyed by purpose for each need.
15. **Reinvention is a defect, even when it looks locally rational.** Where a spec and the
    platform disagree, fix the spec first, then adapt, then change the platform at its
    source.
16. **A model left alone preserves old behavior instead of doing the right thing.** A bug
    with a known fix should be called one, loudly.

**Control**

17. **Gates and per-task contracts do not scale.** They need thousands of files, and
    knowledge of what to test before the work is understood. That is the complaint
    against waterfall, seen from another side. Control comes from how small a piece is
    and what its role is shown. The program judges nothing.
18. **One model's reading is not trusted alone.** Models from different vendors write,
    push back and check each other, and their disagreement is the signal to ask a person.
19. **State is files.** It is kept with the application and its code, roles work through
    files, and the tool is never written by a run.
20. **The method is generic.** What is specific to a platform lives in its pack.
21. **The method is applied to building the method.**
22. **A degree is not a promise.** How fast, how big and how many are aims to strive
    for, or are left open until someone cares. How fast something must be is the wrong
    question, since the work may take as long as it takes. What can be answered is what
    the application does when a degree cannot be met. Those answers are kept as options,
    and one is chosen when it has been measured. A limit tested on every build is the
    per-task contract again.
23. **Versions matter when a build is published, not while it is built.** While the
    application is being built, each piece's code is in one folder, and a piece uses
    what is there now, not the version it was built against. A piece built again is
    changed in place. Where that breaks a piece that uses it, the break is an issue for
    that piece, not a reason to keep the old version. What a build is made of is pinned
    only when it is published and kept, by a commit. The several versions of one piece
    that are built to be compared (tenet 12) are a choice, not versioning.

One application has been taken from a description to an assembled build under the
program, on one platform, with one owner. `RUNS.md` says which tenets that run bore out
and which it did not: choices from sets, tenet 12, have so far been made only at the
leaves.

## How it works

Four things are kept apart: Espalier itself, which no run ever writes to; an application,
with its state and its code; a pack, which holds what one platform provides; and the
platform. An application goes through these steps:

| Step | Role | What it leaves |
|---|---|---|
| 1. Read the platform, once | cataloger | The pack: the platform's parts, an index of what each offers by purpose, and a vocabulary |
| 2. Frame the application | framer | `frame.md`: what is being built and why, in about 600 words, and a point for each proposal the owner could want otherwise |
| 3. Settle the questions | answer-writer, pushback, collision, overseer | Each answer read back, pushed back on by every model in the seat, and checked against the other answers. Details are decided and listed, not asked |
| 4. Survey the platform for this application | surveyor | `survey.md`: what the platform already provides for each need |
| After 4 | architect | `architecture.md`: the targets the application is delivered to and the known architecture of each, the parts that run separately, the layers, the systems in each and what each offers the others. Which targets is a question for the owner |
| Before 5 | outfitter | `outfit.md`: what the application is built with. Its language, what each target is written with, its tools, and the libraries it takes from outside the platform. Each choice is a question for the tech-lead seat |
| 5. Break it down | decomposer | The spec tree: the application, its systems, their pieces, down to mini-specs |
| 6. Bind each piece to the platform | binder | `binding.md`: every named use checked against the platform. Where they disagree, the spec is fixed first |
| 7. Build each mini-spec several times | builder | Versions of the piece, from different models. A piece that is built again is mended from the version it replaces |
| 8. Compare the versions | comparer | Evidence, and the version that is chosen |
| 9. Try each system on its own, then the assembled application | examiner | Evidence for each promise of the frame: kept, broken, or not tried. An aim is measured and is no fault. A system is tried before anything is built on it. Each fault becomes an issue |
| 10. Weigh what was found | triage | A weight for each issue: blocking, serious, minor or nice to have. The first two are fixed now. The other two are kept for later, and a run goes through them when nothing more pressing is left. A build with nothing left to fix is kept, and the owner is told |
| When a point, an issue, or a piece with no version good enough would wait for the owner and their `ask` line does not put it to them. Now and then, to look over the details decided | stand-in | An answer as the owner would give it, from their record, with where it came from and how sure it is. It is read back and pushed back on as theirs would be. A detail is overturned only where it goes against their record |
| When a point on a piece must be put to someone | question-writer | A brief, written twice, by models from two vendors |
| When the platform has changed under an open request | follow-up | Which of the request's items the platform now meets. They are taken off it, and a request met in full is closed |
| When the platform itself must change | repair | A change at the platform's source. It is held until the maintainer starts it |

Nothing in this order waits on a person. A step starts as soon as the state shows it is
ready, several calls side by side, and a later step is built on what is proposed until an
answer changes it. Then what rested on that answer is marked stale and built again.

The program decides what runs next from the state files, starts each role call as its own
process, and turns the reply into state. It is the only writer of state. It does not judge
work: nothing in it passes or fails a piece. Each role's text is in `method\roles\`.

## Quick start

```
<espalier>\espalier selfcheck                 once: build the program and check it
<espalier>\espalier models --try              once: check the models named in machine.md

cd <the application's folder>
<espalier>\espalier init --pack <the pack's folder>
.espalier\espalier run --only cataloger       read the platform, if its pack has no catalog yet
.espalier\espalier ask                        say what you want built, and answer its questions
.espalier\espalier call surveyor app          then go on, one role at a time
.espalier\espalier run --persist              or leave it to run: it rests when nothing is ready
```

`<espalier>` is the folder this repository is in. `START.md` takes each of these steps in
full, and says what to do when something looks wrong.

## Where to read more

This file is kept short on purpose: it is what a person, or a model, reads first.
Everything longer is in a file of its own, to be opened when it is needed.

| To | Read |
|---|---|
| Set it up and use it, step by step, or find what a message means | `START.md` |
| See what has been run so far, on what, and what it showed | `RUNS.md` |
| Know how the work is run, and the choices made, by number | `method\orchestration.md` |
| Know where an application's state lives, file by file, and what a pack holds | `method\layout.md` |
| Read a role's text, or what was seen when it ran | `method\roles\`, and its `README.md` |
| Say which models this machine has | `machine.md` |
| Run an application on a Claude Project | `project\instructions.md` |
| Change Espalier itself | `CLAUDE.md` |
| See how the state layout came to be as it is | `archive\layout-changes.md` |
