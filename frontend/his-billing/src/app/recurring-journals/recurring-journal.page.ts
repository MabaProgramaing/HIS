import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent, AuthService, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { Observable } from 'rxjs';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';

type RecurrenceFrequency = 'Daily' | 'Weekly' | 'Monthly' | 'Quarterly' | 'Yearly' | 'Custom';
type RecurringJournalStatus = 'Active' | 'Paused' | 'Completed';

interface RecurringJournalTemplate {
  id: string;
  code: string;
  name: string;
  description: string | null;
  frequency: RecurrenceFrequency | null;
  intervalCount: number;
  startDate: string | null;
  endDate: string | null;
  maxOccurrences: number | null;
  occurrencesGenerated: number;
  nextRunDate: string | null;
  lastRunDate: string | null;
  autoPost: boolean;
  status: RecurringJournalStatus;
  amount: number;
  lines: {
    lineNumber: number;
    accountId: string;
    accountCode: string;
    accountName: string;
    debit: number;
    credit: number;
    description: string | null;
    costCenterId: string | null;
    departmentId: string | null;
    projectId: string | null;
    branchId: string | null;
    companyId: string | null;
  }[];
  recentRuns: { occurrenceDate: string; journalEntryId: string; journalEntryNumber: string; journalEntryStatus: string; generatedAt: string }[];
}

const FREQUENCIES: { value: RecurrenceFrequency; label: string }[] = [
  { value: 'Daily', label: 'Daily' },
  { value: 'Weekly', label: 'Weekly' },
  { value: 'Monthly', label: 'Monthly' },
  { value: 'Quarterly', label: 'Quarterly' },
  { value: 'Yearly', label: 'Yearly' },
  { value: 'Custom', label: 'Every N days' },
];

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

/**
 * Journal templates and recurring journals (spec §82, §176-177): rent, subscriptions, insurance and the like. A
 * template without a schedule is used by hand; with one, the nightly job drafts (or posts, if set) an entry for each
 * occurrence that falls due -- once per occurrence, however often the job runs.
 */
@Component({
  selector: 'his-billing-recurring-journal-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputTextModule,
    ReactiveFormsModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rj-page">
        <header class="rj-page__header">
          <div>
            <h1>Recurring Journals</h1>
            <p class="rj-page__subtitle">
              Journal templates, optionally on a schedule (spec §82, §176-177). Scheduled entries are generated nightly as Drafts for
              approval -- or posted directly when Auto-post is set -- exactly once per occurrence.
            </p>
          </div>
          @if (canWrite()) {
            <p-button label="New Template" icon="pi pi-plus" (onClick)="templateDialogOpen.set(true)" />
          }
          @if (canRun()) {
            <p-button label="Generate Due Now" icon="pi pi-play" severity="secondary" [loading]="running()" (onClick)="generateDue()" />
          }
        </header>

        @if (canWrite()) {
          <p-dialog [header]="editing() ? 'Edit Template -- ' + editing()!.code : 'New Template'" [modal]="true" [(visible)]="templateDialogOpen" (onHide)="resetForm()" [style]="{ width: 'min(64rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="rj-page__form">
              <div class="rj-page__row">
                <label class="rj-page__field">
                  Code <span aria-hidden="true">*</span>
                  <input pInputText formControlName="code" [readonly]="editing() !== null" />
                </label>
                <label class="rj-page__field">
                  Name <span aria-hidden="true">*</span>
                  <input pInputText formControlName="name" />
                </label>
                <label class="rj-page__field">
                  Description
                  <input pInputText formControlName="description" />
                </label>
              </div>
              <div class="rj-page__row">
                <label class="rj-page__field">
                  Repeats
                  <p-select formControlName="frequency" [options]="frequencies" optionLabel="label" optionValue="value" placeholder="Not scheduled (template only)" [showClear]="true" />
                </label>
                <label class="rj-page__field">
                  Every
                  <input pInputText type="number" min="1" formControlName="intervalCount" />
                </label>
                <label class="rj-page__field">
                  Start date
                  <input pInputText type="date" formControlName="startDate" />
                </label>
                <label class="rj-page__field">
                  End date
                  <input pInputText type="date" formControlName="endDate" />
                </label>
                <label class="rj-page__field">
                  Max occurrences
                  <input pInputText type="number" min="1" formControlName="maxOccurrences" />
                </label>
                <label class="rj-page__toggle">
                  <p-checkbox formControlName="autoPost" [binary]="true" inputId="rj-autopost" />
                  Auto-post
                </label>
              </div>

              <div formArrayName="lines" class="rj-page__lines">
                @for (line of lines.controls; track line) {
                  <div class="rj-page__line" [formGroupName]="$index">
                    <p-select
                      formControlName="accountId"
                      [options]="accounts()"
                      optionLabel="code"
                      optionValue="id"
                      [filter]="true"
                      filterBy="code,name"
                      placeholder="Account"
                      [ariaLabel]="'Line ' + ($index + 1) + ' account'"
                    >
                      <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                    </p-select>
                    <input pInputText type="number" min="0" step="0.01" formControlName="debit" placeholder="Debit" [attr.aria-label]="'Line ' + ($index + 1) + ' debit'" />
                    <input pInputText type="number" min="0" step="0.01" formControlName="credit" placeholder="Credit" [attr.aria-label]="'Line ' + ($index + 1) + ' credit'" />
                    <input pInputText formControlName="description" placeholder="Line narrative" [attr.aria-label]="'Line ' + ($index + 1) + ' narrative'" />
                    @if (companies().length > 0) {
                      <p-select
                        formControlName="companyId"
                        [options]="companies()"
                        optionLabel="name"
                        optionValue="id"
                        [showClear]="true"
                        placeholder="Company"
                        [ariaLabel]="'Line ' + ($index + 1) + ' company'"
                      />
                    }
                    <p-button type="button" severity="secondary" [text]="true" icon="pi pi-trash" (onClick)="removeLine($index)" [disabled]="lines.length <= 2" ariaLabel="Remove line" />
                  </div>
                }
              </div>
              <div class="rj-page__actions">
                <p-button type="button" severity="secondary" [text]="true" label="Add Line" (onClick)="addLine()" />
                <span [class.rj-page__unbalanced]="!balanced()">Debits {{ totals().debit | number: '1.2-2' }} / Credits {{ totals().credit | number: '1.2-2' }}</span>
                @if (editing()) {
                  <p-button type="button" severity="secondary" [text]="true" label="Cancel" (onClick)="resetForm()" />
                }
                <p-button type="submit" [label]="editing() ? 'Save Changes' : 'Create Template'" [loading]="creating()" [disabled]="form.invalid || !balanced()" />
              </div>
            </form>
          </p-dialog>
        }

        <p-card header="Templates">
          @if (templates().length === 0) {
            <div class="rj-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-replay" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No journal templates yet</p>
            </div>
          } @else {
            <p-table [value]="templates()" dataKey="id" styleClass="billing-table" [expandedRowKeys]="expanded()">
              <ng-template #header>
                <tr>
                  <th></th>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Schedule</th>
                  <th>Next</th>
                  <th class="rj-page__num">Amount</th>
                  <th>Status</th>
                  <th class="rj-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-t let-expandedRow="expanded">
                <tr>
                  <td>
                    <p-button [text]="true" severity="secondary" [icon]="expandedRow ? 'pi pi-chevron-down' : 'pi pi-chevron-right'" (onClick)="toggle(t.id)" ariaLabel="Show lines and runs" />
                  </td>
                  <td class="rj-page__code">{{ t.code }}</td>
                  <td>{{ t.name }}</td>
                  <td>{{ scheduleLabel(t) }}</td>
                  <td>{{ t.nextRunDate ?? '—' }}</td>
                  <td class="rj-page__num">{{ t.amount | number: '1.2-2' }}</td>
                  <td><p-tag [severity]="t.status === 'Active' ? 'success' : 'secondary'" [value]="t.status" /></td>
                  <td class="rj-page__actions-col">
                    @if (canUse()) {
                      <p-button [text]="true" label="Draft Entry" (onClick)="useTemplate(t)" />
                    }
                    @if (canWrite() && t.status !== 'Completed') {
                      <p-button [text]="true" severity="secondary" label="Edit" (onClick)="edit(t)" />
                    }
                    @if (canWrite() && t.status === 'Active' && t.frequency) {
                      <p-button [text]="true" severity="secondary" label="Pause" (onClick)="setActive(t, false)" />
                    }
                    @if (canWrite() && t.status === 'Paused') {
                      <p-button [text]="true" severity="secondary" label="Resume" (onClick)="setActive(t, true)" />
                    }
                  </td>
                </tr>
              </ng-template>
              <ng-template #expandedrow let-t>
                <tr>
                  <td colspan="8">
                    <div class="rj-page__detail">
                      <p-table [value]="t.lines" styleClass="billing-table">
                        <ng-template #header>
                          <tr><th>Account</th><th>Narrative</th><th class="rj-page__num">Debit</th><th class="rj-page__num">Credit</th></tr>
                        </ng-template>
                        <ng-template #body let-l>
                          <tr>
                            <td><span class="rj-page__code">{{ l.accountCode }}</span> {{ l.accountName }}</td>
                            <td>{{ l.description ?? '' }}</td>
                            <td class="rj-page__num">{{ l.debit ? (l.debit | number: '1.2-2') : '' }}</td>
                            <td class="rj-page__num">{{ l.credit ? (l.credit | number: '1.2-2') : '' }}</td>
                          </tr>
                        </ng-template>
                      </p-table>
                      @if (t.recentRuns.length > 0) {
                        <p-table [value]="t.recentRuns" styleClass="billing-table">
                          <ng-template #header>
                            <tr><th>Occurrence</th><th>Journal Entry</th><th>Status</th></tr>
                          </ng-template>
                          <ng-template #body let-r>
                            <tr>
                              <td>{{ r.occurrenceDate }}</td>
                              <td class="rj-page__code">{{ r.journalEntryNumber }}</td>
                              <td>{{ r.journalEntryStatus }}</td>
                            </tr>
                          </ng-template>
                        </p-table>
                      }
                    </div>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './recurring-journal.page.scss',
})
export class RecurringJournalPage {
  private readonly api = inject(ApiClient);
  private readonly toast = inject(ToastService);
  private readonly auth = inject(AuthService);
  private readonly accountService = inject(AccountService);
  private readonly companyService = inject(CompanyService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly templateDialogOpen = signal(false);
  protected readonly frequencies = FREQUENCIES;
  protected readonly accounts = signal<Account[]>([]);
  protected readonly templates = signal<RecurringJournalTemplate[]>([]);
  protected readonly companies = signal<Company[]>([]);
  /** The template being edited; null while the form creates a new one. */
  protected readonly editing = signal<RecurringJournalTemplate | null>(null);
  protected readonly expanded = signal<Record<string, boolean>>({});
  protected readonly creating = signal(false);
  protected readonly running = signal(false);
  protected readonly canWrite = computed(() => this.has('billing:recurring-journals:write'));
  protected readonly canRun = computed(() => this.has('billing:recurring-journals:run'));
  protected readonly canUse = computed(() => this.has('billing:journal-entries:write'));

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    description: [''],
    frequency: [null as RecurrenceFrequency | null],
    intervalCount: [1, [Validators.required, Validators.min(1)]],
    startDate: [today()],
    endDate: [''],
    maxOccurrences: [null as number | null],
    autoPost: [false],
    lines: this.formBuilder.array([this.lineGroup(), this.lineGroup()]),
  });

  private readonly formValue = signal(this.form.getRawValue());

  protected readonly totals = computed(() => {
    const lines = this.formValue().lines;
    return {
      debit: lines.reduce((s, l) => s + (Number(l.debit) || 0), 0),
      credit: lines.reduce((s, l) => s + (Number(l.credit) || 0), 0),
    };
  });

  protected readonly balanced = computed(() => {
    const t = this.totals();
    return t.debit > 0 && Math.abs(t.debit - t.credit) < 0.00005;
  });

  constructor() {
    this.form.valueChanges.subscribe(() => this.formValue.set(this.form.getRawValue()));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts.filter((a) => a.isPostingAccount)));
    // Group companies, when there are any: a line can be booked to one (spec §47); a single-company ledger never sees the field.
    this.companyService.list().subscribe({ next: (companies) => this.companies.set(companies), error: () => this.companies.set([]) });
    this.load();
  }

  protected get lines(): FormArray {
    return this.form.controls.lines;
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected scheduleLabel(t: RecurringJournalTemplate): string {
    if (!t.frequency) {
      return 'Template only';
    }

    const every = t.frequency === 'Custom' ? `Every ${t.intervalCount} days` : t.intervalCount > 1 ? `Every ${t.intervalCount} ${t.frequency.toLowerCase()}` : t.frequency;
    return `${every} from ${t.startDate}${t.autoPost ? ', auto-post' : ''}`;
  }

  protected addLine(): void {
    this.lines.push(this.lineGroup());
  }

  protected removeLine(index: number): void {
    if (this.lines.length > 2) {
      this.lines.removeAt(index);
    }
  }

  protected toggle(id: string): void {
    this.expanded.update((all) => ({ ...all, [id]: !all[id] }));
  }

  /** Loads a template into the form; saving then rewrites it instead of creating a new one. */
  protected edit(t: RecurringJournalTemplate): void {
    this.templateDialogOpen.set(true);
    this.editing.set(t);
    this.lines.clear();
    t.lines.forEach(() => this.lines.push(this.lineGroup()));
    this.form.reset({
      code: t.code,
      name: t.name,
      description: t.description ?? '',
      frequency: t.frequency,
      intervalCount: t.intervalCount,
      startDate: t.startDate ?? today(),
      endDate: t.endDate ?? '',
      maxOccurrences: t.maxOccurrences,
      autoPost: t.autoPost,
      lines: t.lines.map((l) => ({
        accountId: l.accountId,
        debit: l.debit,
        credit: l.credit,
        description: l.description ?? '',
        companyId: l.companyId,
        costCenterId: l.costCenterId,
        departmentId: l.departmentId,
        projectId: l.projectId,
        branchId: l.branchId,
      })),
    });
  }

  protected resetForm(): void {
    this.templateDialogOpen.set(false);
    this.editing.set(null);
    this.lines.clear();
    this.lines.push(this.lineGroup());
    this.lines.push(this.lineGroup());
    this.form.reset({ code: '', name: '', description: '', frequency: null, intervalCount: 1, startDate: today(), endDate: '', maxOccurrences: null, autoPost: false });
  }

  protected save(): void {
    const v = this.form.getRawValue();

    if (this.form.invalid || !this.balanced() || v.lines.some((l) => !l.accountId)) {
      return;
    }

    this.creating.set(true);
    const editing = this.editing();
    const body = {
      name: v.name,
      description: v.description || null,
      frequency: v.frequency,
      intervalCount: Number(v.intervalCount),
      startDate: v.frequency ? v.startDate || null : null,
      endDate: v.frequency ? v.endDate || null : null,
      maxOccurrences: v.frequency && v.maxOccurrences ? Number(v.maxOccurrences) : null,
      autoPost: v.autoPost,
      // Dimensions the page does not edit ride along unchanged, so an edit never strips them.
      lines: v.lines.map((l) => ({
        accountId: l.accountId,
        debit: Number(l.debit) || 0,
        credit: Number(l.credit) || 0,
        description: l.description || null,
        companyId: l.companyId || null,
        costCenterId: l.costCenterId,
        departmentId: l.departmentId,
        projectId: l.projectId,
        branchId: l.branchId,
      })),
    };

    const request: Observable<unknown> = editing
      ? this.api.put<void>(`/billing/recurring-journals/${editing.id}`, { id: editing.id, ...body })
      : this.api.post<{ id: string }>('/billing/recurring-journals', { code: v.code, ...body }, crypto.randomUUID());

    request.subscribe({
      next: () => {
        this.toast.success(editing ? `${editing.code} saved.` : 'Journal template created.');
        this.resetForm();
        this.creating.set(false);
        this.load();
      },
      error: (err: { error?: { detail?: string } }) => {
        this.toast.error(err?.error?.detail ?? (editing ? 'Failed to save the template.' : 'Failed to create the template.'));
        this.creating.set(false);
      },
    });
  }

  protected useTemplate(t: RecurringJournalTemplate): void {
    this.api.post<{ id: string }>(`/billing/recurring-journals/${t.id}/journal-entries`, { entryDate: today() }, crypto.randomUUID()).subscribe({
      next: () => this.toast.success(`Draft journal entry created from ${t.code}. Submit it from Journal Entries.`),
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to draft the entry.'),
    });
  }

  protected setActive(t: RecurringJournalTemplate, active: boolean): void {
    this.api.put<void>(`/billing/recurring-journals/${t.id}/active`, { active }).subscribe({
      next: () => {
        this.toast.success(active ? 'Schedule resumed.' : 'Schedule paused.');
        this.load();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to update the schedule.'),
    });
  }

  protected generateDue(): void {
    this.running.set(true);

    this.api.post<{ generated: number; skipped: string[] }>('/billing/recurring-journals/generate-due', {}, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.running.set(false);
        this.toast.success(`${result.generated} journal entr${result.generated === 1 ? 'y' : 'ies'} generated.`);
        result.skipped.forEach((reason) => this.toast.error(reason));
        this.load();
      },
      error: (err) => {
        this.running.set(false);
        this.toast.error(err?.error?.detail ?? 'Generation failed.');
      },
    });
  }

  private lineGroup() {
    return this.formBuilder.nonNullable.group({
      accountId: [null as string | null, Validators.required],
      debit: [0, Validators.min(0)],
      credit: [0, Validators.min(0)],
      description: [''],
      companyId: [null as string | null],
      costCenterId: [null as string | null],
      departmentId: [null as string | null],
      projectId: [null as string | null],
      branchId: [null as string | null],
    });
  }

  private has(code: string): boolean {
    return this.auth.currentUser()?.permissions.includes(code) ?? false;
  }

  private load(): void {
    this.api.get<RecurringJournalTemplate[]>('/billing/recurring-journals').subscribe((t) => this.templates.set(t));
  }
}
