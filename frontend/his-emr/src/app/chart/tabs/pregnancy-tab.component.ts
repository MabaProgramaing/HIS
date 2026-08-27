import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { PREGNANCY_CONCLUDE_STATUS_OPTIONS, PregnancyRecord, PregnancyStatus } from '../../pregnancy-records/pregnancy-record.models';
import { PregnancyRecordService } from '../../pregnancy-records/pregnancy-record.service';

@Component({
  selector: 'his-emr-pregnancy-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, InputNumberModule],
  template: `
    <div class="pregnancy-tab">
      <section class="pregnancy-tab__form">
        <h2>Record Pregnancy</h2>
        <form [formGroup]="form" (ngSubmit)="create()">
          <label class="pregnancy-tab__field">
            Estimated Due Date
            <input pInputText type="date" formControlName="estimatedDueDate" />
          </label>

          <label class="pregnancy-tab__field">
            Last Menstrual Period
            <input pInputText type="date" formControlName="lastMenstrualPeriodDate" />
          </label>

          <label class="pregnancy-tab__field" for="pregnancy-tab-gravidity">
            Gravidity
            <p-inputnumber inputId="pregnancy-tab-gravidity" formControlName="gravidity" [min]="1" />
          </label>

          <label class="pregnancy-tab__field" for="pregnancy-tab-parity">
            Parity
            <p-inputnumber inputId="pregnancy-tab-parity" formControlName="parity" [min]="0" />
          </label>

          <gl-input label="Notes" formControlName="notes" />

          <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">Record Pregnancy</gl-button>
        </form>
      </section>

      <section>
        <h2>Pregnancy Records</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (records().length === 0) {
          <p class="pregnancy-tab__empty">No pregnancy records.</p>
        } @else {
          <p-table [value]="records()">
            <ng-template #header>
              <tr><th>EDD</th><th>Gravidity/Parity</th><th>Status</th><th>Outcome</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-record>
              <tr>
                <td>{{ record.estimatedDueDate }}</td>
                <td>G{{ record.gravidity }}P{{ record.parity }}</td>
                <td>{{ record.status }}</td>
                <td>{{ record.outcome ?? '—' }}</td>
                <td>
                  @if (record.status === 'Active') {
                    <gl-button variant="secondary" (pressed)="openConcludeForm(record)">Conclude</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>

      @if (concludingRecord(); as record) {
        <section class="pregnancy-tab__inline-form">
          <h3>Conclude Pregnancy — EDD {{ record.estimatedDueDate }}</h3>
          <form [formGroup]="concludeForm" (ngSubmit)="submitConclude(record.id)">
            <label class="pregnancy-tab__field" for="pregnancy-tab-conclude-status">
              Status
              <p-select inputId="pregnancy-tab-conclude-status" formControlName="status" [options]="concludeStatusOptions" />
            </label>

            <label class="pregnancy-tab__field">
              Concluded Date
              <input pInputText type="date" formControlName="concludedDate" />
            </label>

            <gl-input label="Outcome" formControlName="outcome" />

            <gl-button [loading]="concluding()" [disabled]="concludeForm.invalid" (pressed)="submitConclude(record.id)">
              Submit
            </gl-button>
            <gl-button variant="secondary" (pressed)="concludingRecord.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class PregnancyTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly pregnancyService = inject(PregnancyRecordService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly records = signal<PregnancyRecord[]>([]);
  protected readonly loading = signal(false);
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
