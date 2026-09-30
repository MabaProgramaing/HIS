/** Why a pharmacist is withdrawn from pharmacy work (spec §42; HIS-098). */
export type PharmacySuspensionReason =
  | 'CredentialExpired'
  | 'CredentialWithdrawn'
  | 'EmploymentEnded'
  | 'Manual';

/** HR's verification status for a credential. */
export type CredentialVerificationStatus =
  | 'Draft'
  | 'PendingVerification'
  | 'Verified'
  | 'Rejected'
  | 'Expiring'
  | 'Expired'
  | 'Suspended'
  | 'Revoked';

export interface PharmacyCredentialStatus {
  appUserId: string;
  userName: string;
  employeeId: string | null;
  credentialId: string | null;
  credentialNumber: string | null;
  issuingAuthority: string | null;
  expiryDate: string | null;
  credentialStatus: CredentialVerificationStatus | null;
  isExpiringSoon: boolean;
  isBlocked: boolean;
  blockingReason: PharmacySuspensionReason | null;
  /** The suspension row, where a suspension is what blocks. A bad licence is fixed in HR. */
  suspensionId: string | null;
  suspendedFrom: string | null;
  suspensionNote: string | null;
}

/**
 * What the row is telling a pharmacy manager, in one word. Blocked people cannot work today;
 * "expiring" is a month's warning and not a block, because stopping a pharmacist a month before
 * their licence runs out would be its own kind of harm.
 */
export function credentialState(row: PharmacyCredentialStatus): 'blocked' | 'expiring' | 'missing' | 'clear' {
  if (row.isBlocked) {
    return 'blocked';
  }

  if (row.isExpiringSoon) {
    return 'expiring';
  }

  // No licence on file does not block — it is an HR gap, and this board is where somebody notices it.
  return row.credentialId ? 'clear' : 'missing';
}

export function credentialTone(row: PharmacyCredentialStatus): 'danger' | 'warn' | 'secondary' | 'success' {
  switch (credentialState(row)) {
    case 'blocked':
      return 'danger';
    case 'expiring':
      return 'warn';
    case 'missing':
      return 'secondary';
    default:
      return 'success';
  }
}

/** Only a suspension can be lifted; a bad licence is fixed in HR, not here. */
export function canLift(row: PharmacyCredentialStatus): boolean {
  return row.isBlocked && row.suspendedFrom !== null;
}
