import { Injectable, signal } from '@angular/core';

export interface PageTab {
  label: string;
  /** PrimeIcons name, e.g. 'pi-box'. */
  icon: string;
  routerLink: string;
}

/**
 * Carries the tab bar of the page on screen from the sidebar menu, which knows which pages belong
 * together, to the shell layout, which draws the bar above the page. The layout provides it, so each
 * page gets its own and a page without tabs never inherits the last one's.
 */
@Injectable()
export class PageTabsHost {
  readonly tabs = signal<readonly PageTab[]>([]);
}
