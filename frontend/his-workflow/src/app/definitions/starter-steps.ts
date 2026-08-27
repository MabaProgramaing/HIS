/** Seed content for the steps editor: one direct-manager approval, which the builder can represent. */
export const STARTER_STEPS_JSON = `{
  "start": "step1",
  "steps": [
    {
      "key": "step1",
      "type": "Approval",
      "taskTitle": "Approve the request",
      "assignee": { "resolver": "DirectManager" },
      "policy": "Any",
      "disallowSelfApproval": true,
      "slaHours": 48,
      "next": "done"
    },
    { "key": "done", "type": "Terminal", "outcome": "Completed" }
  ]
}`;
