import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, AuthService, ButtonComponent, PageHeaderComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { Observable, interval } from 'rxjs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { AdtService } from '../adt/adt.service';
import { Ward } from '../adt/adt.models';
import { NursingTaskListComponent } from './nursing-task-list.component';
import { NursingTaskService } from './nursing-task.service';
import { WardNursingWorklist, localWhen } from './nursing-task.models';

const WARD_KEY = 'emr.nursingTasks.ward';

/**
 * A ward's nursing worklist for the shift: every open task for the patients on the ward, escalated and
 * overdue first, with who is in charge. The charge nurse takes charge here (and so receives escalations);
 * the list refreshes every minute so a task turning late shows without a reload.
 */
@Component({
  selector: 'his-emr-ward-nursing-worklist-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, SelectModule, FormsModule, TranslatePipe, NursingTaskListComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="nw">
        <gl-page-header icon="pi-check-square" [title]="'emr.nav.nursingTasks' | translate" [subtitle]="'emr.nt.worklistSubtitle' | translate">
          <div gl-page-header-actions>
            <p-select
              class="nw__ward"
              [options]="wards()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="wardId()"
              (ngModelChange)="selectWard($event)"
              [placeholder]="'emr.nt.chooseWard' | translate"
              [ariaLabel]="'emr.nt.ward' | translate"
              appendTo="body"
            />
          </div>
        </gl-page-header>

        @if (worklist(); as w) {
          <section class="nw__charge pf-card" [class.nw__charge--none]="!w.chargeNurseId">
            <i class="pi pi-id-card" aria-hidden="true"></i>
            <div class="nw__charge-text">
              @if (w.chargeNurse) {
                <strong>{{ 'emr.nt.inCharge' | translate: { name: w.chargeNurse } }}</strong>
                <span dir="ltr">{{ since(w.chargeNurseSince) }}</span>
              } @else {
                <strong>{{ 'emr.nt.nobodyInCharge' | translate }}</strong>
                <span>{{ 'emr.nt.nobodyInChargeHint' | translate }}</span>
              }
            </div>
            @if (canSupervise()) {
              <div class="nw__charge-actions">
                @if (w.chargeNurseId !== myId()) {
                  <gl-button [disabled]="busy()" (pressed)="run(service.takeCharge(w.wardId), 'emr.nt.chargeTaken')">{{ 'emr.nt.takeCharge' | translate }}</gl-button>
                }
                @if (w.chargeNurseId) {
                  <gl-button variant="secondary" [disabled]="busy()" (pressed)="run(service.releaseCharge(w.wardId), 'emr.nt.chargeReleased')">
                    {{ 'emr.nt.releaseCharge' | translate }}
                  </gl-button>
                }
              </div>
            }
          </section>

          <div class="nw__stats">
            <div class="nw__stat nw__stat--escalated"><span>{{ 'emr.nt.escalated' | translate }}</span><strong>{{ counts().escalated }}</strong></div>
            <div class="nw__stat nw__stat--overdue"><span>{{ 'emr.nt.overdue' | translate }}</span><strong>{{ counts().overdue }}</strong></div>
            <div class="nw__stat"><span>{{ 'emr.nt.dueNextHour' | translate }}</span><strong>{{ counts().nextHour }}</strong></div>
            <div class="nw__stat"><span>{{ 'emr.nt.openTasks' | translate }}</span><strong>{{ w.tasks.length }}</strong></div>
          </div>

          <section class="pf-card nw__list">
            <h2 class="nw__h">{{ 'emr.nt.openTasks' | translate }}</h2>
            <his-emr-nursing-task-list
              [tasks]="w.tasks"
              [showPatient]="true"
              [canWrite]="canWrite()"
              [canSupervise]="canSupervise()"
              [emptyMessage]="'emr.nt.wardClear' | translate"
              (changed)="load()"
            />
          </section>

          @if (w.recentlyDone.length > 0) {
            <section class="pf-card nw__list">
              <h2 class="nw__h">{{ 'emr.nt.doneThisShift' | translate }}</h2>
              <his-emr-nursing-task-list [tasks]="w.recentlyDone" [showPatient]="true" (changed)="load()" />
            </section>
          }
        } @else if (!wardId()) {
          <section class="pf-card nw__empty">
            <i class="pi pi-building" aria-hidden="true"></i>
            <p>{{ 'emr.nt.chooseWardHint' | translate }}</p>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styles: `
    .nw { display: flex; flex-direction: column; gap: var(--gl-space-4); }
    .nw__ward { min-width: 220px; }
    .nw__charge { display: flex; flex-flow: row wrap; align-items: center; gap: 12px; padding: 14px 18px; border-inline-start: 4px solid var(--gl-color-primary); }
    .nw__charge--none { border-inline-start-color: var(--gl-color-warning-fg); background: var(--gl-color-warning-bg); }
    .nw__charge > .pi { font-size: 22px; color: var(--gl-color-primary); }
    .nw__charge-text { display: grid; flex: 1 1 240px; gap: 2px; }
    .nw__charge-text span { color: var(--gl-color-text-muted); font-size: 13px; }
    .nw__charge-actions { display: flex; flex-flow: row wrap; gap: 8px; }
    .nw__stats { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 12px; }
    .nw__stat { display: grid; gap: 4px; padding: 12px 16px; border: 1px solid var(--gl-color-border); border-radius: 12px; background: var(--gl-color-bg); }
    .nw__stat span { color: var(--gl-color-text-muted); font-size: 13px; }
    .nw__stat strong { font-size: 24px; }
    .nw__stat--escalated strong { color: var(--gl-color-danger-fg, var(--gl-color-danger)); }
    .nw__stat--overdue strong { color: var(--gl-color-warning-fg); }
    .nw__list { gap: 12px; padding: 16px 18px; }
    .nw__h { margin: 0; font-size: 16px; }
    .nw__empty { display: grid; justify-items: center; gap: 10px; padding: 48px 16px; color: var(--gl-color-text-muted); }
    .nw__empty .pi { font-size: 36px; color: var(--gl-color-accent); }
  `,
})
export class WardNursingWorklistPage {
  protected readonly service = inject(NursingTaskService);
  private readonly adtService = inject(AdtService);
  private readonly permissionService = inject(PermissionService);
  private readonly authService = inject(AuthService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly allWards = signal<Ward[]>([]);
  protected readonly wardId = signal<string | null>(readWard());
  protected readonly worklist = signal<WardNursingWorklist | null>(null);
  protected readonly busy = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:nursing-tasks:write'));
  protected readonly canSupervise = computed(() => this.permissionService.hasPermission('emr:nursing-tasks:supervise'));
  protected readonly myId = computed(() => this.authService.currentUser()?.userId ?? null);

  protected readonly wards = computed(() => {
    const arabic = this.translate.currentLang() === 'ar';
    return this.allWards().map((w) => ({ value: w.id, label: (arabic && w.nameAr) || w.nameEn }));
  });

  protected readonly counts = computed(() => {
    const tasks = this.worklist()?.tasks ?? [];
    const inAnHour = Date.now() + 60 * 60 * 1000;
    return {
      escalated: tasks.filter((t) => t.escalationLevel === 2).length,
      overdue: tasks.filter((t) => t.overdue && t.escalationLevel < 2).length,
      nextHour: tasks.filter((t) => !t.overdue && new Date(t.dueAt).getTime() <= inAnHour).length,
    };
  });

  constructor() {
    this.adtService
      .listWards()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (wards) => {
          this.allWards.set(wards);
          if (!this.wardId() && wards.length === 1) {
            this.selectWard(wards[0].id);
          }
        },
        error: () => this.allWards.set([]),
      });
    this.load();
    interval(60_000)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.load());
  }

  protected since(instant: string | null): string {
    return instant ? this.translate.instant('emr.nt.since', { time: localWhen(instant) }) : '';
  }

  protected selectWard(id: string | null): void {
    this.wardId.set(id);
    this.worklist.set(null);
    try {
      if (id) {
        localStorage.setItem(WARD_KEY, id);
      }
    } catch {
      // The ward is picked again next time.
    }
    this.load();
  }

  protected load(): void {
    const wardId = this.wardId();
    if (!wardId) {
      return;
    }
    this.service
      .worklist(wardId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (w) => this.worklist.set(w), error: () => this.worklist.set(null) });
  }

  protected run(request: Observable<unknown>, message: string): void {
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.busy.set(false);
        this.toastService.success(this.translate.instant(message));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }
}

function readWard(): string | null {
  try {
    return localStorage.getItem(WARD_KEY);
  } catch {
    return null;
  }
}
