/** Which EPC scheme a tag's identifier follows. `Unknown` is honest, not a failure. */
export type EpcScheme = 'Sgtin96' | 'Sscc96' | 'Unknown';

export type RfidTagStatus = 'Active' | 'Retired' | 'Lost';

export const RFID_TAG_STATUSES: RfidTagStatus[] = ['Active', 'Retired', 'Lost'];

export interface RfidTag {
  id: string;
  epc: string;
  scheme: EpcScheme;
  decodedGtin: string | null;
  decodedSerial: string | null;
  itemId: string | null;
  itemCode: string | null;
  itemName: string | null;
  itemArabicName: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  stockSerialId: string | null;
  serialNumber: string | null;
  status: RfidTagStatus;
  assignedAt: string;
  lastSeenWarehouseId: string | null;
  lastSeenWarehouseName: string | null;
  lastSeenAt: string | null;
}

export interface RfidRead {
  id: string;
  epc: string;
  readerCode: string;
  readAt: string;
  warehouseId: string | null;
  warehouseName: string | null;
  locationId: string | null;
  signalStrength: number | null;
  rfidTagId: string | null;
  itemId: string | null;
  itemCode: string | null;
  itemName: string | null;
  isUnknownTag: boolean;
}

export interface EpcResolution {
  epc: string;
  scheme: EpcScheme;
  gtin: string | null;
  serial: string | null;
  sscc: string | null;
  registered: boolean;
  rfidTagId: string | null;
  itemId: string | null;
  itemCode: string | null;
  itemName: string | null;
  warnings: string[];
}

export interface RegisterRfidTagRequest {
  epc: string;
  itemId: string | null;
  stockLotId: string | null;
  stockSerialId: string | null;
}

export interface BindRfidTagRequest {
  id: string;
  itemId: string | null;
  stockLotId: string | null;
  stockSerialId: string | null;
}
