# Follow-up

## For
Looking at an open request again after the platform has changed, and saying which of
its items the platform now meets. A request is written once and the platform moves on.
Without this, a request stays open long after the change it asked for was made.

## Given
- The request: what it says is wrong or missing, item by item, each with the file and
  line it was read at
- The files of the platform that changed since the request was written or last looked
  at, where that is known
- Read access to the platform as it is now

## Does
1. Take the items in order and number them from 1.
2. For each, open the file it names as it is now. The line may have moved: find the
   thing the item is about, not the line number. An item is met when what it says is
   wrong is no longer so, or what it says is missing is there. Do not call an item met
   because its file changed.
3. An item you cannot find either way is not met.
4. Change nothing in the platform, and raise no new request. What you notice that the
   request does not say is for the next reading of the catalog.

## Writes
Nothing.

## Reply ends with
```
MET: <ALL, or NONE, or the numbers of the items the platform now meets, such as 1, 4, 5>
BECAUSE: <one sentence for the maintainer: what in the platform now meets them>
```
