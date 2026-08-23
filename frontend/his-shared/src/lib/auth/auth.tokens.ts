import { HttpContextToken } from '@angular/common/http';

/**
 * Marks a request as exempt from the auth interceptor's token-attach and 401-refresh-retry
 * behavior -- used by the login/refresh/logout calls themselves, which must never recurse.
 */
export const SKIP_AUTH = new HttpContextToken<boolean>(() => false);
