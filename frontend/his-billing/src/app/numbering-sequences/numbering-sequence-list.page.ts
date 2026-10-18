import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { NumberingDocumentType, NumberingSequence } from './numbering-sequence.models';
import { NumberingSequenceService } from './numbering-sequence.service';

const DOCUMENT_TYPES: { label: string; value: NumberingDocumentType }[] = [
  { label: 'Sales Invoice', value: 'SalesInvoice' },
  { label: 'Purchase Invoice', value: 'PurchaseInvoice' },
  { label: 'Quotation', value: 'Quotation' },
  { label: 'Sales Order', value: 'SalesOrder' },
  { label: 'Delivery Note', value: 'DeliveryNote' },
  { label: 'Sales Return', value: 'SalesReturn' },
];

@Component({
  selector: 'his-billing-numbering-sequence-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DialogModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="numbering-page">
        <header class="numbering-page__header">
          <div>
            <h1>Numbering Sequences</h1>
            <p class="numbering-page__subtitle">
              Spec §65-67: real sequential document numbers (e.g. INV-2026-000001), scoped to one fiscal year so a
              new year naturally resets the count. The first invoice of a fiscal year creates one automatically with
              sensible defaults -- pre-configure one here only to pick a different prefix, padding, or starting value.
            </p>
          </div>
          <p-button label="New Numbering Sequence" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
        </header>

        <div class="numbering-page__grid">
          <p-dialog header="New Numbering Sequence" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="numbering-page__form">
              <label class="numbering-page__field">
                Document Type <span class="numbering-page__required" aria-hidden="true">*</span>
                <p-select formControlName="documentType" [options]="documentTypes" optionLabel="label" optionValue="value" placeholder="Select..." />
              </label>
              <label class="numbering-page__field">
                Fiscal Year <span class="numbering-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalYearId" [options]="fiscalYears()" optionLabel="name" optionValue="id" placeholder="Select year..." />
              </label>
              <label class="numbering-page__field">
                Prefix <span class="numbering-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="prefix" placeholder="INV" />
              </label>
              <label class="numbering-page__field">
                Padding (digits) <span class="numbering-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="1" max="10" formControlName="padding" />
              </label>
              <label class="numbering-page__field">
                Starting Value <span class="numbering-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="1" formControlName="startingValue" />
              </label>
              <div class="numbering-page__form-actions">
                <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" label="Create Sequence" />
              </div>
            </form>
          </p-dialog>

          <p-card header="Sequences">
            @if (sequences().length === 0) {
              <div class="numbering-page__empty">
                <span class="billing-empty__icon"><i class="pi pi-hashtag" aria-hidden="true"></i></span>
                <p class="billing-empty__title">No sequences configured yet</p>
                <p class="billing-empty__subtitle">One is created automatically the first time it's needed, with default settings.</p>
              </div>
            } @else {
              <p-table [value]="sequences()" dataKey="id" styleClass="billing-table">
                <ng-template #header>
                  <tr>
                    <th>Document Type</th>
                    <th>Year</th>
                    <th>Prefix</th>
                    <th class="numbering-page__amount">Next Value</th>
                    <th class="numbering-page__amount">Padding</th>
                    <th>Preview</th>
                  </tr>
                </ng-template>
                <ng-template #body let-sequence>
                  <tr>
                    <td><p-tag severity="info" [value]="sequence.documentType" /></td>
                    <td>{{ sequence.yearLabel }}</td>
                    <td class="numbering-page__code">{{ sequence.prefix }}</td>
                    <td class="numbering-page__amount">{{ sequence.nextValue }}</td>
                    <td class="numbering-page__amount">{{ sequence.padding }}</td>
                    <td>{{ preview(sequence) }}</td>
                  </tr>
                </ng-template>
              </p-table>
            }
          </p-card>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './numbering-sequence-list.page.scss',
})
export class NumberingSequenceListPage {
  private readonly numberingSequenceService = inject(NumberingSequenceService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly saveDialogOpen = signal(false);
  protected readonly documentTypes = DOCUMENT_TYPES;
  protected readonly sequences = signal<NumberingSequence[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    documentType: [null as NumberingDocumentType | null, Validators.required],
    fiscalYearId: [null as string | null, Validators.required],
    prefix: ['', Validators.required],
    padding: [6, [Validators.required, Validators.min(1), Validators.max(10)]],
    startingValue: [1, [Validators.required, Validators.min(1)]],
  });

  constructor() {
    this.loadSequences();
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
  }

  protected preview(sequence: NumberingSequence): string {
    return `${sequence.prefix}-${sequence.yearLabel}-${sequence.nextValue.toString().padStart(sequence.padding, '0')}`;
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (value.documentType === null || value.fiscalYearId === null) {
      return;
    }

    this.creating.set(true);

    this.numberingSequenceService
      .create(
        { documentType: value.documentType, fiscalYearId: value.fiscalYearId, prefix: value.prefix, padding: value.padding, startingValue: value.startingValue },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saveDialogOpen.set(false);
          this.toastService.success('Numbering sequence created.');
          this.form.reset({ prefix: '', padding: 6, startingValue: 1 });
          this.creating.set(false);
          this.loadSequences();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to create numbering sequence.');
          this.creating.set(false);
        },
      });
  }

  private loadSequences(): void {
    this.numberingSequenceService.list().subscribe((sequences) => this.sequences.set(sequences));
  }
}
