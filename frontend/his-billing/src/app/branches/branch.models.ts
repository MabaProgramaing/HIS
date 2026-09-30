export interface Branch {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateBranchRequest {
  code: string;
  name: string;
}
