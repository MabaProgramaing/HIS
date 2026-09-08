import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    InputComponent,
    ReactiveFormsModule,
    FormsModule,
    CheckboxModule,
    SelectModule,
    TableModule,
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

              <form [formGroup]="mappingForm" (ngSubmit)="createMapping()" class="master-data-page__form">
                <label class="master-data-page__field" for="mapping-component-type">
                  {{ 'payrollAccounting.mappings.componentTypeLabel' | translate }}
                  <p-select
                    inputId="mapping-component-type"
                    formControlName="componentType"
                    [options]="componentTypes()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'payrollAccounting.mappings.none' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="mapping-component">
                  {{ 'payrollAccounting.mappings.componentLabel' | translate }}
                  <p-select
                    inputId="mapping-component"
                    formControlName="payrollComponentId"
                    [options]="componentOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [placeholder]="'payrollAccounting.mappings.none' | translate"
                    [showClear]="true"
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="mapping-cost-center">
                  {{ 'payrollAccounting.mappings.costCenterLabel' | translate }}
                  <p-select
                    inputId="mapping-cost-center"
                    formControlName="costCenterId"
                    [options]="costCenters()"
                    optionLabel="name"
                    optionValue="id"
                    [placeholder]="'payrollAccounting.mappings.allCostCenters' | translate"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <gl-input [label]="'payrollAccounting.mappings.accountCode' | translate" formControlName="accountCode" [required]="true" />
                <gl-input [label]="'payrollAccounting.mappings.accountName' | translate" formControlName="accountName" [required]="true" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingMapping()" [disabled]="mappingForm.invalid" (pressed)="createMapping()">
                    {{ 'payrollAccounting.mappings.addButton' | translate }}
                  </gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">{{ 'payrollAccounting.mappings.listTitle' | translate }}</h2>
                <label class="master-data-page__toggle" for="mappings-show-inactive">
                  <p-checkbox
                    inputId="mappings-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveMappings()"
                    (onChange)="toggleShowInactiveMappings()"
                  />
                  {{ 'common.showInactive' | translate }}
                </label>
              </div>

              <p-table [value]="mappings()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'payrollAccounting.mappings.columnAppliesTo' | translate }}</th>
                    <th>{{ 'payrollAccounting.mappings.columnCostCenter' | translate }}</th>
                    <th>{{ 'payrollAccounting.mappings.columnAccount' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-m>
                  <tr>
                    <td>{{ appliesToLabel(m) }}</td>
                    <td>{{ m.costCenterName ?? ('payrollAccounting.mappings.allCostCenters' | translate) }}</td>
                    <td>{{ m.accountCode }} — {{ m.accountName }}</td>
                    <td><p-tag [severity]="m.isActive ? 'success' : 'secondary'" [value]="(m.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleMappingActive(m)">{{ (m.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="5" class="master-data-page__empty">{{ 'payrollAccounting.mappings.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>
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
              <h2 class="master-data-page__card-title">{{ 'payrollAccounting.journalEntries.listTitle' | translate }}</h2>
              <p-table [value]="journalEntries()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>{{ 'payrollAccounting.journalEntries.columnPayrollRun' | translate }}</th>
                    <th>{{ 'payrollAccounting.journalEntries.columnBatchNumber' | translate }}</th>
                    <th>{{ 'payrollAccounting.journalEntries.columnStatus' | translate }}</th>
                    <th>{{ 'payrollAccounting.journalEntries.columnPostedAt' | translate }}</th>
                    <th>{{ 'payrollAccounting.journalEntries.columnExportedAt' | translate }}</th>
                    <th>{{ 'payrollAccounting.journalEntries.columnTotalDebits' | translate }}</th>
                    <th>{{ 'payrollAccounting.journalEntries.columnTotalCredits' | translate }}</th>
                    <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-e>
                  <tr (click)="selectEntry(e)" class="master-data-page__row">
                    <td>{{ e.payrollRunNumber }}</td>
                    <td>{{ e.batchNumber }}</td>
                    <td><p-tag [severity]="e.status === 'Exported' ? 'success' : 'secondary'" [value]="entryStatusLabel(e.status)" /></td>
                    <td>{{ e.postedAt.substring(0, 16) }}</td>
                    <td>{{ e.exportedAt ? e.exportedAt.substring(0, 16) : '—' }}</td>
                    <td>{{ e.totalDebits }}</td>
                    <td>{{ e.totalCredits }}</td>
                    <td class="master-data-page__actions-col">
                      @if (e.status !== 'Exported') {
                        <gl-button variant="ghost" [loading]="markingExportedId() === e.id" (click)="$event.stopPropagation()" (pressed)="markExported(e)">
                          {{ 'payrollAccounting.journalEntries.markExported' | translate }}
                        </gl-button>
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="8" class="master-data-page__empty">{{ 'payrollAccounting.journalEntries.empty' | translate }}</td></tr>
                </ng-template>
              </p-table>

              @if (selectedEntryId()) {
                @if (selectedEntryChecksum(); as checksum) {
                  <p>{{ 'payrollAccounting.journalEntries.checksumLabel' | translate }} <code>{{ checksum }}</code></p>
                }
                <h3 class="master-data-page__card-title">{{ 'payrollAccounting.journalEntries.linesTitle' | translate }}</h3>
                <p-table [value]="journalLines()" [rowHover]="true">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'payrollAccounting.journalEntries.columnAccount' | translate }}</th>
                      <th>{{ 'payrollAccounting.journalEntries.columnDebit' | translate }}</th>
                      <th>{{ 'payrollAccounting.journalEntries.columnCredit' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-l>
                    <tr>
                      <td>{{ l.accountCode }} — {{ l.accountName }}</td>
                      <td>{{ l.debitAmount }}</td>
                      <td>{{ l.creditAmount }}</td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr><td colspan="3" class="master-data-page__empty">{{ 'payrollAccounting.journalEntries.noLines' | translate }}</td></tr>
                  </ng-template>
                </p-table>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<PayrollAccountingTab>('mappings');
  protected readonly componentTypes = computed(() => {
    this.translate.currentLang();
    return PAYROLL_COMPONENT_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`payrollComponents.types.${t.translationKey}`) }));
  });

  protected readonly mappings = signal<PayrollAccountMapping[]>([]);
  protected readonly components = signal<PayrollComponent[]>([]);
  protected readonly componentOptions = computed(() => this.components().map((c) => ({ label: `${c.code} — ${c.name}`, value: c.id })));
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly creatingMapping = signal(false);
  protected readonly showInactiveMappings = signal(false);

  protected readonly runs = signal<PayrollRun[]>([]);
  protected readonly journalEntries = signal<PayrollJournalEntry[]>([]);
  protected readonly journalLines = signal<PayrollJournalLine[]>([]);
  protected readonly selectedEntryId = signal<string | null>(null);
  protected readonly selectedEntryChecksum = computed(() => this.journalEntries().find((e) => e.id === this.selectedEntryId())?.checksum ?? null);
  protected readonly generatingEntry = signal(false);
  protected readonly markingExportedId = signal<string | null>(null);

  protected generateRunIdInput: string | null = null;

  protected readonly mappingForm = this.formBuilder.nonNullable.group({
    componentType: [null as number | null],
    payrollComponentId: [null as string | null],
    costCenterId: [null as string | null],
    accountCode: ['', Validators.required],
    accountName: ['', Validators.required],
  });

  constructor() {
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

    this.accountingService.createMapping(value, crypto.randomUUID()).subscribe({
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

  private loadMappings(): void {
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
