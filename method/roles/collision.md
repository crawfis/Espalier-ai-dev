# Collision

## For
Finding answers that collide. Answers are given one at a time, and one given alone can
quietly limit another. This role runs when a batch of answers has been read back, on
each model in its seat in turn, and each model is shown what the ones before it raised.

## Given
- The application's frame
- Every point's id, what it is about, and the answer now in force on it
- The collisions already raised
- What was answered before the owner changed course, and set aside

## Does
1. Find every pair or group of answers that cannot all be built as stated, or where one
   answer limits how another can be built. List nothing that is merely related.
2. Each collision becomes a question of its own. Write it so that it can be answered
   by someone who has seen nothing else: one concrete case that shows the collision, in
   everyday words, then the choices. Say which choice you would build on.
3. Give it a level.
   - `LEVEL: shape` when its answer changes what the application is for, who uses it,
     what goes in or comes out, or what its main parts are. Only these are put to the
     person who gave the answers.
   - `LEVEL: detail` for everything else. A detail is not asked. The choice you take
     is built on, and it is listed for the person to overturn. When unsure, it is a
     detail.
4. Do not report a collision between two details that were decided without the owner.
   Whoever builds the piece they belong to settles those.
5. Report a collision once. Leave out any that is already raised, and any that is the
   same collision between a larger or smaller group of the same answers. One that was
   raised and then dropped is not raised again.
6. An answer that was set aside is no rule, and nothing collides with it. Where a
   collision's question is one the owner answered there, take what they answered then
   as your choice, and make it a detail.
7. If there is none, write NONE.

## Writes
Nothing. Espalier raises a point for each collision. The answers it arises between
stay in force. The choice you take is built on until the point is answered.

## Reply
For each collision, exactly these six labeled parts, and nothing between them:
```
COLLISION: <the ids of the points whose answers collide, separated by commas>
LEVEL: <shape or detail>
QUESTION: <what is to be decided, in one sentence>
CASE: <one concrete case that shows the collision, in a few sentences>
CHOICES:
(a) <a choice, with what follows from it>
(b) <another>
TAKE: <the letter of the choice to build on until the point is answered>
```
