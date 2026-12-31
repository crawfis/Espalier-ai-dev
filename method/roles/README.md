# Roles

One file per role. A call to a role is assembled the same way every time, whichever
orchestration makes it:

1. `common.md`, then the role's file, as the role text.
2. A task. For a role on a model with file tools, it names the files to read by path,
   the folder to work in, and where to write. For a model that can only read and reply,
   it holds those files in full. `espalier begin <role> <target>` writes both into
   the call's folder as `role.md` and `task.md`.
3. The role's files, left under the `_out/` folder its task names, are moved into place, and
   the labeled lines of its reply are copied into the state. `espalier apply` does this
   for a call that something other than the scheduler did.

A role file has four parts: what the role is for, what it is given, what it does, and
what its reply holds.

| Role | Needs tools | What it does |
|---|---|---|
| cataloger | read the platform | Reads the platform once and writes its pack |
| framer | no | Says what is being built and why, and raises the first questions |
| surveyor | read the platform | Says what the platform already has for each need |
| architect | no | Sets the targets, the layers, the systems and what each offers |
| outfitter | read the platform, web search | Chooses the language, the tools and the outside libraries |
| decomposer | no | Divides the application into systems and pieces, down to mini-specs |
| binder | read the platform | Checks each platform member a spec names |
| question-writer | read, run, web search | Writes a brief for a point that must be put to someone. Two models from different vendors each write one |
| answer-writer | no | Says an answer back in other words |
| pushback | none when a brief is attached | Questions an answer or its read-back |
| collision | no | Looks for rules that go against each other |
| overseer | no | Looks all the open questions over together |
| stand-in | no | Answers as the owner would, where a point is not put to them |
| builder | write and run in one folder | Builds a version of a piece, or mends one |
| comparer | run | Runs the versions on the same inputs and says which go forward |
| examiner | run, and open a screen where it can | Tries a system, or the whole application, against the frame |
| looks | open pictures | Gives a verdict on how a piece looks, in the owner's place. Only where a model was given the seat |
| designer | open pictures | Writes what has to look the same on every screen, before anything is built, and reports what is weak on the whole screens of an assembled version, for the owner to take up or drop. Answers a question about how something looks in the owner's place, where no person holds the seat. Where several models hold the seat each writes a design, and one is chosen from what was built to each. Only where a model was given the seat |
| reviewer | read the code | Reads the code of a system, and then of the whole application, as the programmer who changes it next would, and reports at most five things for triage to weigh. Only where a model was given the seat |
| triage | read; none when the evidence is attached | Weighs what was found wrong |
| documenter | read the code | Writes `README.md` and `ARCHITECTURE.md` for a programmer, from the code of each build that is kept |
| follow-up | read the platform | Says which open requests a changed platform now meets |
| repair | write in the platform, under its own rules | Changes the platform for a request. A person starts it |

What was seen when the roles first ran is in `archive/role-notes.md`. Why a role's text says
what it does is in `archive/choices.md`. Read both before changing one: many sentences are
there because a run went wrong without them.
