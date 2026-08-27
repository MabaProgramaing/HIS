import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Payroll Accounting</h1>

        <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)" class="master-data-page__tabs">
          <p-tablist>
            <p-tab value="mappings">Account Mappings</p-tab>
            <p-tab value="journal-entries">Journal Entries</p-tab>
          </p-tablist>
        </p-tabs>

        @if (activeTab() === 'mappings') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Account Mapping</h2>

              <form [formGroup]="mappingForm" (ngSubmit)="createMapping()" class="master-data-page__form">
                <label class="master-data-page__field" for="mapping-component-type">
                  Component Type (blank = applies to a specific component instead)
                  <p-select
                    inputId="mapping-component-type"
                    formControlName="componentType"
                    [options]="componentTypes"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="None"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="mapping-component">
                  Payroll Component (blank = applies to a component type instead)
                  <p-select
                    inputId="mapping-component"
                    formControlName="payrollComponentId"
                    [options]="componentOptions()"
                    optionLabel="label"
                    optionValue="value"
                    placeholder="None"
                    [showClear]="true"
                    [filter]="true"
                    fluid
                  />
                </label>
                <label class="master-data-page__field" for="mapping-cost-center">
                  Cost Center (blank = all cost centers)
                  <p-select
                    inputId="mapping-cost-center"
                    formControlName="costCenterId"
                    [options]="costCenters()"
                    optionLabel="name"
                    optionValue="id"
                    placeholder="All cost centers"
                    [showClear]="true"
                    fluid
                  />
                </label>
                <gl-input label="Account Code" formControlName="accountCode" [required]="true" />
                <gl-input label="Account Name" formControlName="accountName" [required]="true" />
                <div class="master-data-page__form-actions">
                  <gl-button [loading]="creatingMapping()" [disabled]="mappingForm.invalid" (pressed)="createMapping()">Add Mapping</gl-button>
                </div>
              </form>
            </section>

            <section class="master-data-page__card">
              <div class="master-data-page__card-header">
                <h2 class="master-data-page__card-title">Mappings</h2>
                <label class="master-data-page__toggle" for="mappings-show-inactive">
                  <p-checkbox
                    inputId="mappings-show-inactive"
                    [binary]="true"
                    [ngModel]="showInactiveMappings()"
                    (onChange)="toggleShowInactiveMappings()"
                  />
                  Show inactive
                </label>
              </div>

              <p-table [value]="mappings()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Applies To</th>
                    <th>Cost Center</th>
                    <th>Account</th>
                    <th>Status</th>
                    <th class="master-data-page__actions-col">Actions</th>
                  </tr>
                </ng-template>
                <ng-template #body let-m>
                  <tr>
                    <td>{{ m.payrollComponentName ?? m.componentType ?? 'All components' }}</td>
                    <td>{{ m.costCenterName ?? 'All cost centers' }}</td>
                    <td>{{ m.accountCode }} — {{ m.accountName }}</td>
                    <td><p-tag [severity]="m.isActive ? 'success' : 'secondary'" [value]="m.isActive ? 'Active' : 'Inactive'" /></td>
                    <td class="master-data-page__actions-col">
                      <gl-button variant="ghost" (pressed)="toggleMappingActive(m)">{{ m.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="5" class="master-data-page__empty">No account mappings yet.</td></tr>
                </ng-template>
              </p-table>
            </section>
          </div>
        }

        @if (activeTab() === 'journal-entries') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Generate Journal Entry</h2>
              <label class="master-data-page__field" for="journal-run">
                Payroll Run <span aria-hidden="true">*</span>
                <p-select
                  inputId="journal-run"
                  [(ngModel)]="generateRunIdInput"
                  [ngModelOptions]="{ standalone: true }"
                  [options]="runs()"
                  optionLabel="payrollRunNumber"
                  optionValue="id"
                  placeholder="Select payroll run..."
                  fluid
                />
              </label>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="generatingEntry()" [disabled]="!generateRunIdInput" (pressed)="generateJournalEntry()">Generate</gl-button>
              </div>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Journal Entries</h2>
              <p-table [value]="journalEntries()" [rowHover]="true">
                <ng-template #header>
                  <tr>
                    <th>Payroll Run</th>
                    <th>Posted At</th>
                    <th>Total Debits</th>
                    <th>Total Credits</th>
                  </tr>
                </ng-template>
                <ng-template #body let-e>
                  <tr (click)="selectEntry(e)" class="master-data-page__row">
                    <td>{{ e.payrollRunNumber }}</td>
                    <td>{{ e.postedAt.substring(0, 16) }}</td>
                    <td>{{ e.totalDebits }}</td>
                    <td>{{ e.totalCredits }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr><td colspan="4" class="master-data-page__empty">No journal entries yet.</td></tr>
                </ng-template>
              </p-table>

              @if (selectedEntryId()) {
                <h3 class="master-data-page__card-title">Lines</h3>
                <p-table [value]="journalLines()" [rowHover]="true">
                  <ng-template #header>
                    <tr>
                      <th>Account</th>
                      <th>Debit</th>
                      <th>Credit</th>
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
                    <tr><td colspan="3" class="master-data-page__empty">No journal lines.</td></tr>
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

  protected readonly activeTab = signal<PayrollAccountingTab>('mappings');
  protected readonly componentTypes = [...PAYROLL_COMPONENT_TYPES];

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
  protected readonly generatingEntry = signal(false);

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
        this.toastService.success('Account mapping created.');
        this.mappingForm.reset();
        this.creatingMapping.set(false);
        this.loadMappings();
      },
      error: () => {
        this.toastService.error('Failed to create account mapping.');
        this.creatingMapping.set(false);
      },
    });
  }

  protected toggleMappingActive(mapping: PayrollAccountMapping): void {
    const nextActive = !mapping.isActive;

    this.accountingService.setMappingActive(mapping.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Mapping activated.' : 'Mapping deactivated.');
        this.loadMappings();
      },
      error: () => this.toastService.error('Failed to update mapping status.'),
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
        this.toastService.success('Journal entry generated.');
        this.generateRunIdInput = null;
        this.generatingEntry.set(false);
        this.loadJournalEntries();
      },
      error: () => {
        this.toastService.error('Failed to generate journal entry.');
        this.generatingEntry.set(false);
      },
    });
  }

  protected selectEntry(entry: PayrollJournalEntry): void {
    this.selectedEntryId.set(entry.id);
    this.accountingService.listJournalLines(entry.id).subscribe((lines) => this.journalLines.set([...lines]));
  }

  private loadJournalEntries(): void {
    this.accountingService.listJournalEntries(null).subscribe((entries) => this.journalEntries.set([...entries]));
  }
}
