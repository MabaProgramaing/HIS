export interface AnatomicalStructure {
  id: string;
  code: string;
  displayName: string;
  anatomicalSystem: string;
  anatomicalRegion: string;
  supportsLaterality: boolean;
  parentStructureId: string | null;
}
