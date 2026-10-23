import { DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { SliderModule } from 'primeng/slider';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { forkJoin, of } from 'rxjs';
import { catchError, map } from 'rxjs/operators';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { EmrEnumPipe } from '../shared/enum-label';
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
} from './facility.models';
import { FacilityService } from './facility.service';
import type { HospitalScene } from './hospital-scene';

type LoadState = 'loading' | 'ready' | 'empty' | 'error';

/**
 * The hospital in 3D (built from the architect's plans): every floor stacked at its elevation with
 * its drawing on the slab and its walls standing, and a marker on every labelled space. Ward rooms
 * show live bed occupancy. Click or search a space for its details; isolate a floor, or pull the
 * stack apart to see the lower ones. The list under the map is the same data without WebGL.
 */
@Component({
  selector: 'his-emr-hospital-map-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    EmrNavComponent,
    EmptyStateComponent,
    EmrEnumPipe,
    TranslatePipe,
    DecimalPipe,
    FormsModule,
    RouterLink,
    ButtonModule,
    SelectModule,
    SliderModule,
    ToggleSwitchModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="hospital-map">
        <header class="hospital-map__header">
          <div>
            <h1>{{ 'emr.map.title' | translate }}</h1>
            @if (layout(); as building) {
              <p class="hospital-map__subtitle">{{ lang() === 'ar' ? building.nameAr : building.nameEn }}</p>
            }
          </div>
          <p class="hospital-map__hint">{{ 'emr.map.hint' | translate }}</p>
        </header>

        @switch (state()) {
          @case ('loading') {
            <p class="hospital-map__status" role="status">{{ 'emr.map.loading' | translate }}</p>
          }
          @case ('empty') {
            <his-emr-empty [message]="'emr.map.emptyTitle' | translate" [hint]="'emr.map.emptyHint' | translate" />
          }
          @case ('error') {
            <his-emr-empty
              [message]="'emr.map.loadFailed' | translate"
              [actionLabel]="'emr.map.retry' | translate"
              (action)="load()"
            />
          }
        }

        <div class="hospital-map__toolbar" [hidden]="state() !== 'ready'">
          <div class="hospital-map__floors" role="group" [attr.aria-label]="'emr.map.floors' | translate">
            <button type="button" class="hospital-map__floor" [class.is-active]="floorCode() === null" (click)="setFloor(null)">
              {{ 'emr.map.allFloors' | translate }}
            </button>
            @for (floor of floors(); track floor.code) {
              <button
                type="button"
                class="hospital-map__floor"
                [class.is-active]="floorCode() === floor.code"
                [attr.aria-pressed]="floorCode() === floor.code"
                [title]="floorLabel(floor.code)"
                (click)="setFloor(floor.code)"
              >
                {{ floor.code }}
              </button>
            }
          </div>

          <div class="hospital-map__controls">
            @if (floorCode() === null) {
              <div class="hospital-map__control">
                <span aria-hidden="true">{{ 'emr.map.spacing' | translate }}</span>
                <p-slider
                  class="hospital-map__slider"
                  [ngModel]="explode()"
                  (ngModelChange)="setExplode($event)"
                  [min]="1"
                  [max]="4"
                  [step]="0.1"
                  [ariaLabel]="'emr.map.spacing' | translate"
                />
              </div>
            }
            <div class="hospital-map__control">
              <p-toggleswitch inputId="hospital-map-walls" [ngModel]="showWalls()" (ngModelChange)="setWalls($event)" />
              <label for="hospital-map-walls">{{ 'emr.map.walls' | translate }}</label>
            </div>
            <p-button
              icon="pi pi-refresh"
              severity="secondary"
              [text]="true"
              [label]="'emr.map.resetView' | translate"
              (onClick)="resetView()"
            />
          </div>
        </div>

        <div class="hospital-map__body" [hidden]="state() !== 'ready'">
          <div class="hospital-map__stage">
            <div #viewport class="hospital-map__viewport" [attr.aria-label]="'emr.map.viewportLabel' | translate" role="img"></div>
            @if (webglFailed()) {
              <p class="hospital-map__webgl" role="status">{{ 'emr.map.webglUnavailable' | translate }}</p>
            }
            @if (tooltip(); as tip) {
              <div class="hospital-map__tooltip" [style.left.px]="tip.x + 14" [style.top.px]="tip.y + 14">{{ tip.text }}</div>
            }
            <div class="hospital-map__legend" [attr.aria-label]="'emr.map.legend' | translate">
              <span class="hospital-map__legend-title">{{ 'emr.map.beds' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.free"></i>{{ 'emr.map.occupancy.free' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.partial"></i>{{ 'emr.map.occupancy.partial' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.full"></i>{{ 'emr.map.occupancy.full' | translate }}</span>
              <span class="hospital-map__chip"><i [style.background]="occupancyColors.closed"></i>{{ 'emr.map.occupancy.closed' | translate }}</span>
              <span class="hospital-map__legend-title">{{ 'emr.map.spaces' | translate }}</span>
              @for (type of legendTypes(); track type) {
                <span class="hospital-map__chip"><i [style.background]="typeColors[type]"></i>{{ 'emr.map.type.' + type | translate }}</span>
              }
            </div>
          </div>

          <aside class="hospital-map__panel" aria-live="polite">
            <label class="hospital-map__search">
              <span class="sr-only">{{ 'emr.map.search' | translate }}</span>
              <i class="pi pi-search" aria-hidden="true"></i>
              <input
                type="search"
                [ngModel]="query()"
                (ngModelChange)="query.set($event)"
                [placeholder]="'emr.map.searchPlaceholder' | translate"
              />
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
                    [ariaLabel]="'emr.map.clearSelection' | translate"
                    (onClick)="selectSpace(null)"
                  />
                </div>
                <dl class="hospital-map__facts">
                  <dt>{{ 'emr.map.use' | translate }}</dt>
                  <dd>{{ 'emr.map.type.' + space.type | translate }}</dd>
                  @if (space.areaM2) {
                    <dt>{{ 'emr.map.area' | translate }}</dt>
                    <dd>{{ 'emr.map.areaValue' | translate: { value: (space.areaM2 | number: '1.0-2') } }}</dd>
                  }
                  @if (space.drawingNumber) {
                    <dt>{{ 'emr.map.drawingNumber' | translate }}</dt>
                    <dd>{{ space.drawingNumber }}</dd>
                  }
                  @if (space.ward; as ward) {
                    <dt>{{ 'emr.map.ward' | translate }}</dt>
                    <dd>{{ lang() === 'ar' && ward.nameAr ? ward.nameAr : ward.nameEn }}</dd>
                  }
                </dl>
                @if (space.beds.length) {
                  @if (bedSummary(space.beds); as summary) {
                    <p class="hospital-map__bed-summary">
                      {{ 'emr.map.bedsFree' | translate: { available: summary.available, total: summary.total } }}
                    </p>
                  }
                  <ul class="hospital-map__beds">
                    @for (bed of space.beds; track bed.id) {
                      <li [class]="'hospital-map__bed is-' + bed.status">
                        <span>{{ 'emr.map.bedCode' | translate: { code: bed.code } }}</span>
                        <span>{{ bed.status | emrEnum }}</span>
                      </li>
                    }
                  </ul>
                  <a class="hospital-map__link" routerLink="/ward-board">{{ 'emr.map.openWardBoard' | translate }}</a>
                }
                @if (space.sourceNote) {
                  <p class="hospital-map__note">
                    <i class="pi pi-info-circle" aria-hidden="true"></i>
                    {{ 'emr.map.inferredNote' | translate }}
                  </p>
                }
              </section>
            } @else {
              <section class="hospital-map__summary">
                <h2>{{ 'emr.map.floorSummary' | translate }}</h2>
                <ul>
                  @for (row of floorSummaries(); track row.floor.code) {
                    <li>
                      <button type="button" (click)="setFloor(row.floor.code)">
                        <strong>{{ row.floor.code }}</strong>
                        <span>{{ floorLabel(row.floor.code) }}</span>
                        @if (row.beds.total) {
                          <em>{{ 'emr.map.bedsFree' | translate: { available: row.beds.available, total: row.beds.total } }}</em>
                        } @else {
                          <em>{{ 'emr.map.spaceCount' | translate: { count: row.spaces } }}</em>
                        }
                      </button>
                    </li>
                  }
                </ul>
              </section>
            }

            <section class="hospital-map__list">
              <h2>
                {{ (floorCode() ? 'emr.map.spacesOnFloor' : 'emr.map.allSpaces') | translate: { floor: floorCode() ? floorLabel(floorCode()!) : '' } }}
                <span class="hospital-map__count">{{ listedSpaces().length }}</span>
              </h2>
              @if (listedSpaces().length === 0) {
                <p class="hospital-map__status">{{ 'emr.map.noMatches' | translate }}</p>
              } @else {
                <ul>
                  @for (space of listedSpaces(); track space.code) {
                    <li>
                      <button
                        type="button"
                        [class.is-selected]="space.code === selectedCode()"
                        (click)="selectSpace(space, true)"
                      >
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
    </gl-app-shell-layout>
  `,
  styleUrl: './hospital-map.page.scss',
})
export class HospitalMapPage {
  private readonly facilityService = inject(FacilityService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly viewport = viewChild<ElementRef<HTMLDivElement>>('viewport');
  private scene: HospitalScene | null = null;

  protected readonly state = signal<LoadState>('loading');
  protected readonly layout = signal<FacilityLayout | null>(null);
  protected readonly webglFailed = signal(false);
  protected readonly floorCode = signal<string | null>(null);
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

  protected readonly floorOptions = computed(() => {
    const lang = this.lang();
    return this.floors().map((f) => ({ value: f.code, label: `${f.code} · ${floorName(f, lang)}` }));
  });

  protected readonly selected = computed(() => this.layout()?.spaces.find((s) => s.code === this.selectedCode()) ?? null);

  protected readonly selectedFloor = computed(() => {
    const space = this.selected();
    return space ? this.layout()?.floors.find((f) => f.code === space.floorCode) ?? null : null;
  });

  /** The list under the map: the isolated floor's spaces, or every floor's, filtered by the search. */
  protected readonly listedSpaces = computed(() => {
    const floor = this.floorCode();
    const query = this.query();
    return (this.layout()?.spaces ?? [])
      .filter((s) => (floor === null || s.floorCode === floor) && matchesSpace(s, query))
      .filter((s) => query || !MINOR_SPACE_TYPES.has(s.type));
  });

  /** Per floor: how many ward beds, and how many free -- the summary a bed manager looks for first. */
  protected readonly floorSummaries = computed(() =>
    this.floors().map((floor) => {
      const spaces = (this.layout()?.spaces ?? []).filter((s) => s.floorCode === floor.code);
      const beds = bedSummary(spaces.flatMap((s) => s.beds));
      return { floor, spaces: spaces.length, beds };
    }),
  );

  protected readonly legendTypes = computed(() => {
    const present = new Set((this.layout()?.spaces ?? []).map((s) => s.type));
    return FACILITY_SPACE_TYPES.filter((t) => present.has(t) && t !== 'PatientRoom' && t !== 'Isolation');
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

  protected load(): void {
    this.state.set('loading');
    this.facilityService
      .getLayout()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (layout) => {
          this.layout.set(layout);
          this.state.set(layout.floors.length ? 'ready' : 'empty');
          if (layout.floors.length) void this.buildScene(layout);
        },
        error: (error: { status?: number }) => this.state.set(error?.status === 404 ? 'empty' : 'error'),
      });
  }

  protected setFloor(code: string | null): void {
    this.floorCode.set(code);
    this.scene?.isolate(code);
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
    this.scene?.select(space?.code ?? null);
    if (space && focus) {
      if (this.floorCode() !== null && this.floorCode() !== space.floorCode) this.setFloor(space.floorCode);
      this.scene?.focus(space.code);
    }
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
    const plans = await new Promise<Map<string, import('three').Texture>>((resolve) => {
      const floorsWithPlans = layout.floors.filter((f) => f.hasPlan);
      if (floorsWithPlans.length === 0) return resolve(new Map());
      forkJoin(
        floorsWithPlans.map((floor) =>
          this.facilityService.getFloorPlan(floor.id).pipe(
            map((blob) => ({ floor, blob })),
            catchError(() => of({ floor, blob: null as Blob | null })),
          ),
        ),
      ).subscribe(async (results) => {
        const loader = new THREE.TextureLoader();
        const textures = new Map<string, import('three').Texture>();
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
