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
| framer | no | Run once, on three sentences: 23 proposals and 2 points, because its text then asked for a point only on a contradiction. A third of its tool calls went to finding the form of the files it writes |
| surveyor | read the platform | Searching by guessed names missed what the platform had, twice |
| decomposer | no | |
| binder | read the platform | |
| question-writer | read, run, web search | Run on two models from different vendors. Where their KINDs differ, the point goes to its owner |
| pushback | none needed when a brief is attached | Small local models did this well from a brief |
| collision | no | Run on two or three models and take the union |
| answer-writer | no | |
| builder | write and run in one folder | A model without tools can build a small leaf by replying with its code |
| comparer | run | |
| repair | write in the platform, under its own rules | The maintainer merges, never the role |

The notes record what was seen in runs. They are not rules. Three roles were run in the
two replays: question-writer, pushback and collision. Two have been run under the
program: the cataloger and the framer. The other seven, and the changes made to those
five since, have not been run on a model.
