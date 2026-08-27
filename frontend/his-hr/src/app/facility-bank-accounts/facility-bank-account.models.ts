export interface FacilityBankAccount {
  id: string;
  facilityId: string;
  facilityName: string;
  bankName: string;
  accountNumber: string;
  iban: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateFacilityBankAccountRequest {
  facilityId: string;
  bankName: string;
  accountNumber: string;
  iban: string | null;
}

export interface UpdateFacilityBankAccountRequest {
  id: string;
  bankName: string;
  accountNumber: string;
  iban: string | null;
}
