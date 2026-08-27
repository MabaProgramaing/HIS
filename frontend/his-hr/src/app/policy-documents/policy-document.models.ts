export interface PolicyDocument {
  id: string;
  title: string;
  category: string | null;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  isActive: boolean;
  createdAt: string;
}

export interface PolicyAssistantAnswer {
  summary: string;
}
