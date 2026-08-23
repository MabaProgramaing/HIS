export interface CurrentUser {
  userId: string;
  username: string;
  moduleAccess: readonly string[];
  /** Full permission set (e.g. "admin:roles:read"), decoded from the access token -- moduleAccess is just its "module:*" subset. */
  permissions: readonly string[];
}
