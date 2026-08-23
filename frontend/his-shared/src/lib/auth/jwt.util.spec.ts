import { decodeJwtPayload, getPermissionsFromToken } from './jwt.util';

function makeToken(payload: Record<string, unknown>): string {
  const base64url = (obj: unknown) =>
    Buffer.from(JSON.stringify(obj)).toString('base64').replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

  return `${base64url({ alg: 'HS256', typ: 'JWT' })}.${base64url(payload)}.signature`;
}

describe('decodeJwtPayload', () => {
  it('decodes a well-formed JWT payload', () => {
    const token = makeToken({ sub: 'user-1', exp: 1999999999, permission: ['module:emr'] });

    expect(decodeJwtPayload(token)).toEqual({
      sub: 'user-1',
      exp: 1999999999,
      permission: ['module:emr'],
    });
  });

  it('returns null for a malformed token', () => {
    expect(decodeJwtPayload('not-a-jwt')).toBeNull();
  });
});

describe('getPermissionsFromToken', () => {
  it('returns an array when the permission claim is already an array', () => {
    const token = makeToken({ sub: 'user-1', exp: 1999999999, permission: ['module:emr', 'module:billing'] });

    expect(getPermissionsFromToken(token)).toEqual(['module:emr', 'module:billing']);
  });

  it('wraps a single permission claim into an array', () => {
    const token = makeToken({ sub: 'user-1', exp: 1999999999, permission: 'module:emr' });

    expect(getPermissionsFromToken(token)).toEqual(['module:emr']);
  });

  it('returns an empty array when there is no permission claim', () => {
    const token = makeToken({ sub: 'user-1', exp: 1999999999 });

    expect(getPermissionsFromToken(token)).toEqual([]);
  });
});
