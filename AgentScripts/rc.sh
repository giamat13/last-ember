#!/bin/sh
# recompile the open project and wait; prints only errors
timeout 100 unity command script recompile --project-path . >/dev/null 2>&1
for i in $(seq 1 60); do s=$(timeout 20 unity command script recompile_status --project-path . 2>&1); echo "$s" | grep -qE 'status: "?(completed|up_to_date)' && break; sleep 1; done
echo "$s" | grep -E "failed|error|compilationFailed" | cut -c1-600
echo "$s" | grep -q "failed: false"
