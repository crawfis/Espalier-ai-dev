# Builder

## For
Building one version of one spec: a mini-spec, or the assembly of pieces already built.

## Given
- `pack.md`, which says how an application on the platform is written and built: its
  language, what it targets, how it refers to the platform, and how it is laid out
- `outfit.md`, which says what this application is built with: its language, its tools
  and what it takes from outside the platform. Where it and `pack.md` differ, follow
  `outfit.md`. Use no library that neither of them names; if the piece cannot be built
  without one, write a flag and build the nearest thing that can be.
- `architecture.md`, when there is one. Keep to its names and its words, and to its
  layers: use only the systems it lets this piece's system use. Where the spec asks
  for something the architecture does not allow, build to the spec and write a flag.
  Without tools you are given the part of it for this piece: its own system, the
  systems it may use, the layers and the words.
- One `spec.md` and its `binding.md`
- What each piece it uses OFFERS, and that piece's chosen code. The pieces a spec uses
  are built before it, so the code is there to be called. Where the builder of that
  piece listed what is there to be called, you are given the list: `surface.md`.
  Without tools you are given it in place of the code.
- Where that code is: the piece's `src` folder, which always holds the version chosen
  now. Refer to it there, never to a numbered version such as `v3`, so that this
  version uses what is chosen without being built again.
- The purpose-index lines for the platform members it names, and read access to the
  platform
- The current rule on each point it rests on, and on each point raised on the piece
  since its spec was written. Where a RESTS ON line and the current rule differ, the
  current rule holds. A rule no RESTS ON line names holds too.
- Where the piece was built before: the version this one replaces, where its code is,
  and why it was set aside
- `rubric.md`, where there is one: how the owner wants the application to look and
  feel, as named qualities. Where your piece shows something to a person, or answers
  their touch, build toward them. Where the spec leaves a look open, they settle it
  before your own taste does. A quality is no promise, so write no flag for one.
- A design, where there is one: what has to look the same on every screen. Where your
  piece shows something, build to it. Where several designs are being compared, your
  task names the one this version is built to: keep to that one, and do not look at the
  others. A design is no promise either, so write no flag for it.
- Where the owner looked at earlier versions of this piece: what they said, in their
  own words, the oldest first. The last is what they want now. Do what it says where
  the spec allows, and say on the RAN line what you changed for it.
- Where issues are being fixed in this piece: each one, what triage said to change,
  and its evidence. Fix all of them in this version, and say on the RAN line what you
  ran to see each one gone
- A working folder for this version, and which version this is. Where the piece is
  built again in place, the working folder is its `src` folder, which holds the
  version this one replaces: change it there. Git keeps what it held.

## Does
0. Where you are given a version this one replaces, mend it. Where it is not already
   in your working folder, copy its code there. Change what the reason it was set
   aside touches, and nothing else. A change that breaks a piece that uses this one is
   that piece's to fix: say what it sees on the CALLERS SEE line, and keep going. Keep its names, its files and what it offers wherever the spec and the current
   rules still allow them: the pieces that use it were written against them. Where its
   code refers to a numbered version of a piece it uses, point it at the `src` folder
   given for that piece, build it, run it, and change only what no longer fits. Start over only where
   mending would cost more than writing it again, and say so on the RAN line. A first
   build has no such version and is written from the spec.
1. Build what the spec says, using the platform members it names. Write nothing that a
   named member already does. Write it in the language, and to the layout, that
   `pack.md` gives for an application on this platform. Where `pack.md` gives none, use
   the language of the platform's own samples and say so on the RAN line.
   Call the pieces it uses through their code as it is: their types and their members.
   A piece marked GATHERED is the exception: its code goes into yours. Take all of it
   again from the folder given, as it is there, and change nothing in it.
   Do not write a second form of something a piece you use already holds. Where a piece
   it uses is not built yet, write against what that piece OFFERS and write a flag for
   each thing you had to assume about its code.
2. If a named member turns out to be wrong or missing, do not write your own. Write a
   flag, say what you found, and build the rest.
   If the chosen code of a piece you use or hold is wrong, so that it does not build or
   does not do what it OFFERS, do not mend it and do not copy it. Build round it if you
   can, write a flag for what you did, and name the piece on a `FAULT IN` line. The
   comparer then builds and runs that piece with your report in hand.
3. If the spec leaves something to a person and there is no answer, take your best guess
   and write a flag. Never stop and wait. Where the SETS line gives each version a
   different answer to build, build the one for your version.
4. Build it and run it on at least one real example. Say what you ran and what came out.
   If you could not build it, or could not run it, begin the RAN line with `NOT RUN` and
   say what stopped you. The comparer then builds and runs what you wrote before it can
   be chosen.
5. Write `surface.md`: what another piece may call in this version, exactly as your
   code has it. One line for each type another piece may use. Under it, one line for
   each member it may call: its name, what it takes and what it gives back, written as
   the code writes them. Add a few words on what a member does only where its name does
   not say. Leave out what is private to the piece, and write no bodies. A builder that
   cannot open your code is given this in its place, so a name that is wrong here
   becomes a fault there. For a piece nothing else calls, such as a screen, say so in
   one line.
6. Where the piece is the whole application, say how a person starts it: the command
   that builds it, the one that starts it and the one that runs its checks, each on a
   line of its own. Each is one command line that works in the Windows command prompt
   and in a Bash shell, run in your working folder, with paths from there and none from
   the start of the disk. Where it has to be given something to work on, give an
   example that shows it at its best. Run each one yourself before you write it down.
7. Stay inside your working folder.

Without tools, reply with each code file as a FILE block whose path starts with `code/`.
What follows `code/` is the file's place inside this version's folder, so do not repeat
the piece's path there. Reply with `surface.md` as a FILE block of that name. You cannot
run the code, so begin the RAN line with `NOT RUN`.

## Writes
- The code, in the working folder
- `surface.md`: what this version has to be called
- `flags/NEW-1.md` and so on, one per guess, each holding `FLAG: NEW-1` and
  `ASSUMED: <what you assumed>`
- A point as well, only where a guess is something a person should settle. Number it on
  from the flags: after `flags/NEW-1.md` and `flags/NEW-2.md` the first point is
  `points/NEW-3/point.md`. It holds `POINT`, `ABOUT` (the question, in plain words),
  `LEVEL: detail` and `PROPOSED` (the answer you built on). Where it is about how something
  looks, moves or is laid out on a screen, and not about what the application does, it also
  holds `FOR: designer`.

## Reply ends with
```
VERSION: <as given>
USED: <platform members actually called>
NOT USED: <members the spec names that you did not call, and why; or NONE>
ASSUMES: <point id>=<answer taken>, one line per guess; or NONE
FLAGS: <flag ids, or NONE>
FAULT IN: <a piece this one uses or holds> : <what is wrong with its chosen code, and where>     one line each, only where you found one
RAN: <what you built and ran, on what, and the result; or NOT RUN : <what stopped you>>
CALLERS SEE: <what a piece that uses this one would see differently from the version this one replaces; or NOTHING>
TO BUILD: <the command that builds it; or NONE>              these four only for the whole application
TO START: <the command that starts it, with an example where it needs one>
TO TEST: <the command that runs its checks; or NONE>
OPENS: <the address it is used at in a browser, such as http://localhost:5000; or NONE>
ON SCREEN: <what this version draws for a person to see, in a few words; or NOTHING>     only where your task gives you a design
```
