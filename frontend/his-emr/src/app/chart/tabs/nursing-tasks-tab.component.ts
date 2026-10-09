import { ChangeDetectionStrategy, Component, DestroyRef, Input, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { NursingTaskListComponent } from '../../nursing-tasks/nursing-task-list.component';
import { NursingTaskService } from '../../nursing-tasks/nursing-task.service';
import {
  NURSING_TASK_PRIORITIES,
  NursingTask,
  NursingTaskPriority,
  REPEAT_OPTIONS,
  isOpen,
  repeatLabel,
  toLocalInput,
} from '../../nursing-tasks/nursing-task.models';

/**
 * The patient's nursing tasks: what is due on them now and what was done. A task is queued on the ward the
 * patient is admitted to, so the whole shift sees it on the ward worklist; it can repeat (e.g. reposition
 * every 2 hours) and escalates to the charge nurse when it runs late.
 */
@Component({
  selector: 'his-emr-nursing-tasks-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, SelectModule, ButtonComponent, ClinicalLookupComponent, SectionCardComponent, NursingTaskListComponent],
  template: `
    <div class="ntt">
      <his-emr-section [heading]="'emr.nt.openTasks' | translate" icon="pi-check-square" [count]="open().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="adding() ? adding.set(false) : startAdd()">
            {{ (adding() ? 'emr.s.cancel' : 'emr.nt.addTask') | translate }}
          </gl-button>
        }

        @if (adding()) {
          <div class="ntt__form">
            <his-emr-clinical-lookup
              class="ntt__grow"
              [source]="typeSource"
              [label]="'emr.nt.taskType' | translate"
              [placeholder]="'emr.s.typeToSearch' | translate"
              [required]="true"
              [item]="type()"
              (itemChange)="type.set($event)"
            />
            <label class="ntt__field">
              <span>{{ 'emr.nt.dueAt' | translate }} <span class="ntt__req">*</span></span>
              <input type="datetime-local" class="ntt__input" [ngModel]="dueAt()" (ngModelChange)="dueAt.set($event)" />
            </label>
            <label class="ntt__field" for="ntt-priority">
              <span>{{ 'emr.nt.priority' | translate }}</span>
              <p-select
                inputId="ntt-priority"
                [options]="priorityOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="priority()"
                (ngModelChange)="priority.set($event)"
                appendTo="body"
              />
            </label>
            <label class="ntt__field" for="ntt-repeat">
              <span>{{ 'emr.nt.repeat' | translate }}</span>
              <p-select
                inputId="ntt-repeat"
                [options]="repeatOptions()"
                optionLabel="label"
                optionValue="value"
                [ngModel]="repeatEvery()"
                (ngModelChange)="repeatEvery.set($event)"
                appendTo="body"
              />
            </label>
            @if (repeatEvery()) {
              <label class="ntt__field">
                <span>{{ 'emr.nt.repeatUntil' | translate }} <span class="ntt__req">*</span></span>
                <input type="datetime-local" class="ntt__input" [min]="dueAt()" [ngModel]="repeatUntil()" (ngModelChange)="repeatUntil.set($event)" />
              </label>
            }
            <label class="ntt__field ntt__grow">
              <span>{{ 'emr.nt.instructions' | translate }}</span>
              <input class="ntt__input" maxlength="1000" [ngModel]="instructions()" (ngModelChange)="instructions.set($event)" />
            </label>
            <label class="ntt__check">
              <input type="checkbox" [ngModel]="assignToMe()" (ngModelChange)="assignToMe.set($event)" />
              {{ 'emr.nt.assignToMe' | translate }}
            </label>
            <div class="ntt__actions">
              <gl-button [disabled]="!canCreate() || busy()" (pressed)="create()">{{ 'emr.nt.addTask' | translate }}</gl-button>
            </div>
          </div>
        }

        @if (loading()) {
          <p class="ntt__muted">{{ 'emr.s.loading' | translate }}</p>
        } @else {
          <his-emr-nursing-task-list
            [tasks]="open()"
            [canWrite]="canWrite()"
            [canSupervise]="canSupervise()"
            [emptyMessage]="'emr.nt.noOpenTasks' | translate"
            (changed)="load()"
          />
        }
      </his-emr-section>

      @if (closed().length > 0) {
        <his-emr-section [heading]="'emr.nt.history' | translate" icon="pi-history" [count]="closed().length">
          <his-emr-nursing-task-list [tasks]="closed()" (changed)="load()" />
        </his-emr-section>
      }
    </div>
  `,
  styles: `
    .ntt { display: grid; gap: 16px; }
    .ntt__form {
      display: flex; flex-wrap: wrap; align-items: flex-end; gap: 12px 16px; margin-bottom: 12px; padding: 14px 16px;
      border: 1px solid var(--gl-color-border); border-inline-start: 4px solid var(--gl-color-primary); border-radius: 10px;
    }
    .ntt__field { display: flex; flex-direction: column; gap: 6px; font-size: 13px; font-weight: 600; min-width: 0; }
    .ntt__grow { flex: 1 1 260px; }
    .ntt__req { color: var(--gl-color-danger); }
    .ntt__input { box-sizing: border-box; height: 40px; padding: 0 12px; border-radius: 10px; font: inherit; font-weight: 400; }
    .ntt__check { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; }
    .ntt__actions { margin-inline-start: auto; }
    .ntt__muted { color: var(--gl-color-text-muted); }
  `,
})
export class NursingTasksTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly service = inject(NursingTaskService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly typeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'nursing-task-type' };

  protected readonly tasks = signal<NursingTask[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly adding = signal(false);

  protected readonly type = signal<ClinicalLookupItem | null>(null);
  protected readonly dueAt = signal('');
  protected readonly priority = signal<NursingTaskPriority>('Normal');
  protected readonly repeatEvery = signal<number | null>(null);
  protected readonly repeatUntil = signal('');
  protected readonly instructions = signal('');
  protected readonly assignToMe = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:nursing-tasks:write'));
  protected readonly canSupervise = computed(() => this.permissionService.hasPermission('emr:nursing-tasks:supervise'));

  protected readonly open = computed(() => this.tasks().filter(isOpen));
  protected readonly closed = computed(() => this.tasks().filter((t) => !isOpen(t)));

  protected readonly priorityOptions = computed(() => {
    this.translate.currentLang();
    return NURSING_TASK_PRIORITIES.map((p) => ({ value: p, label: this.translate.instant(`emr.nt.priority${p}`) }));
  });

  protected readonly repeatOptions = computed(() => {
    this.translate.currentLang();
    return REPEAT_OPTIONS.map((minutes) => {
      const label = repeatLabel(minutes);
      return { value: minutes, label: this.translate.instant(label.key, label.params) };
    });
  });

  protected readonly canCreate = computed(
    () => !!this.type() && !!this.dueAt() && (!this.repeatEvery() || (!!this.repeatUntil() && this.repeatUntil() > this.dueAt())),
  );

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.service
      .forPatient(this.patientId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (tasks) => {
          this.tasks.set(tasks);
          this.loading.set(false);
        },
        error: () => {
          this.tasks.set([]);
          this.loading.set(false);
        },
      });
  }

  protected startAdd(): void {
    const soon = new Date();
    soon.setMinutes(soon.getMinutes() + 30 - (soon.getMinutes() % 15), 0, 0);
    this.type.set(null);
    this.dueAt.set(toLocalInput(soon));
    this.priority.set('Normal');
    this.repeatEvery.set(null);
    this.repeatUntil.set('');
    this.instructions.set('');
    this.assignToMe.set(false);
    this.adding.set(true);
  }

  protected create(): void {
    const type = this.type();
    if (!type || !this.canCreate()) {
      return;
    }
    this.busy.set(true);
    this.service
      .create({
        patientId: this.patientId,
        taskTypeItemId: type.id,
        dueAt: new Date(this.dueAt()).toISOString(),
        priority: this.priority(),
        instructions: this.instructions().trim() || null,
        repeatEveryMinutes: this.repeatEvery(),
        repeatUntil: this.repeatEvery() ? new Date(this.repeatUntil()).toISOString() : null,
        assignToMe: this.assignToMe(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.adding.set(false);
          this.toastService.success(this.translate.instant('emr.nt.created'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.busy.set(false);
          this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        },
      });
  }
}
