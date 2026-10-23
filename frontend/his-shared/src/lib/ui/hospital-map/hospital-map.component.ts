import { DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SliderModule } from 'primeng/slider';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { forkJoin, of } from 'rxjs';
import { catchError, map } from 'rxjs/operators';
import type { Texture } from 'three';
import {
  FACILITY_SPACE_TYPES,
  FacilityLayout,
  FacilitySpace,
  MINOR_SPACE_TYPES,
  OCCUPANCY_COLORS,
  SPACE_TYPE_COLORS,
  bedSummary,
  floorName,
  markerColor,
  matchesSpace,
  spaceName,
} from './hospital-map.models';
import { HospitalMapService } from './hospital-map.service';
import type { HospitalScene } from './hospital-scene';

type LoadState = 'loading' | 'ready' | 'empty' | 'error';

/** Which floors the viewer last had switched on -- a per-browser convenience, never required. */
const FLOORS_STORAGE_KEY = 'gl-hospital-map-floors';

/**
 * The hospital in 3D, built from the architect's plans, for any module to host inside its own shell
 * (EMR, Inventory, ...). Every floor sits at its elevation with its drawing on the slab and its walls
 * standing, and every labelled space has a marker. Floors switch on and off independently. Ward
 * rooms show live bed occupancy for users who may see it (the API leaves beds out otherwise). Click
 * or search a space for its details. The list beside the map is the same data without WebGL.
 *
 * Catalog keys live under `hospitalMap.*` in each host app's own catalog.
 */
@Component({
  selector: 'gl-hospital-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, DecimalPipe, FormsModule, RouterLink, ButtonModule, SliderModule, ToggleSwitchModule],
  template: `
    <div class="hospital-map">
      <header class="hospital-map__header">
        <div>
          <h1>{{ 'hospitalMap.title' | translate }}</h1>
          @if (layout(); as building) {
            <p class="hospital-map__subtitle">{{ lang() === 'ar' ? building.nameAr : building.nameEn }}</p>
          }
        </div>
        <p class="hospital-map__hint">{{ 'hospitalMap.hint' | translate }}</p>
      </header>

      @switch (state()) {
        @case ('loading') {
          <p class="hospital-map__status" role="status">{{ 'hospitalMap.loading' | translate }}</p>
        }
        @case ('empty') {
          <div class="hospital-map__message" role="status">
            <strong>{{ 'hospitalMap.emptyTitle' | translate }}</strong>
            <p>{{ 'hospitalMap.emptyHint' | translate }}</p>
          </div>
        }
        @case ('error') {
          <div class="hospital-map__message" role="alert">
            <strong>{{ 'hospitalMap.loadFailed' | translate }}</strong>
            <p-button severity="secondary" [label]="'hospitalMap.retry' | translate" (onClick)="load()" />
          </div>
        }
      }

      <div class="hospital-map__toolbar" [hidden]="state() !== 'ready'">
        <div class="hospital-map__floors" role="group" [attr.aria-label]="'hospitalMap.floors' | translate">
          @for (floor of floors(); track floor.code) {
            <button
              type="button"
              class="hospital-map__floor"
              [class.is-active]="isFloorOn(floor.code)"
              [attr.aria-pressed]="isFloorOn(floor.code)"
              [title]="floorLabel(floor.code)"
              (click)="toggleFloor(floor.code)"
            >
              <i class="pi" [class.pi-eye]="isFloorOn(floor.code)" [class.pi-eye-slash]="!isFloorOn(floor.code)" aria-hidden="true"></i>
              {{ floor.code }}
            </button>
          }
          <p-button severity="secondary" [text]="true" size="small" [label]="'hospitalMap.showAll' | translate" (onClick)="showAllFloors()" />
          <p-button severity="secondary" [text]="true" size="small" [label]="'hospitalMap.hideAll' | translate" (onClick)="hideAllFloors()" />
        </div>

        <div class="hospital-map__controls">
          @if (visibleCount() > 1) {
            <div class="hospital-map__control">
              <span aria-hidden="true">{{ 'hospitalMap.spacing' | translate }}</span>
              <p-slider
                class="hospital-map__slider"
                [ngModel]="explode()"
                (ngModelChange)="setExplode($event)"
                [min]="1"
                [max]="4"
                [step]="0.1"
                [ariaLabel]="'hospitalMap.spacing' | translate"
              />
            </div>
          }
          <div class="hospital-map__control">
            <p-toggleswitch inputId="hospital-map-walls" [ngModel]="showWalls()" (ngModelChange)="setWalls($event)" />
            <label for="hospital-map-walls">{{ 'hospitalMap.walls' | translate }}</label>
          </div>
          <p-button icon="pi pi-refresh" severity="secondary" [text]="true" [label]="'hospitalMap.resetView' | translate" (onClick)="resetView()" />
        </div>
      </div>

      <div class="hospital-map__body" [hidden]="state() !== 'ready'">
        <div class="hospital-map__stage">
          <div #viewport class="hospital-map__viewport" [attr.aria-label]="'hospitalMap.viewportLabel' | translate" role="img"></div>
          @if (webglFailed()) {
            <p class="hospital-map__webgl" role="status">{{ 'hospitalMap.webglUnavailable' | translate }}</p>
          } @else if (visibleCount() === 0) {
            <p class="hospital-map__webgl" role="status">{{ 'hospitalMap.noFloorsOn' | translate }}</p>
          }
          @if (tooltip(); as tip) {
            <div class="hospital-map__tooltip" [style.left.px]="tip.x + 14" [style.top.px]="tip.y + 14">{{ tip.text }}</div>
          }
          <div class="hospital-map__legend" [attr.aria-label]="'hospitalMap.legend' | translate">
            @if (hasBeds()) {
              <span class="hospital-map__legend-title">{{ 'hospitalMap.beds' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.free"></i>{{ 'hospitalMap.occupancy.free' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.partial"></i>{{ 'hospitalMap.occupancy.partial' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.full"></i>{{ 'hospitalMap.occupancy.full' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.closed"></i>{{ 'hospitalMap.occupancy.closed' | translate }}</span>
            }
            <span class="hospital-map__legend-title">{{ 'hospitalMap.spaces' | translate }}</span>
            @for (type of legendTypes(); track type) {
              <span class="hospital-map__chip"><i [style.background]="typeColors[type]"></i>{{ 'hospitalMap.type.' + type | translate }}</span>
            }
          </div>
        </div>

        <aside class="hospital-map__panel" aria-live="polite">
          <label class="hospital-map__search">
            <span class="hospital-map__sr-only">{{ 'hospitalMap.search' | translate }}</span>
            <i class="pi pi-search" aria-hidden="true"></i>
            <input type="search" [ngModel]="query()" (ngModelChange)="query.set($event)" [placeholder]="'hospitalMap.searchPlaceholder' | translate" />
          </label>

          @if (selected(); as space) {
            <section class="hospital-map__detail">
              <div class="hospital-map__detail-head">
                <span class="hospital-map__swatch" [style.background]="markerColor(space)"></span>
                <div>
                  <h2>{{ spaceName(space) }}</h2>
                  <p>{{ space.code }} · {{ floorLabel(space.floorCode) }}</p>
                </div>
                <p-button
                  icon="pi pi-times"
                  severity="secondary"
                  [text]="true"
                  [rounded]="true"
                  [ariaLabel]="'hospitalMap.clearSelection' | translate"
                  (onClick)="selectSpace(null)"
                />
              </div>
              <dl class="hospital-map__facts">
                <dt>{{ 'hospitalMap.use' | translate }}</dt>
                <dd>{{ 'hospitalMap.type.' + space.type | translate }}</dd>
                @if (space.areaM2) {
                  <dt>{{ 'hospitalMap.area' | translate }}</dt>
                  <dd>{{ 'hospitalMap.areaValue' | translate: { value: (space.areaM2 | number: '1.0-2') } }}</dd>
                }
                @if (space.drawingNumber) {
                  <dt>{{ 'hospitalMap.drawingNumber' | translate }}</dt>
                  <dd>{{ space.drawingNumber }}</dd>
                }
                @if (space.ward; as ward) {
                  <dt>{{ 'hospitalMap.ward' | translate }}</dt>
                  <dd>{{ lang() === 'ar' && ward.nameAr ? ward.nameAr : ward.nameEn }}</dd>
                }
              </dl>
              @if (space.beds.length) {
                @if (bedSummary(space.beds); as summary) {
                  <p class="hospital-map__bed-summary">
                    {{ 'hospitalMap.bedsFree' | translate: { available: summary.available, total: summary.total } }}
                  </p>
                }
                <ul class="hospital-map__beds">
                  @for (bed of space.beds; track bed.id) {
                    <li [class]="'hospital-map__bed is-' + bed.status">
                      <span>{{ 'hospitalMap.bedCode' | translate: { code: bed.code } }}</span>
                      <span>{{ 'hospitalMap.bedStatus.' + bed.status | translate }}</span>
                    </li>
                  }
                </ul>
                @if (wardBoardLink(); as link) {
                  <a class="hospital-map__link" [routerLink]="link">{{ 'hospitalMap.openWardBoard' | translate }}</a>
                }
              }
              @if (space.sourceNote) {
                <p class="hospital-map__note">
                  <i class="pi pi-info-circle" aria-hidden="true"></i>
                  {{ 'hospitalMap.inferredNote' | translate }}
                </p>
              }
            </section>
          } @else {
            <section class="hospital-map__summary">
              <h2>{{ 'hospitalMap.floorSummary' | translate }}</h2>
              <ul>
                @for (row of floorSummaries(); track row.floor.code) {
                  <li>
                    <button type="button" [class.is-off]="!isFloorOn(row.floor.code)" (click)="showOnly(row.floor.code)">
                      <strong>{{ row.floor.code }}</strong>
                      <span>{{ floorLabel(row.floor.code) }}</span>
                      @if (row.beds.total) {
                        <em>{{ 'hospitalMap.bedsFree' | translate: { available: row.beds.available, total: row.beds.total } }}</em>
                      } @else {
                        <em>{{ 'hospitalMap.spaceCount' | translate: { count: row.spaces } }}</em>
                      }
                    </button>
                  </li>
                }
              </ul>
            </section>
          }

          <section class="hospital-map__list">
            <h2>
              {{ 'hospitalMap.spacesShown' | translate }}
              <span class="hospital-map__count">{{ listedSpaces().length }}</span>
            </h2>
            @if (listedSpaces().length === 0) {
              <p class="hospital-map__status">{{ 'hospitalMap.noMatches' | translate }}</p>
            } @else {
              <ul>
                @for (space of listedSpaces(); track space.code) {
                  <li>
                    <button type="button" [class.is-selected]="space.code === selectedCode()" (click)="selectSpace(space, true)">
                      <span class="hospital-map__swatch" [style.background]="markerColor(space)"></span>
                      <span class="hospital-map__code">{{ space.code }}</span>
                      <span class="hospital-map__name">{{ spaceName(space) }}</span>
                      @if (space.beds.length) {
                        @if (bedSummary(space.beds); as summary) {
                          <span class="hospital-map__beds-mini">{{ summary.available }}/{{ summary.total }}</span>
                        }
                      }
                    </button>
                  </li>
                }
              </ul>
            }
          </section>
        </aside>
      </div>
    </div>
  `,
  styleUrl: './hospital-map.component.scss',
})
export class HospitalMapComponent {
  /** Where "open the ward board" goes in the host app; no link when the host has no ward board. */
  readonly wardBoardLink = input<string | null>(null);

  private readonly mapService = inject(HospitalMapService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly viewport = viewChild<ElementRef<HTMLDivElement>>('viewport');
  private scene: HospitalScene | null = null;

  protected readonly state = signal<LoadState>('loading');
  protected readonly layout = signal<FacilityLayout | null>(null);
  protected readonly webglFailed = signal(false);
  /** Floors switched on; null = all. */
  protected readonly visibleFloors = signal<ReadonlySet<string> | null>(readStoredFloors());
  protected readonly explode = signal(1.6);
  protected readonly showWalls = signal(true);
  protected readonly selectedCode = signal<string | null>(null);
  protected readonly query = signal('');
  protected readonly tooltip = signal<{ text: string; x: number; y: number } | null>(null);

  protected readonly typeColors = SPACE_TYPE_COLORS;
  protected readonly occupancyColors = OCCUPANCY_COLORS;
  protected readonly bedSummary = bedSummary;
  protected readonly markerColor = markerColor;

  protected readonly lang = computed(() => this.translate.currentLang() ?? 'en');

  protected readonly floors = computed(() => [...(this.layout()?.floors ?? [])].sort((a, b) => b.level - a.level));

  protected readonly visibleCount = computed(() => this.floors().filter((f) => this.isFloorOn(f.code)).length);

  protected readonly hasBeds = computed(() => (this.layout()?.spaces ?? []).some((s) => s.beds.length > 0));

  protected readonly selected = computed(() => this.layout()?.spaces.find((s) => s.code === this.selectedCode()) ?? null);

  /** The list beside the map: the spaces of the floors that are on, filtered by the search. */
  protected readonly listedSpaces = computed(() => {
    const query = this.query();
    return (this.layout()?.spaces ?? [])
      .filter((s) => this.isFloorOn(s.floorCode) && matchesSpace(s, query))
      .filter((s) => query || !MINOR_SPACE_TYPES.has(s.type));
  });

  /** Per floor: how many ward beds, and how many free -- the summary a bed manager looks for first. */
  protected readonly floorSummaries = computed(() =>
    this.floors().map((floor) => {
      const spaces = (this.layout()?.spaces ?? []).filter((s) => s.floorCode === floor.code);
      return { floor, spaces: spaces.length, beds: bedSummary(spaces.flatMap((s) => s.beds)) };
    }),
  );

  protected readonly legendTypes = computed(() => {
    const present = new Set((this.layout()?.spaces ?? []).map((s) => s.type));
    const hasBeds = this.hasBeds();
    return FACILITY_SPACE_TYPES.filter((t) => present.has(t) && !(hasBeds && (t === 'PatientRoom' || t === 'Isolation')));
  });

  constructor() {
    afterNextRender(() => this.load());
    this.destroyRef.onDestroy(() => this.scene?.dispose());
  }

  protected spaceName(space: FacilitySpace): string {
    return spaceName(space, this.lang());
  }

  protected floorLabel(code: string): string {
    const floor = this.layout()?.floors.find((f) => f.code === code);
    return floor ? floorName(floor, this.lang()) : code;
  }

  protected isFloorOn(code: string): boolean {
    const visible = this.visibleFloors();
    return visible === null || visible.has(code);
  }

  protected load(): void {
    this.state.set('loading');
    this.mapService
      .getLayout()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (layout) => {
          this.layout.set(layout);
          // A stored floor that no longer exists must not leave everything switched off.
          const stored = this.visibleFloors();
          if (stored) this.applyFloors(new Set([...stored].filter((code) => layout.floors.some((f) => f.code === code))));
          this.state.set(layout.floors.length ? 'ready' : 'empty');
          if (layout.floors.length) void this.buildScene(layout);
        },
        error: (error: { status?: number }) => this.state.set(error?.status === 404 ? 'empty' : 'error'),
      });
  }

  protected toggleFloor(code: string): void {
    const next = new Set(this.visibleFloors() ?? this.floors().map((f) => f.code));
    if (next.has(code)) next.delete(code);
    else next.add(code);
    this.applyFloors(next);
  }

  protected showOnly(code: string): void {
    this.applyFloors(new Set([code]));
  }

  protected showAllFloors(): void {
    this.applyFloors(null);
  }

  protected hideAllFloors(): void {
    this.applyFloors(new Set());
  }

  protected setExplode(value: number): void {
    this.explode.set(value);
    this.scene?.setExplode(value);
  }

  protected setWalls(value: boolean): void {
    this.showWalls.set(value);
    this.scene?.setWallsVisible(value);
  }

  protected resetView(): void {
    this.scene?.resetView();
  }

  protected selectSpace(space: FacilitySpace | null, focus = false): void {
    this.selectedCode.set(space?.code ?? null);
    if (space && !this.isFloorOn(space.floorCode)) this.toggleFloor(space.floorCode);
    this.scene?.select(space?.code ?? null);
    if (space && focus) this.scene?.focus(space.code);
  }

  private applyFloors(floors: ReadonlySet<string> | null): void {
    // Every floor on is "all", so a floor added to the building later is on too.
    const all = this.floors().length > 0 && floors !== null && this.floors().every((f) => floors.has(f.code));
    const value = all ? null : floors;
    this.visibleFloors.set(value);
    this.scene?.setVisibleFloors(value);
    writeStoredFloors(value);
  }

  private async buildScene(layout: FacilityLayout): Promise<void> {
    const host = this.viewport()?.nativeElement;
    if (!host) return;
    if (!webglAvailable()) {
      this.webglFailed.set(true);
      return;
    }
    const [{ HospitalScene }, THREE] = await Promise.all([import('./hospital-scene'), import('three')]);

    // Plans load alongside the scene; a floor whose image fails is still drawn, as a plain slab.
    const plans = await new Promise<Map<string, Texture>>((resolve) => {
      const floorsWithPlans = layout.floors.filter((f) => f.hasPlan);
      if (floorsWithPlans.length === 0) return resolve(new Map());
      forkJoin(
        floorsWithPlans.map((floor) =>
          this.mapService.getFloorPlan(floor.id).pipe(
            map((blob) => ({ floor, blob })),
            catchError(() => of({ floor, blob: null as Blob | null })),
          ),
        ),
      ).subscribe(async (results) => {
        const loader = new THREE.TextureLoader();
        const textures = new Map<string, Texture>();
        for (const { floor, blob } of results) {
          if (!blob) continue;
          const url = URL.createObjectURL(blob);
          try {
            textures.set(floor.id, await loader.loadAsync(url));
          } catch {
            // drawn without its plan
          } finally {
            URL.revokeObjectURL(url);
          }
        }
        resolve(textures);
      });
    });

    if (this.destroyRef.destroyed) return;
    try {
      this.scene = new HospitalScene(host, {
        pick: (code) => this.selectSpace(this.layout()?.spaces.find((s) => s.code === code) ?? null),
        hover: (code, x, y) => {
          const space = code ? this.layout()?.spaces.find((s) => s.code === code) : null;
          this.tooltip.set(space ? { text: `${space.code} · ${this.spaceName(space)}`, x, y } : null);
        },
      });
      this.scene.load(layout, plans);
      this.scene.setExplode(this.explode());
      this.scene.setVisibleFloors(this.visibleFloors());
    } catch {
      this.webglFailed.set(true);
    }
  }
}

function webglAvailable(): boolean {
  try {
    const canvas = document.createElement('canvas');
    return !!(canvas.getContext('webgl2') ?? canvas.getContext('webgl'));
  } catch {
    return false;
  }
}

function readStoredFloors(): ReadonlySet<string> | null {
  try {
    const raw = localStorage.getItem(FLOORS_STORAGE_KEY);
    const parsed: unknown = raw ? JSON.parse(raw) : null;
    return Array.isArray(parsed) ? new Set(parsed.filter((v): v is string => typeof v === 'string')) : null;
  } catch {
    return null;
  }
}

function writeStoredFloors(floors: ReadonlySet<string> | null): void {
  try {
    if (floors === null) localStorage.removeItem(FLOORS_STORAGE_KEY);
    else localStorage.setItem(FLOORS_STORAGE_KEY, JSON.stringify([...floors]));
  } catch {
    // storage blocked: the choice just isn't remembered
  }
}
