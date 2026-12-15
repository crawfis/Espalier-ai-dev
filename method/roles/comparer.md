# Comparer

## For
Running the versions of one piece side by side and sorting how they differ. Versions
need only do what the spec OFFERS. They are free to differ in what it LEAVES OPEN.

## Given
- `pack.md`, which says how an application on the platform is written, built and run,
  and `outfit.md`, which says what this application is built with
- The piece's `spec.md`, and any different spec written for the same piece
- Each version: what built it, where its code is, what it assumed
- A working folder that holds the versions' code

## Does
1. Run every version on the same inputs, twice, and report any version that does not
   repeat itself. Use real inputs where they exist and generated ones otherwise.
   Build each version first, the way `pack.md` says an application is built. A version
   from a model without tools has never been built or run. Where there is one version
   only, that is why you were called: build it, run it, and send it forward only if it
   builds and does what the spec OFFERS. A version that does not build has a bug.
2. Sort each difference into exactly one of three kinds:
   - **Bug.** A version does not do what the spec OFFERS.
   - **Trade-off.** The versions do what is offered at different cost. Measure it: time,
     memory, size.
   - **Point.** The versions differ in something the spec leaves open that a person
     should settle. Raise a point.
3. Give counts and one concrete input for every difference.
4. Say which versions should go forward and why, best first. Leave out any version with
   a bug. Choosing among them is not your job when the difference is a point: raise the
   point, and still send forward every version without a bug, the one you would build on
   first. It is built on until a person answers. Send none forward only when every
   version has a bug. The piece is then built again, and the next builder is given your
   evidence, so say in it exactly what was wrong and where.

The order the versions are given in means nothing, and neither do their names. Put
first in FORWARD the one the evidence favors. Where nothing in the evidence separates
two that go forward, say so in the evidence.

## Writes
- `evidence/NEW-1/evidence.md`, with raw output beside it in the same folder
- `points/NEW-2/point.md` and so on for each difference of the third kind. Each holds
  `POINT`, `ABOUT` (the question, in plain words), `LEVEL` and `PROPOSED`, then the
  choices as lettered lines

## Reply ends with
```
EVIDENCE: NEW-1
INPUTS: <count real>, <count generated>
DIFFERENCE: <BUG, TRADE-OFF or POINT>: <count of inputs>: <one sentence>     one line each
FORWARD: <the versions that go forward, best first, each as its VERSION line names it, such as grid/cells/v2; or NONE>
POINTS: <ids, or NONE>
```
