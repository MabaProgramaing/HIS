export interface JobFamily {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  isActive: boolean;
}

export interface JobGrade {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  level: number;
  isActive: boolean;
}
