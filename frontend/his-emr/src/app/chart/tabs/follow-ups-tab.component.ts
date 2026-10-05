import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
import { FollowUp, FollowUpService } from '../../follow-ups/follow-up.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-follow-ups-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, TableModule, ClinicalLookupComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="follow-ups-tab">
      <his-emr-section [heading]="'emr.s.plannedFollowUp' | translate" [count]="loading() ? null : openFollowUps().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.planFollowUp2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="follow-ups-tab__inline-form" [formGroup]="form" (ngSubmit)="create()">
          <his-emr-clinical-lookup [source]="specialtySource" [label]="'emr.s.specialty' | translate" [required]="true"
            [item]="specialtyItem()" (itemChange)="specialtyItem.set($event)" />
          @if (!specialtyItem()) {
            <gl-input [label]="'emr.s.specialtyOtherFreeText' | translate" formControlName="specialty" />
          }

          <label class="follow-ups-tab__field">
            {{ 'emr.s.recommendedDate' | translate }}
            <input pInputText type="date" formControlName="recommendedDate" />
          </label>

          <gl-input [label]="'emr.s.reason' | translate" formControlName="reason" />
          <gl-input [label]="'emr.s.instructions' | translate" formControlName="instructions" />

          <gl-button [loading]="acting()" [disabled]="!canCreate()" (pressed)="create()">{{ 'emr.s.planFollowUp' | translate }}</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="follow-ups-tab__meta">{{ 'emr.s.loadingFollowUp' | translate }}</p>
        } @else if (openFollowUps().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noFollowUpIsPlanned' | translate"
            [hint]="'emr.s.aPatientLeavingWithoutPlannedFollowUpIsHowCo' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.planFollowUp2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="openFollowUps()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.due' | translate }}</th>
                <th>{{ 'emr.s.specialty' | translate }}</th>
                <th>{{ 'emr.s.reason' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.appointment' | translate }}</th>
                <th class="follow-ups-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-followUp>
              <tr [class.gl-row--warning]="isOverdue(followUp.recommendedDate)">
                <td>{{ followUp.recommendedDate }}</td>
                <td class="follow-ups-tab__name">{{ followUp.specialty }}</td>
                <td>{{ followUp.reason ?? '—' }}</td>
                <td><his-emr-status-badge [value]="followUp.status" /></td>
                <td>{{ followUp.appointmentReference ?? ('emr.s.notBooked' | translate) }}</td>
                <td class="follow-ups-tab__actions-col">
                  @if (canWrite()) {
                    @if (followUp.status === 'Planned') {
                      <gl-button variant="secondary" (pressed)="openScheduleForm(followUp)">{{ 'emr.s.schedule' | translate }}</gl-button>
                    }
                    <gl-button variant="secondary" (pressed)="complete(followUp)">{{ 'emr.s.complete' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="cancel(followUp)">{{ 'emr.s.cancel' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (closedFollowUps().length > 0) {
        <his-emr-section [heading]="'emr.s.completedCancelled' | translate" [count]="closedFollowUps().length">
          <p-table [value]="closedFollowUps()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.due' | translate }}</th>
                <th>{{ 'emr.s.specialty' | translate }}</th>
                <th>{{ 'emr.s.reason' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-followUp>
              <tr class="gl-row--inactive">
                <td>{{ followUp.recommendedDate }}</td>
                <td>{{ followUp.specialty }}</td>
                <td>{{ followUp.reason ?? '—' }}</td>
                <td><his-emr-status-badge [value]="followUp.status" /></td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      @if (schedulingTarget(); as followUp) {
        <his-emr-section [heading]="'emr.s.scheduleFollowUpHeading' | translate: { specialty: followUp.specialty }">
          <form class="follow-ups-tab__inline-form" [formGroup]="scheduleForm" (ngSubmit)="submitSchedule(followUp.id)">
            <gl-input [label]="'emr.s.appointmentReference' | translate" formControlName="appointmentReference" />
            <gl-button [loading]="acting()" [disabled]="scheduleForm.invalid" (pressed)="submitSchedule(followUp.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="schedulingTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class FollowUpsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly followUpService = inject(FollowUpService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly followUps = signal<FollowUp[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:follow-ups:write'));

  protected readonly openFollowUps = computed(() =>
    this.followUps().filter((followUp) => followUp.status === 'Planned' || followUp.status === 'Scheduled'),
  );

  protected readonly closedFollowUps = computed(() =>
    this.followUps().filter((followUp) => followUp.status !== 'Planned' && followUp.status !== 'Scheduled'),
  );

  private readonly today = localDateKey();

  protected isOverdue(recommendedDate: string): boolean {
    return recommendedDate < this.today;
  }
  protected readonly acting = signal(false);
  protected readonly schedulingTarget = signal<FollowUp | null>(null);

  protected readonly specialtySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'specialty' };
  protected readonly specialtyItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    specialty: [''],
    recommendedDate: ['', Validators.required],
    reason: [''],
    instructions: [''],
  });

  protected readonly scheduleForm = this.formBuilder.nonNullable.group({
    appointmentReference: ['', Validators.required],
  });

  ngOnInit(): void {
    this.load();
  }

  protected canCreate(): boolean {
    const hasSpecialty = this.specialtyItem() !== null || this.form.getRawValue().specialty.trim().length > 0;
    return this.form.valid && hasSpecialty;
  }

  protected create(): void {
    if (!this.canCreate()) {
      return;
    }

    const value = this.form.getRawValue();
    this.acting.set(true);

    this.followUpService
      .create({
        patientId: this.patientId,
        specialty: this.specialtyItem() ? null : value.specialty,
        recommendedDate: value.recommendedDate,
        specialtyItemId: this.specialtyItem()?.id ?? null,
        reason: value.reason || null,
        instructions: value.instructions || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Follow-up planned.');
          this.specialtyItem.set(null);
          this.form.reset({ specialty: '', recommendedDate: '', reason: '', instructions: '' });
          this.acting.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to plan follow-up.');
          this.acting.set(false);
        },
      });
  }

  protected openScheduleForm(followUp: FollowUp): void {
    this.scheduleForm.reset({ appointmentReference: '' });
    this.schedulingTarget.set(followUp);
  }

  protected submitSchedule(id: string): void {
    if (this.scheduleForm.invalid) {
      return;
    }

    this.acting.set(true);

    this.followUpService.schedule(id, this.scheduleForm.getRawValue().appointmentReference).subscribe({
      next: () => {
        this.toastService.success('Follow-up scheduled.');
        this.schedulingTarget.set(null);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to schedule follow-up.');
        this.acting.set(false);
      },
    });
  }

  protected complete(followUp: FollowUp): void {
    this.followUpService.complete(followUp.id).subscribe({
      next: () => {
        this.toastService.success('Follow-up completed.');
        this.load();
      },
      error: () => this.toastService.error('Failed to complete follow-up.'),
    });
  }

  protected cancel(followUp: FollowUp): void {
    this.followUpService.cancel(followUp.id).subscribe({
      next: () => {
        this.toastService.success('Follow-up cancelled.');
        this.load();
      },
      error: () => this.toastService.error('Failed to cancel follow-up.'),
    });
  }

  private load(): void {
    this.loading.set(true);

    this.followUpService.listForPatient(this.patientId).subscribe({
      next: (followUps) => {
        this.followUps.set(followUps);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load follow-ups.');
        this.loading.set(false);
      },
    });
  }
}
