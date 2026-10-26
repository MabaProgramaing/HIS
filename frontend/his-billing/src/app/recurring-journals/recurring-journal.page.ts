import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ApiClient, AppShellLayoutComponent, AuthService, DataTableCellDirective, DataTableComponent, DataTableExpansionDirective, ToastService, localDateKey,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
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

const FREQUENCIES: RecurrenceFrequency[] = ['Daily', 'Weekly', 'Monthly', 'Quarterly', 'Yearly', 'Custom'];

function today(): string {
  return localDateKey();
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
    DataTableCellDirective,
    DataTableComponent,
    DataTableExpansionDirective,
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputTextModule,
    ReactiveFormsModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="rj-page">
        <header class="rj-page__header">
          <div>
            <h1>{{ 'recurringJournals.title' | translate }}</h1>
            <p class="rj-page__subtitle">{{ 'recurringJournals.subtitle' | translate }}</p>
          </div>
          @if (canWrite()) {
            <p-button [label]="'recurringJournals.newTemplate' | translate" icon="pi pi-plus" (onClick)="templateDialogOpen.set(true)" />
          }
          @if (canRun()) {
            <p-button [label]="'recurringJournals.generateDueNow' | translate" icon="pi pi-play" severity="secondary" [loading]="running()" (onClick)="generateDue()" />
          }
        </header>

        @if (canWrite()) {
          <p-dialog [header]="editing() ? ('recurringJournals.editTemplate' | translate: { code: editing()!.code }) : ('recurringJournals.newTemplate' | translate)" [modal]="true" [(visible)]="templateDialogOpen" (onHide)="resetForm()" [style]="{ width: 'min(64rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="rj-page__form">
              <div class="rj-page__row">
                <label class="rj-page__field">
                  {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
                  <input pInputText formControlName="code" [readonly]="editing() !== null" />
                </label>
                <label class="rj-page__field">
                  {{ 'common.name' | translate }} <span aria-hidden="true">*</span>
                  <input pInputText formControlName="name" />
                </label>
                <label class="rj-page__field">
                  {{ 'common.description' | translate }}
                  <input pInputText formControlName="description" />
                </label>
              </div>
              <div class="rj-page__row">
                <label class="rj-page__field">
                  {{ 'recurringJournals.form.repeats' | translate }}
                  <p-select formControlName="frequency" [options]="frequencies()" optionLabel="label" optionValue="value" [placeholder]="'recurringJournals.form.notScheduled' | translate" [showClear]="true" />
                </label>
                <label class="rj-page__field">
                  {{ 'recurringJournals.form.every' | translate }}
                  <input pInputText type="number" min="1" formControlName="intervalCount" />
                </label>
                <label class="rj-page__field">
                  {{ 'common.startDate' | translate }}
                  <input pInputText type="date" formControlName="startDate" />
                </label>
                <label class="rj-page__field">
                  {{ 'common.endDate' | translate }}
                  <input pInputText type="date" formControlName="endDate" />
                </label>
                <label class="rj-page__field">
                  {{ 'recurringJournals.form.maxOccurrences' | translate }}
                  <input pInputText type="number" min="1" formControlName="maxOccurrences" />
                </label>
                <label class="rj-page__toggle">
                  <p-checkbox formControlName="autoPost" [binary]="true" inputId="rj-autopost" />
                  {{ 'recurringJournals.form.autoPost' | translate }}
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
                      [placeholder]="'common.account' | translate"
                      [ariaLabel]="'recurringJournals.line.account' | translate: { n: $index + 1 }"
                    >
                      <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                      <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                    </p-select>
                    <input pInputText type="number" min="0" step="0.01" formControlName="debit" [placeholder]="'common.debit' | translate" [attr.aria-label]="'recurringJournals.line.debit' | translate: { n: $index + 1 }" />
                    <input pInputText type="number" min="0" step="0.01" formControlName="credit" [placeholder]="'common.credit' | translate" [attr.aria-label]="'recurringJournals.line.credit' | translate: { n: $index + 1 }" />
                    <input pInputText formControlName="description" [placeholder]="'recurringJournals.line.narrativePlaceholder' | translate" [attr.aria-label]="'recurringJournals.line.narrative' | translate: { n: $index + 1 }" />
                    @if (companies().length > 0) {
                      <p-select
                        formControlName="companyId"
                        [options]="companies()"
                        optionLabel="name"
                        optionValue="id"
                        [showClear]="true"
                        [placeholder]="'recurringJournals.line.companyPlaceholder' | translate"
                        [ariaLabel]="'recurringJournals.line.company' | translate: { n: $index + 1 }"
                      />
                    }
                    <p-button type="button" severity="secondary" [text]="true" icon="pi pi-trash" (onClick)="removeLine($index)" [disabled]="lines.length <= 2" [ariaLabel]="'recurringJournals.line.remove' | translate" />
                  </div>
                }
              </div>
              <div class="rj-page__actions">
                <p-button type="button" severity="secondary" [text]="true" [label]="'recurringJournals.addLine' | translate" (onClick)="addLine()" />
                <span [class.rj-page__unbalanced]="!balanced()">{{ 'recurringJournals.totals' | translate: { debit: (totals().debit | number: '1.2-2'), credit: (totals().credit | number: '1.2-2') } }}</span>
                @if (editing()) {
                  <p-button type="button" severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="resetForm()" />
                }
                <p-button type="submit" [label]="(editing() ? 'recurringJournals.saveChanges' : 'recurringJournals.createTemplate') | translate" [loading]="creating()" [disabled]="form.invalid || !balanced()" />
              </div>
            </form>
          </p-dialog>
        }

        <p-card [header]="'recurringJournals.templates' | translate">
          @if (templates().length === 0) {
            <div class="rj-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-replay" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'recurringJournals.empty' | translate }}</p>
            </div>
          } @else {
            <gl-data-table [items]="templates()" [columns]="templateColumns()" [lazy]="false" [rowKey]="'id'" [expandable]="true" [rowActions]="templateRowActions()">
              <ng-template glCell="schedule" let-t>{{ scheduleLabel(t) }}</ng-template>
              <ng-template glCell="next" let-t>{{ t.nextRunDate ?? '—' }}</ng-template>
              <ng-template glCell="amount" let-t>{{ t.amount | number: '1.2-2' }}</ng-template>
              <ng-template glCell="status" let-t>
                <p-tag [severity]="t.status === 'Active' ? 'success' : 'secondary'" [value]="('recurringJournals.status.' + t.status) | translate" />
              </ng-template>
              <ng-template glExpansion let-t>
                <div class="rj-page__detail">
                  <gl-data-table [items]="t.lines" [columns]="lineColumns()" [lazy]="false" [rowKey]="'lineNumber'">
                    <ng-template glCell="account" let-l><span class="rj-page__code">{{ l.accountCode }}</span> {{ l.accountName }}</ng-template>
                    <ng-template glCell="narrative" let-l>{{ l.description ?? '' }}</ng-template>
                    <ng-template glCell="debit" let-l>{{ l.debit ? (l.debit | number: '1.2-2') : '' }}</ng-template>
                    <ng-template glCell="credit" let-l>{{ l.credit ? (l.credit | number: '1.2-2') : '' }}</ng-template>
                  </gl-data-table>
                  @if (t.recentRuns.length > 0) {
                    <gl-data-table [items]="t.recentRuns" [columns]="recentRunColumns()" [lazy]="false" [rowKey]="'journalEntryId'">
                      <ng-template glCell="journalEntry" let-r><span class="rj-page__code">{{ r.journalEntryNumber }}</span></ng-template>
                      <ng-template glCell="status" let-r>{{ ('journalEntries.status.' + r.journalEntryStatus) | translate }}</ng-template>
                    </gl-data-table>
                  }
                </div>
              </ng-template>
            </gl-data-table>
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
  private readonly translate = inject(TranslateService);

  protected readonly templateDialogOpen = signal(false);
  protected readonly frequencies = computed(() => {
    // Reading currentLang() re-runs this on a language switch.
    this.translate.currentLang();
    return FREQUENCIES.map((value) => ({ value, label: this.translate.instant('recurringJournals.frequency.' + value) }));
  });
  protected readonly accounts = signal<Account[]>([]);
  protected readonly templates = signal<RecurringJournalTemplate[]>([]);
  protected readonly companies = signal<Company[]>([]);
  /** The template being edited; null while the form creates a new one. */
  protected readonly editing = signal<RecurringJournalTemplate | null>(null);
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

  protected readonly templateColumns = computed<DataTableColumn<RecurringJournalTemplate>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'schedule', header: this.translate.instant('recurringJournals.columns.schedule'), exportable: false },
      { key: 'next', header: this.translate.instant('recurringJournals.columns.next'), exportable: false },
      { key: 'amount', header: this.translate.instant('common.amount'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly templateRowActions = computed<DataTableRowAction<RecurringJournalTemplate>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-file-plus',
        label: this.translate.instant('recurringJournals.draftEntry'),
        visible: () => this.canUse(),
        onClick: (row: RecurringJournalTemplate) => this.useTemplate(row),
      },
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('common.edit'),
        severity: 'secondary' as const,
        visible: (row: RecurringJournalTemplate) => this.canWrite() && row.status !== 'Completed',
        onClick: (row: RecurringJournalTemplate) => this.edit(row),
      },
      {
        icon: 'pi pi-pause',
        label: this.translate.instant('recurringJournals.pause'),
        severity: 'secondary' as const,
        visible: (row: RecurringJournalTemplate) => this.canWrite() && row.status === 'Active' && !!row.frequency,
        onClick: (row: RecurringJournalTemplate) => this.setActive(row, false),
      },
      {
        icon: 'pi pi-play',
        label: this.translate.instant('recurringJournals.resume'),
        severity: 'secondary' as const,
        visible: (row: RecurringJournalTemplate) => this.canWrite() && row.status === 'Paused',
        onClick: (row: RecurringJournalTemplate) => this.setActive(row, true),
      },
    ];
  });

  protected readonly lineColumns = computed<DataTableColumn<RecurringJournalTemplate['lines'][number]>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'account', header: this.translate.instant('common.account'), alwaysVisible: true, exportable: false },
      { key: 'narrative', header: this.translate.instant('recurringJournals.columns.narrative'), exportable: false },
      { key: 'debit', header: this.translate.instant('common.debit'), exportable: false },
      { key: 'credit', header: this.translate.instant('common.credit'), exportable: false },
    ];
  });

  protected readonly recentRunColumns = computed<DataTableColumn<RecurringJournalTemplate['recentRuns'][number]>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'occurrence', header: this.translate.instant('recurringJournals.columns.occurrence'), alwaysVisible: true, cell: (row) => row.occurrenceDate },
      { key: 'journalEntry', header: this.translate.instant('recurringJournals.columns.journalEntry'), cell: (row) => row.journalEntryNumber },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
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
      return this.translate.instant('recurringJournals.schedule.templateOnly');
    }

    const every =
      t.frequency === 'Custom' || t.intervalCount > 1
        ? this.translate.instant('recurringJournals.schedule.every.' + t.frequency, { count: t.intervalCount })
        : this.translate.instant('recurringJournals.frequency.' + t.frequency);
    return this.translate.instant(t.autoPost ? 'recurringJournals.schedule.fromAutoPost' : 'recurringJournals.schedule.from', { every, date: t.startDate });
  }

  protected addLine(): void {
    this.lines.push(this.lineGroup());
  }

  protected removeLine(index: number): void {
    if (this.lines.length > 2) {
      this.lines.removeAt(index);
    }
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
        this.toast.success(editing ? this.translate.instant('recurringJournals.toast.saved', { code: editing.code }) : this.translate.instant('recurringJournals.toast.created'));
        this.resetForm();
        this.creating.set(false);
        this.load();
      },
      error: (err: { error?: { detail?: string } }) => {
        this.toast.error(err?.error?.detail ?? this.translate.instant(editing ? 'recurringJournals.toast.saveFailed' : 'recurringJournals.toast.createFailed'));
        this.creating.set(false);
      },
    });
  }

  protected useTemplate(t: RecurringJournalTemplate): void {
    this.api.post<{ id: string }>(`/billing/recurring-journals/${t.id}/journal-entries`, { entryDate: today() }, crypto.randomUUID()).subscribe({
      next: () => this.toast.success(this.translate.instant('recurringJournals.toast.drafted', { code: t.code })),
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('recurringJournals.toast.draftFailed')),
    });
  }

  protected setActive(t: RecurringJournalTemplate, active: boolean): void {
    this.api.put<void>(`/billing/recurring-journals/${t.id}/active`, { active }).subscribe({
      next: () => {
        this.toast.success(this.translate.instant(active ? 'recurringJournals.toast.resumed' : 'recurringJournals.toast.paused'));
        this.load();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('recurringJournals.toast.updateFailed')),
    });
  }

  protected generateDue(): void {
    this.running.set(true);

    this.api.post<{ generated: number; skipped: string[] }>('/billing/recurring-journals/generate-due', {}, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.running.set(false);
        this.toast.success(
          this.translate.instant(result.generated === 1 ? 'recurringJournals.toast.generatedOne' : 'recurringJournals.toast.generated', { count: result.generated }),
        );
        result.skipped.forEach((reason) => this.toast.error(reason));
        this.load();
      },
      error: (err) => {
        this.running.set(false);
        this.toast.error(err?.error?.detail ?? this.translate.instant('recurringJournals.toast.generateFailed'));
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
