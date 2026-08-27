export type BodyMapView =
  | 'AnteriorBody'
  | 'PosteriorBody'
  | 'LeftLateral'
  | 'RightLateral'
  | 'Skeleton'
  | 'MajorJoints'
  | 'MajorOrgans'
  | 'Musculoskeletal'
  | 'Dermatological';

export interface AnatomicalAnnotation {
  id: string;
  anatomicalFindingId: string;
  bodyMapView: BodyMapView;
  coordinateX: number;
  coordinateY: number;
  regionId: string | null;
}

export interface AddAnatomicalAnnotationRequest {
  anatomicalFindingId: string;
  bodyMapView: BodyMapView;
  coordinateX: number;
  coordinateY: number;
  regionId: string | null;
}
