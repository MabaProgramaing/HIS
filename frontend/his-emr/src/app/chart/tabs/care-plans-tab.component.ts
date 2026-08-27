import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { CARE_PLAN_CLOSE_STATUS_OPTIONS, CarePlan, CarePlanStatus } from '../../care-plans/care-plan.models';
import { CarePlanService } from '../../care-plans/care-plan.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-care-plans-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="care-plans-tab">
      <his-emr-section heading="Active care plans" [count]="loading() ? null : activePlans().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? 'Cancel' : 'Create care plan' }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="care-plans-tab__inline-form" [formGroup]="form" (ngSubmit)="create()">
          <gl-input label="Problem" formControlName="problemDescription" />
          <gl-input label="Goal" formControlName="goal" />
          <gl-input label="Target" formControlName="target" />
          <gl-input label="Intervention" formControlName="intervention" />
          <gl-input label="Responsible Team" formControlName="responsibleTeam" />

          <label class="care-plans-tab__field">
            Planned Date
            <input pInputText type="date" formControlName="plannedDate" />
          </label>

          <label class="care-plans-tab__field">
            Review Date
            <input pInputText type="date" formControlName="reviewDate" />
          </label>

          <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Create Care Plan</gl-button>
        </form>
        }

        @if (loading() && carePlans().length === 0) {
          <p class="care-plans-tab__meta">Loading care plans…</p>
        } @else if (activePlans().length === 0) {
          <his-emr-empty
            message="No active care plan."
            hint="A care plan carries the nursing problem, its goal, the interventions and how progress is evaluated."
            [actionLabel]="canWrite() && !formOpen() ? 'Create care plan' : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          @for (carePlan of activePlans(); track carePlan.id) {
            <article class="care-plans-tab__plan">
              <header class="care-plans-tab__plan-head">
                <span class="care-plans-tab__name">{{ carePlan.problemDescription }}</span>
                <his-emr-status-badge [value]="carePlan.status" />
              </header>
              <dl class="care-plans-tab__plan-detail">
                <div><dt>Goal</dt><dd>{{ carePlan.goal }}</dd></div>
                <div><dt>Target</dt><dd>{{ carePlan.target ?? '—' }}</dd></div>
                <div><dt>Intervention</dt><dd>{{ carePlan.intervention }}</dd></div>
                <div><dt>Responsible team</dt><dd>{{ carePlan.responsibleTeam ?? '—' }}</dd></div>
                <div><dt>Planned</dt><dd>{{ carePlan.plannedDate ?? '—' }}</dd></div>
                <div><dt>Review</dt><dd>{{ carePlan.reviewDate ?? '—' }}</dd></div>
                <div><dt>Progress</dt><dd>{{ carePlan.progress ?? 'Not yet evaluated' }}</dd></div>
              </dl>
              @if (canWrite()) {
                <div class="care-plans-tab__actions">
                  <gl-button variant="secondary" (pressed)="openProgressForm(carePlan)">Record progress</gl-button>
                  <gl-button variant="danger" (pressed)="openCloseForm(carePlan)">Close plan</gl-button>
                </div>
              }
            </article>
          }
        }
      </his-emr-section>

      @if (closedPlans().length > 0) {
        <his-emr-section heading="Closed care plans" [count]="closedPlans().length">
          <p-table [value]="closedPlans()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Problem</th>
                <th>Goal</th>
                <th>Outcome</th>
                <th>Status</th>
              </tr>
            </ng-template>
            <ng-template #body let-carePlan>
              <tr class="gl-row--inactive">
                <td>{{ carePlan.problemDescription }}</td>
                <td>{{ carePlan.goal }}</td>
                <td>{{ carePlan.outcome ?? '—' }}</td>
                <td><his-emr-status-badge [value]="carePlan.status" /></td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load older plans</gl-button>
          }
        </his-emr-section>
      }

      @if (recordingProgressFor(); as carePlan) {
        <his-emr-section [heading]="'Record progress — ' + carePlan.problemDescription">
          <form class="care-plans-tab__inline-form" [formGroup]="progressForm" (ngSubmit)="submitProgress(carePlan.id)">
            <gl-input label="Progress" formControlName="progress" />
            <gl-button [loading]="transitioning()" [disabled]="progressForm.invalid" (pressed)="submitProgress(carePlan.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="recordingProgressFor.set(null)">Cancel</gl-button>
          </form>
        </his-emr-section>
      }

      @if (closingPlan(); as carePlan) {
        <his-emr-section [heading]="'Close care plan — ' + carePlan.problemDescription">
          <form class="care-plans-tab__inline-form" [formGroup]="closeForm" (ngSubmit)="submitClose(carePlan.id)">
            <label class="care-plans-tab__field" for="care-plans-tab-close-status">
              Status
              <p-select inputId="care-plans-tab-close-status" formControlName="status" [options]="closeStatusOptions" />
            </label>
            <gl-input label="Outcome" formControlName="outcome" />
            <gl-button [loading]="transitioning()" (pressed)="submitClose(carePlan.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="closingPlan.set(null)">Cancel</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class CarePlansTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly carePlanService = inject(CarePlanService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly carePlans = signal<CarePlan[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:care-plans:write'));

  protected readonly activePlans = computed(() => this.carePlans().filter((plan) => plan.status === 'Active'));
  protected readonly closedPlans = computed(() => this.carePlans().filter((plan) => plan.status !== 'Active'));
  protected readonly creating = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly recordingProgressFor = signal<CarePlan | null>(null);
  protected readonly closingPlan = signal<CarePlan | null>(null);

  protected readonly closeStatusOptions = CARE_PLAN_CLOSE_STATUS_OPTIONS;

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    problemDescription: ['', Validators.required],
    goal: ['', Validators.required],
    target: [''],
    intervention: ['', Validators.required],
    responsibleTeam: [''],
    plannedDate: [''],
    reviewDate: [''],
  });

  protected readonly progressForm = this.formBuilder.nonNullable.group({
    progress: ['', Validators.required],
  });

  protected readonly closeForm = this.formBuilder.nonNullable.group({
    status: ['Achieved' as CarePlanStatus, Validators.required],
    outcome: [''],
  });

  ngOnInit(): void {
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.carePlanService
      .create({
        patientId: this.patientId,
        problemDescription: value.problemDescription,
        goal: value.goal,
        intervention: value.intervention,
        encounterId: null,
        target: value.target || null,
        responsiblePersonId: null,
        responsibleTeam: value.responsibleTeam || null,
        plannedDate: value.plannedDate || null,
        reviewDate: value.reviewDate || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Care plan created.');
          this.form.reset({ problemDescription: '', goal: '', target: '', intervention: '', responsibleTeam: '', plannedDate: '', reviewDate: '' });
          this.creating.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to create care plan.');
          this.creating.set(false);
        },
      });
  }

  protected openProgressForm(carePlan: CarePlan): void {
    this.progressForm.reset({ progress: '' });
    this.recordingProgressFor.set(carePlan);
    this.closingPlan.set(null);
  }

  protected submitProgress(id: string): void {
    if (this.progressForm.invalid) {
      return;
    }

    this.transitioning.set(true);

    this.carePlanService.recordProgress(id, this.progressForm.getRawValue().progress).subscribe({
      next: () => {
        this.toastService.success('Progress recorded.');
        this.transitioning.set(false);
        this.recordingProgressFor.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to record progress.');
        this.transitioning.set(false);
      },
    });
  }

  protected openCloseForm(carePlan: CarePlan): void {
    this.closeForm.reset({ status: 'Achieved', outcome: '' });
    this.closingPlan.set(carePlan);
    this.recordingProgressFor.set(null);
  }

  protected submitClose(id: string): void {
    const value = this.closeForm.getRawValue();
    this.transitioning.set(true);

    this.carePlanService.close(id, value.status, value.outcome || null).subscribe({
      next: () => {
        this.toastService.success('Care plan closed.');
        this.transitioning.set(false);
        this.closingPlan.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to close care plan.');
        this.transitioning.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.carePlans.set([]);
    }

    this.loading.set(true);

    this.carePlanService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.carePlans.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load care plans.');
        this.loading.set(false);
      },
    });
  }
}
