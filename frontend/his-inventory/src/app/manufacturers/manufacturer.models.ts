export interface Manufacturer {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  country: string | null;
  isActive: boolean;
}

export interface CreateManufacturerRequest {
  code: string;
  name: string;
  arabicName: string | null;
  country: string | null;
}

export interface UpdateManufacturerRequest {
  id: string;
  name: string;
  arabicName: string | null;
  country: string | null;
}
