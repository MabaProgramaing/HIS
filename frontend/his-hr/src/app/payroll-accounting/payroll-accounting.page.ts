import { formatDate } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { PAYROLL_COMPONENT_TYPES, PayrollComponent } from '../payroll-components/payroll-components.models';
import { PayrollComponentService } from '../payroll-components/payroll-components.service';
import { PayrollRun } from '../payroll-runs/payroll-runs.models';
import { PayrollRunService } from '../payroll-runs/payroll-runs.service';
import { PayrollAccountMapping, PayrollJournalEntry, PayrollJournalLine } from './payroll-accounting.models';
import { PayrollAccountingService } from './payroll-accounting.service';

type PayrollAccountingTab = 'mappings' | 'journal-entries';

@Component({
  selector: 'his-hr-payroll-accounting-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    DynamicFormComponent,
    FormsModule,
    CheckboxModule,
    SelectModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    TabsModule,
    TagModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'payrollAccounting.title' | translate }}</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="mappings">{{ 'payrollAccounting.tabs.mappings' | translate }}</p-tab>
            <p-tab value="journal-entries">{{ 'payrollAccounting.tabs.journalEntries' | translate }}</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'mappings') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'payrollAccounting.mappings.newTitle' | translate }}</h2>

              <form (ngSubmit)="createMapping()" class="master-data-page__form">
                <pf-dynamic-form [definition]="mappingDefinition()" [form]="mappingForm" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingMapping()" [disabled]="!mappingFormState.valid()" (pressed)="createMapping()">
                    {{ 'payrollAccounting.mappings.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="mappings()"
                [columns]="mappingColumns()"
                [lazy]="false"
                [rowKey]="'id'"
                [title]="'payrollAccounting.mappings.listTitle' | translate"
                [showFiltersButton]="true"
                [activeFilterSummary]="mappingFilterSummary()"
                (clearFilters)="showInactiveMappings.set(false); loadMappings()"
                [rowActions]="mappingRowActions()"
              >
                <ng-template glFilters>
                  <label class="master-data-page__toggle" for="mappings-show-inactive">
                    <p-checkbox
                      inputId="mappings-show-inactive"
                      [binary]="true"
                      [ngModel]="showInactiveMappings()"
                      (onChange)="toggleShowInactiveMappings()"
                    />
                    {{ 'common.showInactive' | translate }}
                  </label>
                </ng-template>
                <ng-template glCell="status" let-m>
                  <p-tag [severity]="m.isActive ? 'success' : 'secondary'" [value]="(m.isActive ? 'common.active' : 'common.inactive') | translate" />
                </ng-template>
              </gl-data-table>
            </section>
          </div>
        }

        @if (activeTab() === 'journal-entries') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">{{ 'payrollAccounting.journalEntries.generateTitle' | translate }}</h2>
              <label class="master-data-page__field" for="journal-run">
                {{ 'payrollAccounting.journalEntries.payrollRunLabel' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="journal-run"
                  [(ngModel)]="generateRunIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="runs()"
                  optionLabel="payrollRunNumber"
                  optionValue="id"
                  [placeholder]="'payrollAccounting.journalEntries.selectRunPlaceholder' | translate"
                  fluid
                />
              </label>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="generatingEntry()" [disabled]="!generateRunIdInput" (pressed)="generateJournalEntry()">
                  {{ 'payrollAccounting.journalEntries.generateButton' | translate }}
                </gl-button>
              </div>
            </section>

            <section class="master-data-page__card">
              <gl-data-table
                [items]="journalEntries()"
                [columns]="journalEntryColumns()"
                [lazy]="false"
                [clickableRows]="true"
                [rowKey]="'id'"
                [title]="'payrollAccounting.journalEntries.listTitle' | translate"
                [rowActions]="journalEntryRowActions()"
                (rowClick)="selectEntry($event)"
              >
                <ng-template glCell="status" let-e>
                  <p-tag [severity]="e.status === 'Exported' ? 'success' : 'secondary'" [value]="entryStatusLabel(e.status)" />
                </ng-template>
              </gl-data-table>

              @if (selectedEntryId()) {
                @if (selectedEntryChecksum(); as checksum) {
                  <p>{{ 'payrollAccounting.journalEntries.checksumLabel' | translate }} <code>{{ checksum }}</code></p>
                }
                <gl-data-table
                  [items]="journalLines()"
                  [columns]="journalLineColumns()"
                  [lazy]="false"
                  [rowKey]="'id'"
                  [title]="'payrollAccounting.journalEntries.linesTitle' | translate"
                />
              }
            </section>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class PayrollAccountingPage {
  private readonly accountingService = inject(PayrollAccountingService);
  private readonly componentService = inject(PayrollComponentService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly runService = inject(PayrollRunService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<PayrollAccountingTab>('mappings');
  protected readonly componentTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_COMPONENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`payrollComponents.types.${t.translationKey}`) }));
  });

  protected readonly mappingColumns = computed<DataTableColumn<PayrollAccountMapping>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'appliesTo', header: this.translate.instant('payrollAccounting.mappings.columnAppliesTo'), alwaysVisible: true, cell: (row) => this.appliesToLabel(row) },
      {
        key: 'costCenter',
        header: this.translate.instant('payrollAccounting.mappings.columnCostCenter'),
        cell: (row) => row.costCenterName ?? this.translate.instant('payrollAccounting.mappings.allCostCenters'),
      },
      { key: 'account', header: this.translate.instant('payrollAccounting.mappings.columnAccount'), cell: (row) => `${row.accountCode} — ${row.accountName}` },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly mappingFilterSummary = computed(() =>
    this.showInactiveMappings() ? [this.translate.instant('common.showInactive')] : [],
  );

  protected readonly mappingRowActions = computed<DataTableRowAction<PayrollAccountMapping>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-eye-slash', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleMappingActive(row) },
      { icon: 'pi pi-eye', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleMappingActive(row) },
    ];
  });

  protected readonly componentTypeFieldOptions = computed<readonly FieldOption[]>(() => this.componentTypes().map((t) => ({ id: String(t.value), label: t.label })));
  protected readonly mappings = signal<PayrollAccountMapping[]>([]);
  protected readonly components = signal<PayrollComponent[]>([]);
  protected readonly componentOptions = computed(() => this.components().map((c) => ({ label: `${c.code} — ${c.name}`, value: c.id })));
  protected readonly componentFieldOptions = computed<readonly FieldOption[]>(() => this.components().map((c) => ({ id: c.id, label: `${c.code} — ${c.name}` })));
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly costCenterFieldOptions = computed<readonly FieldOption[]>(() => this.costCenters().map((c) => ({ id: c.id, label: c.name })));
  protected readonly creatingMapping = signal(false);
  protected readonly showInactiveMappings = signal(false);

  protected readonly runs = signal<PayrollRun[]>([]);
  protected readonly journalEntries = signal<PayrollJournalEntry[]>([]);
  protected readonly journalLines = signal<PayrollJournalLine[]>([]);

  protected readonly journalEntryColumns = computed<DataTableColumn<PayrollJournalEntry>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'payrollRun', header: this.translate.instant('payrollAccounting.journalEntries.columnPayrollRun'), alwaysVisible: true, cell: (row) => row.payrollRunNumber },
      { key: 'batchNumber', header: this.translate.instant('payrollAccounting.journalEntries.columnBatchNumber'), cell: (row) => row.batchNumber },
      { key: 'status', header: this.translate.instant('payrollAccounting.journalEntries.columnStatus'), exportable: false },
      { key: 'postedAt', header: this.translate.instant('payrollAccounting.journalEntries.columnPostedAt'), cell: (row) => formatDate(row.postedAt, 'yyyy-MM-dd HH:mm', 'en') },
      { key: 'exportedAt', header: this.translate.instant('payrollAccounting.journalEntries.columnExportedAt'), cell: (row) => (row.exportedAt ? formatDate(row.exportedAt, 'yyyy-MM-dd HH:mm', 'en') : '—') },
      { key: 'totalDebits', header: this.translate.instant('payrollAccounting.journalEntries.columnTotalDebits'), cell: (row) => String(row.totalDebits) },
      { key: 'totalCredits', header: this.translate.instant('payrollAccounting.journalEntries.columnTotalCredits'), cell: (row) => String(row.totalCredits) },
    ];
  });

  protected readonly journalEntryRowActions = computed<DataTableRowAction<PayrollJournalEntry>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-upload',
        label: this.translate.instant('payrollAccounting.journalEntries.markExported'),
        visible: (row) => row.status !== 'Exported',
        disabled: (row) => this.markingExportedId() === row.id,
        onClick: (row) => this.markExported(row),
      },
    ];
  });

  protected readonly journalLineColumns = computed<DataTableColumn<PayrollJournalLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'account', header: this.translate.instant('payrollAccounting.journalEntries.columnAccount'), alwaysVisible: true, cell: (row) => `${row.accountCode} — ${row.accountName}` },
      { key: 'debit', header: this.translate.instant('payrollAccounting.journalEntries.columnDebit'), cell: (row) => String(row.debitAmount) },
      { key: 'credit', header: this.translate.instant('payrollAccounting.journalEntries.columnCredit'), cell: (row) => String(row.creditAmount) },
    ];
  });
  protected readonly selectedEntryId = signal<string | null>(null);
  protected readonly selectedEntryChecksum = computed(() => this.journalEntries().find((e) => e.id === this.selectedEntryId())?.checksum ?? null);
  protected readonly generatingEntry = signal(false);
  protected readonly markingExportedId = signal<string | null>(null);

  protected generateRunIdInput: string | null = null;

  private static readonly MAPPING_FIELDS: readonly FieldDefinition[] = [
    { key: 'componentType', fieldType: 'select' },
    { key: 'payrollComponentId', fieldType: 'select' },
    { key: 'costCenterId', fieldType: 'select' },
    { key: 'accountCode', fieldType: 'text', required: true },
    { key: 'accountName', fieldType: 'text', required: true },
  ];

  protected readonly mappingForm = buildFormGroup({ id: 'payroll-mapping', fields: PayrollAccountingPage.MAPPING_FIELDS });
  protected readonly mappingFormState = trackFormInstanceState(this.mappingForm);

  protected readonly mappingDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'payroll-mapping',
      fields: [
        { ...PayrollAccountingPage.MAPPING_FIELDS[0], label: this.translate.instant('payrollAccounting.mappings.componentTypeLabel'), props: { options: this.componentTypeFieldOptions(), showClear: true, placeholder: this.translate.instant('payrollAccounting.mappings.none') } },
        { ...PayrollAccountingPage.MAPPING_FIELDS[1], label: this.translate.instant('payrollAccounting.mappings.componentLabel'), props: { options: this.componentFieldOptions(), showClear: true, filter: true, placeholder: this.translate.instant('payrollAccounting.mappings.none') } },
        { ...PayrollAccountingPage.MAPPING_FIELDS[2], label: this.translate.instant('payrollAccounting.mappings.costCenterLabel'), props: { options: this.costCenterFieldOptions(), showClear: true, placeholder: this.translate.instant('payrollAccounting.mappings.allCostCenters') } },
        { ...PayrollAccountingPage.MAPPING_FIELDS[3], label: this.translate.instant('payrollAccounting.mappings.accountCode') },
        { ...PayrollAccountingPage.MAPPING_FIELDS[4], label: this.translate.instant('payrollAccounting.mappings.accountName') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.componentService.list(null, false).subscribe((components) => this.components.set([...components]));
    this.costCenterService.list(null, null, false, 1, 200).subscribe((page) => this.costCenters.set([...page.items]));
    this.runService.list(null, null).subscribe((runs) => this.runs.set([...runs]));
    this.loadMappings();
    this.loadJournalEntries();
  }

  protected componentTypeLabel(name: string): string {
    const t = PAYROLL_COMPONENT_TYPES.find((x) => x.name === name);
    return t ? this.translate.instant(`payrollComponents.types.${t.translationKey}`) : name;
  }

  protected appliesToLabel(mapping: PayrollAccountMapping): string {
    if (mapping.payrollComponentName) {
      return mapping.payrollComponentName;
    }

    return mapping.componentType ? this.componentTypeLabel(mapping.componentType) : this.translate.instant('payrollAccounting.mappings.allComponents');
  }

  protected onTabChange(value: string | number | undefined): void {
    if (value !== undefined) {
      this.activeTab.set(value as PayrollAccountingTab);
    }
  }

  protected createMapping(): void {
    if (this.mappingForm.invalid) {
      return;
    }

    const value = this.mappingForm.getRawValue();
    this.creatingMapping.set(true);

    this.accountingService
      .createMapping({ ...value, componentType: value.componentType === null ? null : Number(value.componentType) }, crypto.randomUUID())
      .subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payrollAccounting.toast.mappingCreated'));
        this.mappingForm.reset();
        this.creatingMapping.set(false);
        this.loadMappings();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollAccounting.toast.mappingCreateFailed'));
        this.creatingMapping.set(false);
      },
    });
  }

  protected toggleMappingActive(mapping: PayrollAccountMapping): void {
    const nextActive = !mapping.isActive;

    this.accountingService.setMappingActive(mapping.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'payrollAccounting.toast.mappingActivated' : 'payrollAccounting.toast.mappingDeactivated'));
        this.loadMappings();
      },
      error: () => this.toastService.error(this.translate.instant('payrollAccounting.toast.mappingUpdateStatusFailed')),
    });
  }

  protected toggleShowInactiveMappings(): void {
    this.showInactiveMappings.update((v) => !v);
    this.loadMappings();
  }

  protected loadMappings(): void {
    this.accountingService.listMappings(this.showInactiveMappings()).subscribe((mappings) => this.mappings.set([...mappings]));
  }

  protected generateJournalEntry(): void {
    if (!this.generateRunIdInput) {
      return;
    }

    this.generatingEntry.set(true);

    this.accountingService.generateJournalEntry(this.generateRunIdInput).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payrollAccounting.toast.journalEntryGenerated'));
        this.generateRunIdInput = null;
        this.generatingEntry.set(false);
        this.loadJournalEntries();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollAccounting.toast.journalEntryGenerateFailed'));
        this.generatingEntry.set(false);
      },
    });
  }

  protected selectEntry(entry: PayrollJournalEntry): void {
    this.selectedEntryId.set(entry.id);
    this.accountingService.listJournalLines(entry.id).subscribe((lines) => this.journalLines.set([...lines]));
  }

  protected entryStatusLabel(status: string): string {
    return this.translate.instant(`payrollAccounting.journalEntries.statuses.${status.toLowerCase()}`);
  }

  protected markExported(entry: PayrollJournalEntry): void {
    this.markingExportedId.set(entry.id);

    this.accountingService.markJournalEntryExported(entry.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('payrollAccounting.toast.journalEntryMarkedExported'));
        this.markingExportedId.set(null);
        this.loadJournalEntries();
      },
      error: () => {
        this.toastService.error(this.translate.instant('payrollAccounting.toast.journalEntryMarkExportedFailed'));
        this.markingExportedId.set(null);
      },
    });
  }

  private loadJournalEntries(): void {
    this.accountingService.listJournalEntries(null).subscribe((entries) => this.journalEntries.set([...entries]));
  }
}
