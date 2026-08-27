import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Employee } from '../employees/employee.models';
import { EmployeeService } from '../employees/employee.service';
import { ASSET_CONDITIONS, ASSET_STATUSES, ASSET_TYPES, EmployeeAsset } from './employee-asset.models';
import { EmployeeAssetService } from './employee-asset.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-employee-assets-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>Employee Assets</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Issue Asset</h2>

            <form [formGroup]="form" (ngSubmit)="issue()" class="master-data-page__form">
              <label class="master-data-page__field">
                Employee <span aria-hidden="true">*</span>
                <select class="master-data-page__select" formControlName="employeeId">
                  <option [ngValue]="null">Select employee...</option>
                  @for (e of employees(); track e.id) {
                    <option [ngValue]="e.id">{{ e.employeeNumber }} — {{ e.fullName }}</option>
                  }
                </select>
              </label>

              <label class="master-data-page__field">
                Asset Type
                <select class="master-data-page__select" formControlName="assetType">
                  @for (t of assetTypes; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>

              <gl-input label="Asset Name" formControlName="assetName" placeholder="optional" />
              <gl-input label="Serial Number" formControlName="serialNumber" placeholder="optional" />
              <gl-input type="date" label="Issue Date" formControlName="issueDate" [required]="true" placeholder="YYYY-MM-DD" />

              <label class="master-data-page__field">
                Condition
                <select class="master-data-page__select" formControlName="condition">
                  @for (c of conditions; track c.value) {
                    <option [ngValue]="c.value">{{ c.label }}</option>
                  }
                </select>
              </label>

              <gl-input label="Return Due Date" formControlName="returnDueDate" placeholder="optional, YYYY-MM-DD" />
              <gl-input label="Notes" formControlName="notes" placeholder="optional" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="issuing()" [disabled]="form.invalid" (pressed)="issue()">Issue Asset</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">Assets</h2>

            <div class="master-data-page__row" style="display:flex; gap: var(--gl-space-4); flex-wrap: wrap;">
              <label class="master-data-page__field">
                Type
                <select class="master-data-page__select" [ngModel]="filterAssetType()" (ngModelChange)="onFilterTypeChange($event)">
                  <option [ngValue]="null">All types</option>
                  @for (t of assetTypes; track t.value) {
                    <option [ngValue]="t.value">{{ t.label }}</option>
                  }
                </select>
              </label>
              <label class="master-data-page__field">
                Status
                <select class="master-data-page__select" [ngModel]="filterStatus()" (ngModelChange)="onFilterStatusChange($event)">
                  <option [ngValue]="null">All statuses</option>
                  @for (s of statuses; track s) {
                    <option [ngValue]="s">{{ s }}</option>
                  }
                </select>
              </label>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">Loading...</p>
            } @else if (assets().length === 0) {
              <p class="master-data-page__empty">No assets found.</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Type</th>
                      <th>Asset</th>
                      <th>Serial</th>
                      <th>Issued</th>
                      <th>Condition</th>
                      <th>Status</th>
                      <th class="master-data-page__actions-col">Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (a of assets(); track a.id) {
                      <tr>
                        <td>{{ a.employeeNumber }} — {{ a.employeeName }}</td>
                        <td>{{ a.assetType }}</td>
                        <td>{{ a.assetName ?? '—' }}</td>
                        <td>{{ a.serialNumber ?? '—' }}</td>
                        <td>{{ a.issueDate }}</td>
                        <td>{{ a.condition }}</td>
                        <td>{{ a.status }}</td>
                        <td class="master-data-page__actions-col">
                          @if (a.status === 'Issued') {
                            <gl-button variant="ghost" (pressed)="startReturn(a)">Record Return</gl-button>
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
                <div class="master-data-page__card-title">Record Return — {{ r.assetName ?? r.assetType }} ({{ r.employeeName }})</div>
                <div class="eval-page__row">
                  <gl-input type="date" label="Return Date" [(ngModel)]="returnDateInput" [ngModelOptions]="{ standalone: true }" placeholder="YYYY-MM-DD" />
                  <label class="master-data-page__field">
                    Return Condition
                    <select class="master-data-page__select" [(ngModel)]="returnConditionInput" [ngModelOptions]="{ standalone: true }">
                      @for (c of conditions; track c.value) {
                        <option [ngValue]="c.value">{{ c.label }}</option>
                      }
                    </select>
                  </label>
                </div>
                <gl-input label="Notes" [(ngModel)]="returnNotesInput" [ngModelOptions]="{ standalone: true }" placeholder="optional" />
                <div class="master-data-page__form-actions">
                  <gl-button variant="secondary" (pressed)="returningAsset.set(null)">Cancel</gl-button>
                  <gl-button variant="danger" [disabled]="!returnDateInput" [loading]="returning()" (pressed)="confirmReturn()">
                    Confirm Return
                  </gl-button>
                </div>
              </div>
            }

            @if (totalCount() > 0) {
              <div class="we-list__pager" style="display:flex; align-items:center; gap: var(--gl-space-3);">
                <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
                <span>Page {{ pageNumber() }} of {{ totalPages() }}</span>
                <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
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

  protected readonly assetTypes = ASSET_TYPES;
  protected readonly conditions = ASSET_CONDITIONS;
  protected readonly statuses = ASSET_STATUSES;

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
          this.toastService.success('Asset issued.');
          this.form.reset({ assetType: 1, assetName: '', serialNumber: '', issueDate: '', condition: 1, returnDueDate: '', notes: '' });
          this.issuing.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to issue asset.');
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
          this.toastService.success('Return recorded.');
          this.returningAsset.set(null);
          this.returning.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record return.');
          this.returning.set(false);
        },
      });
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
        this.toastService.error('Failed to load employee assets.');
        this.loading.set(false);
      },
    });
  }
}
