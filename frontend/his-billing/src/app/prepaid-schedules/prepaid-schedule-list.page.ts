import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ToastService, type AppError, localDateKey } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Company, CompanyService } from '../shared/company.service';
import { PREPAID_SCHEDULE_TYPES, PrepaidSchedule, PrepaidScheduleSummary, PrepaidScheduleType } from './prepaid-schedule.models';
import { PrepaidScheduleService } from './prepaid-schedule.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-prepaid-schedule-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, DecimalPipe, FormsModule, ReactiveFormsModule, BillingNavComponent, ButtonModule, CardModule, DialogModule, InputTextModule, SelectModule, TableModule, TagModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="ppd-page">
        <header class="ppd-page__header">
          <div>
            <h1>{{ 'prepaidSchedules.title' | translate }}</h1>
            <p class="ppd-page__subtitle">{{ 'prepaidSchedules.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'prepaidSchedules.newSchedule' | translate" icon="pi pi-plus" (onClick)="createDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'prepaidSchedules.newSchedule' | translate" [modal]="true" [(visible)]="createDialogOpen" [style]="{ width: 'min(64rem, 95vw)' }">
          <form [formGroup]="createForm" (ngSubmit)="create()" class="ppd-page__form">
            <div class="ppd-page__row">
              <label class="ppd-page__field">
                {{ 'common.type' | translate }} <span class="ppd-page__required" aria-hidden="true">*</span>
                <p-select formControlName="type" [options]="scheduleTypeOptions()" optionLabel="label" optionValue="value" [placeholder]="'prepaidSchedules.selectType' | translate" />
              </label>
              <label class="ppd-page__field">
                {{ (createForm.controls.type.value === 'DeferredRevenue' ? 'prepaidSchedules.deferredRevenueAccount' : 'prepaidSchedules.prepaidAssetAccount') | translate }}
                <span class="ppd-page__required" aria-hidden="true">*</span>
                <p-select [options]="accounts()" optionLabel="code" optionValue="id" [placeholder]="'prepaidSchedules.selectAccount' | translate" formControlName="prepaidAccountId">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="ppd-page__field">
                {{ (createForm.controls.type.value === 'DeferredRevenue' ? 'prepaidSchedules.revenueAccount' : 'prepaidSchedules.expenseAccount') | translate }}
                <span class="ppd-page__required" aria-hidden="true">*</span>
                <p-select [options]="accounts()" optionLabel="code" optionValue="id" [placeholder]="'prepaidSchedules.selectAccount' | translate" formControlName="recognitionAccountId">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="ppd-page__row">
              <label class="ppd-page__field">
                {{ 'common.description' | translate }}
                <input pInputText formControlName="description" />
              </label>
              @if (activeCompanies().length > 0) {
                <label class="ppd-page__field">
                  {{ 'prepaidSchedules.company' | translate }}
                  <p-select formControlName="companyId" [options]="activeCompanies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'prepaidSchedules.noCompany' | translate" />
                </label>
              }
              <label class="ppd-page__field">
                {{ 'prepaidSchedules.fiscalYearForLines' | translate }} <span class="ppd-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalYears()" optionLabel="code" optionValue="id" [placeholder]="'prepaidSchedules.selectFiscalYear' | translate" [ngModel]="selectedFiscalYearId()" (ngModelChange)="onSelectFiscalYear($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            <div class="ppd-page__lines" formArrayName="lines">
              @for (line of lines.controls; track $index) {
                <div class="ppd-page__line" [formGroupName]="$index">
                  <label class="ppd-page__field">
                    {{ 'prepaidSchedules.period' | translate }} <span class="ppd-page__required" aria-hidden="true">*</span>
                    <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'prepaidSchedules.selectPeriod' | translate" />
                  </label>
                  <label class="ppd-page__field">
                    {{ 'common.amount' | translate }} <span class="ppd-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" step="0.01" formControlName="amount" />
                  </label>
                  <p-button type="button" severity="secondary" [text]="true" icon="pi pi-trash" [attr.aria-label]="'prepaidSchedules.removeLine' | translate" (onClick)="removeLine($index)" [disabled]="lines.length <= 1" />
                </div>
              }
            </div>
            <div class="ppd-page__form-actions">
              <p-button type="button" severity="secondary" [text]="true" [label]="'prepaidSchedules.addLine' | translate" (onClick)="addLine()" />
              <span class="ppd-page__total">{{ 'prepaidSchedules.totalLabel' | translate: { total: (linesTotal() | number: '1.2-2') } }}</span>
            </div>
            <div class="ppd-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" [label]="'prepaidSchedules.createSchedule' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'prepaidSchedules.schedules' | translate">
          @if (schedules().length === 0) {
            <div class="ppd-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-calendar" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'prepaidSchedules.emptyTitle' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'prepaidSchedules.emptySubtitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="schedules()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedSummary" (onRowSelect)="onSelectSchedule($event.data)">
              <ng-template #header>
                <tr>
                  <th>{{ 'prepaidSchedules.number' | translate }}</th>
                  <th>{{ 'common.type' | translate }}</th>
                  <th>{{ 'common.description' | translate }}</th>
                  <th class="ppd-page__amount-col">{{ 'common.total' | translate }}</th>
                  <th>{{ 'prepaidSchedules.recognized' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-row>
                <tr [pSelectableRow]="row">
                  <td class="ppd-page__code">{{ row.number }}</td>
                  <td>{{ ('prepaidSchedules.type.' + row.type) | translate }}</td>
                  <td>{{ row.description || '—' }}</td>
                  <td class="ppd-page__amount-col">{{ row.totalAmount | number: '1.2-2' }}</td>
                  <td>{{ row.recognizedLineCount }} / {{ row.lineCount }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (schedule() !== null) {
          <p-card [header]="'prepaidSchedules.linesHeader' | translate: { number: schedule()!.number }">
            <p-table [value]="schedule()!.lines" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'prepaidSchedules.period' | translate }}</th>
                  <th class="ppd-page__amount-col">{{ 'common.amount' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.fiscalPeriodName }}</td>
                  <td class="ppd-page__amount-col">{{ line.amount | number: '1.2-2' }}</td>
                  <td><p-tag [severity]="line.recognized ? 'success' : 'secondary'" [value]="(line.recognized ? 'prepaidSchedules.lineStatus.recognized' : 'prepaidSchedules.lineStatus.pending') | translate" /></td>
                  <td>
                    @if (!line.recognized) {
                      <p-button [text]="true" [label]="'prepaidSchedules.recognize' | translate" (onClick)="recognize(line)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './prepaid-schedule-list.page.scss',
})
export class PrepaidScheduleListPage {
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly scheduleService = inject(PrepaidScheduleService);
  private readonly companyService = inject(CompanyService);
  protected readonly createDialogOpen = signal(false);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly scheduleTypeOptions = computed(() => {
    this.translate.currentLang();
    return PREPAID_SCHEDULE_TYPES.map((value) => ({ value, label: this.translate.instant(`prepaidSchedules.type.${value}`) as string }));
  });
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedFiscalYearId = signal<string | null>(null);
  protected readonly schedules = signal<PrepaidScheduleSummary[]>([]);
  protected readonly selectedSummary = signal<PrepaidScheduleSummary | null>(null);
  protected readonly schedule = signal<PrepaidSchedule | null>(null);
  protected readonly creating = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    type: ['PrepaidExpense' as PrepaidScheduleType, Validators.required],
    prepaidAccountId: [null as string | null, Validators.required],
    recognitionAccountId: [null as string | null, Validators.required],
    description: [''],
    companyId: [null as string | null],
    lines: this.formBuilder.array([this.createLineGroup()]),
  });

  protected get lines(): FormArray {
    return this.createForm.controls.lines;
  }

  private createLineGroup() {
    return this.formBuilder.group({
      fiscalPeriodId: [null as string | null, Validators.required],
      amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    });
  }

  protected linesTotal(): number {
    return this.lines.controls.reduce((sum, line) => sum + (Number(line.value.amount) || 0), 0);
  }

  constructor() {
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => this.fiscalYears.set(years));
    this.loadSchedules();
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected onSelectFiscalYear(fiscalYearId: string | null): void {
    this.selectedFiscalYearId.set(fiscalYearId);

    if (fiscalYearId !== null) {
      this.fiscalYearService.listPeriods(fiscalYearId).subscribe((periods) => this.fiscalPeriods.set(periods));
    } else {
      this.fiscalPeriods.set([]);
    }
  }

  protected addLine(): void {
    this.lines.push(this.createLineGroup());
  }

  protected removeLine(index: number): void {
    if (this.lines.length > 1) {
      this.lines.removeAt(index);
    }
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.prepaidAccountId === null || value.recognitionAccountId === null) {
      return;
    }

    const lines = value.lines
      .filter((line): line is { fiscalPeriodId: string; amount: number } => line.fiscalPeriodId !== null && line.amount !== null)
      .map((line) => ({ fiscalPeriodId: line.fiscalPeriodId, amount: line.amount }));

    if (lines.length !== value.lines.length) {
      return;
    }

    this.creating.set(true);

    this.scheduleService
      .create(
        { type: value.type, prepaidAccountId: value.prepaidAccountId, recognitionAccountId: value.recognitionAccountId, description: value.description || null, lines, companyId: value.companyId },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.createDialogOpen.set(false);
          this.toastService.success(this.translate.instant('prepaidSchedules.created'));
          this.createForm.reset({ type: 'PrepaidExpense', prepaidAccountId: null, recognitionAccountId: null, description: '' });
          this.lines.clear();
          this.lines.push(this.createLineGroup());
          this.creating.set(false);
          this.loadSchedules();
        },
        error: (err: AppError) => {
          this.toastService.error(err.detail);
          this.creating.set(false);
        },
      });
  }

  protected onSelectSchedule(summary: PrepaidScheduleSummary | PrepaidScheduleSummary[] | undefined): void {
    if (!summary || Array.isArray(summary)) {
      return;
    }

    this.selectedSummary.set(summary);
    this.loadSchedule(summary.id);
  }

  protected recognize(line: { id: string }): void {
    const schedule = this.schedule();

    if (schedule === null) {
      return;
    }

    this.scheduleService.recognizeLine(schedule.id, line.id, { entryDate: today() }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('prepaidSchedules.lineRecognized'));
        this.loadSchedule(schedule.id);
        this.loadSchedules();
      },
      error: (err: AppError) => this.toastService.error(err.detail),
    });
  }

  private loadSchedules(): void {
    this.scheduleService.list().subscribe((schedules) => this.schedules.set(schedules));
  }

  private loadSchedule(id: string): void {
    this.scheduleService.get(id).subscribe((schedule) => this.schedule.set(schedule));
  }
}
