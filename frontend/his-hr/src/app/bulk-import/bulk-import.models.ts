export interface BulkImportRowResult {
  rowNumber: number;
  success: boolean;
  createdId: string | null;
  error: string | null;
}

export interface BulkImportResult {
  totalRows: number;
  successCount: number;
  failureCount: number;
  rows: BulkImportRowResult[];
}
