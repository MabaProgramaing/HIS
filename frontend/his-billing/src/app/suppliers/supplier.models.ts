export interface Supplier {
  id: string;
  code: string;
  name: string;
  email: string | null;
  paymentTermsDays: number;
  isActive: boolean;
}

export interface CreateSupplierRequest {
  code: string;
  name: string;
  email: string | null;
  paymentTermsDays: number;
}
