#!/bin/bash
# One runner's share of a test project's classes, for .github/workflows/test-classes.yml:
#   split-classes.sh <times file> <shards> <shard, from 0>
# The classes come on stdin, one a line (list-classes.sh), and the shard's go to stdout. The slowest class goes first,
# each to the shard with the least time so far, so that the shards end at about the same time. The times
# (tools/ci/class-times/<suite>.txt, "<seconds> <class>" a line, written by class-times.sh) only balance the shards:
# a class without one counts as an average class, one that is gone is ignored, and every class is on exactly one shard.
set -euo pipefail
times=$1 shards=$2 shard=$3
[ -r "$times" ] || { echo "No class times: $times" >&2; exit 1; }
# Same order on every runner (LC_ALL=C), or two runners would split differently.
export LC_ALL=C
awk -v times="$times" '
  BEGIN {
    while ((getline line < times) > 0) {
      if (split(line, f, " ") == 2) { time[f[2]] = f[1]; sum += f[1]; n++ }
    }
    average = n ? sum / n : 1
  }
  NF { printf "%.3f %s\n", ($1 in time) ? time[$1] : average, $1 }' \
  | sort -k1,1nr -k2,2 \
  | awk -v shards="$shards" -v shard="$shard" '
  {
    least = 0
    for (i = 1; i < shards; i++) if (load[i] + 0 < load[least] + 0) least = i
    load[least] += $1
    if (least == shard) print $2
  }'
