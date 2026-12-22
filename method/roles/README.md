# Roles

One file per role. A call to a role is assembled the same way every time, whichever
orchestration makes it:

1. `common.md`, then the role's file, as the role text.
2. A task. For a role on a model with file tools, it names the files to read by path,
   the folder to work in, and where to write. For a model that can only read and reply,
   it holds those files in full. `espalier begin <role> <target>` writes both into
   the call's folder as `role.md` and `task.md`.
3. The role's files, left under `_out/` in its working folder, are moved into place, and
   the labeled lines of its reply are copied into the state. `espalier apply` does this
   for a call that something other than the scheduler did.

A role file has four parts: what the role is for, what it is given, what it does, and
what its reply holds.

| Role | Needs tools | Notes from the two replay runs |
|---|---|---|
| cataloger | read the platform | Run once, on a platform of 26 libraries: 44 calls. Until its text said otherwise it split a large sample into four parts and listed the sample's types beside library members |
| framer | no | Run once, on three sentences: 23 proposals and 2 points, because its text then asked for a point only on a contradiction. A third of its tool calls went to finding the form of the files it writes. Told to raise a point for each proposal, it raised 10, then 7 more over seven rewrites, and the frame grew to 10,949 words. It now marks details, aims at a frame of about 600 words, and drops points when the owner changes course. On its first change of course it kept 15 earlier answers as rules and named 6 of them in the new frame. Its frames since have run from 600 to 709 words, and in one call it spent time cutting a draft to fit, so the length is now given as a goal. It now sets aside what the new frame does not rest on |
| surveyor | read the platform | Searching by guessed names missed what the platform had, twice |
| outfitter | read the platform, web search | Added after the first piece built came back in a language the platform does not use: the pack named one only for the platform's own samples, and nothing said what this application is built with. Run once, after the breakdown: 7 points for 7 lines, 5 decided as details and 2 asked. One detail added a test project to every version, which the pack does not ask for |
| architect | no | Added after the first build on models, where the breakdown named five systems in one call, no spec but one spoke of a layer, no interface between systems was written down or offered in more than one form, and 73 guesses by builders about each other's pieces were left held. Run once, by hand, on the application already built: 630 seconds and 5,465 words. Three layers, the five systems with what each offers as signatures, and one change to the shape: two systems of one layer no longer use each other. It gave no interface in more than one form, having been shown what was already built, and its text now asks why where it gives one |
| decomposer | no | In the first build on models it gave every system one version and wrote no alternative spec at any level |
| binder | read the platform | Asked to check 17 bindings again after the platform changed, it rewrote 16 with 1 to 26 lines changed and left every spec as it was |
| question-writer | read, run, web search | Run on two models from different vendors. Where their KINDs differ, the point goes to its owner |
| pushback | none needed when a brief is attached | Small local models did this well from a brief. Under the program, judging the typed answer alone, the three models sent back 7 of 10 answers, often asking what the read-back had settled. It now judges the read-back. Under that text it sent back two of four answers, each on one model's objection. Over 61 answers it made 25 objections, 22 of them to what the read-back had added and not to the answer. It now says what an objection is against, and gives choices with a question |
| collision | no | Run on two or three models and take the union. Under the program it found the collisions the test was chosen for. Its notes ran into each other and were listed under every point they named, so each is now a question of its own. Of five findings in the next run, two were folded into another's point for lying between the same answers, and lost their case and choices. A finding is now folded only when it repeats a question word for word. In the first full run all 8 checks raised at least one question, 16 in all, some of them between answers to earlier collisions. It now says whether a collision is a detail, and which choice it takes |
| answer-writer | no | Under the program it spelled out what a short answer implied, which is what the collision check then caught. It read "unsure" back as a rule, so it now marks a choice left open, and did so on the one answer that left it open. In 43 of 61 read-backs it added something the person had not said, and it read a change of course as a choice left open. It now adds less, hands on what goes beyond the point, and writes a read-back again when another model objects to it |
| overseer | no | Added after the first full run, where questions raised one at a time by roles that did not see each other's asked the same thing more than once. Run once, on three open questions: it settled two from answers the owner had already given and kept one. Both rules it wrote carried a default the owner had not stated, marked ADDED inside the rule, which its text does not allow |
| stand-in | no | Added after a session stood in for the owner on the trial application's overnight run: of 58 points, 17 were of shape, and it overturned about 25 details the roles had decided, some from the owner's record and some on its own judgment. Replayed once, on 55 of those points: it answered as the session had on 45 and nearly so on 5. The 5 it answered otherwise were points the owner's record did not settle, and the one it was unsure of would have been put to the owner |
| builder | write and run in one folder | A model without tools can build a small leaf by replying with its code |
| comparer | run | Run ten times in the first build on models. It found a fault in four versions, by running each on hundreds of generated inputs. One call waited 13 minutes on a command that never ended and came back without its last lines, and the question it had written was left in the state, with no question line, beside the same question from the second try. Where both versions went forward, in five of five it named the first one first |
| examiner | run, and open a screen where it can | Added after the first build on models, where every piece was chosen and nothing had run the whole against what was asked for. Run once: 128 seconds, 14 of the frame's promises tried, and one fault, between two systems, which was the result the build's own example had left unexplained. Its two questions had no lettered choices, which its text now asks for. It said it had not opened the screen |
| triage | read; none needed when the evidence is attached | Added after the first whole build with nobody answering, where every fault the examiner named sent a piece back, at least 9 of its 22 faults were against a promise nobody had asked for, and nothing brought two findings about one piece together. Not run on a model |
| follow-up | read the platform | Added after the first build on models, where 100 requests stayed open across two changes of the platform and a second reading of the catalog closed none. Run once, on 67 of those requests, at a median of 12 seconds each: it closed 32, took 222 items off 22 more, and found nothing met in 13. Six of its verdicts were checked by hand and were right |
| repair | write in the platform, under its own rules | The maintainer merges, never the role. Run once, on a defect, with the maintainer's word on how to meet it: it did as told, followed the platform's rules, and stopped at a commit on its branch because those rules let it push only when asked |

The notes record what was seen in runs. They are not rules. Three roles were run in the
two replays: question-writer, pushback and collision. Twelve have been run under the
program: the cataloger, the framer, the surveyor, the decomposer, the binder, the answer
writer, pushback, collision, the overseer and, once each, the outfitter, repair and the
builder, the builder on a model without tools. The first build on models has since
run the builder with tools and the comparer. The examiner and the architect have each run once on a
model. The texts of the framer, pushback, collision
and the answer writer have changed since they ran. Of the changed texts, the answer
writer's and the framer's have each run on one change of course, where the answer
writer handed the owner's words on and the framer dropped 15 of 33 points and kept the
frame to 600 words. Pushback's has run on one answer, which all three models accepted,
so no objection has yet said what it is against. Collision's has not run.
