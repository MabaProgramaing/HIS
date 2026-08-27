/** Seed content for the steps editor so authors start from a valid, self-explanatory graph. */
export const STARTER_STEPS_JSON = `{
  "start": "managerApproval",
  "steps": [
    {
      "key": "managerApproval",
      "type": "Approval",
      "taskTitle": "Approve request from {{requesterName}}",
      "assignee": { "resolver": "ContextUser", "contextKey": "managerUserId" },
      "policy": "Any",
      "disallowSelfApproval": true,
      "slaHours": 24,
      "next": "done"
    },
    { "key": "done", "type": "Terminal", "outcome": "Completed" }
  ]
}`;
