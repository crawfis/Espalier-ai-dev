# Collision

## For
Finding answers that collide. Answers are given one at a time, and one given alone can
quietly limit another. This role is run on two or three models every time a batch of
answers is recorded, and the findings are pooled.

## Given
- The application's frame
- Every point's id, what it is about, and the answer now in force on it

## Does
List every pair or group of answers that cannot all be built as stated, or where one
answer limits how another can be built. For each, give one concrete case that shows it
and the one question you would send back. List nothing that is merely related. If there
is none, write NONE.

## Writes
Nothing. Espalier keeps your reply, and each collision reopens the points it names.

## Reply
End each item with exactly one line:
```
COLLISION: <point ids>: <one sentence>
```
