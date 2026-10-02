export interface AssetCategory {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface CreateAssetCategoryRequest {
  code: string;
  name: string;
}
