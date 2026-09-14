import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, of } from 'rxjs';
import { ApiClient } from '../../http/api-client.service';
import { PermissionService } from '../../services/permission/permission.service';
import {
  COMMAND_PALETTE_CONFIG,
  CommandPaletteConfig,
  PaletteCommand,
  PaletteHit,
  PaletteRecent,
  PaletteSearchResult,
} from './command-palette.models';

const RECENT_LIMIT = 8;

/**
 * The palette's state and the two things it does (HIS-063): search the module through the shared
 * endpoint, and open a hit -- as a router link when the route is inside this app, as a plain
 * navigation when it belongs to another module. Recent hits are kept per module in localStorage
 * and every read is guarded, so a private window only means an empty list.
 */
@Injectable({ providedIn: 'root' })
export class CommandPaletteService {
  private readonly config = inject(COMMAND_PALETTE_CONFIG, { optional: true });
  private readonly apiClient = inject(ApiClient);
  private readonly router = inject(Router);
  private readonly permissionService = inject(PermissionService);

  readonly isOpen = signal(false);
  readonly recent = signal<PaletteRecent[]>(this.readRecent());

  /** True when an app has registered itself; the shell only draws the palette then. */
  readonly enabled = computed(() => this.config !== null);

  readonly commands = computed<PaletteCommand[]>(() =>
    (this.config?.commands ?? []).filter((c) => !c.permission || this.permissionService.hasPermission(c.permission)),
  );

  open(): void {
    this.isOpen.set(true);
  }

  close(): void {
    this.isOpen.set(false);
  }

  toggle(): void {
    this.isOpen.set(!this.isOpen());
  }

  search(query: string): Observable<PaletteSearchResult> {
    const config = this.config;
    if (!config) {
      return of({ query, module: null, groups: [] });
    }
    if (config.search) {
      return config.search(query);
    }
    return this.apiClient.get<PaletteSearchResult>('/search', { q: query, module: config.module });
  }

  /** A server route under this app's base becomes a router link; anything else is another module. */
  toAppRoute(route: string): string | null {
    const base = this.config?.basePath ?? '';
    if (!base) {
      return route;
    }
    if (route === base) {
      return '/';
    }
    return route.startsWith(`${base}/`) ? route.slice(base.length) : null;
  }

  openHit(hit: PaletteHit): void {
    this.remember(hit);
    this.close();
    this.navigate(hit.route);
  }

  runCommand(command: PaletteCommand): void {
    this.close();
    if (command.action) {
      command.action();
    } else if (command.route) {
      void this.router.navigateByUrl(command.route);
    }
  }

  navigate(route: string): void {
    const inApp = this.toAppRoute(route);
    if (inApp !== null) {
      void this.router.navigateByUrl(inApp);
    } else {
      this.leaveApp(route);
    }
  }

  /** A full navigation into another module's app; separate so a spec can watch it without touching window.location. */
  protected leaveApp(route: string): void {
    window.location.assign(route);
  }

  private remember(hit: PaletteHit): void {
    const next: PaletteRecent[] = [
      { type: hit.type, id: hit.id, title: hit.title, subtitle: hit.subtitle, route: hit.route, openedAt: new Date().toISOString() },
      ...this.recent().filter((r) => !(r.type === hit.type && r.id === hit.id)),
    ].slice(0, RECENT_LIMIT);
    this.recent.set(next);
    try {
      localStorage.setItem(this.storageKey(), JSON.stringify(next));
    } catch {
      // Storage unavailable: recents last for this page only.
    }
  }

  private readRecent(): PaletteRecent[] {
    try {
      const raw = localStorage.getItem(this.storageKey());
      const parsed = raw ? (JSON.parse(raw) as unknown) : [];
      return Array.isArray(parsed) ? (parsed as PaletteRecent[]).filter((r) => typeof r?.route === 'string').slice(0, RECENT_LIMIT) : [];
    } catch {
      return [];
    }
  }

  private storageKey(): string {
    return `gl.palette.recent.${(this.config as CommandPaletteConfig | null)?.module ?? 'app'}`;
  }
}
