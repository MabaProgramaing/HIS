export interface Organization {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  legalName: string | null;
  country: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateOrganizationRequest {
  code: string;
  name: string;
  arabicName: string | null;
  legalName: string | null;
  country: string | null;
}

export interface UpdateOrganizationRequest {
  id: string;
  name: string;
  arabicName: string | null;
  legalName: string | null;
  country: string | null;
}
