interface DecodedJwt {
  sub: string;
  exp: number;
  permission?: string | string[];
  [claim: string]: unknown;
}

/** Decodes a JWT payload without verifying the signature -- verification is the server's job. */
export function decodeJwtPayload(token: string): DecodedJwt | null {
  const parts = token.split('.');

  if (parts.length !== 3) {
    return null;
  }

  try {
    const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
    const json = decodeURIComponent(
      atob(base64)
        .split('')
        .map((c) => '%' + c.charCodeAt(0).toString(16).padStart(2, '0'))
        .join(''),
    );

    return JSON.parse(json) as DecodedJwt;
  } catch {
    return null;
  }
}

export function getPermissionsFromToken(token: string): string[] {
  const payload = decodeJwtPayload(token);

  if (!payload?.permission) {
    return [];
  }

  return Array.isArray(payload.permission) ? payload.permission : [payload.permission];
}
