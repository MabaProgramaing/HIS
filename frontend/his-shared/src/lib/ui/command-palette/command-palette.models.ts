import { InjectionToken, Provider } from '@angular/core';
import { Observable } from 'rxjs';

/** One row of the palette's search results, as the server sends it (`GET /search`). */
export interface PaletteHit {
  type: string;
  id: string;
  title: string;
  subtitle: string | null;
  /** Absolute app route (`/inventory/items/{id}`); the palette decides router link vs. plain navigation. */
  route: string;
  score: number;
}

export interface PaletteGroup {
  type: string;
  hits: PaletteHit[];
}

export interface PaletteSearchResult {
  query: string;
  module: string | null;
  groups: PaletteGroup[];
}

/**
 * A command the palette offers: "go to" a route or run an action. `labelKey` is translated by the
 * host app's catalog (falling back to `label`), `keywords` widen what typed text matches it, and
 * `permission` hides it from anyone who could not act on it anyway.
 */
export interface PaletteCommand {
  id: string;
  label: string;
  labelKey?: string;
  icon?: string;
  /** In-app route, relative to the app's router (`/purchase-orders/new`). */
  route?: string;
  action?: () => void;
  keywords?: string[];
  permission?: string;
}

/** What an app tells the shared palette about itself (HIS-063). */
export interface CommandPaletteConfig {
  /** Passed as `module=` to the search endpoint. */
  module: string;
  /** The app's mount path (`/inventory`): a server route under it becomes a router link, any other opens as a plain navigation. */
  basePath: string;
  commands: PaletteCommand[];
  /** Override the search (tests, or an app with its own index); defaults to `GET /search?q=&module=`. */
  search?: (query: string) => Observable<PaletteSearchResult>;
}

export const COMMAND_PALETTE_CONFIG = new InjectionToken<CommandPaletteConfig>('COMMAND_PALETTE_CONFIG');

export function provideCommandPalette(config: CommandPaletteConfig): Provider {
  return { provide: COMMAND_PALETTE_CONFIG, useValue: config };
}

/** A recently opened hit, kept per module in localStorage. */
export interface PaletteRecent {
  type: string;
  id: string;
  title: string;
  subtitle: string | null;
  route: string;
  openedAt: string;
}
