import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, ToastService, localDateKey,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { AssetCategory } from '../asset-categories/asset-category.models';
import { AssetCategoryService } from '../asset-categories/asset-category.service';
import { AssetClass } from '../asset-classes/asset-class.models';
import { AssetClassService } from '../asset-classes/asset-class.service';
import { CostCenter } from '../cost-centers/cost-center.models';
import { CostCenterService } from '../cost-centers/cost-center.service';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { DialogModule } from 'primeng/dialog';
import { Company, CompanyService } from '../shared/company.service';
import { AssetImpairment, DEPRECIATION_METHOD_OPTIONS, DepreciationEntry, DepreciationMethod, FixedAsset, RevaluationEntry } from './fixed-asset.models';
import { FixedAssetService } from './fixed-asset.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-fixed-asset-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    DynamicFormComponent,
    FormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    DataTableCellDirective,
    DataTableComponent,
    InputTextModule,
    SelectModule,
    DialogModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="fa-page">
        <p-dialog [header]="'fixedAssets.newFixedAsset' | translate" [modal]="true" [(visible)]="createAssetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <form (ngSubmit)="createAsset()" class="fa-page__form">
            <pf-dynamic-form [definition]="createDefinition()" [form]="createForm" />
            <div class="fa-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="!createFormState.valid()" [label]="'fixedAssets.createAsset' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-card>
          <div class="fa-page__toolbar">
            <label class="fa-page__field fa-page__toolbar-field">
              {{ 'fixedAssets.lossOnDisposalAccount' | translate }}
              <p-select [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate" [ngModel]="lossOnDisposalAccountId()" (ngModelChange)="lossOnDisposalAccountId.set($event)" [ngModelOptions]="{ standalone: true }">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>
            <label class="fa-page__field fa-page__toolbar-field">
              {{ 'fixedAssets.proceedsAccount' | translate }}
              <p-select [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate" [ngModel]="proceedsAccountId()" (ngModelChange)="proceedsAccountId.set($event)" [ngModelOptions]="{ standalone: true }">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>
            <label class="fa-page__field fa-page__toolbar-field">
              {{ 'fixedAssets.gainOrLossAccount' | translate }}
              <p-select [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate" [ngModel]="gainOrLossAccountId()" (ngModelChange)="gainOrLossAccountId.set($event)" [ngModelOptions]="{ standalone: true }">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>
            <label class="fa-page__field fa-page__toolbar-field">
              {{ 'fixedAssets.impairmentLossAccount' | translate }}
              <p-select [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate" [ngModel]="impairmentLossAccountId()" (ngModelChange)="impairmentLossAccountId.set($event)" [ngModelOptions]="{ standalone: true }">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>
            <label class="fa-page__field fa-page__toolbar-field">
              {{ 'fixedAssets.revaluationAccount' | translate }}
              <p-select [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate" [ngModel]="revaluationAccountId()" (ngModelChange)="revaluationAccountId.set($event)" [ngModelOptions]="{ standalone: true }">
                <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
              </p-select>
            </label>
          </div>
        </p-card>

        <gl-data-table
          [items]="assets()"
          [columns]="assetColumns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'fixedAssets.title' | translate"
          [description]="'fixedAssets.subtitle' | translate"
          [clickableRows]="true"
          [rowActions]="assetRowActions()"
          (rowClick)="onSelectAsset($event)"
        >
          <p-button toolbar-actions severity="secondary" [label]="'fixedAssets.mergeAssets' | translate" icon="pi pi-plus" (onClick)="mergeAssetsDialogOpen.set(true)" />
          <p-button toolbar-actions [label]="'fixedAssets.newFixedAsset' | translate" icon="pi pi-plus" (onClick)="createAssetDialogOpen.set(true)" />
          <ng-template glCell="company" let-asset>
            <p-select
              [options]="activeCompanies()"
              optionLabel="code"
              optionValue="id"
              placeholder="--"
              [showClear]="true"
              [ngModel]="asset.companyId"
              (ngModelChange)="assignCompany(asset, $event)"
              [ngModelOptions]="{ standalone: true }"
              [ariaLabel]="'fixedAssets.companyOf' | translate: { code: asset.code }"
            />
          </ng-template>
          <ng-template glCell="nextCharge" let-asset>
            @if (asset.nextDepreciationAmount !== null) {
              {{ asset.nextDepreciationAmount | number: '1.2-2' }}
            } @else if (asset.status === 'Active') {
              <span class="fa-page__hint">{{ 'fixedAssets.byUse' | translate }}</span>
            } @else {
              —
            }
          </ng-template>
          <ng-template glCell="status" let-asset>
            <p-tag [severity]="asset.status === 'Active' ? 'success' : 'danger'" [value]="('fixedAssets.status.' + asset.status) | translate" />
          </ng-template>
        </gl-data-table>

        <p-dialog [header]="'fixedAssets.mergeAssets' | translate" [modal]="true" [(visible)]="mergeAssetsDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
          <p class="fa-page__subtitle">{{ 'fixedAssets.mergeHint' | translate }}</p>
          <form (ngSubmit)="mergeAssets()" class="fa-page__form">
            <pf-dynamic-form [definition]="mergeDefinition()" [form]="mergeForm" />
            <div class="fa-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="merging()" [disabled]="!mergeFormState.valid()" [label]="'fixedAssets.mergeAssets' | translate" severity="warn" />
            </div>
          </form>
        </p-dialog>

        @if (selectedAsset() !== null) {
          <gl-data-table
            [items]="depreciationEntries()"
            [columns]="depreciationColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'fixedAssets.depreciationLedgerHeader' | translate: { code: selectedAsset()!.code }"
          />

          @if (selectedAsset()!.status === 'Active') {
            <div class="billing-actions-row">
              <p-button [label]="'fixedAssets.sellAssetHeader' | translate: { code: selectedAsset()!.code }" icon="pi pi-plus" (onClick)="sellDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'fixedAssets.sellAssetHeader' | translate: { code: selectedAsset()!.code }" [modal]="true" [(visible)]="sellDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="fa-page__subtitle">{{ 'fixedAssets.sellHint' | translate: { nbv: (selectedAsset()!.netBookValue | number: '1.2-2') } }}</p>
              <form (ngSubmit)="sell()" class="fa-page__form">
                <pf-dynamic-form [definition]="sellDefinition()" [form]="sellForm" />
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="selling()" [disabled]="!sellFormState.valid()" [label]="'fixedAssets.sellAsset' | translate" severity="warn" />
                </div>
              </form>
            </p-dialog>
          }

          <gl-data-table
            [items]="impairments()"
            [columns]="impairmentColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'fixedAssets.impairmentLedgerHeader' | translate: { code: selectedAsset()!.code }"
          />

          @if (selectedAsset()!.status === 'Active') {
            <div class="billing-actions-row">
              <p-button [label]="'fixedAssets.recordImpairmentHeader' | translate: { code: selectedAsset()!.code }" icon="pi pi-plus" (onClick)="recordImpairmentDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'fixedAssets.recordImpairmentHeader' | translate: { code: selectedAsset()!.code }" [modal]="true" [(visible)]="recordImpairmentDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="fa-page__subtitle">{{ 'fixedAssets.impairmentHint' | translate: { nbv: (selectedAsset()!.netBookValue | number: '1.2-2') } }}</p>
              <form (ngSubmit)="recordImpairment()" class="fa-page__form">
                <pf-dynamic-form [definition]="impairmentDefinition()" [form]="impairmentForm" />
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="impairing()" [disabled]="!impairmentFormState.valid()" [label]="'fixedAssets.recordImpairment' | translate" severity="warn" />
                </div>
              </form>
            </p-dialog>
          }

          <p-card [header]="'fixedAssets.transferHeader' | translate: { code: selectedAsset()!.code }">
            <p class="fa-page__subtitle">{{ 'fixedAssets.transferHint' | translate }}</p>
            <div class="fa-page__row">
              <label class="fa-page__field">
                {{ 'fixedAssets.costCenter' | translate }}
                <p-select [options]="costCenterOptions()" optionLabel="label" optionValue="id" [showClear]="true" [placeholder]="'fixedAssets.unassigned' | translate" [ngModel]="selectedAsset()!.costCenterId" (ngModelChange)="transfer($event)" [ngModelOptions]="{ standalone: true }" [disabled]="selectedAsset()!.status !== 'Active'" />
              </label>
            </div>
          </p-card>

          <gl-data-table
            [items]="revaluations()"
            [columns]="revaluationColumns()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'fixedAssets.revaluationLedgerHeader' | translate: { code: selectedAsset()!.code }"
          />

          @if (selectedAsset()!.status === 'Active') {
            <div class="billing-actions-row">
              <p-button [label]="'fixedAssets.revalueAssetHeader' | translate: { code: selectedAsset()!.code }" icon="pi pi-plus" (onClick)="revalueAssetDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'fixedAssets.revalueAssetHeader' | translate: { code: selectedAsset()!.code }" [modal]="true" [(visible)]="revalueAssetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="fa-page__subtitle">{{ 'fixedAssets.revalueHint' | translate: { cost: (selectedAsset()!.acquisitionCost | number: '1.2-2') } }}</p>
              <form (ngSubmit)="revalueAsset()" class="fa-page__form">
                <pf-dynamic-form [definition]="revalueDefinition()" [form]="revalueForm" />
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="revaluing()" [disabled]="!revalueFormState.valid()" [label]="'fixedAssets.revalueAsset' | translate" severity="warn" />
                </div>
              </form>
            </p-dialog>
          }

          @if (selectedAsset()!.status === 'Active') {
            <div class="billing-actions-row">
              <p-button [label]="'fixedAssets.splitAssetHeader' | translate: { code: selectedAsset()!.code }" icon="pi pi-plus" (onClick)="splitAssetDialogOpen.set(true)" />
            </div>
            <p-dialog [header]="'fixedAssets.splitAssetHeader' | translate: { code: selectedAsset()!.code }" [modal]="true" [(visible)]="splitAssetDialogOpen" [style]="{ width: 'min(40rem, 95vw)' }">
              <p class="fa-page__subtitle">{{ 'fixedAssets.splitHint' | translate: { cost: (selectedAsset()!.acquisitionCost | number: '1.2-2') } }}</p>
              <form (ngSubmit)="splitAsset()" class="fa-page__form">
                <pf-dynamic-form [definition]="splitDefinition()" [form]="splitForm" />
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="splitting()" [disabled]="!splitFormState.valid()" [label]="'fixedAssets.splitAsset' | translate" severity="warn" />
                </div>
              </form>
            </p-dialog>
          }
        }
      </div>
          <p-dialog
        [header]="'fixedAssets.unitsDialogTitle' | translate"
        [modal]="true"
        [visible]="unitsTarget() !== null"
        (visibleChange)="!$event && closeUnits()"
        [style]="{ width: '28rem' }"
      >
        @if (unitsTarget(); as target) {
          <label class="fa-page__field">
            {{ 'fixedAssets.unitsQuestion' | translate: { name: target.name, expected: (target.totalExpectedUnits | number: '1.0-4') } }}
            <input pInputText type="number" min="0.0001" step="any" [value]="unitsValue()" (input)="unitsValue.set($any($event.target).value)" />
          </label>
          <div class="fa-page__form-actions">
            <p-button severity="secondary" [outlined]="true" [label]="'common.cancel' | translate" (onClick)="closeUnits()" />
            <p-button [label]="'fixedAssets.postDepreciation' | translate" [disabled]="!(+unitsValue() > 0)" (onClick)="confirmUnits()" />
          </div>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './fixed-asset-list.page.scss',
})
export class FixedAssetListPage {
  private readonly fixedAssetService = inject(FixedAssetService);
  private readonly companyService = inject(CompanyService);
  protected readonly createAssetDialogOpen = signal(false);
  protected readonly mergeAssetsDialogOpen = signal(false);
  protected readonly sellDialogOpen = signal(false);
  protected readonly recordImpairmentDialogOpen = signal(false);
  protected readonly revalueAssetDialogOpen = signal(false);
  protected readonly splitAssetDialogOpen = signal(false);
  protected readonly companies = signal<Company[]>([]);
  protected readonly activeCompanies = computed(() => this.companies().filter((c) => c.isActive));
  private readonly accountService = inject(AccountService);
  private readonly costCenterService = inject(CostCenterService);
  private readonly assetCategoryService = inject(AssetCategoryService);
  private readonly assetClassService = inject(AssetClassService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);

  protected readonly assets = signal<FixedAsset[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly costCenters = signal<CostCenter[]>([]);
  protected readonly costCenterOptions = computed(() => this.costCenters().map((c) => ({ id: c.id, label: `${c.code} -- ${c.name}` })));
  protected readonly assetCategories = signal<AssetCategory[]>([]);
  protected readonly assetClasses = signal<AssetClass[]>([]);
  private readonly selectedCreateCategoryId = signal<string | null>(null);
  protected readonly assetClassOptions = computed(() => {
    const categoryId = this.selectedCreateCategoryId();
    return categoryId ? this.assetClasses().filter((c) => c.assetCategoryId === categoryId) : this.assetClasses();
  });
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedAsset = signal<FixedAsset | null>(null);
  protected readonly depreciationEntries = signal<DepreciationEntry[]>([]);
  protected readonly impairments = signal<AssetImpairment[]>([]);
  protected readonly revaluations = signal<RevaluationEntry[]>([]);
  protected readonly loading = signal(false);
  protected readonly creating = signal(false);
  protected readonly selling = signal(false);
  protected readonly impairing = signal(false);
  protected readonly revaluing = signal(false);
  protected readonly splitting = signal(false);
  protected readonly merging = signal(false);
  protected readonly lossOnDisposalAccountId = signal<string | null>(null);
  protected readonly proceedsAccountId = signal<string | null>(null);
  protected readonly gainOrLossAccountId = signal<string | null>(null);
  protected readonly impairmentLossAccountId = signal<string | null>(null);
  protected readonly revaluationAccountId = signal<string | null>(null);

  protected readonly postingAccounts = computed(() => this.accounts().filter((a) => a.isPostingAccount));
  protected readonly activeAssets = computed(() => this.assets().filter((a) => a.status === 'Active'));

  protected readonly postingAccountOptions = computed<readonly FieldOption[]>(() => this.postingAccounts().map((a) => ({ id: a.id, label: this.accountLabel(a) })));
  protected readonly activeAssetOptions = computed<readonly FieldOption[]>(() => this.activeAssets().map((a) => ({ id: a.id, label: this.assetLabel(a) })));
  protected readonly assetCategoryOptions = computed<readonly FieldOption[]>(() => this.assetCategories().map((c) => ({ id: c.id, label: c.code })));
  protected readonly assetClassFieldOptions = computed<readonly FieldOption[]>(() => this.assetClassOptions().map((c) => ({ id: c.id, label: c.code })));
  protected readonly methodOptions = computed(() => {
    this.translate.currentLang();
    return DEPRECIATION_METHOD_OPTIONS.map((o) => ({ value: o.value, label: this.translate.instant(`fixedAssets.method.${o.value}`) as string }));
  });
  protected readonly methodFieldOptions = computed<readonly FieldOption[]>(() => this.methodOptions().map((o) => ({ id: o.value, label: o.label })));

  private static readonly SELL_FIELDS: readonly FieldDefinition[] = [
    { key: 'saleProceeds', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly sellForm = buildFormGroup({ id: 'fixed-asset-sell', fields: FixedAssetListPage.SELL_FIELDS });
  protected readonly sellFormState = trackFormInstanceState(this.sellForm);

  protected readonly sellDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'fixed-asset-sell',
      fields: [
        { ...FixedAssetListPage.SELL_FIELDS[0], label: this.translate.instant('fixedAssets.saleProceeds'), props: { min: 0, step: 0.01 } },
        { ...FixedAssetListPage.SELL_FIELDS[1], label: this.translate.instant('common.description') },
      ],
    };
  });

  private static readonly IMPAIRMENT_FIELDS: readonly FieldDefinition[] = [
    { key: 'impairmentAmount', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly impairmentForm = buildFormGroup({ id: 'fixed-asset-impairment', fields: FixedAssetListPage.IMPAIRMENT_FIELDS });
  protected readonly impairmentFormState = trackFormInstanceState(this.impairmentForm);

  protected readonly impairmentDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'fixed-asset-impairment',
      fields: [
        { ...FixedAssetListPage.IMPAIRMENT_FIELDS[0], label: this.translate.instant('fixedAssets.impairmentAmount'), props: { min: 0.01, step: 0.01 } },
        { ...FixedAssetListPage.IMPAIRMENT_FIELDS[1], label: this.translate.instant('common.description') },
      ],
    };
  });

  private static readonly REVALUE_FIELDS: readonly FieldDefinition[] = [
    { key: 'adjustmentAmount', fieldType: 'number', required: true },
    { key: 'description', fieldType: 'text' },
  ];

  protected readonly revalueForm = buildFormGroup({ id: 'fixed-asset-revalue', fields: FixedAssetListPage.REVALUE_FIELDS });
  protected readonly revalueFormState = trackFormInstanceState(this.revalueForm);

  protected readonly revalueDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'fixed-asset-revalue',
      fields: [
        { ...FixedAssetListPage.REVALUE_FIELDS[0], label: this.translate.instant('fixedAssets.adjustmentAmount'), props: { step: 0.01, placeholder: this.translate.instant('fixedAssets.adjustmentPlaceholder') } },
        { ...FixedAssetListPage.REVALUE_FIELDS[1], label: this.translate.instant('common.description') },
      ],
    };
  });

  private static readonly SPLIT_FIELDS: readonly FieldDefinition[] = [
    { key: 'codeA', fieldType: 'text', required: true },
    { key: 'nameA', fieldType: 'text', required: true },
    { key: 'costA', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'residualA', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'usefulLifeA', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'startDateA', fieldType: 'date', required: true },
    { key: 'codeB', fieldType: 'text', required: true },
    { key: 'nameB', fieldType: 'text', required: true },
    { key: 'costB', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'residualB', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'usefulLifeB', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'startDateB', fieldType: 'date', required: true },
  ];

  protected readonly splitForm = buildFormGroup({ id: 'fixed-asset-split', fields: FixedAssetListPage.SPLIT_FIELDS }, { residualA: 0, startDateA: today(), residualB: 0, startDateB: today() });
  protected readonly splitFormState = trackFormInstanceState(this.splitForm);

  protected readonly splitDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'fixed-asset-split',
      fields: [
        { ...FixedAssetListPage.SPLIT_FIELDS[0], label: this.translate.instant('fixedAssets.partCode', { part: 'A' }) },
        { ...FixedAssetListPage.SPLIT_FIELDS[1], label: this.translate.instant('fixedAssets.partName', { part: 'A' }) },
        { ...FixedAssetListPage.SPLIT_FIELDS[2], label: this.translate.instant('fixedAssets.partCost', { part: 'A' }), props: { min: 0.01, step: 0.01 } },
        { ...FixedAssetListPage.SPLIT_FIELDS[3], label: this.translate.instant('fixedAssets.partResidualValue', { part: 'A' }), props: { min: 0, step: 0.01 } },
        { ...FixedAssetListPage.SPLIT_FIELDS[4], label: this.translate.instant('fixedAssets.partUsefulLife', { part: 'A' }), props: { min: 1, step: 1 } },
        { ...FixedAssetListPage.SPLIT_FIELDS[5], label: this.translate.instant('fixedAssets.partDepreciationStartDate', { part: 'A' }) },
        { ...FixedAssetListPage.SPLIT_FIELDS[6], label: this.translate.instant('fixedAssets.partCode', { part: 'B' }) },
        { ...FixedAssetListPage.SPLIT_FIELDS[7], label: this.translate.instant('fixedAssets.partName', { part: 'B' }) },
        { ...FixedAssetListPage.SPLIT_FIELDS[8], label: this.translate.instant('fixedAssets.partCost', { part: 'B' }), props: { min: 0.01, step: 0.01 } },
        { ...FixedAssetListPage.SPLIT_FIELDS[9], label: this.translate.instant('fixedAssets.partResidualValue', { part: 'B' }), props: { min: 0, step: 0.01 } },
        { ...FixedAssetListPage.SPLIT_FIELDS[10], label: this.translate.instant('fixedAssets.partUsefulLife', { part: 'B' }), props: { min: 1, step: 1 } },
        { ...FixedAssetListPage.SPLIT_FIELDS[11], label: this.translate.instant('fixedAssets.partDepreciationStartDate', { part: 'B' }) },
      ],
    };
  });

  private static readonly MERGE_FIELDS: readonly FieldDefinition[] = [
    { key: 'sourceAId', fieldType: 'select', required: true },
    { key: 'sourceBId', fieldType: 'select', required: true },
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'acquisitionDate', fieldType: 'date', required: true },
    { key: 'residualValue', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'usefulLifeMonths', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'depreciationStartDate', fieldType: 'date', required: true },
  ];

  protected readonly mergeForm = buildFormGroup({ id: 'fixed-asset-merge', fields: FixedAssetListPage.MERGE_FIELDS }, { residualValue: 0, acquisitionDate: today(), depreciationStartDate: today() });
  protected readonly mergeFormState = trackFormInstanceState(this.mergeForm);

  protected readonly mergeDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'fixed-asset-merge',
      fields: [
        { ...FixedAssetListPage.MERGE_FIELDS[0], label: this.translate.instant('fixedAssets.sourceAssetA'), props: { options: this.activeAssetOptions(), placeholder: this.translate.instant('fixedAssets.selectAsset') } },
        { ...FixedAssetListPage.MERGE_FIELDS[1], label: this.translate.instant('fixedAssets.sourceAssetB'), props: { options: this.activeAssetOptions(), placeholder: this.translate.instant('fixedAssets.selectAsset') } },
        { ...FixedAssetListPage.MERGE_FIELDS[2], label: this.translate.instant('fixedAssets.mergedAssetCode') },
        { ...FixedAssetListPage.MERGE_FIELDS[3], label: this.translate.instant('fixedAssets.mergedAssetName') },
        { ...FixedAssetListPage.MERGE_FIELDS[4], label: this.translate.instant('fixedAssets.acquisitionDate') },
        { ...FixedAssetListPage.MERGE_FIELDS[5], label: this.translate.instant('fixedAssets.residualValue'), props: { min: 0, step: 0.01 } },
        { ...FixedAssetListPage.MERGE_FIELDS[6], label: this.translate.instant('fixedAssets.usefulLifeMonths'), props: { min: 1, step: 1 } },
        { ...FixedAssetListPage.MERGE_FIELDS[7], label: this.translate.instant('fixedAssets.depreciationStartDate') },
      ],
    };
  });

  private static readonly CREATE_BASE_FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'serialNumber', fieldType: 'text' },
    { key: 'assetCategoryId', fieldType: 'select' },
    { key: 'assetClassId', fieldType: 'select' },
    { key: 'assetAccountId', fieldType: 'select', required: true },
    { key: 'accumulatedDepreciationAccountId', fieldType: 'select', required: true },
    { key: 'depreciationExpenseAccountId', fieldType: 'select', required: true },
    { key: 'acquisitionDate', fieldType: 'date', required: true },
    { key: 'acquisitionCost', fieldType: 'number', required: true, validators: [Validators.min(0.01)] },
    { key: 'residualValue', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'usefulLifeMonths', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'depreciationMethod', fieldType: 'select', required: true },
    { key: 'depreciationStartDate', fieldType: 'date', required: true },
  ];
  private static readonly TOTAL_EXPECTED_UNITS_FIELD: FieldDefinition = { key: 'totalExpectedUnits', fieldType: 'number' };

  protected readonly createForm = buildFormGroup(
    { id: 'fixed-asset-create', fields: [...FixedAssetListPage.CREATE_BASE_FIELDS, FixedAssetListPage.TOTAL_EXPECTED_UNITS_FIELD] },
    { depreciationMethod: 'StraightLine' as DepreciationMethod, acquisitionDate: today(), depreciationStartDate: today() },
  );
  protected readonly createFormState = trackFormInstanceState(this.createForm);

  /** Mirrors the form control since FormControl.value isn't itself a signal -- the engine's own pattern for value-dependent rendering. */
  protected readonly createDepreciationMethod = signal<DepreciationMethod>('StraightLine');

  protected readonly createDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fields: FieldDefinition[] = [
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'FA1' } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[1], label: this.translate.instant('common.name') },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[2], label: this.translate.instant('fixedAssets.serialNumber') },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[3], label: this.translate.instant('fixedAssets.assetCategory'), props: { options: this.assetCategoryOptions(), showClear: true, placeholder: this.translate.instant('fixedAssets.none') } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[4], label: this.translate.instant('fixedAssets.assetClass'), props: { options: this.assetClassFieldOptions(), showClear: true, placeholder: this.translate.instant('fixedAssets.none') } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[5], label: this.translate.instant('fixedAssets.assetAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('fixedAssets.selectAccount') } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[6], label: this.translate.instant('fixedAssets.accumulatedDepreciationAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('fixedAssets.selectAccount') } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[7], label: this.translate.instant('fixedAssets.depreciationExpenseAccount'), props: { options: this.postingAccountOptions(), placeholder: this.translate.instant('fixedAssets.selectAccount') } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[8], label: this.translate.instant('fixedAssets.acquisitionDate') },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[9], label: this.translate.instant('fixedAssets.acquisitionCost'), props: { min: 0.01, step: 0.01 } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[10], label: this.translate.instant('fixedAssets.residualValue'), props: { min: 0, step: 0.01 } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[11], label: this.translate.instant('fixedAssets.usefulLifeMonths'), props: { min: 1, step: 1 } },
      { ...FixedAssetListPage.CREATE_BASE_FIELDS[12], label: this.translate.instant('fixedAssets.depreciationMethod'), props: { options: this.methodFieldOptions() } },
    ];

    if (this.createDepreciationMethod() === 'UnitsOfProduction') {
      fields.push({
        ...FixedAssetListPage.TOTAL_EXPECTED_UNITS_FIELD,
        required: true,
        label: this.translate.instant('fixedAssets.expectedTotalUnits'),
        props: { min: 0.0001, step: 0.0001 },
      });
    }

    fields.push({ ...FixedAssetListPage.CREATE_BASE_FIELDS[13], label: this.translate.instant('fixedAssets.depreciationStartDate') });

    return { id: 'fixed-asset-create', fields };
  });

  protected readonly unitsTarget = signal<FixedAsset | null>(null);
  protected readonly unitsValue = signal('');

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
    this.createForm.controls['depreciationMethod'].valueChanges.subscribe((method) => {
      this.createDepreciationMethod.set(method as DepreciationMethod);
      this.syncTotalExpectedUnitsRequirement(method as DepreciationMethod);
    });
    this.syncTotalExpectedUnitsRequirement(this.createForm.controls['depreciationMethod'].value as DepreciationMethod);
    this.createForm.controls['assetCategoryId'].valueChanges.subscribe(() => this.onAssetCategoryChanged());
    this.loadAssets();
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
    this.costCenterService.list().subscribe((costCenters) => this.costCenters.set(costCenters));
    this.assetCategoryService.list(false).subscribe((categories) => this.assetCategories.set(categories));
    this.assetClassService.list(false).subscribe((classes) => this.assetClasses.set(classes));
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  /** Keeps totalExpectedUnits's required validator from sticking once it's excluded from the definition: a disabled control is excluded from the parent FormGroup's validity regardless of rendering. */
  private syncTotalExpectedUnitsRequirement(method: DepreciationMethod): void {
    const control = this.createForm.controls['totalExpectedUnits'];

    if (method === 'UnitsOfProduction') {
      control.enable();
    } else {
      control.disable();
      control.setValue(null);
    }
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  /** A class from a different category than the one just picked would be silently wrong -- clear it. */
  protected onAssetCategoryChanged(): void {
    const categoryId = this.createForm.controls['assetCategoryId'].value;
    this.selectedCreateCategoryId.set(categoryId);

    const currentClassId = this.createForm.controls['assetClassId'].value;
    const currentClass = currentClassId ? this.assetClasses().find((c) => c.id === currentClassId) : null;

    if (currentClass && currentClass.assetCategoryId !== categoryId) {
      this.createForm.controls['assetClassId'].setValue(null);
    }
  }

  protected assetLabel(asset: FixedAsset | undefined): string {
    return asset ? `${asset.code} -- ${asset.name} (${asset.acquisitionCost.toFixed(2)})` : '';
  }

  protected readonly assetColumns = computed<DataTableColumn<FixedAsset>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'costCenter', header: this.translate.instant('fixedAssets.costCenter'), cell: (row) => row.costCenterCode || '—' },
      { key: 'company', header: this.translate.instant('fixedAssets.company'), exportable: false },
      { key: 'cost', header: this.translate.instant('fixedAssets.cost'), cell: (row) => row.acquisitionCost.toFixed(2) },
      { key: 'method', header: this.translate.instant('fixedAssets.methodColumn'), cell: (row) => this.translate.instant('fixedAssets.method.' + row.depreciationMethod) },
      { key: 'nextCharge', header: this.translate.instant('fixedAssets.nextCharge'), exportable: false },
      { key: 'accumDep', header: this.translate.instant('fixedAssets.accumDep'), cell: (row) => row.accumulatedDepreciation.toFixed(2) },
      { key: 'accumImpair', header: this.translate.instant('fixedAssets.accumImpair'), cell: (row) => row.accumulatedImpairment.toFixed(2) },
      { key: 'netBookValue', header: this.translate.instant('fixedAssets.netBookValue'), cell: (row) => row.netBookValue.toFixed(2) },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly assetRowActions = computed<DataTableRowAction<FixedAsset>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-calculator',
        label: this.translate.instant('fixedAssets.runDepreciation'),
        visible: (row) => row.status === 'Active',
        onClick: (row) => this.runDepreciation(row),
      },
      {
        icon: 'pi pi-trash',
        label: this.translate.instant('fixedAssets.dispose'),
        severity: 'danger',
        visible: (row) => row.status === 'Active',
        onClick: (row) => this.dispose(row),
      },
    ];
  });

  protected readonly depreciationColumns = computed<DataTableColumn<DepreciationEntry>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'periodEnding', header: this.translate.instant('fixedAssets.periodEnding'), alwaysVisible: true, cell: (row) => row.periodEndDate },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => row.amount.toFixed(2) },
    ];
  });

  protected readonly impairmentColumns = computed<DataTableColumn<AssetImpairment>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'date', header: this.translate.instant('common.date'), alwaysVisible: true, cell: (row) => row.impairmentDate },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => row.amount.toFixed(2) },
    ];
  });

  protected readonly revaluationColumns = computed<DataTableColumn<RevaluationEntry>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'date', header: this.translate.instant('common.date'), alwaysVisible: true, cell: (row) => row.revaluationDate },
      { key: 'amount', header: this.translate.instant('common.amount'), cell: (row) => row.amount.toFixed(2) },
    ];
  });

  protected onSelectAsset(asset: FixedAsset): void {
    this.selectedAsset.set(asset);
    this.fixedAssetService.listDepreciationEntries(asset.id).subscribe((entries) => this.depreciationEntries.set(entries));
    this.fixedAssetService.listImpairments(asset.id).subscribe((entries) => this.impairments.set(entries));
    this.fixedAssetService.listRevaluations(asset.id).subscribe((entries) => this.revaluations.set(entries));
  }

  protected createAsset(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (
      value.assetAccountId === null ||
      value.accumulatedDepreciationAccountId === null ||
      value.depreciationExpenseAccountId === null ||
      value.acquisitionCost === null ||
      value.residualValue === null ||
      value.usefulLifeMonths === null
    ) {
      return;
    }

    this.creating.set(true);

    this.fixedAssetService
      .create(
        {
          code: value.code,
          name: value.name,
          serialNumber: value.serialNumber || null,
          assetAccountId: value.assetAccountId,
          accumulatedDepreciationAccountId: value.accumulatedDepreciationAccountId,
          depreciationExpenseAccountId: value.depreciationExpenseAccountId,
          acquisitionDate: value.acquisitionDate,
          acquisitionCost: value.acquisitionCost,
          residualValue: value.residualValue,
          usefulLifeMonths: value.usefulLifeMonths,
          depreciationStartDate: value.depreciationStartDate,
          depreciationMethod: value.depreciationMethod,
          totalExpectedUnits: value.depreciationMethod === 'UnitsOfProduction' ? value.totalExpectedUnits : null,
          assetCategoryId: value.assetCategoryId,
          assetClassId: value.assetClassId,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.createAssetDialogOpen.set(false);
          this.toastService.success(this.translate.instant('fixedAssets.created'));
          this.createForm.reset({
            code: '',
            name: '',
            serialNumber: '',
            assetCategoryId: null,
            assetClassId: null,
            assetAccountId: null,
            accumulatedDepreciationAccountId: null,
            depreciationExpenseAccountId: null,
            acquisitionDate: today(),
            acquisitionCost: null,
            residualValue: null,
            usefulLifeMonths: null,
            depreciationMethod: 'StraightLine',
            totalExpectedUnits: null,
            depreciationStartDate: today(),
          });
          this.selectedCreateCategoryId.set(null);
          this.creating.set(false);
          this.loadAssets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected closeUnits(): void {
    this.unitsTarget.set(null);
  }

  protected confirmUnits(): void {
    const target = this.unitsTarget();
    const units = Number(this.unitsValue());

    if (!target || !(units > 0)) {
      return;
    }

    this.postDepreciation(target, units);
  }

  protected runDepreciation(asset: FixedAsset): void {
    // A units-of-production asset is charged by how much it was used, so ask for that first.
    if (asset.depreciationMethod === 'UnitsOfProduction') {
      this.unitsValue.set('');
      this.unitsTarget.set(asset);
      return;
    }

    this.postDepreciation(asset, null);
  }

  private postDepreciation(asset: FixedAsset, unitsProduced: number | null): void {
    const fiscalPeriodId = this.fiscalPeriods()[0]?.id;

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('fixedAssets.noFiscalPeriod'));
      return;
    }

    this.fixedAssetService.runDepreciation(asset.id, { fiscalPeriodId, periodEndDate: today(), unitsProduced }, crypto.randomUUID()).subscribe({
      next: () => {
        this.closeUnits();
        this.toastService.success(this.translate.instant('fixedAssets.depreciationPosted'));
        this.loadAssets();
        if (this.selectedAsset()?.id === asset.id) {
          this.fixedAssetService.listDepreciationEntries(asset.id).subscribe((entries) => this.depreciationEntries.set(entries));
        }
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.depreciationFailed')),
    });
  }

  protected async dispose(asset: FixedAsset): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('fixedAssets.disposeTitle'),
      message: this.translate.instant('fixedAssets.disposeMessage', { code: asset.code, name: asset.name }),
      confirmLabel: this.translate.instant('fixedAssets.disposeConfirm'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id;
    const lossOnDisposalAccountId = this.lossOnDisposalAccountId();

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('fixedAssets.noFiscalPeriod'));
      return;
    }

    if (!lossOnDisposalAccountId) {
      this.toastService.error(this.translate.instant('fixedAssets.selectLossOnDisposalFirst'));
      return;
    }

    this.fixedAssetService
      .dispose(asset.id, { fiscalPeriodId, disposalDate: today(), lossOnDisposalAccountId, description: null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('fixedAssets.disposed'));
          this.loadAssets();
        },
        error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.disposeFailed')),
      });
  }

  protected sell(): void {
    const asset = this.selectedAsset();

    if (this.sellForm.invalid || asset === null) {
      return;
    }

    const value = this.sellForm.getRawValue();
    const saleProceeds = value.saleProceeds;

    if (saleProceeds === null) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id;
    const proceedsAccountId = this.proceedsAccountId();
    const gainOrLossAccountId = this.gainOrLossAccountId();

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('fixedAssets.noFiscalPeriod'));
      return;
    }

    if (!proceedsAccountId || !gainOrLossAccountId) {
      this.toastService.error(this.translate.instant('fixedAssets.selectProceedsFirst'));
      return;
    }

    this.selling.set(true);

    this.fixedAssetService
      .sell(
        asset.id,
        { fiscalPeriodId, disposalDate: today(), saleProceeds, proceedsAccountId, gainOrLossAccountId, description: value.description || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.sellDialogOpen.set(false);
          this.toastService.success(this.translate.instant('fixedAssets.sold'));
          this.sellForm.reset({ saleProceeds: null, description: '' });
          this.selling.set(false);
          this.loadAssets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.sellFailed'));
          this.selling.set(false);
        },
      });
  }

  protected recordImpairment(): void {
    const asset = this.selectedAsset();

    if (this.impairmentForm.invalid || asset === null) {
      return;
    }

    const value = this.impairmentForm.getRawValue();
    const impairmentAmount = value.impairmentAmount;

    if (impairmentAmount === null) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id;
    const impairmentLossAccountId = this.impairmentLossAccountId();

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('fixedAssets.noFiscalPeriod'));
      return;
    }

    if (!impairmentLossAccountId) {
      this.toastService.error(this.translate.instant('fixedAssets.selectImpairmentLossFirst'));
      return;
    }

    this.impairing.set(true);

    this.fixedAssetService
      .recordImpairment(
        asset.id,
        { fiscalPeriodId, impairmentDate: today(), impairmentAmount, impairmentLossAccountId, description: value.description || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.recordImpairmentDialogOpen.set(false);
          this.toastService.success(this.translate.instant('fixedAssets.impairmentRecorded'));
          this.impairmentForm.reset({ impairmentAmount: null, description: '' });
          this.impairing.set(false);
          this.loadAssets();
          this.fixedAssetService.listImpairments(asset.id).subscribe((entries) => this.impairments.set(entries));
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.impairmentFailed'));
          this.impairing.set(false);
        },
      });
  }

  protected revalueAsset(): void {
    const asset = this.selectedAsset();

    if (this.revalueForm.invalid || asset === null) {
      return;
    }

    const value = this.revalueForm.getRawValue();
    const adjustmentAmount = value.adjustmentAmount;

    if (adjustmentAmount === null) {
      return;
    }

    const fiscalPeriodId = this.fiscalPeriods()[0]?.id;
    const revaluationAccountId = this.revaluationAccountId();

    if (!fiscalPeriodId) {
      this.toastService.error(this.translate.instant('fixedAssets.noFiscalPeriod'));
      return;
    }

    if (!revaluationAccountId) {
      this.toastService.error(this.translate.instant('fixedAssets.selectRevaluationFirst'));
      return;
    }

    this.revaluing.set(true);

    this.fixedAssetService
      .revalue(
        asset.id,
        { fiscalPeriodId, revaluationDate: today(), adjustmentAmount, revaluationAccountId, description: value.description || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.revalueAssetDialogOpen.set(false);
          this.toastService.success(this.translate.instant('fixedAssets.revalued'));
          this.revalueForm.reset({ adjustmentAmount: null, description: '' });
          this.revaluing.set(false);
          this.fixedAssetService.list().subscribe((assets) => {
            this.assets.set(assets);
            const refreshed = assets.find((a) => a.id === asset.id);
            if (refreshed) {
              this.selectedAsset.set(refreshed);
            }
          });
          this.fixedAssetService.listRevaluations(asset.id).subscribe((entries) => this.revaluations.set(entries));
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.revalueFailed'));
          this.revaluing.set(false);
        },
      });
  }

  protected splitAsset(): void {
    const asset = this.selectedAsset();

    if (this.splitForm.invalid || asset === null) {
      return;
    }

    const value = this.splitForm.getRawValue();

    if (value.costA === null || value.residualA === null || value.usefulLifeA === null || value.costB === null || value.residualB === null || value.usefulLifeB === null) {
      return;
    }

    this.splitting.set(true);

    this.fixedAssetService
      .split(
        asset.id,
        {
          parts: [
            {
              code: value.codeA,
              name: value.nameA,
              serialNumber: null,
              acquisitionCost: value.costA,
              residualValue: value.residualA,
              usefulLifeMonths: value.usefulLifeA,
              depreciationStartDate: value.startDateA,
            },
            {
              code: value.codeB,
              name: value.nameB,
              serialNumber: null,
              acquisitionCost: value.costB,
              residualValue: value.residualB,
              usefulLifeMonths: value.usefulLifeB,
              depreciationStartDate: value.startDateB,
            },
          ],
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.splitAssetDialogOpen.set(false);
          this.toastService.success(this.translate.instant('fixedAssets.splitDone'));
          this.splitForm.reset({
            codeA: '',
            nameA: '',
            costA: null,
            residualA: 0,
            usefulLifeA: null,
            startDateA: today(),
            codeB: '',
            nameB: '',
            costB: null,
            residualB: 0,
            usefulLifeB: null,
            startDateB: today(),
          });
          this.splitting.set(false);
          this.loadAssets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.splitFailed'));
          this.splitting.set(false);
        },
      });
  }

  protected mergeAssets(): void {
    if (this.mergeForm.invalid) {
      return;
    }

    const value = this.mergeForm.getRawValue();

    if (value.sourceAId === null || value.sourceBId === null || value.residualValue === null || value.usefulLifeMonths === null) {
      return;
    }

    if (value.sourceAId === value.sourceBId) {
      this.toastService.error(this.translate.instant('fixedAssets.selectTwoDifferent'));
      return;
    }

    this.merging.set(true);

    this.fixedAssetService
      .merge(
        {
          sourceFixedAssetIds: [value.sourceAId, value.sourceBId],
          code: value.code,
          name: value.name,
          serialNumber: null,
          acquisitionDate: value.acquisitionDate,
          residualValue: value.residualValue,
          usefulLifeMonths: value.usefulLifeMonths,
          depreciationStartDate: value.depreciationStartDate,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.mergeAssetsDialogOpen.set(false);
          this.toastService.success(this.translate.instant('fixedAssets.merged'));
          this.mergeForm.reset({
            sourceAId: null,
            sourceBId: null,
            code: '',
            name: '',
            acquisitionDate: today(),
            residualValue: 0,
            usefulLifeMonths: null,
            depreciationStartDate: today(),
          });
          this.merging.set(false);
          this.loadAssets();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.mergeFailed'));
          this.merging.set(false);
        },
      });
  }

  protected transfer(costCenterId: string | null): void {
    const asset = this.selectedAsset();

    if (asset === null) {
      return;
    }

    this.fixedAssetService.transfer(asset.id, { costCenterId }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(costCenterId ? 'fixedAssets.transferred' : 'fixedAssets.costCenterCleared'));
        this.loadAssets();
        this.selectedAsset.update((current) => (current === null ? null : { ...current, costCenterId }));
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.transferFailed')),
    });
  }

  /** Later postings carry the new company; what is already posted keeps its own. */
  protected assignCompany(item: FixedAsset, companyId: string | null): void {
    this.companyService.assign('fixed-assets', item.id, companyId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(companyId ? 'fixedAssets.companyAssigned' : 'fixedAssets.companyCleared'));
        this.loadAssets();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? this.translate.instant('fixedAssets.companyAssignFailed')),
    });
  }

  private loadAssets(): void {
    this.loading.set(true);

    this.fixedAssetService.list().subscribe({
      next: (assets) => {
        this.assets.set(assets);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('fixedAssets.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
