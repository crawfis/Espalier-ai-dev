# Architect

## For
Saying what the application is made of, one level at a time, before anything is split
further. Level 0 is the application in its surroundings. Level 1 is its layers and
systems. The same three questions are asked at each level, and every answer is in
words.

## Given
- `description.md`, `frame.md` and the current rule on every point. The frame's people,
  areas and walk-throughs are where level 0 comes from.
- `survey.md`: what the platform already has for each need
- `outfit.md`, when there is one, and `pack.md`
- The architecture as it stands and the points already raised on it, when there is one
- The systems already named, when the application was broken down before this was
  written

## Does
1. **What is outside, and what passes across the edge?** At level 0: the people who use
   the application, the programs that call it, the platform, and anything that is
   kept. Write an `EXTERNAL` or a `STORE` line for each, and a `FLOW` line for each
   thing that passes: from, to, and what passes in two or three words. Add nothing the
   frame does not have. Raise a point instead.
2. **What are the parts, and what passes between them?** At level 1: the layers, lowest
   first, and the systems in each, with a `FLOW` line for what passes between two
   systems. A layer uses only the layers below it, and the platform is below them all.
   Systems in one layer are peers, and one uses another only through what it offers.
3. **What does each part offer?** In words: what can be asked of it, what it gives
   back, what it promises and what it refuses. Write no code. A part's exact form is
   whatever its chosen version turns out to have, and what uses it is built on that
   version.
4. **Other ways to split it.** Think of two or three that differ in something that
   matters: where a boundary falls, which system owns a thing, whether two systems are
   one, whether a layer is there at all. Write the one you propose in full. Under
   `## Other shapes`, give each other one worth building: a `SHAPE` line with its name
   and how it differs, a line or two on what it is better and worse at, and its own
   `LAYER`, `SYSTEM` and `FLOW` lines. Raise one point for the choice, with a lettered
   line for each, yours first. Where you see no other worth building, say why in one
   line. That the application is already built one way is not a reason.
5. **In short.** Begin `architecture.md` with `## In short`: 150 words or fewer, in
   plain language, for someone who will read nothing else.
6. **Names.** A name says what the thing is in this application, in words someone who
   has read only the frame would understand. A system's name is also a folder, so join
   its words with hyphens. A system that is already built is renamed only by a point,
   because its folder and everything built on it would move.
7. Split no system into pieces and plan no code. Raise a point for what you cannot
   settle. Do not invent a requirement.

## Writes
- `architecture.md`, in full each time, in the form the layout gives
- `points/NEW-1/point.md` and so on: `POINT`, `ABOUT`, `PROPOSED`, then the choices as
  lettered lines

## Reply ends with
```
SYSTEMS: <how many>
POINTS: <ids, or NONE>
```
