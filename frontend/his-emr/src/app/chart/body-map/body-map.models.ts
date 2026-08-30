import { Laterality } from '../../anatomical-findings/anatomical-finding.models';

/**
 * Anatomical body-map regions: a realistic human silhouette drawn as SVG paths, split into
 * clickable regions along clinical boundaries. Only externally-visible structures get a
 * clickable region here -- internal organs (liver, heart, brain, etc.) are reached through the
 * structure picker dropdown instead, since they have no honest external silhouette position.
 * Region `code` values match AnatomicalStructure.Code from the seeded catalog
 * (AnatomicalStructureSeeder.cs).
 *
 * All paths use absolute M/L/C/Z commands only, with every coordinate written as an explicit
 * x y pair -- mirrorX() depends on that grammar to flip left-side paths into right-side ones.
 */
export interface BodyRegion {
  code: string;
  laterality: Laterality;
  label: string;
  path: string;
}

export const BODY_MAP_VIEWBOX = '0 0 240 520';

const VIEWBOX_WIDTH = 240;

function mirrorX(d: string): string {
  let isX = true;
  return d.replace(/-?\d+(\.\d+)?/g, (n) => {
    const mirrored = isX ? (VIEWBOX_WIDTH - parseFloat(n)).toString() : n;
    isX = !isX;
    return mirrored;
  });
}

const HEAD = `M 120 6
  C 105 6 96 17 96 32
  C 96 44 100 52 106 58
  C 110 62.5 115 64.5 120 64.5
  C 125 64.5 130 62.5 134 58
  C 140 52 144 44 144 32
  C 144 17 135 6 120 6 Z`;

const NECK = `M 107 57.5
  C 108 63 107.5 70 104.5 76.5
  C 104 77.7 103.5 78.8 103 80
  L 137 80
  C 136.5 78.8 136 77.7 135.5 76.5
  C 132.5 70 132 63 133 57.5
  C 129 62.5 125 64.5 120 64.5
  C 115 64.5 111 62.5 107 57.5 Z`;

const SHOULDER_L = `M 103 80
  C 95 82 86 87 78 93
  C 69 97.5 63 104 63 113
  L 82 113
  C 86 101 92 89.5 98 84.5
  C 99.5 82.8 101 81.3 103 80 Z`;

const ARM_L = `M 63 113
  C 60 133 54 152 46 170
  L 64 174
  C 71 156 77 137 80.5 122
  C 81 119 81.5 116 82 113 Z`;

const ELBOW_L = `M 46 170
  C 44.5 176 43.5 182 43 188
  L 61 192
  C 61.8 186 62.8 180 64 174 Z`;

const FOREARM_L = `M 43 188
  C 40 202 37 216 35.5 230
  L 45.5 233
  C 49 219 54 205 61 192 Z`;

const HAND_L = `M 35.5 230
  C 31 235 27.5 241 26 248
  C 24.5 254 25.5 258.5 28 258
  C 30.5 257.5 32.5 253.5 33.5 249
  C 33 257 33 265 34 272
  C 35 278.5 38.5 281.5 42 279
  C 45.5 276.5 47.5 270 47.8 262
  C 48 252 46.8 242 45.5 233 Z`;

const CHEST = `M 103 80
  L 137 80
  C 139 81.3 140.5 82.8 142 84.5
  C 148 89.5 154 101 158 113
  L 158 118
  C 157.3 128 156 138 155 148
  L 85 148
  C 84 138 82.7 128 82 118
  L 82 113
  C 86 101 92 89.5 98 84.5
  C 99.5 82.8 101 81.3 103 80 Z`;

const ABDOMEN = `M 85 148
  L 155 148
  C 154.2 156 153.5 164 153.5 172
  C 153.5 182 154.5 192 155.5 201
  L 84.5 201
  C 85.5 192 86.5 182 86.5 172
  C 86.5 164 85.8 156 85 148 Z`;

const PELVIS = `M 84.5 201
  L 155.5 201
  C 156.5 209 157 217 157 225
  L 157 234
  L 83 234
  L 83 225
  C 83 217 83.5 209 84.5 201 Z`;

const HIP_L = `M 83 234
  L 119.5 234
  L 119.5 254
  C 111 257.5 96 260 84 260
  C 83.6 251.3 83.3 242.7 83 234 Z`;

const THIGH_L = `M 84 260
  C 96 260 111 257.5 119.5 254
  C 118 268 116 284 114.5 300
  C 113 318 111.7 335 111 352
  L 88 352
  C 86 320 84.5 290 84 260 Z`;

const KNEE_L = `M 88 352
  L 111 352
  C 110.7 358.7 110.3 365.3 110 372
  L 89 372
  C 88.7 365.3 88.3 358.7 88 352 Z`;

const LEG_L = `M 89 372
  C 86 382 85.5 392 87 402
  C 89 420 91.5 438 93 456
  L 104 458
  C 107 438 110.5 418 111.2 400
  C 111.6 390 111 380 110 372 Z`;

const ANKLE_L = `M 93 456
  C 93.5 462 93.8 468 93.5 474
  L 103.5 474
  C 103.6 468.7 103.8 463.3 104 458 Z`;

const FOOT_L = `M 93.5 474
  C 90 480 85 484.5 79.5 489
  C 75.5 492.5 76.5 497.5 82 498
  L 98.5 498
  C 103 498 105.2 495.2 104.8 490.5
  C 104.4 485 104 479.5 103.5 474 Z`;

const FOOT_POSTERIOR_L = `M 93.5 474
  C 91.5 479.5 90 485.5 89.5 491
  C 89.2 495.5 91 498 95 498
  L 100.5 498
  C 103.5 498 105 495.5 104.7 491
  C 104.3 485.3 103.9 479.7 103.5 474 Z`;

const SPINE = `M 113 82
  C 113 80.7 114 80 115 80
  L 125 80
  C 126 80 127 80.7 127 82
  L 127 199
  C 127 200.3 126 201 125 201
  L 115 201
  C 114 201 113 200.3 113 199
  L 113 82 Z`;

function limbs(footPath: string): BodyRegion[] {
  return [
    { code: 'shoulder', laterality: 'Left', label: 'Left Shoulder', path: SHOULDER_L },
    { code: 'shoulder', laterality: 'Right', label: 'Right Shoulder', path: mirrorX(SHOULDER_L) },
    { code: 'arm', laterality: 'Left', label: 'Left Arm', path: ARM_L },
    { code: 'arm', laterality: 'Right', label: 'Right Arm', path: mirrorX(ARM_L) },
    { code: 'elbow', laterality: 'Left', label: 'Left Elbow', path: ELBOW_L },
    { code: 'elbow', laterality: 'Right', label: 'Right Elbow', path: mirrorX(ELBOW_L) },
    { code: 'wrist', laterality: 'Left', label: 'Left Forearm/Wrist', path: FOREARM_L },
    { code: 'wrist', laterality: 'Right', label: 'Right Forearm/Wrist', path: mirrorX(FOREARM_L) },
    { code: 'hand', laterality: 'Left', label: 'Left Hand', path: HAND_L },
    { code: 'hand', laterality: 'Right', label: 'Right Hand', path: mirrorX(HAND_L) },
    { code: 'hip', laterality: 'Left', label: 'Left Hip', path: HIP_L },
    { code: 'hip', laterality: 'Right', label: 'Right Hip', path: mirrorX(HIP_L) },
    { code: 'thigh', laterality: 'Left', label: 'Left Thigh', path: THIGH_L },
    { code: 'thigh', laterality: 'Right', label: 'Right Thigh', path: mirrorX(THIGH_L) },
    { code: 'knee', laterality: 'Left', label: 'Left Knee', path: KNEE_L },
    { code: 'knee', laterality: 'Right', label: 'Right Knee', path: mirrorX(KNEE_L) },
    { code: 'leg', laterality: 'Left', label: 'Left Leg', path: LEG_L },
    { code: 'leg', laterality: 'Right', label: 'Right Leg', path: mirrorX(LEG_L) },
    { code: 'ankle', laterality: 'Left', label: 'Left Ankle', path: ANKLE_L },
    { code: 'ankle', laterality: 'Right', label: 'Right Ankle', path: mirrorX(ANKLE_L) },
    { code: 'foot', laterality: 'Left', label: 'Left Foot', path: footPath },
    { code: 'foot', laterality: 'Right', label: 'Right Foot', path: mirrorX(footPath) },
  ];
}

export const ANTERIOR_REGIONS: BodyRegion[] = [
  { code: 'head', laterality: 'NotApplicable', label: 'Head', path: HEAD },
  { code: 'neck', laterality: 'NotApplicable', label: 'Neck', path: NECK },
  { code: 'chest', laterality: 'NotApplicable', label: 'Chest', path: CHEST },
  { code: 'abdomen', laterality: 'NotApplicable', label: 'Abdomen', path: ABDOMEN },
  { code: 'pelvis', laterality: 'NotApplicable', label: 'Pelvis', path: PELVIS },
  ...limbs(FOOT_L),
];

export const POSTERIOR_REGIONS: BodyRegion[] = [
  { code: 'head', laterality: 'NotApplicable', label: 'Head', path: HEAD },
  { code: 'neck', laterality: 'NotApplicable', label: 'Neck', path: NECK },
  { code: 'spine', laterality: 'NotApplicable', label: 'Spine', path: SPINE },
  { code: 'pelvis', laterality: 'NotApplicable', label: 'Pelvis', path: PELVIS },
  ...limbs(FOOT_POSTERIOR_L),
];

/**
 * The back of the torso has no clickable structure of its own in the seeded catalog (only the
 * spine strip), so the posterior view paints this panel behind the regions to keep the
 * silhouette whole.
 */
export const POSTERIOR_BACK_SILHOUETTE = `M 103 80
  L 137 80
  C 139 81.3 140.5 82.8 142 84.5
  C 148 89.5 154 101 158 113
  L 158 118
  C 156.5 136 154.5 154 153.5 172
  C 153.5 182 154.5 192 155.5 201
  L 84.5 201
  C 85.5 192 86.5 182 86.5 172
  C 85.5 154 83.5 136 82 118
  L 82 113
  C 86 101 92 89.5 98 84.5
  C 99.5 82.8 101 81.3 103 80 Z`;

// Non-interactive anatomy hints (clavicles, pectoral curves, navel / scapulae, vertebrae,
// gluteal and popliteal creases) drawn over the regions to keep the figure looking human.
export const ANTERIOR_DETAIL_PATHS: string[] = [
  'M 100 87 C 106 84.5 113 84 119 85.5',
  'M 140 87 C 134 84.5 127 84 121 85.5',
  'M 90 122 C 96 128 105 130 113 128',
  'M 150 122 C 144 128 135 130 127 128',
  'M 118.4 185 C 118.4 184 119.1 183.4 120 183.4 C 120.9 183.4 121.6 184 121.6 185 C 121.6 186 120.9 186.6 120 186.6 C 119.1 186.6 118.4 186 118.4 185',
];

export const POSTERIOR_DETAIL_PATHS: string[] = [
  'M 97 98 C 93.5 108 94.5 119 100 126',
  'M 143 98 C 146.5 108 145.5 119 140 126',
  'M 117 95 L 123 95',
  'M 117 110 L 123 110',
  'M 117 125 L 123 125',
  'M 117 140 L 123 140',
  'M 117 155 L 123 155',
  'M 117 170 L 123 170',
  'M 117 185 L 123 185',
  'M 120 236 L 120 257',
  'M 88 258.5 C 96 262 105 262.5 113 259.5',
  'M 152 258.5 C 144 262 135 262.5 127 259.5',
  'M 92 363 L 106 363',
  'M 134 363 L 148 363',
];
