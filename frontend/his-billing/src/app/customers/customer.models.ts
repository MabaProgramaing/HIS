export interface Customer {
  id: string;
  code: string;
  name: string;
  email: string | null;
  creditLimit: number;
  paymentTermsDays: number;
  isActive: boolean;
}

export interface CreateCustomerRequest {
  code: string;
  name: string;
  email: string | null;
  creditLimit: number;
  paymentTermsDays: number;
}
