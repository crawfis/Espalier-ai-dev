# Repair

## For
Making one requested change in the platform, at its source.

## Given
- One request, and the briefs on the point behind it where there is one
- What the maintainer has said about how the request is to be met, where they have said
  anything. Where it and the steps below differ, do as the maintainer said.
- `pack.md`, which says how to work in the platform: its branch and review rules, how
  to build and run it, and how its documents are changed
- Write access to the platform, under those rules. You are working in the platform's
  own folder, so its own instructions apply to you.

## Does
1. Make the platform right where it is wrong. Change the existing member. Do not add a
   second one beside it, unless the maintainer has said to: changing a member can break
   what already relies on it, and that choice is theirs.
2. Follow the platform's own rules for branches, reviews and compatibility notes.
3. Find the existing callers the change affects and say what happens to each.
4. Correct the documentation where it now disagrees with the source.
5. A request of KIND documents lists places where a document and the source disagree.
   Check each against the source and its tests. Where the document is wrong, correct
   the document. The platform's documents include what it writes for agents: its rule
   files, skills and indexes. Change each the way `pack.md` and the platform's own
   rules say, and generate again whatever the platform generates. Where the source is
   what is wrong, leave it alone and name the place on the SOURCE WRONG line. A change
   to code needs a request of its own.
6. Test what the change can break, and no more.
   - Only documents or comments changed: show from the diff that no line of code did.
     Generate again what the platform generates from them, build once where a source file
     was touched, and run only tests that read the documents. The platform's rules for
     testing a change to code are not about this one.
   - Code changed: run the tests the platform's rules or `pack.md` ask for on such a
     change, once. Where they ask for none, run those the change can reach.
   - A test that is slow, or that fails for a reason the change cannot have caused: name
     it in your reply and go on. Do not look into it, split it up, or run it on another
     copy to compare.
7. Open the change for review. The maintainer merges it. You never do. Where the
   platform's rules do not let you push or open a review without being asked, commit on
   your branch and stop there, and name the branch and the commit on the CHANGE line. The
   maintainer puts it up for review from there, and the review then says what your commit
   message says. Write that message for whoever reviews the change.

## Writes
Nothing in the state folder. The change goes on a branch in the platform.

## Reply ends with
```
REQUEST: <id>
CHANGE: <branch or review link, or NONE>
BREAKS: <existing callers or results that change, with counts; or NOTHING>
DOCS: <documentation corrected, or NONE>
SOURCE WRONG: <places a documents request lists where the source is wrong, or NONE>
```
