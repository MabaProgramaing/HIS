export type TemperatureReadingSource = 'Manual' | 'Sensor' | 'ShipmentLogger';

export type ExcursionStatus = 'Open' | 'UnderReview' | 'ResolvedStockUsable' | 'ResolvedStockCompromised';

export interface TemperatureReading {
  id: string;
  warehouseId: string;
  warehouseName: string;
  locationId: string | null;
  locationCode: string | null;
  temperatureCelsius: number;
  humidityPercent: number | null;
  readingAt: string;
  source: TemperatureReadingSource;
  deviceReference: string | null;
  minAllowedCelsius: number | null;
  maxAllowedCelsius: number | null;
  isExcursion: boolean;
  /** How far outside the range, in degrees. Zero when in range. */
  deviationCelsius: number;
  notes: string | null;
}

export interface TemperatureExcursion {
  id: string;
  number: string;
  warehouseId: string;
  warehouseName: string;
  locationId: string | null;
  locationCode: string | null;
  startedAt: string;
  endedAt: string | null;
  durationMinutes: number | null;
  peakTemperatureCelsius: number;
  minAllowedCelsius: number | null;
  maxAllowedCelsius: number | null;
  status: ExcursionStatus;
  readingCount: number;
  isOngoing: boolean;
  reviewedByUserId: string | null;
  reviewedAt: string | null;
  reviewNotes: string | null;
}

export interface ColdChainStatus {
  warehouseId: string;
  warehouseName: string;
  locationId: string | null;
  locationCode: string | null;
  locationName: string | null;
  minAllowedCelsius: number | null;
  maxAllowedCelsius: number | null;
  latestTemperatureCelsius: number | null;
  latestReadingAt: string | null;
  isCurrentlyOutOfRange: boolean;
  /** A fridge nobody has read looks healthy unless it is called out. */
  hasNeverBeenRead: boolean;
  ongoingExcursionId: string | null;
}

export interface RecordReadingRequest {
  warehouseId: string;
  temperatureCelsius: number;
  locationId: string | null;
  readingAt: string | null;
  source: TemperatureReadingSource;
  humidityPercent: number | null;
  deviceReference: string | null;
  notes: string | null;
}

export interface ReviewExcursionRequest {
  stockIsUsable: boolean;
  reviewNotes: string;
}

export const READING_SOURCES: readonly TemperatureReadingSource[] = ['Manual', 'Sensor', 'ShipmentLogger'];

export const EXCURSION_STATUSES: readonly ExcursionStatus[] = [
  'Open',
  'UnderReview',
  'ResolvedStockUsable',
  'ResolvedStockCompromised',
];
