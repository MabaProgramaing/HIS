export interface AssetClass {
  id: string;
  code: string;
  name: string;
  assetCategoryId: string;
  assetCategoryCode: string;
  isActive: boolean;
}

export interface CreateAssetClassRequest {
  code: string;
  name: string;
  assetCategoryId: string;
}
