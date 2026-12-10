#!/bin/bash
# One shard's share of a test project's classes, balanced by their past durations:
#   split-classes.sh <classes file> <timings file> <shards> <shard>
# The classes file lists them one a line (list-classes.sh); the timings file has "<class><TAB><seconds>" lines, from
# main's last run (timings.sh), and may be missing or empty. Longest first, each class goes to the shard with the least
# time so far (a class with no timing, new since, counts as the known ones' average; with no timings at all, every class
# counts the same, so the shards get even counts). Ties go to the lowest shard and classes of equal time are taken by
# name, so every shard computes the same split. Prints this shard's classes, one a line.
set -euo pipefail
classes=$1 timings=$2 shards=$3 shard=$4
[ -s "$timings" ] || timings=""
awk -F '\t' -v n="$shards" -v me="$shard" -v tf="$timings" '
  BEGIN {
    # The timings, when there are any (an empty first file would leave FNR == NR on the classes).
    if (tf != "") { while ((getline line < tf) > 0) { split(line, f, "\t"); if (f[2] != "") t[f[1]] = f[2] + 0 } }
  }
  NF && !($0 in seen) { seen[$0] = 1; c[++k] = $0 }
  END {
    for (i = 1; i <= k; i++) if (c[i] in t) { sum += t[c[i]]; known++ }
    avg = known ? sum / known : 1
    for (i = 1; i <= k; i++) w[i] = (c[i] in t) ? t[c[i]] : avg
    # Insertion sort: longest first, then by name (a few hundred classes).
    for (i = 2; i <= k; i++) {
      x = c[i]; y = w[i]
      for (j = i - 1; j >= 1 && (w[j] < y || (w[j] == y && c[j] > x)); j--) { c[j + 1] = c[j]; w[j + 1] = w[j] }
      c[j + 1] = x; w[j + 1] = y
    }
    for (s = 0; s < n; s++) load[s] = 0
    for (i = 1; i <= k; i++) {
      best = 0
      for (s = 1; s < n; s++) if (load[s] < load[best]) best = s
      load[best] += w[i]
      if (best == me) print c[i]
    }
  }' "$classes"
