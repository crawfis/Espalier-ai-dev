# Espalier

Espalier builds an application from what you say you want. It uses AI models, and it
builds on a library or framework you already have. It asks you the questions that are
yours to answer, divides the work into small pieces, has several models build and check
them, and gives you a build to try. A program on your computer decides what runs next
and keeps every decision in files beside the code.

An espalier is a fruit tree trained to grow in flat tiers along a frame, and pruned as it
grows. An application grows here the same way: tier by tier, first systems and then
pieces, on the frame of your library. It is cut back and regrown whenever an answer
changes, because building again is cheap.

## Start

You need the .NET SDK (8 or later), git, and Claude Code, signed in. `START.md` has the
whole list. Then:

```
git clone https://github.com/crawfis/Espalier-ai-dev
cd Espalier-ai-dev
.\espalier.cmd          on Linux: ./espalier.sh
```

A page opens in your browser, and everything is done from it: set up an application, say
what you want, answer questions, start the work, then start each build and try it.

**Or have Claude Code do the first part.** Open it in the folder you cloned, and paste:

> I want to build a new application with Espalier, which is this folder. Read README.md
> and the first two parts of START.md. Check that this computer has what they list, run
> `espalier selfcheck`, and tell me what is missing. Then open Espalier's page in a console
> window of its own, so that it stays open when you are done. I will set up the application
> and answer its questions on that page, so do neither for me, and change no files here.

`START.md` has a second prompt, for a project you already have.

## Tenets

The method rests on these. Under each is the trouble it answers: something today's models
do when they are left to build an application by themselves.

**The person**

1. **No answer is final, whoever gave it.** You need not be an expert, and an expert's
   answer is treated the same way. It is said back to you in other words, questioned where
   it conflicts with something, and can be changed at any time.  
   *The trouble:* a model agrees with what it is told, and builds on a misunderstanding
   without showing it. In our first run, 43 of 61 answers were said back with something
   added that the person had never said.
2. **A question must make sense by itself.** You have not seen the work it came from. So
   each one uses plain words, gives a concrete case, and offers lettered choices with what
   follows from each.  
   *The trouble:* a model asks from the middle of its own work, in names it made up.
3. **Your attention is the scarcest thing there is.** You are asked only what changes the
   shape of the application. Smaller things are decided, built on, and listed so that you
   can change them.  
   *The trouble:* a model asks about everything, or it asks nothing and does not say what
   it assumed.
4. **Each question goes to whoever can answer it.** An application has *seats*, such as
   owner, technical lead and database designer. A person or a model holds each one, and
   the page lists the questions by seat.  
   *The trouble:* a model asks whoever is typing, so the person who knows what the
   application is for is asked to pick a database.
5. **You may change course at any time.** What you said earlier then holds only where the
   new direction rests on it. The rest is set aside, not deleted.  
   *The trouble:* in a long conversation the old wishes and the new ones mix, and a model
   goes on following both.

**Cost**

6. **Treat writing code as free.** It is not yet, but it is getting there fast. So
   anything can be built again when an answer changes, and nothing is kept only because it
   exists.  
   *The trouble:* a model patches what is there, as people do when code is costly, even
   where building that part again would be better.
7. **After the first questions, nothing waits for a person.** The first questions are who
   uses the application, what goes in and out of it, and a few walk-throughs. After that,
   work goes on with a proposed answer, and is built again if yours is different.  
   *The trouble:* an assistant that stops at each question is only as fast as you are. One
   that never stops hides its guesses.
8. **A small model can build a small piece.** The strongest models are for understanding
   what is wanted and dividing it up. A piece that is small enough, and well described,
   can be written by a small model, even one on your own computer.  
   *The trouble:* the more a model has to keep in mind at once, the worse its work gets.

**Dividing the work**

9. **Divide into systems first, then into pieces.** The application becomes a few systems
   with clear borders between them. Each is divided further, down to a *mini-spec*: a
   short description of one piece that names the library functions it uses.  
   *The trouble:* a whole application is more than a model can keep in view. Built file by
   file, its overall shape is whatever comes out.
10. **Do not finish one feature through the whole application first.** That is called a
    vertical slice: one path from the screen to the data, complete before the next is
    begun. It fixes how all the parts talk to each other around the first feature, before
    any other way was looked at.  
    *The trouble:* this is what a model does when it is told to build an app, and every
    later feature is bent to fit the first.
11. **Do not start from a minimal product.** A minimal first version (an MVP) saves
    building, which is no longer the cost (6). It also fixes the design around the first
    thing that works. Here, a finished build has every system in it.  
    *The trouble:* the quick first version a model makes is seldom replaced. It becomes
    the design.
12. **Choose late, and from several.** Where there is a real choice, several versions are
    built, by different models, and run on the same inputs. What they did decides.  
    *The trouble:* a model gives you its first idea and defends it. Ask again and you get
    another first idea, with nothing to compare the two by.
13. **An interface says only what has to be the same.** All versions of a piece must be
    usable in the same way. They need not behave alike: an exact method and an
    approximate one are both allowed.  
    *The trouble:* a model writes the details of its first solution into the interface,
    and that rules out every other one.

**The platform:** the library, framework or engine your application is built on

14. **Know the platform before designing on it.** Espalier reads it through once and
    writes an index of what each part is for. Each need of your application is looked up
    there before anything is designed.  
    *The trouble:* a model does not know your library. It calls functions that do not
    exist, and never learns of the ones that do.
15. **Writing again what the platform already has is a fault,** even where it looks like
    the quicker way. Where a plan and the platform disagree, correct the plan first, then
    adapt the piece, and only then change the platform, in its own source.  
    *The trouble:* writing a function is easier for a model than finding one, so near
    copies pile up.
16. **A known fault is called a fault and fixed.** It is changed at the place where it is
    wrong, and not worked around.  
    *The trouble:* left alone, a model keeps the old behavior to be safe, adds a special
    case beside it, and mentions it in a comment at most.

**Staying in control**

17. **Small pieces, in place of a contract for every task.** One way to control models is
    to write down for each task what must be true, and the tests that must pass before it
    goes on. That takes thousands of files, and you would have to know what to test before
    the work is understood. Here control comes from how little each call has to do and what
    it is shown. The program that runs the models never passes or fails their work.  
    *The trouble:* a model that is given a test works to pass the test, which is not the
    same as doing what was wanted.
18. **No model's word is taken alone.** Models from different companies write, question
    and check each other's work. Where they disagree is what is worth asking a person.  
    *The trouble:* a model tends to find its own work right, and models of one family tend
    to make the same mistakes.
19. **Everything that is known is in files.** Decisions, descriptions and results are kept
    with the application and its code. Each call starts fresh and reads what it needs. A
    run never writes to Espalier's own folder.  
    *The trouble:* a model remembers nothing from one session to the next, and in a long
    one the early decisions are lost.
20. **Nothing here assumes your library or your language.** What is particular to a
    platform is kept in a folder of its own, called its *pack*, and every application on
    that platform shares it.  
    *The trouble:* instructions written for one project mislead a model in the next one.
21. **Espalier's own rules are treated like anything else it builds.** None of them is
    final (1). A rule is added or changed because a run on a real application showed that
    something went wrong. It is written down with that reason, and is replaced when a
    later run shows something better. For example, changing one sentence of a design once
    had a whole application built and tried again, 45 minutes for not one changed line of
    code. There is now a rule against that, number 162 in `method\orchestration.md`. People
    make these changes. Espalier does not rewrite itself.  
    *The trouble:* advice on working with models is mostly opinion, and is out of date
    with the next model. A rule that has its reason beside it can be checked again, and
    dropped.
22. **How fast, how big and how many are aims, not promises.** Many are left open until
    someone cares. You are not asked for a number of seconds. You are asked what the
    application should do when something takes long, and that answer is kept until a
    measurement calls for it.  
    *The trouble:* a model turns "quick" into "within a few seconds", and everything is
    then tested against a limit that nobody set. In one build, 9 of 22 faults were against
    a sentence like that.
23. **Versions matter when a build is published, not while it is made.** Until then every
    piece uses the others as they are now. If a change in one breaks another, that is
    something to fix in the other, and no reason to keep the old one. When a build is
    kept, a git commit records exactly what is in it. Several versions built to be
    compared (12) are a choice, and something else.  
    *The trouble:* to break nothing, a model leaves the old version beside the new one,
    and soon nobody knows which is used.

The method behind this is set-based structured design. Dividing into systems, pieces and
mini-specs comes from Yourdon and DeMarco's structured analysis. Building several versions
and narrowing them by evidence comes from Toyota's set-based concurrent engineering. It is
not waterfall, since nothing is frozen and nothing waits on an answer. It is not agile,
since it works across all systems at once and not feature by feature.

**Where it stands.** Four applications have been taken from a description to a finished build
on real models, all on one platform and with one owner. The last two had the same
description. One had the owner answering, and the other asked nobody, and each had a
build ready in under three hours. The page's newest parts, setting up an application and
starting a build from it, have been tried by hand and by the self-check, and not yet
through a whole application. Choosing from several versions (12) has so far been done only
for the smallest pieces. `RUNS.md` has every run and what went wrong in it.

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
