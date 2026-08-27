import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  INTAKE_CATEGORY_OPTIONS,
  IntakeOutputRecord,
  IntakeOutputTotals,
  IntakeOutputType,
  OUTPUT_CATEGORY_OPTIONS,
} from '../../intake-output-records/intake-output-record.models';
import { IntakeOutputRecordService } from '../../intake-output-records/intake-output-record.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-intake-output-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, InputNumberModule, ClinicalLookupComponent],
  template: `
    <div class="intake-output-tab">
      <section class="intake-output-tab__form">
        <h2>Record Intake/Output</h2>
        @if (encounters().length === 0) {
          <p class="intake-output-tab__empty">Open an encounter first before recording intake/output.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="record()">
            <label class="intake-output-tab__field" for="io-tab-encounter">
              Encounter
              <p-select
                inputId="io-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <label class="intake-output-tab__field" for="io-tab-type">
              Type
              <p-select inputId="io-tab-type" formControlName="type" [options]="typeOptions" (onChange)="onTypeChange()" />
            </label>

            <his-emr-clinical-lookup [source]="categorySource" label="Category (catalog)"
              [item]="categoryItem()" (itemChange)="categoryItem.set($event)" />
            @if (!categoryItem()) {
              <label class="intake-output-tab__field" for="io-tab-category">
                Category (other)
                <p-select inputId="io-tab-category" formControlName="category" [options]="categoryOptions()" />
              </label>
            }

            <label class="intake-output-tab__field" for="io-tab-amount">
              Amount (mL)
              <p-inputnumber inputId="io-tab-amount" formControlName="amountMl" [min]="0" />
            </label>

            <gl-input label="Notes" formControlName="notes" />

            <gl-button [loading]="recording()" [disabled]="form.invalid" (pressed)="record()">Record</gl-button>
          </form>
        }
      </section>

      <section class="intake-output-tab__totals">
        <h2>Totals</h2>
        <form [formGroup]="totalsForm" (ngSubmit)="loadTotals()">
          <label class="intake-output-tab__field">
            From
            <input pInputText type="date" formControlName="from" />
          </label>
          <label class="intake-output-tab__field">
            To
            <input pInputText type="date" formControlName="to" />
          </label>
          <gl-button [loading]="loadingTotals()" (pressed)="loadTotals()">Calculate</gl-button>
        </form>
        @if (totals(); as t) {
          <p>Intake: {{ t.totalIntakeMl }} mL — Output: {{ t.totalOutputMl }} mL — Net: {{ t.netBalanceMl }} mL</p>
        }
      </section>

      <section>
        <h2>Records</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (records().length === 0) {
          <p class="intake-output-tab__empty">No intake/output records.</p>
        } @else {
          <p-table [value]="records()">
            <ng-template #header>
              <tr><th>Date</th><th>Type</th><th>Category</th><th>Amount (mL)</th><th>Notes</th></tr>
            </ng-template>
            <ng-template #body let-record>
              <tr>
                <td>{{ record.recordedAt | slice: 0 : 16 }}</td>
                <td>{{ record.type }}</td>
                <td>{{ record.category }}</td>
                <td>{{ record.amountMl }}</td>
                <td>{{ record.notes ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>
    </div>
  `,
})
export class IntakeOutputTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly recordService = inject(IntakeOutputRecordService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly records = signal<IntakeOutputRecord[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly loadingTotals = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly totals = signal<IntakeOutputTotals | null>(null);

  protected readonly typeOptions: IntakeOutputType[] = ['Intake', 'Output'];

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  protected readonly categoryOptions = signal<string[]>(INTAKE_CATEGORY_OPTIONS);
  protected readonly categorySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'io-category' };
  protected readonly categoryItem = signal<ClinicalLookupItem | null>(null);

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    type: ['Intake' as IntakeOutputType, Validators.required],
    category: ['Oral', Validators.required],
    amountMl: [0 as number, Validators.required],
    notes: [''],
  });

  protected readonly totalsForm = this.formBuilder.nonNullable.group({
    from: [new Date().toISOString().slice(0, 10)],
    to: [new Date().toISOString().slice(0, 10)],
  });

  ngOnInit(): void {
    this.load(true);

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected onTypeChange(): void {
    const type = this.form.controls.type.value;
    const options = type === 'Intake' ? INTAKE_CATEGORY_OPTIONS : OUTPUT_CATEGORY_OPTIONS;
    this.categoryOptions.set(options);
    this.form.controls.category.setValue(options[0]);
  }

  protected record(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.recording.set(true);

    this.recordService
      .record({
        patientId: this.patientId,
        encounterId: value.encounterId,
        type: value.type,
        category: this.categoryItem() ? null : value.category,
        categoryItemId: this.categoryItem()?.id ?? null,
        amountMl: value.amountMl,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Intake/output recorded.');
          this.categoryItem.set(null);
          this.form.reset({ encounterId: null, type: 'Intake', category: 'Oral', amountMl: 0, notes: '' });
          this.categoryOptions.set(INTAKE_CATEGORY_OPTIONS);
          this.recording.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to record intake/output.');
          this.recording.set(false);
        },
      });
  }

  protected loadTotals(): void {
    const value = this.totalsForm.getRawValue();

    if (!value.from || !value.to) {
      return;
    }

    this.loadingTotals.set(true);

    const from = new Date(`${value.from}T00:00:00Z`).toISOString();
    const to = new Date(`${value.to}T23:59:59Z`).toISOString();

    this.recordService.getTotals(this.patientId, from, to).subscribe({
      next: (totals) => {
        this.totals.set(totals);
        this.loadingTotals.set(false);
      },
      error: () => {
        this.toastService.error('Failed to calculate totals.');
        this.loadingTotals.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.records.set([]);
    }

    this.loading.set(true);

    this.recordService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.records.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load intake/output records.');
        this.loading.set(false);
      },
    });
  }
}
