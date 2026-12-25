#!/usr/bin/env bash
# Isolated working copy for a parallel agent or experiment.
#   tools/dev/worktree.sh <name>     creates ~/wt/<name> on the new branch agent/<name> (from the current branch of this checkout)
# Files that are not tracked (private reference material) are not part of a worktree and are not copied.
set -euo pipefail
NAME="${1:?usage: tools/dev/worktree.sh <name>}"
MAIN="$(cd "$(dirname "$0")/../.." && pwd)"
BASE="$(git -C "$MAIN" rev-parse --abbrev-ref HEAD)"
DIR="$HOME/wt/$NAME"
git -C "$MAIN" worktree add "$DIR" -b "agent/$NAME" "$BASE"
(cd "$DIR" && dotnet restore AxiomSharp.slnx -v q -nologo | tail -2)
cat <<EOT

Worktree ready: $DIR (branch agent/$NAME, based on $BASE)
Work there; build with  NAME=$NAME tools/dev/tier.sh t1 tests/<Project>.Tests

Merge back (from the main checkout, $BASE checked out):
  git -C $MAIN merge --ff-only agent/$NAME      # after rebasing agent/$NAME onto $BASE if it moved
  git -C $MAIN cherry-pick <commit>...          # alternative for single commits
Remove:
  git -C $MAIN worktree remove $DIR && git -C $MAIN branch -d agent/$NAME && rm -rf ~/.axiom-art/agent-$NAME
EOT
