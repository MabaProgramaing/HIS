export type PharmacyServiceType =
  | 'Central'
  | 'Inpatient'
  | 'Outpatient'
  | 'Emergency'
  | 'OperatingRoom'
  | 'Satellite'
  | 'Oncology'
  | 'IvRoom';

export interface PharmacyLocation {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  serviceType: PharmacyServiceType;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  warehouseLocationId: string | null;
  warehouseLocationName: string | null;
  responsiblePharmacistUserId: string | null;
  responsiblePharmacistName: string | null;
  operatesAroundTheClock: boolean;
  opensAt: string | null;
  closesAt: string | null;
  allowsControlledDrugs: boolean;
  allowsHazardous: boolean;
  allowsCompounding: boolean;
  fulfillmentPriority: number;
  isActive: boolean;
}

export interface SavePharmacyLocationRequest {
  code: string;
  nameEn: string;
  nameAr: string | null;
  serviceType: PharmacyServiceType;
  warehouseId: string;
  warehouseLocationId: string | null;
  responsiblePharmacistUserId: string | null;
  operatesAroundTheClock: boolean;
  opensAt: string | null;
  closesAt: string | null;
  allowsControlledDrugs: boolean;
  allowsHazardous: boolean;
  allowsCompounding: boolean;
  fulfillmentPriority: number;
}
