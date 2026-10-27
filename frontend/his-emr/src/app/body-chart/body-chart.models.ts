/**
 * The body chart shared by the visit intake and the physiotherapy assessment: the hospital form's own drawing,
 * traced to vector in four views. A point on it is a view plus a position as fractions of that view, so it stays
 * on the anatomy at any size.
 */

export type BodyChartView = 'Anterior' | 'LateralRight' | 'LateralLeft' | 'Posterior';

/** A point on one view, as fractions of its width and height. */
export interface ChartPoint {
  view: BodyChartView;
  x: number;
  y: number;
}

/** A circle drawn on the chart; its size is a fraction of the view's height, so it covers the same area on every view. */
export interface BodyChartMark extends ChartPoint {
  size: number;
}

/** The body chart's four views with their drawing size; circle sizes are fractions of the view's height. */
export const BODY_VIEWS: { view: BodyChartView; asset: string; width: number; height: number }[] = [
  { view: 'Anterior', asset: 'body-chart/body-anterior.svg', width: 180, height: 399 },
  { view: 'LateralRight', asset: 'body-chart/body-lateral-right.svg', width: 60, height: 198 },
  { view: 'LateralLeft', asset: 'body-chart/body-lateral-left.svg', width: 60, height: 196 },
  { view: 'Posterior', asset: 'body-chart/body-posterior.svg', width: 180, height: 401 },
];

/**
 * The region a point on a view falls in, from its position as fractions of the drawing (calibrated on the
 * drawing's landmarks: chin, shoulders, elbows, wrists, groin, knees, ankles). The patient's right is the
 * viewer's left on the front view and the viewer's right on the back view.
 */
export function regionAt(view: BodyChartView, fx: number, fy: number): string {
  if (view === 'LateralRight' || view === 'LateralLeft') {
    const s = view === 'LateralRight' ? 'R' : 'L';
    if (fy < 0.18) return 'HEAD';
    if (fy < 0.22) return 'NECK';
    if (fy < 0.36) return `SHOULDER-${s}`;
    if (fy < 0.47) return `FLANK-${s}`;
    if (fy < 0.55) return `HIP-${s}`;
    if (fy < 0.7) return `THIGH-${s}`;
    if (fy < 0.78) return `KNEE-${s}`;
    if (fy < 0.92) return `LEG-${s}`;
    return `FOOT-${s}`;
  }

  const front = view === 'Anterior';
  const s = (front ? fx < 0.5 : fx > 0.5) ? 'R' : 'L';
  if (fy < 0.16) return front ? 'HEAD' : 'OCCIPUT';
  if (fy < 0.2) return 'NECK';
  if ((fx < 0.26 || fx > 0.74) && fy > 0.22 && fy < 0.64) {
    if (fy < 0.37) return `UPPER-ARM-${s}`;
    if (fy < 0.5) return `FOREARM-${s}`;
    return `HAND-${s}`;
  }
  if (fy < 0.27 && (fx < 0.36 || fx > 0.64)) return `SHOULDER-${s}`;
  if (fy < 0.36) return front ? 'CHEST' : 'UPPER-BACK';
  if (fy < 0.47) return front ? 'ABDOMEN' : 'LOWER-BACK';
  if (fy < 0.56) return front ? `HIP-${s}` : `BUTTOCK-${s}`;
  if (fy < 0.69) return `THIGH-${s}`;
  if (fy < 0.77) return front ? `KNEE-${s}` : `POPLITEAL-${s}`;
  if (fy < 0.91) return front ? `LEG-${s}` : `CALF-${s}`;
  return front ? `FOOT-${s}` : `HEEL-${s}`;
}

/** The same point on the patient's other side: mirrored across the midline, or onto the other side view. */
export function mirrorPoint<T extends ChartPoint>(point: T): T {
  switch (point.view) {
    case 'LateralRight': return { ...point, view: 'LateralLeft', x: 1 - point.x };
    case 'LateralLeft': return { ...point, view: 'LateralRight', x: 1 - point.x };
    default: return { ...point, x: Math.round((1 - point.x) * 1000) / 1000 };
  }
}
