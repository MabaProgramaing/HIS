export interface CurrentUser {
  userId: string;
  username: string;
  moduleAccess: readonly string[];
}
