import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, ToastService, type DataTableColumn } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { NumberingDocumentType, NumberingSequence } from './numbering-sequence.models';
import { NumberingSequenceService } from './numbering-sequence.service';

const DOCUMENT_TYPES: { label: string; value: NumberingDocumentType }[] = [
  { label: 'numberingSequences.documentTypes.SalesInvoice', value: 'SalesInvoice' },
  { label: 'numberingSequences.documentTypes.PurchaseInvoice', value: 'PurchaseInvoice' },
  { label: 'numberingSequences.documentTypes.Quotation', value: 'Quotation' },
  { label: 'numberingSequences.documentTypes.SalesOrder', value: 'SalesOrder' },
  { label: 'numberingSequences.documentTypes.DeliveryNote', value: 'DeliveryNote' },
  { label: 'numberingSequences.documentTypes.SalesReturn', value: 'SalesReturn' },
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
    DataTableCellDirective,
    DataTableComponent,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="numbering-page">
        <p-dialog [header]="'numberingSequences.newSequence' | translate" [modal]="true" [(visible)]="saveDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="numbering-page__form">
            <label class="numbering-page__field">
              {{ 'numberingSequences.documentType' | translate }} <span class="numbering-page__required" aria-hidden="true">*</span>
              <p-select formControlName="documentType" [options]="documentTypes()" optionLabel="label" optionValue="value" [placeholder]="'numberingSequences.select' | translate" />
            </label>
            <label class="numbering-page__field">
              {{ 'numberingSequences.fiscalYear' | translate }} <span class="numbering-page__required" aria-hidden="true">*</span>
              <p-select formControlName="fiscalYearId" [options]="fiscalYears()" optionLabel="name" optionValue="id" [placeholder]="'numberingSequences.selectYear' | translate" />
            </label>
            <label class="numbering-page__field">
              {{ 'numberingSequences.prefix' | translate }} <span class="numbering-page__required" aria-hidden="true">*</span>
              <input pInputText formControlName="prefix" placeholder="INV" />
            </label>
            <label class="numbering-page__field">
              {{ 'numberingSequences.paddingDigits' | translate }} <span class="numbering-page__required" aria-hidden="true">*</span>
              <input pInputText type="number" min="1" max="10" formControlName="padding" />
            </label>
            <label class="numbering-page__field">
              {{ 'numberingSequences.startingValue' | translate }} <span class="numbering-page__required" aria-hidden="true">*</span>
              <input pInputText type="number" min="1" formControlName="startingValue" />
            </label>
            <div class="numbering-page__form-actions">
              <p-button type="submit" [loading]="creating()" [disabled]="form.invalid" [label]="'numberingSequences.createSequence' | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="sequences()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'numberingSequences.title' | translate"
          [description]="'numberingSequences.subtitle' | translate"
        >
          <p-button toolbar-actions [label]="'numberingSequences.newSequence' | translate" icon="pi pi-plus" (onClick)="saveDialogOpen.set(true)" />
          <ng-template glCell="documentType" let-sequence>
            <p-tag severity="info" [value]="('numberingSequences.documentTypes.' + sequence.documentType) | translate" />
          </ng-template>
        </gl-data-table>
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
  private readonly translate = inject(TranslateService);

  protected readonly saveDialogOpen = signal(false);
  protected readonly documentTypes = computed(() => {
    this.translate.currentLang();
    return DOCUMENT_TYPES.map((type) => ({ value: type.value, label: this.translate.instant(type.label) }));
  });
  protected readonly sequences = signal<NumberingSequence[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<NumberingSequence>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'documentType', header: this.translate.instant('numberingSequences.documentType'), alwaysVisible: true, exportable: false },
      { key: 'year', header: this.translate.instant('numberingSequences.year'), cell: (row) => row.yearLabel },
      { key: 'prefix', header: this.translate.instant('numberingSequences.prefix'), cell: (row) => row.prefix },
      { key: 'nextValue', header: this.translate.instant('numberingSequences.nextValue'), cell: (row) => String(row.nextValue) },
      { key: 'padding', header: this.translate.instant('numberingSequences.padding'), cell: (row) => String(row.padding) },
      { key: 'preview', header: this.translate.instant('numberingSequences.preview'), cell: (row) => this.preview(row) },
    ];
  });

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
          this.toastService.success(this.translate.instant('numberingSequences.toast.created'));
          this.form.reset({ prefix: '', padding: 6, startingValue: 1 });
          this.creating.set(false);
          this.loadSequences();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('numberingSequences.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  private loadSequences(): void {
    this.numberingSequenceService.list().subscribe((sequences) => this.sequences.set(sequences));
  }
}
