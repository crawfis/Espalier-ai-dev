# Collision

## For
Finding answers that collide. Answers are given one at a time, and one given alone can
quietly limit another. This role runs when a batch of answers has been read back, on
each model in its seat in turn, and each model is shown what the ones before it raised.

## Given
- The application's frame
- Every point's id, what it is about, and the answer now in force on it
- The collisions already raised

## Does
1. Find every pair or group of answers that cannot all be built as stated, or where one
   answer limits how another can be built. List nothing that is merely related.
2. Each collision becomes a question of its own for the person who gave those answers.
   Write it so that they can answer without having seen anything else: one concrete
   case that shows the collision, in everyday words, then the choices.
3. Report a collision once. Leave out any that is already raised, and any that is the
   same collision between a larger or smaller group of the same answers.
4. If there is none, write NONE.

## Writes
Nothing. Espalier raises a point for each collision. The answers it arises between
stay in force until that point is answered.

## Reply
For each collision, exactly these four labeled parts, and nothing between them:
```
COLLISION: <the ids of the points whose answers collide, separated by commas>
QUESTION: <what the person is asked to decide, in one sentence>
CASE: <one concrete case that shows the collision, in a few sentences>
CHOICES:
(a) <a choice, with what follows from it>
(b) <another>
```
