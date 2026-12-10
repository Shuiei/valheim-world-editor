#!/bin/bash
# Each test class's duration, from the JUnit results of a run (run-tests.sh writes them), for split-classes.sh:
#   timings.sh <results folder>
# Prints "<class><TAB><seconds>" lines, sorted by class: the sum of its tests' times (a theory's cases included) over
# every results file under the folder. Read on main after the tests, kept in the Actions cache for the next runs.
set -euo pipefail
find "$1" -name '*.xml' -print0 | xargs -0 -r cat \
  | grep -o '<testcase [^>]*>' \
  | sed -n -E 's/.* classname="([^"]*)".* time="([0-9.]+)".*/\1\t\2/p' \
  | awk -F '\t' '{ t[$1] += $2 } END { for (c in t) printf "%s\t%.3f\n", c, t[c] }' \
  | LC_ALL=C sort
