import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import {
  AppShellLayoutComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent, ToastService, localDateKey,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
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
    FormsModule,
    ReactiveFormsModule,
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
          <form [formGroup]="createForm" (ngSubmit)="createAsset()" class="fa-page__form">
            <div class="fa-page__row">
              <label class="fa-page__field">
                {{ 'common.code' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="FA1" />
              </label>
              <label class="fa-page__field">
                {{ 'common.name' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.serialNumber' | translate }}
                <input pInputText formControlName="serialNumber" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.assetCategory' | translate }}
                <p-select formControlName="assetCategoryId" [options]="assetCategories()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.none' | translate" [showClear]="true" (onChange)="onAssetCategoryChanged()" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.assetClass' | translate }}
                <p-select formControlName="assetClassId" [options]="assetClassOptions()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.none' | translate" [showClear]="true" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.assetAccount' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <p-select formControlName="assetAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.accumulatedDepreciationAccount' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <p-select formControlName="accumulatedDepreciationAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.depreciationExpenseAccount' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <p-select formControlName="depreciationExpenseAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAccount' | translate">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.acquisitionDate' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="acquisitionDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.acquisitionCost' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0.01" step="0.01" formControlName="acquisitionCost" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.residualValue' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" step="0.01" formControlName="residualValue" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.usefulLifeMonths' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="1" step="1" formControlName="usefulLifeMonths" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.depreciationMethod' | translate }}
                <p-select formControlName="depreciationMethod" [options]="methodOptions()" optionLabel="label" optionValue="value" />
              </label>
              @if (createForm.controls.depreciationMethod.value === 'UnitsOfProduction') {
                <label class="fa-page__field">
                  {{ 'fixedAssets.expectedTotalUnits' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                  <input pInputText type="number" min="0.0001" step="any" formControlName="totalExpectedUnits" />
                  <span class="fa-page__hint">{{ 'fixedAssets.expectedUnitsHint' | translate }}</span>
                </label>
              }
              <label class="fa-page__field">
                {{ 'fixedAssets.depreciationStartDate' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="depreciationStartDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <div class="fa-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" [label]="'fixedAssets.createAsset' | translate" />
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
          <form [formGroup]="mergeForm" (ngSubmit)="mergeAssets()" class="fa-page__form">
            <div class="fa-page__row">
              <label class="fa-page__field">
                {{ 'fixedAssets.sourceAssetA' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <p-select formControlName="sourceAId" [options]="activeAssets()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAsset' | translate">
                  <ng-template #selectedItem let-selected>{{ assetLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ assetLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.sourceAssetB' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <p-select formControlName="sourceBId" [options]="activeAssets()" optionLabel="code" optionValue="id" [placeholder]="'fixedAssets.selectAsset' | translate">
                  <ng-template #selectedItem let-selected>{{ assetLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ assetLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="fa-page__row">
              <label class="fa-page__field">
                {{ 'fixedAssets.mergedAssetCode' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.mergedAssetName' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.acquisitionDate' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="acquisitionDate" placeholder="YYYY-MM-DD" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.residualValue' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" step="0.01" formControlName="residualValue" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.usefulLifeMonths' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="1" step="1" formControlName="usefulLifeMonths" />
              </label>
              <label class="fa-page__field">
                {{ 'fixedAssets.depreciationStartDate' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="depreciationStartDate" placeholder="YYYY-MM-DD" />
              </label>
            </div>
            <div class="fa-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="merging()" [disabled]="mergeForm.invalid" [label]="'fixedAssets.mergeAssets' | translate" severity="warn" />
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
              <form [formGroup]="sellForm" (ngSubmit)="sell()" class="fa-page__form">
                <div class="fa-page__row">
                  <label class="fa-page__field">
                    {{ 'fixedAssets.saleProceeds' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0" step="0.01" formControlName="saleProceeds" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'common.description' | translate }}
                    <input pInputText formControlName="description" />
                  </label>
                </div>
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="selling()" [disabled]="sellForm.invalid" [label]="'fixedAssets.sellAsset' | translate" severity="warn" />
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
              <form [formGroup]="impairmentForm" (ngSubmit)="recordImpairment()" class="fa-page__form">
                <div class="fa-page__row">
                  <label class="fa-page__field">
                    {{ 'fixedAssets.impairmentAmount' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="impairmentAmount" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'common.description' | translate }}
                    <input pInputText formControlName="description" />
                  </label>
                </div>
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="impairing()" [disabled]="impairmentForm.invalid" [label]="'fixedAssets.recordImpairment' | translate" severity="warn" />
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
              <form [formGroup]="revalueForm" (ngSubmit)="revalueAsset()" class="fa-page__form">
                <div class="fa-page__row">
                  <label class="fa-page__field">
                    {{ 'fixedAssets.adjustmentAmount' | translate }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" step="0.01" formControlName="adjustmentAmount" [placeholder]="'fixedAssets.adjustmentPlaceholder' | translate" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'common.description' | translate }}
                    <input pInputText formControlName="description" />
                  </label>
                </div>
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="revaluing()" [disabled]="revalueForm.invalid" [label]="'fixedAssets.revalueAsset' | translate" severity="warn" />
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
              <form [formGroup]="splitForm" (ngSubmit)="splitAsset()" class="fa-page__form">
                <div class="fa-page__row">
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partCode' | translate: { part: 'A' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="codeA" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partName' | translate: { part: 'A' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="nameA" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partCost' | translate: { part: 'A' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="costA" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partResidualValue' | translate: { part: 'A' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0" step="0.01" formControlName="residualA" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partUsefulLife' | translate: { part: 'A' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="1" step="1" formControlName="usefulLifeA" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partDepreciationStartDate' | translate: { part: 'A' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="startDateA" placeholder="YYYY-MM-DD" />
                  </label>
                </div>
                <div class="fa-page__row">
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partCode' | translate: { part: 'B' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="codeB" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partName' | translate: { part: 'B' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="nameB" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partCost' | translate: { part: 'B' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0.01" step="0.01" formControlName="costB" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partResidualValue' | translate: { part: 'B' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="0" step="0.01" formControlName="residualB" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partUsefulLife' | translate: { part: 'B' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText type="number" min="1" step="1" formControlName="usefulLifeB" />
                  </label>
                  <label class="fa-page__field">
                    {{ 'fixedAssets.partDepreciationStartDate' | translate: { part: 'B' } }} <span class="fa-page__required" aria-hidden="true">*</span>
                    <input pInputText formControlName="startDateB" placeholder="YYYY-MM-DD" />
                  </label>
                </div>
                <div class="fa-page__form-actions">
                  <span></span>
                  <p-button type="submit" [loading]="splitting()" [disabled]="splitForm.invalid" [label]="'fixedAssets.splitAsset' | translate" severity="warn" />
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
  private readonly formBuilder = inject(FormBuilder);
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

  protected readonly sellForm = this.formBuilder.nonNullable.group({
    saleProceeds: [null as number | null, [Validators.required, Validators.min(0)]],
    description: [''],
  });

  protected readonly impairmentForm = this.formBuilder.nonNullable.group({
    impairmentAmount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    description: [''],
  });

  protected readonly revalueForm = this.formBuilder.nonNullable.group({
    adjustmentAmount: [null as number | null, [Validators.required]],
    description: [''],
  });

  protected readonly splitForm = this.formBuilder.nonNullable.group({
    codeA: ['', Validators.required],
    nameA: ['', Validators.required],
    costA: [null as number | null, [Validators.required, Validators.min(0.01)]],
    residualA: [0 as number | null, [Validators.required, Validators.min(0)]],
    usefulLifeA: [null as number | null, [Validators.required, Validators.min(1)]],
    startDateA: [today(), Validators.required],
    codeB: ['', Validators.required],
    nameB: ['', Validators.required],
    costB: [null as number | null, [Validators.required, Validators.min(0.01)]],
    residualB: [0 as number | null, [Validators.required, Validators.min(0)]],
    usefulLifeB: [null as number | null, [Validators.required, Validators.min(1)]],
    startDateB: [today(), Validators.required],
  });

  protected readonly mergeForm = this.formBuilder.nonNullable.group({
    sourceAId: [null as string | null, Validators.required],
    sourceBId: [null as string | null, Validators.required],
    code: ['', Validators.required],
    name: ['', Validators.required],
    acquisitionDate: [today(), Validators.required],
    residualValue: [0 as number | null, [Validators.required, Validators.min(0)]],
    usefulLifeMonths: [null as number | null, [Validators.required, Validators.min(1)]],
    depreciationStartDate: [today(), Validators.required],
  });

  protected readonly createForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    serialNumber: [''],
    assetCategoryId: [null as string | null],
    assetClassId: [null as string | null],
    assetAccountId: [null as string | null, Validators.required],
    accumulatedDepreciationAccountId: [null as string | null, Validators.required],
    depreciationExpenseAccountId: [null as string | null, Validators.required],
    acquisitionDate: [today(), Validators.required],
    acquisitionCost: [null as number | null, [Validators.required, Validators.min(0.01)]],
    residualValue: [null as number | null, [Validators.required, Validators.min(0)]],
    usefulLifeMonths: [null as number | null, [Validators.required, Validators.min(1)]],
    depreciationMethod: ['StraightLine' as DepreciationMethod, Validators.required],
    totalExpectedUnits: [null as number | null],
    depreciationStartDate: [today(), Validators.required],
  });

  protected readonly methodOptions = computed(() => {
    this.translate.currentLang();
    return DEPRECIATION_METHOD_OPTIONS.map((o) => ({ value: o.value, label: this.translate.instant(`fixedAssets.method.${o.value}`) as string }));
  });
  protected readonly unitsTarget = signal<FixedAsset | null>(null);
  protected readonly unitsValue = signal('');

  constructor() {
    this.companyService.list(true).subscribe((companies) => this.companies.set(companies));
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

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  /** A class from a different category than the one just picked would be silently wrong -- clear it. */
  protected onAssetCategoryChanged(): void {
    const categoryId = this.createForm.controls.assetCategoryId.value;
    this.selectedCreateCategoryId.set(categoryId);

    const currentClassId = this.createForm.controls.assetClassId.value;
    const currentClass = currentClassId ? this.assetClasses().find((c) => c.id === currentClassId) : null;

    if (currentClass && currentClass.assetCategoryId !== categoryId) {
      this.createForm.controls.assetClassId.setValue(null);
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
