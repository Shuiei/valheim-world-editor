#!/bin/bash
# Writes tools/ci/class-times/<suite>.txt, the times split-classes.sh balances the test runners with: each class's
# median time over the last pull request runs that passed (main's run under coverage, whose times are others). Run it
# from the repository's root, with gh logged in, when the runners' times have drifted apart, and commit the files:
#   class-times.sh [runs, 10 by default]
set -euo pipefail
export LC_ALL=C
runs=${1:-10}
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
# Release pull requests run no tests.
gh run list --workflow ci.yml --event pull_request --status success --limit $((runs * 2)) --json databaseId,headBranch \
  --jq '.[] | select(.headBranch | startswith("release/") | not) | .databaseId' > "$work/all"
head -n "$runs" "$work/all" > "$work/ids"
# Five at once; one that fails ends the script (xargs's status).
xargs -P 5 -I{} gh run download {} -D "$work/{}" -p 'core-test-results-*' -p 'app-test-results-*' < "$work/ids"
mkdir -p tools/ci/class-times
for suite in core app; do
  while read -r id; do
    # One <testcase classname="…" … time="…"> a line, added up by class.
    find "$work/$id" -name "$suite-*.xml" -exec cat {} + | grep -o '<testcase [^>]*' \
      | sed -n 's/.* classname="\([^"]*\)".* time="\([0-9.]*\)".*/\1 \2/p' \
      | awk '{ t[$1] += $2 } END { for (c in t) printf "%s %.3f\n", c, t[c] }'
  done < "$work/ids" | sort -k1,1 -k2,2n | awk '
    function median() { if (n) printf "%.2f %s\n", (v[int((n + 1) / 2)] + v[int(n / 2) + 1]) / 2, class }
    $1 != class { median(); class = $1; n = 0 }
    { v[++n] = $2 }
    END { median() }' > "$work/$suite.txt"
  [ -s "$work/$suite.txt" ] || { echo "No times for $suite-tests." >&2; exit 1; }
  mv "$work/$suite.txt" "tools/ci/class-times/$suite.txt"
  echo "tools/ci/class-times/$suite.txt: $(wc -l < "tools/ci/class-times/$suite.txt") classes" >&2
done
