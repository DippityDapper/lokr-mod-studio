#!/usr/bin/env bash
# Runs the Unity Editor in one of a few slots shared by every build lane and proof (Lab parity: built in
# lanes), at low CPU and disk priority, so work side by side leaves the machine room for other work. Waits for a free slot; a slot
# is freed when its Unity exits (the lock is held by the process itself, so a crash frees it too).
# Usage: UNITY=tools/unity-slot.sh tools/run-tests.sh ...   (UNITY_SLOTS, else the number in the slot folder's "count" file,
# read each time a slot is looked for, so it can be changed while lanes run; 3 by default. REAL_UNITY names the Editor)
set -u
dir="${UNITY_SLOT_DIR:-$HOME/.cache/lokr-build-lanes/slots}"
real="${REAL_UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$dir"
while :; do
  slots="${UNITY_SLOTS:-$(cat "$dir/count" 2>/dev/null || echo 3)}"
  for i in $(seq 1 "$slots"); do
    exec 9>"$dir/slot$i.lock"
    if flock -n 9; then
      exec nice -n 10 ionice -c 2 -n 7 "$real" "$@"
    fi
    exec 9>&-
  done
  sleep 10
done
