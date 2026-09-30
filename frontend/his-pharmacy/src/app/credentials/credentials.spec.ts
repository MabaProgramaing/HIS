import { PharmacyCredentialStatus, canLift, credentialState, credentialTone } from './credentials.models';

function row(overrides: Partial<PharmacyCredentialStatus> = {}): PharmacyCredentialStatus {
  return {
    appUserId: 'user-1',
    userName: 'Pat Pharm',
    employeeId: 'employee-1',
    credentialId: 'credential-1',
    credentialNumber: 'LIC-12345',
    issuingAuthority: 'National Pharmacy Board',
    expiryDate: '2027-01-01',
    credentialStatus: 'Verified',
    isExpiringSoon: false,
    isBlocked: false,
    blockingReason: null,
    suspensionId: null,
    suspendedFrom: null,
    suspensionNote: null,
    ...overrides,
  };
}

describe('credential board (HIS-098)', () => {
  it('separates blocked from expiring from a missing record', () => {
    expect(credentialState(row())).toBe('clear');

    // A month's warning is not a block — stopping a pharmacist a month early is its own harm.
    expect(credentialState(row({ isExpiringSoon: true }))).toBe('expiring');

    expect(credentialState(row({ isBlocked: true, blockingReason: 'CredentialExpired' }))).toBe('blocked');

    // HR has recorded no licence. Not a block; a gap somebody should close.
    expect(credentialState(row({ credentialId: null, credentialNumber: null }))).toBe('missing');
  });

  it('tones the row by what it is telling a manager', () => {
    expect(credentialTone(row({ isBlocked: true }))).toBe('danger');
    expect(credentialTone(row({ isExpiringSoon: true }))).toBe('warn');
    expect(credentialTone(row({ credentialId: null }))).toBe('secondary');
    expect(credentialTone(row())).toBe('success');
  });

  it('offers to lift only a suspension, never a bad licence', () => {
    // A suspension is pharmacy's to lift.
    expect(canLift(row({ isBlocked: true, suspendedFrom: '2026-05-29', suspensionId: 'suspension-1' }))).toBe(true);

    // An expired licence is fixed in HR; a "lift" here would be pharmacy overruling the register.
    expect(canLift(row({ isBlocked: true, blockingReason: 'CredentialExpired' }))).toBe(false);

    expect(canLift(row())).toBe(false);
  });
});
