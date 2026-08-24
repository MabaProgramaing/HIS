import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { CARE_PLAN_CLOSE_STATUS_OPTIONS, CarePlan, CarePlanStatus } from '../../care-plans/care-plan.models';
import { CarePlanService } from '../../care-plans/care-plan.service';

@Component({
  selector: 'his-emr-care-plans-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule],
  template: `
    <div class="care-plans-tab">
      <section class="care-plans-tab__form">
        <h2>Create Care Plan</h2>
        <form [formGroup]="form" (ngSubmit)="create()">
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
      </section>

      <section>
        <h2>Care Plans</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (carePlans().length === 0) {
          <p class="care-plans-tab__empty">No care plans recorded.</p>
        } @else {
          <p-table [value]="carePlans()">
            <ng-template #header>
              <tr><th>Problem</th><th>Goal</th><th>Team</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-carePlan>
              <tr>
                <td>{{ carePlan.problemDescription }}</td>
                <td>{{ carePlan.goal }}</td>
                <td>{{ carePlan.responsibleTeam ?? '—' }}</td>
                <td>{{ carePlan.status }}</td>
                <td>
                  @if (carePlan.status === 'Active') {
                    <gl-button variant="secondary" (pressed)="openProgressForm(carePlan)">Progress</gl-button>
                    <gl-button variant="danger" (pressed)="openCloseForm(carePlan)">Close</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (recordingProgressFor(); as carePlan) {
        <section class="care-plans-tab__inline-form">
          <h3>Record Progress — {{ carePlan.problemDescription }}</h3>
          <form [formGroup]="progressForm" (ngSubmit)="submitProgress(carePlan.id)">
            <gl-input label="Progress" formControlName="progress" />
            <gl-button [loading]="transitioning()" [disabled]="progressForm.invalid" (pressed)="submitProgress(carePlan.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="recordingProgressFor.set(null)">Cancel</gl-button>
          </form>
        </section>
      }

      @if (closingPlan(); as carePlan) {
        <section class="care-plans-tab__inline-form">
          <h3>Close Care Plan — {{ carePlan.problemDescription }}</h3>
          <form [formGroup]="closeForm" (ngSubmit)="submitClose(carePlan.id)">
            <label class="care-plans-tab__field" for="care-plans-tab-close-status">
              Status
              <p-select inputId="care-plans-tab-close-status" formControlName="status" [options]="closeStatusOptions" />
            </label>
            <gl-input label="Outcome" formControlName="outcome" />
            <gl-button [loading]="transitioning()" (pressed)="submitClose(carePlan.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="closingPlan.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class CarePlansTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly carePlanService = inject(CarePlanService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly carePlans = signal<CarePlan[]>([]);
  protected readonly loading = signal(false);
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
