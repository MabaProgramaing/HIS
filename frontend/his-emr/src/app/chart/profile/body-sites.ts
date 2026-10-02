import { Laterality } from '../../anatomical-findings/anatomical-finding.models';

export type BodyView = 'front' | 'back';

/**
 * Where an anatomical-structure code sits on the profile's body silhouette (the same 143x364 image
 * the New Visit map uses), as a percentage of its width and height. `x` is the patient's RIGHT side
 * as seen from the front (the viewer's left); a lateral site mirrors for the left side.
 *
 * `views` says which silhouette shows the site: the chest is not on the back, the spine and the
 * kidneys are not on the front, limbs and the head are on both. Codes not listed (skin) have no
 * single place to point at, and the card shows no marker for them.
 */
interface BodySite {
  x: number;
  y: number;
  lateral: boolean;
  views: readonly BodyView[];
}

const BOTH: readonly BodyView[] = ['front', 'back'];
const FRONT: readonly BodyView[] = ['front'];
const BACK: readonly BodyView[] = ['back'];

const SITES: Readonly<Record<string, BodySite>> = {
  head: { x: 50, y: 6, lateral: false, views: BOTH },
  brain: { x: 50, y: 4, lateral: false, views: BOTH },
  eye: { x: 46, y: 6, lateral: true, views: FRONT },
  ear: { x: 41, y: 7, lateral: true, views: BOTH },
  nose: { x: 50, y: 7.5, lateral: false, views: FRONT },
  jaw: { x: 50, y: 10, lateral: false, views: FRONT },
  neck: { x: 50, y: 14.5, lateral: false, views: BOTH },
  shoulder: { x: 31, y: 19, lateral: true, views: BOTH },
  arm: { x: 23, y: 30, lateral: true, views: BOTH },
  elbow: { x: 20, y: 38, lateral: true, views: BOTH },
  wrist: { x: 14, y: 48, lateral: true, views: BOTH },
  hand: { x: 11, y: 52, lateral: true, views: BOTH },
  finger: { x: 9, y: 56, lateral: true, views: BOTH },
  chest: { x: 50, y: 23, lateral: false, views: FRONT },
  heart: { x: 55, y: 25, lateral: false, views: FRONT },
  lung: { x: 42, y: 24, lateral: true, views: BOTH },
  abdomen: { x: 50, y: 36, lateral: false, views: FRONT },
  liver: { x: 43, y: 32, lateral: false, views: FRONT },
  gallbladder: { x: 45, y: 34, lateral: false, views: FRONT },
  pancreas: { x: 53, y: 34, lateral: false, views: FRONT },
  spleen: { x: 59, y: 31, lateral: false, views: FRONT },
  stomach: { x: 56, y: 31, lateral: false, views: FRONT },
  intestine: { x: 50, y: 40, lateral: false, views: FRONT },
  kidney: { x: 44, y: 34, lateral: true, views: BACK },
  pelvis: { x: 50, y: 45, lateral: false, views: BOTH },
  spine: { x: 50, y: 30, lateral: false, views: BACK },
  hip: { x: 38, y: 47, lateral: true, views: BOTH },
  thigh: { x: 40, y: 59, lateral: true, views: BOTH },
  knee: { x: 40, y: 70, lateral: true, views: BOTH },
  leg: { x: 41, y: 80, lateral: true, views: BOTH },
  ankle: { x: 42, y: 91, lateral: true, views: BOTH },
  foot: { x: 42, y: 96, lateral: true, views: BOTH },
};

/** The view a site is best seen from: the front unless only the back shows it. */
export function preferredView(code: string | null | undefined): BodyView {
  const site = code ? SITES[code] : undefined;
  return site && !site.views.includes('front') ? 'back' : 'front';
}

/**
 * The marker for a site on one view, or null when that view cannot show it. From the back the
 * patient's right is on the viewer's right, so the sides swap; Bilateral marks both sides.
 */
export function markersFor(
  code: string | null | undefined,
  laterality: Laterality,
  view: BodyView,
): { x: number; y: number }[] {
  const site = code ? SITES[code] : undefined;

  if (!site || !site.views.includes(view)) {
    return [];
  }

  if (!site.lateral) {
    return [{ x: view === 'front' ? site.x : 100 - site.x, y: site.y }];
  }

  const right = { x: view === 'front' ? site.x : 100 - site.x, y: site.y };
  const left = { x: 100 - right.x, y: site.y };

  if (laterality === 'Left') {
    return [left];
  }

  if (laterality === 'Bilateral') {
    return [right, left];
  }

  return [right];
}
