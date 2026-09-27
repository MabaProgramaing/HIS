/** A user's billing document lists restricted to a branch and/or company (spec §60 Data Scope Permissions). */
export interface BillingDataScope {
  id: string;
  userId: string;
  branchId: string | null;
  branchCode: string | null;
  branchName: string | null;
  companyId: string | null;
  companyCode: string | null;
  companyName: string | null;
}

export interface SetBillingDataScopeRequest {
  branchId: string | null;
  companyId: string | null;
}
