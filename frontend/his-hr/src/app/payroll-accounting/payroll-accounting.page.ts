import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Payroll Accounting</h1>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'mappings'"
            (click)="activeTab.set('mappings')"
          >
            Account Mappings
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'journal-entries'"
            (click)="activeTab.set('journal-entries')"
          >
            Journal Entries
          </button>
        </div>

        @if (activeTab() === 'mappings') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">New Account Mapping</h2>

              <form [formGroup]="mappingForm" (ngSubmit)="createMapping()" class="master-data-page__form">
                <label class="master-data-page__field">
                  Component Type (blank = applies to a specific component instead)
                  <select class="master-data-page__select" formControlName="componentType">
                    <option [ngValue]="null">None</option>
                    @for (t of componentTypes; track t.value) {
                      <option [ngValue]="t.value">{{ t.label }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Payroll Component (blank = applies to a component type instead)
                  <select class="master-data-page__select" formControlName="payrollComponentId">
                    <option [ngValue]="null">None</option>
                    @for (c of components(); track c.id) {
                      <option [ngValue]="c.id">{{ c.code }} — {{ c.name }}</option>
                    }
                  </select>
                </label>
                <label class="master-data-page__field">
                  Cost Center (blank = all cost centers)
                  <select class="master-data-page__select" formControlName="costCenterId">
                    <option [ngValue]="null">All cost centers</option>
                    @for (cc of costCenters(); track cc.id) {
                      <option [ngValue]="cc.id">{{ cc.name }}</option>
                    }
                  </select>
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
                <label class="master-data-page__toggle">
                  <input type="checkbox" [checked]="showInactiveMappings()" (change)="toggleShowInactiveMappings()" />
                  Show inactive
                </label>
              </div>

              @if (mappings().length === 0) {
                <p class="master-data-page__empty">No account mappings yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Applies To</th>
                        <th>Cost Center</th>
                        <th>Account</th>
                        <th>Status</th>
                        <th class="master-data-page__actions-col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (m of mappings(); track m.id) {
                        <tr>
                          <td>{{ m.payrollComponentName ?? m.componentType ?? 'All components' }}</td>
                          <td>{{ m.costCenterName ?? 'All cost centers' }}</td>
                          <td>{{ m.accountCode }} — {{ m.accountName }}</td>
                          <td>{{ m.isActive ? 'Active' : 'Inactive' }}</td>
                          <td class="master-data-page__actions-col">
                            <gl-button variant="ghost" (pressed)="toggleMappingActive(m)">{{ m.isActive ? 'Deactivate' : 'Activate' }}</gl-button>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            </section>
          </div>
        }

        @if (activeTab() === 'journal-entries') {
          <div class="master-data-page__grid">
            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Generate Journal Entry</h2>
              <label class="master-data-page__field">
                Payroll Run <span aria-hidden="true">*</span>
                <select class="master-data-page__select" [(ngModel)]="generateRunIdInput" [ngModelOptions]="{ standalone: true }">
                  <option [ngValue]="null">Select payroll run...</option>
                  @for (r of runs(); track r.id) {
                    <option [ngValue]="r.id">{{ r.payrollRunNumber }}</option>
                  }
                </select>
              </label>
              <div class="master-data-page__form-actions">
                <gl-button [loading]="generatingEntry()" [disabled]="!generateRunIdInput" (pressed)="generateJournalEntry()">Generate</gl-button>
              </div>
            </section>

            <section class="master-data-page__card">
              <h2 class="master-data-page__card-title">Journal Entries</h2>
              @if (journalEntries().length === 0) {
                <p class="master-data-page__empty">No journal entries yet.</p>
              } @else {
                <div class="master-data-page__table-wrap">
                  <table class="master-data-page__table">
                    <thead>
                      <tr>
                        <th>Payroll Run</th>
                        <th>Posted At</th>
                        <th>Total Debits</th>
                        <th>Total Credits</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (e of journalEntries(); track e.id) {
                        <tr (click)="selectEntry(e)" class="master-data-page__row">
                          <td>{{ e.payrollRunNumber }}</td>
                          <td>{{ e.postedAt.substring(0, 16) }}</td>
                          <td>{{ e.totalDebits }}</td>
                          <td>{{ e.totalCredits }}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }

              @if (selectedEntryId()) {
                <h3 class="master-data-page__card-title">Lines</h3>
                @if (journalLines().length === 0) {
                  <p class="master-data-page__empty">No journal lines.</p>
                } @else {
                  <div class="master-data-page__table-wrap">
                    <table class="master-data-page__table">
                      <thead>
                        <tr>
                          <th>Account</th>
                          <th>Debit</th>
                          <th>Credit</th>
                        </tr>
                      </thead>
                      <tbody>
                        @for (l of journalLines(); track l.id) {
                          <tr>
                            <td>{{ l.accountCode }} — {{ l.accountName }}</td>
                            <td>{{ l.debitAmount }}</td>
                            <td>{{ l.creditAmount }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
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
  protected readonly componentTypes = PAYROLL_COMPONENT_TYPES;

  protected readonly mappings = signal<PayrollAccountMapping[]>([]);
  protected readonly components = signal<PayrollComponent[]>([]);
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
