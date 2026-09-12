export interface Supplier {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  contactEmail: string | null;
  contactPhone: string | null;
  isActive: boolean;
}

export interface CreateSupplierRequest {
  code: string;
  name: string;
  arabicName?: string | null;
  contactEmail: string | null;
  contactPhone: string | null;
}

export interface UpdateSupplierRequest {
  id: string;
  name: string;
  arabicName?: string | null;
  contactEmail: string | null;
  contactPhone: string | null;
}

