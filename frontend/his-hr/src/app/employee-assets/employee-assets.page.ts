import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { ASSET_CONDITIONS, ASSET_STATUSES, ASSET_TYPES, EmployeeAsset } from './employee-asset.models';
import { EmployeeAssetService } from './employee-asset.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-employee-assets-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'employeeAssets.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'employeeAssets.form.issueAsset' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="issue()" class="master-data-page__form">
              <label class="master-data-page__field">
                {{ 'employeeAssets.form.employee' | translate }} <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">{{ 'employeeAssets.form.selectEmployeePlaceholder' | translate }}</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                {{ 'employeeAssets.form.assetType' | translate }}
                <select class="master-data-page__select" formControlName="assetType">
                  @for (t of assetTypeOptions(); track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>

              <gl-input
                [label]="'employeeAssets.form.assetName' | translate"
                formControlName="assetName"
                [placeholder]="'employeeAssets.form.optionalPlaceholder' | translate"
              />
              <gl-input
                [label]="'employeeAssets.form.serialNumber' | translate"
                formControlName="serialNumber"
                [placeholder]="'employeeAssets.form.optionalPlaceholder' | translate"
              />
              <gl-input
                type="date"
                [label]="'employeeAssets.form.issueDate' | translate"
                formControlName="issueDate"
                [required]="true"
                placeholder="YYYY-MM-DD"
              />

              <label class="master-data-page__field">
                {{ 'employeeAssets.form.condition' | translate }}
                <select class="master-data-page__select" formControlName="condition">
                  @for (c of conditionOptions(); track c.value) {
                    <option [ngValue]="c.value">{{ c.label }}</option>
                  }
                </select>
              </label>

              <gl-input
                [label]="'employeeAssets.form.returnDueDate' | translate"
                formControlName="returnDueDate"
                [placeholder]="'employeeAssets.form.returnDueDatePlaceholder' | translate"
              />
              <gl-input
                [label]="'employeeAssets.form.notes' | translate"
                formControlName="notes"
                [placeholder]="'employeeAssets.form.optionalPlaceholder' | translate"
              />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="issuing()" [disabled]="form.invalid" (pressed)="issue()">
                  {{ 'employeeAssets.form.issueAsset' | translate }}
                </gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'employeeAssets.list.assetsTitle' | translate }}</h2>

            <div class="master-data-page__row" style="display:flex; gap: var(--gl-space-4); flex-wrap: wrap;">
              <label class="master-data-page__field">
                {{ 'common.type' | translate }}
                <select class="master-data-page__select" [ngModel]="filterAssetType()" (ngModelChange)="onFilterTypeChange($event)">
                  <option [ngValue]="null">{{ 'employeeAssets.list.allTypes' | translate }}</option>
                  @for (t of assetTypeOptions(); track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                {{ 'common.status' | translate }}
                <select class="master-data-page__select" [ngModel]="filterStatus()" (ngModelChange)="onFilterStatusChange($event)">
                  <option [ngValue]="null">{{ 'employeeAssets.list.allStatuses' | translate }}</option>
                  @for (s of statusOptions(); track s.value) {
                    <option [ngValue]="s.value">{{ s.label }}</option>
                  }
                </select>
              </label>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">{{ 'employeeAssets.list.loading' | translate }}</p>
            } @else if (assets().length === 0) {
              <p class="master-data-page__empty">{{ 'employeeAssets.list.noResults' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'employeeAssets.list.columnEmployee' | translate }}</th>
                      <th>{{ 'common.type' | translate }}</th>
                      <th>{{ 'employeeAssets.list.columnAsset' | translate }}</th>
                      <th>{{ 'employeeAssets.list.columnSerial' | translate }}</th>
                      <th>{{ 'employeeAssets.list.columnIssued' | translate }}</th>
                      <th>{{ 'employeeAssets.list.columnCondition' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (a of assets(); track a.id) {
                      <tr>
                        <td>{{ a.employeeNumber }} — {{ a.employeeName }}</td>
                        <td>{{ assetTypeLabel(a.assetType) }}</td>
                        <td>{{ a.assetName ?? '—' }}</td>
                        <td>{{ a.serialNumber ?? '—' }}</td>
                        <td>{{ a.issueDate }}</td>
                        <td>{{ conditionLabel(a.condition) }}</td>
                        <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(a.status)">{{ assetStatusLabel(a.status) }}</span></td>
                        <td class="master-data-page__actions-col">
                          @if (a.status === 'Issued') {
                            <gl-button variant="ghost" (pressed)="startReturn(a)">{{ 'employeeAssets.list.recordReturn' | translate }}</gl-button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }

            @if (returningAsset(); as r) {
              <div class="master-data-page__form">
                <div class="master-data-page__card-title">
                  {{ 'employeeAssets.list.recordReturnTitle' | translate }} — {{ r.assetName ?? assetTypeLabel(r.assetType) }} ({{ r.employeeName }})
                </div>
                <div class="eval-page__row">
                  <gl-input
                    type="date"
                    [label]="'employeeAssets.list.returnDate' | translate"
                    [(ngModel)]="returnDateInput"
                    [ngModelOptions]="{ standalone: true }"
                    placeholder="YYYY-MM-DD"
                  />
                  <label class="master-data-page__field">
                    {{ 'employeeAssets.list.returnCondition' | translate }}
                    <select class="master-data-page__select" [(ngModel)]="returnConditionInput" [ngModelOptions]="{ standalone: true }">
                      @for (c of conditionOptions(); track c.value) {
                        <option [ngValue]="c.value">{{ c.label }}</option>
                      }
                    </select>
                  </label>
                </div>
                <gl-input
                  [label]="'employeeAssets.list.notes' | translate"
                  [(ngModel)]="returnNotesInput"
                  [ngModelOptions]="{ standalone: true }"
                  [placeholder]="'employeeAssets.list.optionalPlaceholder' | translate"
                />
                <div class="master-data-page__form-actions">
                  <gl-button variant="secondary" (pressed)="returningAsset.set(null)">{{ 'common.cancel' | translate }}</gl-button>
                  <gl-button variant="danger" [disabled]="!returnDateInput" [loading]="returning()" (pressed)="confirmReturn()">
                    {{ 'employeeAssets.list.confirmReturn' | translate }}
                  </gl-button>
                </div>
              </div>
            }

            @if (totalCount() > 0) {
              <div class="we-list__pager" style="display:flex; align-items:center; gap: var(--gl-space-3);">
                <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
                <span>{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
                <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class EmployeeAssetsPage {
  private readonly assetService = inject(EmployeeAssetService);
  private readonly employeeService = inject(EmployeeService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly translate = inject(TranslateService);

  protected readonly assetTypeOptions = computed(() => {
    this.translate.currentLang();
    return ASSET_TYPES.map((t) => ({ value: t.value, label: this.translate.instant(`employeeAssets.types.${t.translationKey}`) }));
  });
  protected readonly conditionOptions = computed(() => {
    this.translate.currentLang();
    return ASSET_CONDITIONS.map((c) => ({ value: c.value, label: this.translate.instant(`employeeAssets.conditions.${c.translationKey}`) }));
  });
  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return ASSET_STATUSES.map((s) => ({ value: s.name, label: this.translate.instant(`employeeAssets.statuses.${s.translationKey}`) }));
  });

  protected readonly badgeTone = statusBadgeTone;
  protected readonly employees = signal<Employee[]>([]);
  protected readonly assets = signal<EmployeeAsset[]>([]);
  protected readonly issuing = signal(false);
  protected readonly loading = signal(false);

  protected readonly filterAssetType = signal<number | null>(null);
  protected readonly filterStatus = signal<string | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected readonly returningAsset = signal<EmployeeAsset | null>(null);
  protected readonly returning = signal(false);
  protected returnDateInput = '';
  protected returnConditionInput = 2;
  protected returnNotesInput = '';

  protected readonly form = this.formBuilder.nonNullable.group({
    employeeId: [null as string | null, Validators.required],
    assetType: [1],
    assetName: [''],
    serialNumber: [''],
    issueDate: ['', Validators.required],
    condition: [1],
    returnDueDate: [''],
    notes: [''],
  });

  constructor() {
    this.employeeService.list(null, null, null, false, 1, 200).subscribe((page) => this.employees.set([...page.items]));
    this.load();
  }

  protected onFilterTypeChange(value: number | null): void {
    this.filterAssetType.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected onFilterStatusChange(value: string | null): void {
    this.filterStatus.set(value);
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((p) => p - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((p) => p + 1);
      this.load();
    }
  }

  protected issue(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.employeeId) {
      return;
    }

    this.issuing.set(true);

    this.assetService
      .issue(
        {
          employeeId: value.employeeId,
          assetType: value.assetType,
          issueDate: value.issueDate,
          condition: value.condition,
          assetName: value.assetName || null,
          serialNumber: value.serialNumber || null,
          returnDueDate: value.returnDueDate || null,
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('employeeAssets.toast.issued'));
          this.form.reset({ assetType: 1, assetName: '', serialNumber: '', issueDate: '', condition: 1, returnDueDate: '', notes: '' });
          this.issuing.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('employeeAssets.toast.issueFailed'));
          this.issuing.set(false);
        },
      });
  }

  protected startReturn(asset: EmployeeAsset): void {
    this.returningAsset.set(asset);
    this.returnDateInput = '';
    this.returnConditionInput = 2;
    this.returnNotesInput = '';
  }

  protected confirmReturn(): void {
    const asset = this.returningAsset();

    if (!asset || !this.returnDateInput) {
      return;
    }

    this.returning.set(true);

    this.assetService
      .recordReturn(asset.id, { returnDate: this.returnDateInput, returnCondition: this.returnConditionInput, notes: this.returnNotesInput || null })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('employeeAssets.toast.returnRecorded'));
          this.returningAsset.set(null);
          this.returning.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('employeeAssets.toast.recordReturnFailed'));
          this.returning.set(false);
        },
      });
  }

  protected assetTypeLabel(name: string): string {
    const type = ASSET_TYPES.find((t) => t.name === name);
    return type ? this.translate.instant(`employeeAssets.types.${type.translationKey}`) : name;
  }

  protected conditionLabel(name: string): string {
    const condition = ASSET_CONDITIONS.find((c) => c.name === name);
    return condition ? this.translate.instant(`employeeAssets.conditions.${condition.translationKey}`) : name;
  }

  protected assetStatusLabel(name: string): string {
    const status = ASSET_STATUSES.find((s) => s.name === name);
    return status ? this.translate.instant(`employeeAssets.statuses.${status.translationKey}`) : name;
  }

  private load(): void {
    this.loading.set(true);

    this.assetService.list(null, this.filterAssetType(), this.filterStatus(), this.pageNumber(), PAGE_SIZE).subscribe({
      next: (page) => {
        this.assets.set([...page.items]);
        this.totalCount.set(page.totalCount);
        this.totalPages.set(Math.max(page.totalPages, 1));
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('employeeAssets.toast.loadFailed'));
        this.loading.set(false);
      },
    });
  }
}
