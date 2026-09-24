export interface Customer {
  id: string;
  code: string;
  name: string;
  email: string | null;
  creditLimit: number;
  paymentTermsDays: number;
  isActive: boolean;
  /** The customer group whose discounts this customer receives. */
  customerGroupId: string | null;
}

export interface CreateCustomerRequest {
  code: string;
  name: string;
  email: string | null;
  creditLimit: number;
  paymentTermsDays: number;
}

export interface CustomerGroup {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  isActive: boolean;
  customerCount: number;
}

export interface CreateCustomerGroupRequest {
  code: string;
  nameEn: string;
  nameAr: string | null;
}
