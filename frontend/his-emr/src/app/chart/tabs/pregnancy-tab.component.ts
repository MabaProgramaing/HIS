import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { PREGNANCY_CONCLUDE_STATUS_OPTIONS, PregnancyRecord, PregnancyStatus } from '../../pregnancy-records/pregnancy-record.models';
import { PregnancyRecordService } from '../../pregnancy-records/pregnancy-record.service';
import { LaborDeliveryComponent } from '../../pregnancy-records/labor-delivery.component';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';

@Component({
  selector: 'his-emr-pregnancy-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, InputNumberModule, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent, LaborDeliveryComponent],
  template: `
    <div class="pregnancy-tab">
      <his-emr-section [heading]="'emr.s.currentPregnancy' | translate" [count]="loading() ? null : activeRecords().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordPregnancy2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <div class="pregnancy-tab__form-wrapper">
        <h2>{{ 'emr.s.recordPregnancy' | translate }}</h2>
        <form [formGroup]="form" (ngSubmit)="create()">
          <label class="pregnancy-tab__field">
            {{ 'emr.s.estimatedDueDate2' | translate }}
            <input pInputText type="date" formControlName="estimatedDueDate" />
          </label>

          <label class="pregnancy-tab__field">
            {{ 'emr.s.lastMenstrualPeriod' | translate }}
            <input pInputText type="date" formControlName="lastMenstrualPeriodDate" />
          </label>

          <label class="pregnancy-tab__field" for="pregnancy-tab-gravidity">
            {{ 'emr.s.gravidity' | translate }}
            <p-inputnumber inputId="pregnancy-tab-gravidity" formControlName="gravidity" [min]="1" />
          </label>

          <label class="pregnancy-tab__field" for="pregnancy-tab-parity">
            {{ 'emr.s.parity' | translate }}
            <p-inputnumber inputId="pregnancy-tab-parity" formControlName="parity" [min]="0" />
          </label>

          <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

          <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'emr.s.recordPregnancy' | translate }}</gl-button>
        </form>
        </div>
        }

        @if (loading()) {
          <p class="pregnancy-tab__meta">{{ 'emr.s.loadingPregnancyRecords' | translate }}</p>
        } @else if (activeRecords().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noCurrentPregnancyRecorded' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordPregnancy2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeRecords()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.estimatedDueDate' | translate }}</th>
                <th>{{ 'emr.s.gravidityParity' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="pregnancy-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-record>
              <tr>
                <td class="pregnancy-tab__name">{{ record.estimatedDueDate }}</td>
                <td>G{{ record.gravidity }} P{{ record.parity }}</td>
                <td><his-emr-status-badge [value]="record.status" /></td>
                <td class="pregnancy-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="openConcludeForm(record)">{{ 'emr.s.conclude' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      <his-emr-labor-delivery
        [patientId]="patientId"
        [activePregnancyId]="activeRecords().at(0)?.id ?? null"
        (changed)="reload()"
      />

      @if (pastRecords().length > 0) {
        <his-emr-section [heading]="'emr.s.obstetricHistory' | translate" [count]="pastRecords().length">
          <p-table [value]="pastRecords()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.estimatedDueDate' | translate }}</th>
                <th>{{ 'emr.s.gravidityParity' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.outcome' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-record>
              <tr class="gl-row--inactive">
                <td>{{ record.estimatedDueDate }}</td>
                <td>G{{ record.gravidity }} P{{ record.parity }}</td>
                <td><his-emr-status-badge [value]="record.status" /></td>
                <td>{{ record.outcome ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      @if (concludingRecord(); as record) {
        <his-emr-section [heading]="'emr.s.concludePregnancyHeading' | translate: { edd: record.estimatedDueDate }">
          <form class="pregnancy-tab__inline-form" [formGroup]="concludeForm" (ngSubmit)="submitConclude(record.id)">
            <label class="pregnancy-tab__field" for="pregnancy-tab-conclude-status">
              {{ 'emr.s.status' | translate }}
              <p-select inputId="pregnancy-tab-conclude-status" formControlName="status" [options]="concludeStatusOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="pregnancy-tab__field">
              {{ 'emr.s.concludedDate' | translate }}
              <input pInputText type="date" formControlName="concludedDate" />
            </label>

            <gl-input [label]="'emr.s.outcome' | translate" formControlName="outcome" />

            <gl-button [loading]="concluding()" [disabled]="concludeForm.invalid" (pressed)="submitConclude(record.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="concludingRecord.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class PregnancyTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly pregnancyService = inject(PregnancyRecordService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly records = signal<PregnancyRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:pregnancy:write'));

  protected readonly activeRecords = computed(() => this.records().filter((record) => record.status === 'Active'));
  protected readonly pastRecords = computed(() => this.records().filter((record) => record.status !== 'Active'));
  protected readonly creating = signal(false);
  protected readonly concludingRecord = signal<PregnancyRecord | null>(null);
  protected readonly concluding = signal(false);

  protected readonly concludeStatusOptions = PREGNANCY_CONCLUDE_STATUS_OPTIONS;

  protected readonly form = this.formBuilder.nonNullable.group({
    estimatedDueDate: ['', Validators.required],
    lastMenstrualPeriodDate: [''],
    gravidity: [1, [Validators.required, Validators.min(1)]],
    parity: [0, [Validators.required, Validators.min(0)]],
    notes: [''],
  });

  protected readonly concludeForm = this.formBuilder.nonNullable.group({
    status: ['Delivered' as PregnancyStatus, Validators.required],
    concludedDate: ['', Validators.required],
    outcome: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.pregnancyService
      .create({
        patientId: this.patientId,
        estimatedDueDate: value.estimatedDueDate,
        gravidity: value.gravidity,
        parity: value.parity,
        lastMenstrualPeriodDate: value.lastMenstrualPeriodDate || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Pregnancy record created.');
          this.form.reset({ estimatedDueDate: '', lastMenstrualPeriodDate: '', gravidity: 1, parity: 0, notes: '' });
          this.creating.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to create pregnancy record.');
          this.creating.set(false);
        },
      });
  }

  protected openConcludeForm(record: PregnancyRecord): void {
    this.concludeForm.reset({ status: 'Delivered', concludedDate: '', outcome: '' });
    this.concludingRecord.set(record);
  }

  protected submitConclude(id: string): void {
    if (this.concludeForm.invalid) {
      return;
    }

    const value = this.concludeForm.getRawValue();
    this.concluding.set(true);

    this.pregnancyService.conclude(id, value.status, value.concludedDate, value.outcome || null).subscribe({
      next: () => {
        this.toastService.success('Pregnancy record concluded.');
        this.concluding.set(false);
        this.concludingRecord.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to conclude pregnancy record.');
        this.concluding.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.pregnancyService.listForPatient(this.patientId).subscribe({
      next: (records) => {
        this.records.set(records);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load pregnancy records.');
        this.loading.set(false);
      },
    });
  }
}
