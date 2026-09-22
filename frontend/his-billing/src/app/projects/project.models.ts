export interface Project {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateProjectRequest {
  code: string;
  name: string;
}
