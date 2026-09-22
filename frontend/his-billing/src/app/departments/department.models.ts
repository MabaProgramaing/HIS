export interface Department {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateDepartmentRequest {
  code: string;
  name: string;
}
