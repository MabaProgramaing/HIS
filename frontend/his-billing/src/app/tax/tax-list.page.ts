import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService, localDateKey } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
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
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { TaxCode, TaxDirection, TaxGroup, TaxSummary, TaxTransaction } from './tax.models';
import { TaxService } from './tax.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-tax-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="tax-page">
        <header class="tax-page__header">
          <div>
            <h1>{{ 'tax.title' | translate }}</h1>
            <p class="tax-page__subtitle">{{ 'tax.subtitle' | translate }}</p>
          </div>
          <p-button [label]="'tax.newTaxCode' | translate" icon="pi pi-plus" (onClick)="createTaxCodeDialogOpen.set(true)" />
          <p-button [label]="'tax.recordTaxTransaction' | translate" icon="pi pi-plus" (onClick)="recordTransactionDialogOpen.set(true)" />
          <p-button [label]="'tax.newTaxGroup' | translate" icon="pi pi-plus" (onClick)="createTaxGroupDialogOpen.set(true)" />
          <p-button [label]="'tax.addTaxGroupMember' | translate" icon="pi pi-plus" (onClick)="addTaxGroupMemberDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="'tax.newTaxCode' | translate" [modal]="true" [(visible)]="createTaxCodeDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="createCodeForm" (ngSubmit)="createTaxCode()" class="tax-page__form">
            <div class="tax-page__row">
              <label class="tax-page__field">
                {{ 'common.code' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="VAT15" />
              </label>
              <label class="tax-page__field">
                {{ 'common.name' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" [placeholder]="'tax.namePlaceholder' | translate" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.ratePercent' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" step="0.01" formControlName="rate" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.effectiveFrom' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="effectiveFrom" placeholder="YYYY-MM-DD" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.effectiveTo' | translate }}
                <input pInputText formControlName="effectiveTo" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creatingCode()" [disabled]="createCodeForm.invalid" [label]="'tax.createTaxCode' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'tax.taxCodes' | translate">
          @if (taxCodes().length === 0) {
            <div class="tax-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-percentage" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'tax.noTaxCodes' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'tax.createOneAbove' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="taxCodes()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th class="tax-page__amount-col">{{ 'tax.rate' | translate }}</th>
                  <th>{{ 'tax.effectiveFrom' | translate }}</th>
                  <th>{{ 'tax.effectiveTo' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-taxCode>
                <tr>
                  <td class="tax-page__code">{{ taxCode.code }}</td>
                  <td>{{ taxCode.name }}</td>
                  <td class="tax-page__amount-col">{{ taxCode.rate | number: '1.2-2' }}%</td>
                  <td>{{ taxCode.effectiveFrom }}</td>
                  <td>{{ taxCode.effectiveTo || '—' }}</td>
                  <td><p-tag [severity]="taxCode.isActive ? 'success' : 'danger'" [value]="(taxCode.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td>
                    @if (taxCode.isActive) {
                      <p-button severity="secondary" [text]="true" [label]="'common.deactivate' | translate" (onClick)="toggleActive(taxCode)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        <p-dialog [header]="'tax.recordTaxTransaction' | translate" [modal]="true" [(visible)]="recordTransactionDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form [formGroup]="transactionForm" (ngSubmit)="recordTransaction()" class="tax-page__form">
            <div class="tax-page__row">
              <label class="tax-page__field">
                {{ 'tax.taxCode' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="taxCodeId" [options]="activeTaxCodes()" optionLabel="code" optionValue="id" [placeholder]="'tax.selectTaxCode' | translate">
                  <ng-template #selectedItem let-selected>{{ taxCodeLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ taxCodeLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="tax-page__field">
                {{ 'tax.direction' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="direction" [options]="directions()" optionLabel="label" optionValue="value" [placeholder]="'tax.selectDirection' | translate" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.taxableAmount' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.01" step="0.01" formControlName="taxableAmount" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.transactionDate' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="transactionDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.fiscalPeriod' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="fiscalPeriodId" [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'tax.selectPeriod' | translate" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.taxAccount' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="taxAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" [placeholder]="'tax.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="tax-page__field">
                {{ 'tax.offsetAccount' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="offsetAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" [placeholder]="'tax.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="recording()" [disabled]="transactionForm.invalid" [label]="'tax.recordTransaction' | translate" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'tax.taxSummary' | translate">
          <div class="tax-page__row">
            <label class="tax-page__field">
              {{ 'tax.throughFiscalPeriod' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
              <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" [placeholder]="'tax.selectPeriod' | translate" [ngModel]="summaryPeriodId()" (ngModelChange)="onSummaryPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
            </label>
          </div>

          @if (summary() !== null) {
            <div class="tax-page__summary">
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.outputTax' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.totalOutputTax | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.inputTax' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.totalInputTax | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.netTaxPayable' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.netTaxPayable | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.zeroRatedSales' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.zeroRatedOutputTaxable | number: '1.2-2' }}</span>
              </div>
              <div class="tax-page__stat">
                <span class="tax-page__stat-label">{{ 'tax.zeroRatedPurchases' | translate }}</span>
                <span class="tax-page__stat-value">{{ summary()!.zeroRatedInputTaxable | number: '1.2-2' }}</span>
              </div>
            </div>
          }
        </p-card>

        <p-card [header]="'tax.taxTransactions' | translate">
          @if (transactions().length === 0) {
            <div class="tax-page__empty">
              <p class="billing-empty__subtitle">{{ 'tax.noTransactions' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="transactions()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.date' | translate }}</th>
                  <th>{{ 'tax.taxCode' | translate }}</th>
                  <th>{{ 'tax.direction' | translate }}</th>
                  <th class="tax-page__amount-col">{{ 'tax.taxableAmount' | translate }}</th>
                  <th class="tax-page__amount-col">{{ 'tax.taxAmount' | translate }}</th>
                  <th>{{ 'common.description' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-transaction>
                <tr>
                  <td>{{ transaction.transactionDate }}</td>
                  <td class="tax-page__code">{{ transaction.taxCodeCode }}</td>
                  <td><p-tag [severity]="transaction.direction === 'Output' ? 'info' : 'success'" [value]="('tax.directionValue.' + transaction.direction) | translate" /></td>
                  <td class="tax-page__amount-col">{{ transaction.taxableAmount | number: '1.2-2' }}</td>
                  <td class="tax-page__amount-col">{{ transaction.taxAmount | number: '1.2-2' }}</td>
                  <td>{{ transaction.description || '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        <p-dialog [header]="'tax.newTaxGroup' | translate" [modal]="true" [(visible)]="createTaxGroupDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="tax-page__subtitle">{{ 'tax.groupHint' | translate }}</p>
          <form [formGroup]="createGroupForm" (ngSubmit)="createTaxGroup()" class="tax-page__form">
            <div class="tax-page__row">
              <label class="tax-page__field">
                {{ 'common.code' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="COMBO" />
              </label>
              <label class="tax-page__field">
                {{ 'common.name' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
            </div>
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creatingGroup()" [disabled]="createGroupForm.invalid" [label]="'tax.addTaxGroup' | translate" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-dialog [header]="'tax.addTaxGroupMember' | translate" [modal]="true" [(visible)]="addTaxGroupMemberDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="tax-page__subtitle">{{ 'tax.memberHint' | translate }}</p>
          <form [formGroup]="addMemberForm" (ngSubmit)="addTaxGroupMember()" class="tax-page__form">
            <div class="tax-page__row">
              <label class="tax-page__field">
                {{ 'tax.taxGroup' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="taxGroupId" [options]="taxGroups()" optionLabel="code" optionValue="id" [placeholder]="'tax.selectGroup' | translate" />
              </label>
              <label class="tax-page__field">
                {{ 'tax.taxCode' | translate }} <span class="tax-page__required" aria-hidden="true">*</span>
                <p-select formControlName="taxCodeId" [options]="activeTaxCodes()" optionLabel="code" optionValue="id" [placeholder]="'tax.selectTaxCode' | translate">
                  <ng-template #selectedItem let-selected>{{ taxCodeLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ taxCodeLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="tax-page__field tax-page__field--checkbox">
                <p-checkbox formControlName="isCompound" [binary]="true" inputId="tax-group-compound" />
                <label for="tax-group-compound">{{ 'tax.compoundLabel' | translate }}</label>
              </label>
            </div>
            <div class="tax-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="addingMember()" [disabled]="addMemberForm.invalid" [label]="'tax.addMember' | translate" severity="secondary" />
            </div>
          </form>
        </p-dialog>

        <p-card [header]="'tax.taxGroups' | translate">
          @if (taxGroups().length === 0) {
            <div class="tax-page__empty">
              <p class="billing-empty__subtitle">{{ 'tax.noTaxGroups' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="taxGroups()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'tax.members' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-group>
                <tr>
                  <td class="tax-page__code">{{ group.code }}</td>
                  <td>{{ group.name }}</td>
                  <td>
                    @for (member of group.members; track member.id) {
                      <p-tag [severity]="member.isCompound ? 'warn' : 'secondary'" [value]="member.taxCodeCode + ' (' + member.taxCodeRate + '%)' + (member.isCompound ? ' ' + ('tax.compound' | translate) : '')" />
                    } @empty {
                      —
                    }
                  </td>
                  <td><p-tag [severity]="group.isActive ? 'success' : 'secondary'" [value]="(group.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td>
                    <p-button severity="secondary" [text]="true" [label]="(group.isActive ? 'common.deactivate' : 'common.activate') | translate" (onClick)="toggleGroupActive(group)" />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './tax-list.page.scss',
})
export class TaxListPage {
  private readonly taxService = inject(TaxService);
  private readonly accountService = inject(AccountService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly createTaxCodeDialogOpen = signal(false);
  protected readonly recordTransactionDialogOpen = signal(false);
  protected readonly createTaxGroupDialogOpen = signal(false);
  protected readonly addTaxGroupMemberDialogOpen = signal(false);
  protected readonly directions = computed<{ label: string; value: TaxDirection }[]>(() => {
    this.translate.currentLang();
    return [
      { label: this.translate.instant('tax.directionOption.Output'), value: 'Output' },
      { label: this.translate.instant('tax.directionOption.Input'), value: 'Input' },
    ];
  });

  protected readonly taxCodes = signal<TaxCode[]>([]);
  protected readonly transactions = signal<TaxTransaction[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly summary = signal<TaxSummary | null>(null);
  protected readonly summaryPeriodId = signal<string | null>(null);
  protected readonly creatingCode = signal(false);
  protected readonly recording = signal(false);
  protected readonly taxGroups = signal<TaxGroup[]>([]);
  protected readonly creatingGroup = signal(false);
  protected readonly addingMember = signal(false);

  protected readonly activeTaxCodes = computed(() => this.taxCodes().filter((t) => t.isActive));
  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));

  protected readonly createCodeForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    rate: [null as number | null, [Validators.required, Validators.min(0)]],
    effectiveFrom: [today(), Validators.required],
    effectiveTo: [''],
  });

  protected readonly transactionForm = this.formBuilder.nonNullable.group({
    taxCodeId: [null as string | null, Validators.required],
    direction: [null as TaxDirection | null, Validators.required],
    taxableAmount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    transactionDate: [today(), Validators.required],
    fiscalPeriodId: [null as string | null, Validators.required],
    taxAccountId: [null as string | null, Validators.required],
    offsetAccountId: [null as string | null, Validators.required],
  });

  protected readonly createGroupForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
  });

  protected readonly addMemberForm = this.formBuilder.nonNullable.group({
    taxGroupId: [null as string | null, Validators.required],
    taxCodeId: [null as string | null, Validators.required],
    isCompound: [false],
  });

  constructor() {
    this.loadTaxCodes();
    this.loadTransactions();
    this.loadTaxGroups();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected taxCodeLabel(taxCode: TaxCode | undefined): string {
    return taxCode ? `${taxCode.code} -- ${taxCode.name} (${taxCode.rate}%)` : '';
  }

  protected onSummaryPeriodChange(fiscalPeriodId: string | null): void {
    this.summaryPeriodId.set(fiscalPeriodId);

    if (fiscalPeriodId === null) {
      this.summary.set(null);
      return;
    }

    this.taxService.summary(fiscalPeriodId).subscribe({
      next: (summary) => this.summary.set(summary),
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.loadSummaryFailed')),
    });
  }

  protected toggleActive(taxCode: TaxCode): void {
    this.taxService.setCodeActive(taxCode.id, false).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('tax.codeDeactivated'));
        this.loadTaxCodes();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.updateCodeFailed')),
    });
  }

  protected createTaxCode(): void {
    if (this.createCodeForm.invalid) {
      return;
    }

    const value = this.createCodeForm.getRawValue();

    if (value.rate === null) {
      return;
    }

    this.creatingCode.set(true);

    this.taxService
      .createCode({ code: value.code, name: value.name, rate: value.rate, effectiveFrom: value.effectiveFrom, effectiveTo: value.effectiveTo || null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.createTaxCodeDialogOpen.set(false);
          this.toastService.success(this.translate.instant('tax.codeCreated'));
          this.createCodeForm.reset({ code: '', name: '', rate: null, effectiveFrom: today(), effectiveTo: '' });
          this.creatingCode.set(false);
          this.loadTaxCodes();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.createCodeFailed'));
          this.creatingCode.set(false);
        },
      });
  }

  protected recordTransaction(): void {
    if (this.transactionForm.invalid) {
      return;
    }

    const value = this.transactionForm.getRawValue();

    if (
      value.taxCodeId === null ||
      value.direction === null ||
      value.taxableAmount === null ||
      value.fiscalPeriodId === null ||
      value.taxAccountId === null ||
      value.offsetAccountId === null
    ) {
      return;
    }

    this.recording.set(true);

    this.taxService
      .recordTransaction(
        {
          taxCodeId: value.taxCodeId,
          direction: value.direction,
          transactionDate: value.transactionDate,
          taxableAmount: value.taxableAmount,
          fiscalPeriodId: value.fiscalPeriodId,
          taxAccountId: value.taxAccountId,
          offsetAccountId: value.offsetAccountId,
          description: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordTransactionDialogOpen.set(false);
          this.toastService.success(this.translate.instant('tax.transactionRecorded'));
          this.transactionForm.reset({
            taxCodeId: null,
            direction: null,
            taxableAmount: null,
            transactionDate: today(),
            fiscalPeriodId: null,
            taxAccountId: null,
            offsetAccountId: null,
          });
          this.recording.set(false);
          this.loadTransactions();
          const summaryPeriodId = this.summaryPeriodId();
          if (summaryPeriodId !== null) {
            this.onSummaryPeriodChange(summaryPeriodId);
          }
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.recordTransactionFailed'));
          this.recording.set(false);
        },
      });
  }

  protected createTaxGroup(): void {
    if (this.createGroupForm.invalid) {
      return;
    }

    const value = this.createGroupForm.getRawValue();
    this.creatingGroup.set(true);

    this.taxService.createGroup({ code: value.code, name: value.name }, crypto.randomUUID()).subscribe({
      next: () => {
        this.createTaxGroupDialogOpen.set(false);
        this.toastService.success(this.translate.instant('tax.groupCreated'));
        this.createGroupForm.reset({ code: '', name: '' });
        this.creatingGroup.set(false);
        this.loadTaxGroups();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.createGroupFailed'));
        this.creatingGroup.set(false);
      },
    });
  }

  protected addTaxGroupMember(): void {
    if (this.addMemberForm.invalid) {
      return;
    }

    const value = this.addMemberForm.getRawValue();

    if (value.taxGroupId === null || value.taxCodeId === null) {
      return;
    }

    this.addingMember.set(true);

    this.taxService.addGroupMember(value.taxGroupId, { taxCodeId: value.taxCodeId, isCompound: value.isCompound }, crypto.randomUUID()).subscribe({
      next: () => {
        this.addTaxGroupMemberDialogOpen.set(false);
        this.toastService.success(this.translate.instant('tax.memberAdded'));
        this.addMemberForm.reset({ taxGroupId: null, taxCodeId: null, isCompound: false });
        this.addingMember.set(false);
        this.loadTaxGroups();
      },
      error: (err) => {
        this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.addMemberFailed'));
        this.addingMember.set(false);
      },
    });
  }

  protected toggleGroupActive(group: TaxGroup): void {
    this.taxService.setGroupActive(group.id, !group.isActive).subscribe({
      next: () => {
        this.toastService.success(group.isActive ? this.translate.instant('tax.groupDeactivated') : this.translate.instant('tax.groupActivated'));
        this.loadTaxGroups();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('tax.updateGroupFailed')),
    });
  }

  private loadTaxCodes(): void {
    this.taxService.listCodes(true).subscribe((taxCodes) => this.taxCodes.set(taxCodes));
  }

  private loadTransactions(): void {
    this.taxService.listTransactions().subscribe((transactions) => this.transactions.set(transactions));
  }

  private loadTaxGroups(): void {
    this.taxService.listGroups(true).subscribe((taxGroups) => this.taxGroups.set(taxGroups));
  }
}
