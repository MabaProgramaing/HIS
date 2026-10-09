import { ChangeDetectionStrategy, Component, DestroyRef, EventEmitter, Input, Output, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { NursingTask, isOpen, localWhen, repeatLabel } from './nursing-task.models';
import { NursingTaskService } from './nursing-task.service';

type Panel = { task: NursingTask; kind: 'complete' | 'cancel' | 'assign' };

/**
 * A list of nursing tasks with their actions -- take, complete (with an optional note), hand back,
 * cancel with a coded reason (this occurrence or the whole series), and assign (charge nurse). Used by the
 * patient chart and the ward worklist; late tasks are flagged by how far they have escalated.
 */
@Component({
  selector: 'his-emr-nursing-task-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, RouterLink, ButtonComponent, ClinicalLookupComponent],
  template: `
    <div class="ntl">
      @for (t of tasks; track t.id) {
        <article class="ntl__row" [class]="'ntl__row ntl__row--' + rowState(t)">
          <div class="ntl__when">
            <strong dir="ltr">{{ time(t.dueAt) }}</strong>
            <span dir="ltr">{{ date(t.dueAt) }}</span>
          </div>
          <div class="ntl__main">
            <div class="ntl__title">
              <span>{{ title(t) }}</span>
              @if (t.priority === 'High' || t.priority === 'Critical') {
                <span class="ntl__tag ntl__tag--prio">{{ 'emr.nt.priority' + t.priority | translate }}</span>
              }
              @if (t.escalationLevel === 2) {
                <span class="ntl__tag ntl__tag--escalated"><i class="pi pi-exclamation-circle" aria-hidden="true"></i>{{ 'emr.nt.escalated' | translate }}</span>
              } @else if (t.overdue) {
                <span class="ntl__tag ntl__tag--overdue"><i class="pi pi-clock" aria-hidden="true"></i>{{ 'emr.nt.overdue' | translate }}</span>
              }
              @if (t.repeatEveryMinutes) {
                <span class="ntl__tag"><i class="pi pi-replay" aria-hidden="true"></i>{{ repeat(t).key | translate: repeat(t).params }}</span>
              }
            </div>
            <div class="ntl__meta">
              @if (showPatient) {
                <a [routerLink]="['/patients', t.patientId]" [queryParams]="{ tab: 'nursingTasks' }" class="ntl__patient">
                  @if (t.bed) {
                    <span class="ntl__bed" dir="ltr">{{ t.bed }}</span>
                  }
                  {{ t.patientName }} <span dir="ltr">· {{ t.patientMrn }}</span>
                </a>
              }
              @if (t.status === 'Completed') {
                <span>{{ 'emr.nt.doneBy' | translate: { name: t.completedByName ?? '—', time: completedTime(t) } }}</span>
              } @else if (t.status === 'Cancelled') {
                <span>{{ 'emr.nt.cancelledBecause' | translate: { reason: t.cancellationReason ?? '—' } }}</span>
              } @else if (t.assigneeName) {
                <span><i class="pi pi-user" aria-hidden="true"></i> {{ t.assigneeName }}</span>
              } @else {
                <span class="ntl__unassigned">{{ 'emr.nt.inWardQueue' | translate }}</span>
              }
            </div>
            @if (t.instructions) {
              <p class="ntl__text">{{ t.instructions }}</p>
            }
            @if (t.completionNote) {
              <p class="ntl__text"><i class="pi pi-check" aria-hidden="true"></i> {{ t.completionNote }}</p>
            }
          </div>
          @if (open(t) && canWrite) {
            <div class="ntl__actions">
              @if (!t.assigneeId) {
                <gl-button variant="secondary" [disabled]="busy()" (pressed)="run(service.claim(t.id), 'emr.nt.taken')">{{ 'emr.nt.take' | translate }}</gl-button>
              } @else {
                <gl-button variant="secondary" [disabled]="busy()" (pressed)="run(service.release(t.id), 'emr.nt.released')">{{ 'emr.nt.handBack' | translate }}</gl-button>
              }
              <gl-button [disabled]="busy()" (pressed)="openPanel(t, 'complete')">{{ 'emr.nt.done' | translate }}</gl-button>
              @if (canSupervise) {
                <gl-button variant="secondary" [disabled]="busy()" (pressed)="openPanel(t, 'assign')">{{ 'emr.nt.assign' | translate }}</gl-button>
              }
              <button
                type="button"
                class="ntl__icon"
                [attr.aria-label]="'emr.nt.cancelTask' | translate"
                [attr.title]="'emr.nt.cancelTask' | translate"
                (click)="openPanel(t, 'cancel')"
              >
                <i class="pi pi-times" aria-hidden="true"></i>
              </button>
            </div>
          }
          @if (panel()?.task?.id === t.id) {
            <div class="ntl__panel">
              @switch (panel()?.kind) {
                @case ('complete') {
                  <label class="ntl__field ntl__field--grow">
                    <span>{{ 'emr.nt.completionNote' | translate }}</span>
                    <input class="ntl__input" maxlength="1000" [ngModel]="note()" (ngModelChange)="note.set($event)" />
                  </label>
                  <div class="ntl__panel-actions">
                    <gl-button variant="secondary" (pressed)="panel.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                    <gl-button [disabled]="busy()" (pressed)="complete(t)">{{ 'emr.nt.markDone' | translate }}</gl-button>
                  </div>
                }
                @case ('cancel') {
                  <his-emr-clinical-lookup
                    class="ntl__field--grow"
                    [source]="cancelSource"
                    [label]="'emr.nt.cancelReason' | translate"
                    [placeholder]="'emr.s.typeToSearch' | translate"
                    [required]="true"
                    [item]="reason()"
                    (itemChange)="reason.set($event)"
                  />
                  @if (t.repeatEveryMinutes) {
                    <label class="ntl__check">
                      <input type="checkbox" [ngModel]="wholeSeries()" (ngModelChange)="wholeSeries.set($event)" />
                      {{ 'emr.nt.stopSeries' | translate }}
                    </label>
                  }
                  <div class="ntl__panel-actions">
                    <gl-button variant="secondary" (pressed)="panel.set(null)">{{ 'emr.nt.keepTask' | translate }}</gl-button>
                    <gl-button variant="danger" [disabled]="busy() || !reason()" (pressed)="cancel(t)">{{ 'emr.nt.cancelTask' | translate }}</gl-button>
                  </div>
                }
                @case ('assign') {
                  <his-emr-clinical-lookup
                    class="ntl__field--grow"
                    [source]="userSource"
                    [label]="'emr.nt.nurse' | translate"
                    [placeholder]="'emr.s.typeToSearch' | translate"
                    [required]="true"
                    [item]="nurse()"
                    (itemChange)="nurse.set($event)"
                  />
                  <div class="ntl__panel-actions">
                    <gl-button variant="secondary" (pressed)="panel.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                    <gl-button [disabled]="busy() || !nurse()" (pressed)="assign(t)">{{ 'emr.nt.assign' | translate }}</gl-button>
                  </div>
                }
              }
            </div>
          }
        </article>
      } @empty {
        <p class="ntl__empty">{{ emptyMessage }}</p>
      }
    </div>
  `,
  styles: `
    .ntl { display: grid; gap: 8px; }
    .ntl__row {
      display: grid; grid-template-columns: 74px minmax(0, 1fr) auto; gap: 8px 14px; align-items: start;
      padding: 10px 14px; border: 1px solid var(--gl-color-border); border-inline-start: 4px solid var(--gl-color-border);
      border-radius: 10px; background: var(--gl-color-bg);
    }
    .ntl__row--overdue { border-inline-start-color: var(--gl-color-warning-fg); }
    .ntl__row--escalated { border-inline-start-color: var(--gl-color-danger-fg, var(--gl-color-danger)); background: var(--gl-color-danger-bg, var(--gl-color-warning-bg)); }
    .ntl__row--closed { opacity: 0.75; }
    .ntl__when { display: grid; font-variant-numeric: tabular-nums; }
    .ntl__when strong { font-size: 16px; }
    .ntl__when span { color: var(--gl-color-text-muted); font-size: 11px; }
    .ntl__main { min-width: 0; display: grid; gap: 4px; }
    .ntl__title { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; font-weight: 700; }
    .ntl__meta { display: flex; flex-wrap: wrap; gap: 4px 12px; color: var(--gl-color-text-muted); font-size: 13px; }
    .ntl__patient { color: var(--gl-color-primary); font-weight: 600; text-decoration: none; }
    .ntl__bed {
      display: inline-flex; margin-inline-end: 4px; padding: 0 6px; border-radius: 6px;
      background: var(--gl-color-accent-lighter); color: var(--gl-color-primary); font-size: 12px; font-weight: 700;
    }
    .ntl__unassigned { font-style: italic; }
    .ntl__text { margin: 0; font-size: 13px; }
    .ntl__tag {
      display: inline-flex; align-items: center; gap: 4px; padding: 1px 8px; border-radius: 50px;
      background: var(--gl-color-neutral-bg); color: var(--gl-color-neutral-fg); font-size: 11px; font-weight: 700;
    }
    .ntl__tag .pi { font-size: 10px; }
    .ntl__tag--prio { background: var(--gl-color-info-bg); color: var(--gl-color-info-fg); }
    .ntl__tag--overdue { background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); }
    .ntl__tag--escalated { background: var(--gl-color-danger-fg, var(--gl-color-danger)); color: #fff; }
    .ntl__actions { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 6px; }
    .ntl__icon {
      display: inline-flex; align-items: center; justify-content: center; width: 36px; height: 36px;
      border: 1px solid var(--gl-color-border); border-radius: 8px; background: var(--gl-color-bg); cursor: pointer;
    }
    .ntl__icon:hover { border-color: var(--gl-color-danger-border); color: var(--gl-color-danger-fg); }
    .ntl__panel {
      grid-column: 1 / -1; display: flex; flex-wrap: wrap; align-items: flex-end; gap: 10px 14px;
      padding-top: 10px; border-top: 1px dashed var(--gl-color-border);
    }
    .ntl__field { display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 600; }
    .ntl__field--grow { flex: 1 1 260px; }
    .ntl__input { box-sizing: border-box; height: 40px; padding: 0 12px; border-radius: 10px; font: inherit; font-weight: 400; }
    .ntl__check { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; }
    .ntl__panel-actions { display: flex; gap: 8px; margin-inline-start: auto; }
    .ntl__empty { margin: 0; padding: 16px; color: var(--gl-color-text-muted); text-align: center; }
    @media (max-width: 640px) {
      .ntl__row { grid-template-columns: 60px minmax(0, 1fr); }
      .ntl__actions { grid-column: 1 / -1; justify-content: flex-start; }
    }
  `,
})
export class NursingTaskListComponent {
  @Input() tasks: NursingTask[] = [];
  @Input() showPatient = false;
  @Input() canWrite = false;
  @Input() canSupervise = false;
  @Input() emptyMessage = '';
  @Output() readonly changed = new EventEmitter<void>();

  protected readonly service = inject(NursingTaskService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly cancelSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-task-cancellation' };
  protected readonly userSource: ClinicalLookupSource = { kind: 'users' };

  protected readonly busy = signal(false);
  protected readonly panel = signal<Panel | null>(null);
  protected readonly note = signal('');
  protected readonly reason = signal<ClinicalLookupItem | null>(null);
  protected readonly wholeSeries = signal(false);
  protected readonly nurse = signal<ClinicalLookupItem | null>(null);

  protected readonly open = isOpen;

  protected title(task: NursingTask): string {
    return (this.translate.currentLang() === 'ar' && task.titleAr) || task.title;
  }

  protected time(instant: string): string {
    return localWhen(instant).slice(11);
  }

  protected date(instant: string): string {
    return localWhen(instant).slice(0, 10);
  }

  protected completedTime(task: NursingTask): string {
    return task.completedAt ? localWhen(task.completedAt).slice(11) : '';
  }

  protected repeat(task: NursingTask): { key: string; params?: Record<string, number> } {
    return repeatLabel(task.repeatEveryMinutes);
  }

  protected rowState(task: NursingTask): string {
    if (!isOpen(task)) {
      return 'closed';
    }
    return task.escalationLevel === 2 ? 'escalated' : task.overdue ? 'overdue' : 'due';
  }

  protected openPanel(task: NursingTask, kind: Panel['kind']): void {
    this.note.set('');
    this.reason.set(null);
    this.wholeSeries.set(false);
    this.nurse.set(null);
    this.panel.set({ task, kind });
  }

  protected complete(task: NursingTask): void {
    this.run(this.service.complete(task.id, this.note().trim() || null), task.repeatEveryMinutes ? 'emr.nt.doneNextQueued' : 'emr.nt.doneToast');
  }

  protected cancel(task: NursingTask): void {
    const reason = this.reason();
    if (reason) {
      this.run(this.service.cancel(task.id, reason.id, this.wholeSeries()), 'emr.nt.cancelledToast');
    }
  }

  protected assign(task: NursingTask): void {
    const nurse = this.nurse();
    if (nurse) {
      this.run(this.service.assign(task.id, nurse.id), 'emr.nt.assignedToast');
    }
  }

  protected run(request: Observable<unknown>, message: string): void {
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.busy.set(false);
        this.panel.set(null);
        this.toastService.success(this.translate.instant(message));
        this.changed.emit();
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        this.changed.emit();
      },
    });
  }
}
