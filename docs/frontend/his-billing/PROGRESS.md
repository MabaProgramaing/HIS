# Progress tracker

The progress tracker for this spec lives in one place, covering both sides:
[`docs/backend/Billing/PROGRESS.md`](../../backend/Billing/PROGRESS.md).

It's kept backend-side because the spec's own §229 "Sequence of Implementation" and Final
Instruction mandate building backend-first (Domain → ... → APIs → UI) — so `his-billing` frontend
work doesn't start until the tracker's Step 18 (UI), by which point enough of the backend exists
to build a real UI against instead of another placeholder.
