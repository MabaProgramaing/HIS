import { Laterality } from '../../anatomical-findings/anatomical-finding.models';

/**
 * v1 simplified body-map regions (blueprint §6): schematic rounded-rect blocks over a basic
 * humanoid silhouette, not anatomically precise illustration. Only externally-visible
 * structures get a clickable region here -- internal organs (liver, heart, brain, etc.) are
 * reached through the structure picker dropdown instead, since they have no honest external
 * silhouette position at this fidelity. Region `code` values match AnatomicalStructure.Code
 * from the seeded catalog (AnatomicalStructureSeeder.cs).
 */
export interface BodyRegion {
  code: string;
  laterality: Laterality;
  label: string;
  x: number;
  y: number;
  width: number;
  height: number;
  rx: number;
}

export const BODY_MAP_VIEWBOX = '0 0 240 520';

export const ANTERIOR_REGIONS: BodyRegion[] = [
  { code: 'head', laterality: 'NotApplicable', label: 'Head', x: 92, y: 7, width: 56, height: 56, rx: 28 },
  { code: 'neck', laterality: 'NotApplicable', label: 'Neck', x: 105, y: 60, width: 30, height: 18, rx: 4 },
  { code: 'shoulder', laterality: 'Left', label: 'Left Shoulder', x: 45, y: 80, width: 38, height: 22, rx: 8 },
  { code: 'shoulder', laterality: 'Right', label: 'Right Shoulder', x: 157, y: 80, width: 38, height: 22, rx: 8 },
  { code: 'chest', laterality: 'NotApplicable', label: 'Chest', x: 85, y: 80, width: 70, height: 68, rx: 10 },
  { code: 'arm', laterality: 'Left', label: 'Left Arm', x: 30, y: 100, width: 28, height: 68, rx: 10 },
  { code: 'arm', laterality: 'Right', label: 'Right Arm', x: 182, y: 100, width: 28, height: 68, rx: 10 },
  { code: 'elbow', laterality: 'Left', label: 'Left Elbow', x: 28, y: 168, width: 32, height: 18, rx: 8 },
  { code: 'elbow', laterality: 'Right', label: 'Right Elbow', x: 180, y: 168, width: 32, height: 18, rx: 8 },
  { code: 'wrist', laterality: 'Left', label: 'Left Forearm/Wrist', x: 26, y: 186, width: 28, height: 53, rx: 10 },
  { code: 'wrist', laterality: 'Right', label: 'Right Forearm/Wrist', x: 186, y: 186, width: 28, height: 53, rx: 10 },
  { code: 'hand', laterality: 'Left', label: 'Left Hand', x: 22, y: 239, width: 32, height: 30, rx: 10 },
  { code: 'hand', laterality: 'Right', label: 'Right Hand', x: 186, y: 239, width: 32, height: 30, rx: 10 },
  { code: 'abdomen', laterality: 'NotApplicable', label: 'Abdomen', x: 85, y: 148, width: 70, height: 53, rx: 8 },
  { code: 'pelvis', laterality: 'NotApplicable', label: 'Pelvis', x: 85, y: 201, width: 70, height: 37, rx: 8 },
  { code: 'hip', laterality: 'Left', label: 'Left Hip', x: 75, y: 238, width: 35, height: 23, rx: 8 },
  { code: 'hip', laterality: 'Right', label: 'Right Hip', x: 130, y: 238, width: 35, height: 23, rx: 8 },
  { code: 'thigh', laterality: 'Left', label: 'Left Thigh', x: 78, y: 261, width: 32, height: 88, rx: 12 },
  { code: 'thigh', laterality: 'Right', label: 'Right Thigh', x: 130, y: 261, width: 32, height: 88, rx: 12 },
  { code: 'knee', laterality: 'Left', label: 'Left Knee', x: 78, y: 349, width: 32, height: 20, rx: 8 },
  { code: 'knee', laterality: 'Right', label: 'Right Knee', x: 130, y: 349, width: 32, height: 20, rx: 8 },
  { code: 'leg', laterality: 'Left', label: 'Left Leg', x: 80, y: 369, width: 28, height: 88, rx: 10 },
  { code: 'leg', laterality: 'Right', label: 'Right Leg', x: 132, y: 369, width: 28, height: 88, rx: 10 },
  { code: 'ankle', laterality: 'Left', label: 'Left Ankle', x: 78, y: 457, width: 32, height: 16, rx: 6 },
  { code: 'ankle', laterality: 'Right', label: 'Right Ankle', x: 130, y: 457, width: 32, height: 16, rx: 6 },
  { code: 'foot', laterality: 'Left', label: 'Left Foot', x: 70, y: 473, width: 42, height: 22, rx: 8 },
  { code: 'foot', laterality: 'Right', label: 'Right Foot', x: 128, y: 473, width: 42, height: 22, rx: 8 },
];

export const POSTERIOR_REGIONS: BodyRegion[] = [
  { code: 'head', laterality: 'NotApplicable', label: 'Head', x: 92, y: 7, width: 56, height: 56, rx: 28 },
  { code: 'neck', laterality: 'NotApplicable', label: 'Neck', x: 105, y: 60, width: 30, height: 18, rx: 4 },
  { code: 'shoulder', laterality: 'Left', label: 'Left Shoulder', x: 45, y: 80, width: 38, height: 22, rx: 8 },
  { code: 'shoulder', laterality: 'Right', label: 'Right Shoulder', x: 157, y: 80, width: 38, height: 22, rx: 8 },
  { code: 'spine', laterality: 'NotApplicable', label: 'Spine', x: 110, y: 80, width: 20, height: 158, rx: 6 },
  { code: 'arm', laterality: 'Left', label: 'Left Arm', x: 30, y: 100, width: 28, height: 68, rx: 10 },
  { code: 'arm', laterality: 'Right', label: 'Right Arm', x: 182, y: 100, width: 28, height: 68, rx: 10 },
  { code: 'elbow', laterality: 'Left', label: 'Left Elbow', x: 28, y: 168, width: 32, height: 18, rx: 8 },
  { code: 'elbow', laterality: 'Right', label: 'Right Elbow', x: 180, y: 168, width: 32, height: 18, rx: 8 },
  { code: 'wrist', laterality: 'Left', label: 'Left Forearm/Wrist', x: 26, y: 186, width: 28, height: 53, rx: 10 },
  { code: 'wrist', laterality: 'Right', label: 'Right Forearm/Wrist', x: 186, y: 186, width: 28, height: 53, rx: 10 },
  { code: 'hand', laterality: 'Left', label: 'Left Hand', x: 22, y: 239, width: 32, height: 30, rx: 10 },
  { code: 'hand', laterality: 'Right', label: 'Right Hand', x: 186, y: 239, width: 32, height: 30, rx: 10 },
  { code: 'pelvis', laterality: 'NotApplicable', label: 'Pelvis', x: 85, y: 201, width: 70, height: 37, rx: 8 },
  { code: 'hip', laterality: 'Left', label: 'Left Hip', x: 75, y: 238, width: 35, height: 23, rx: 8 },
  { code: 'hip', laterality: 'Right', label: 'Right Hip', x: 130, y: 238, width: 35, height: 23, rx: 8 },
  { code: 'thigh', laterality: 'Left', label: 'Left Thigh', x: 78, y: 261, width: 32, height: 88, rx: 12 },
  { code: 'thigh', laterality: 'Right', label: 'Right Thigh', x: 130, y: 261, width: 32, height: 88, rx: 12 },
  { code: 'knee', laterality: 'Left', label: 'Left Knee', x: 78, y: 349, width: 32, height: 20, rx: 8 },
  { code: 'knee', laterality: 'Right', label: 'Right Knee', x: 130, y: 349, width: 32, height: 20, rx: 8 },
  { code: 'leg', laterality: 'Left', label: 'Left Leg', x: 80, y: 369, width: 28, height: 88, rx: 10 },
  { code: 'leg', laterality: 'Right', label: 'Right Leg', x: 132, y: 369, width: 28, height: 88, rx: 10 },
  { code: 'ankle', laterality: 'Left', label: 'Left Ankle', x: 78, y: 457, width: 32, height: 16, rx: 6 },
  { code: 'ankle', laterality: 'Right', label: 'Right Ankle', x: 130, y: 457, width: 32, height: 16, rx: 6 },
  { code: 'foot', laterality: 'Left', label: 'Left Foot', x: 70, y: 473, width: 42, height: 22, rx: 8 },
  { code: 'foot', laterality: 'Right', label: 'Right Foot', x: 128, y: 473, width: 42, height: 22, rx: 8 },
];
