import { HeatmapAxisItem, HeatmapCell, HeatmapTone, StatTileTone } from '@greenland/his-shared';
import { CoverHeatmap, DashboardTile, DashboardTileKey, StockCoverStatus } from './dashboard.models';

/**
 * The dashboard's presentation rules (HIS-061), kept out of the component so a spec can hold them
 * without a template: which tile gets which tone and icon, how a server route becomes a router link
 * inside this app, and how the cover heatmap's cells are shaded.
 */

export interface TilePresentation {
  labelKey: string;
  icon: string;
  tone: StatTileTone;
}

/** Tone follows urgency: stock-outs and open recalls are red, everything that can still be planned for is amber. */
export const TILE_PRESENTATION: Record<DashboardTileKey, TilePresentation> = {
  stockOuts: { labelKey: 'dashboard.tiles.stockOuts', icon: 'pi-ban', tone: 'danger' },
  belowMin: { labelKey: 'dashboard.tiles.belowMin', icon: 'pi-exclamation-triangle', tone: 'warning' },
  expiring: { labelKey: 'dashboard.tiles.expiring', icon: 'pi-clock', tone: 'warning' },
  quarantined: { labelKey: 'dashboard.tiles.quarantined', icon: 'pi-lock', tone: 'warning' },
  openRecalls: { labelKey: 'dashboard.tiles.openRecalls', icon: 'pi-megaphone', tone: 'danger' },
  overduePurchaseOrders: { labelKey: 'dashboard.tiles.overduePurchaseOrders', icon: 'pi-truck', tone: 'warning' },
  pendingReceipts: { labelKey: 'dashboard.tiles.pendingReceipts', icon: 'pi-inbox', tone: 'primary' },
};

/** The order the tiles read in, urgency first: every key the server sends, and nothing it does not. */
export const TILE_ORDER: DashboardTileKey[] = [
  'stockOuts',
  'belowMin',
  'expiring',
  'quarantined',
  'openRecalls',
  'overduePurchaseOrders',
  'pendingReceipts',
];

const APP_BASE = '/inventory';

/**
 * Server routes and alert deep links are absolute (`/inventory/recalls`), the app's router is
 * rooted at `/inventory/`: strip the base so a routerLink stays inside the SPA. A link into another
 * module (`/pharmacy/...`) is left alone and opened as a plain href.
 */
export function toAppRoute(route: string): string | null {
  if (route === APP_BASE) {
    return '/';
  }
  return route.startsWith(`${APP_BASE}/`) ? route.slice(APP_BASE.length) : null;
}

/** Tiles in the canonical order, dropping any key this build does not know how to draw. */
export function orderTiles(tiles: DashboardTile[]): DashboardTile[] {
  const byKey = new Map(tiles.map((t) => [t.key, t]));
  return TILE_ORDER.map((key) => byKey.get(key)).filter((t): t is DashboardTile => t !== undefined);
}

export function coverTone(status: StockCoverStatus): HeatmapTone {
  switch (status) {
    case 'Short':
      return 'danger';
    case 'Tight':
      return 'warning';
    case 'Covered':
      return 'success';
    default:
      return 'neutral';
  }
}

export interface HeatmapView {
  rows: HeatmapAxisItem[];
  columns: HeatmapAxisItem[];
  cells: HeatmapCell[];
}

/** Warehouses down, categories across, days of cover in the cell shaded by the server's judgement. */
export function toHeatmapView(heatmap: CoverHeatmap, label: (code: string, name: string, arabicName: string | null) => string, dayUnit: string): HeatmapView {
  return {
    rows: heatmap.warehouses.map((w) => ({ id: w.id, label: label(w.code, w.name, w.arabicName) })),
    columns: heatmap.categories.map((c) => ({ id: c.id, label: label(c.code, c.name, c.arabicName) })),
    cells: heatmap.cells.map((cell) => ({
      rowId: cell.warehouseId,
      columnId: cell.categoryId,
      value: cell.coverDays,
      label: cell.coverDays === null ? undefined : `${cell.coverDays} ${dayUnit}`,
      tone: coverTone(cell.status),
    })),
  };
}
