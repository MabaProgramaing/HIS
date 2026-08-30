import { OrderPriority, OrderType } from '../clinical-orders/clinical-order.models';

export type OrderSetStatus = 'Draft' | 'Published' | 'Retired';

export interface OrderSetItem {
  id: string;
  orderType: OrderType;
  orderableName: string;
  defaultPriority: OrderPriority;
  defaultInstructions: string | null;
  selectedByDefault: boolean;
  displayOrder: number;
  labTestDefinitionId: string | null;
  radiologyStudyDefinitionId: string | null;
  procedureDefinitionId: string | null;
}

export interface OrderSet {
  id: string;
  name: string;
  nameAr: string | null;
  specialtyItemId: string | null;
  specialty: string | null;
  indicationDiagnosisId: string | null;
  indication: string | null;
  description: string | null;
  version: number;
  status: OrderSetStatus;
  supersedesOrderSetId: string | null;
  publishedAt: string | null;
  retiredAt: string | null;
  items: OrderSetItem[];
}

export interface ClinicianOrderFavourite {
  id: string;
  orderType: OrderType;
  orderableName: string;
  defaultPriority: OrderPriority;
  defaultInstructions: string | null;
  labTestDefinitionId: string | null;
  radiologyStudyDefinitionId: string | null;
  procedureDefinitionId: string | null;
}

export interface CreateOrderSetDraftRequest {
  name: string;
  nameAr: string | null;
  specialtyItemId: string | null;
  specialty: string | null;
  indicationDiagnosisId: string | null;
  indication: string | null;
  description: string | null;
}

export interface AddOrderSetItemRequest {
  orderType: OrderType;
  defaultPriority: OrderPriority;
  labTestDefinitionId: string | null;
  radiologyStudyDefinitionId: string | null;
  procedureDefinitionId: string | null;
  orderableName: string | null;
  defaultInstructions: string | null;
  selectedByDefault: boolean;
}

export interface AddOrderFavouriteRequest {
  orderType: OrderType;
  defaultPriority: OrderPriority;
  labTestDefinitionId: string | null;
  radiologyStudyDefinitionId: string | null;
  procedureDefinitionId: string | null;
  orderableName: string | null;
  defaultInstructions: string | null;
}
