import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AppShellLayoutComponent, ButtonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { BulkImportResult } from './bulk-import.models';
import { BulkImportService } from './bulk-import.service';

type BulkImportTab = 'employees' | 'leaveBalances' | 'contracts';

@Component({
  selector: 'his-hr-bulk-import-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'bulkImport.title' | translate }}</h1>
        <p >{{ 'bulkImport.intro' | translate }}</p>

        <div class="master-data-page__tabs" role="tablist">
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'employees'"
            [attr.aria-selected]="activeTab() === 'employees'"
            (click)="activeTab.set('employees')"
          >
            <i class="pi pi-users" aria-hidden="true"></i>
            {{ 'bulkImport.tabs.employees' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'leaveBalances'"
            [attr.aria-selected]="activeTab() === 'leaveBalances'"
            (click)="activeTab.set('leaveBalances')"
          >
            <i class="pi pi-chart-pie" aria-hidden="true"></i>
            {{ 'bulkImport.tabs.leaveBalances' | translate }}
          </button>
          <button
            type="button"
            role="tab"
            class="master-data-page__tab"
            [class.master-data-page__tab--active]="activeTab() === 'contracts'"
            [attr.aria-selected]="activeTab() === 'contracts'"
            (click)="activeTab.set('contracts')"
          >
            <i class="pi pi-file" aria-hidden="true"></i>
            {{ 'bulkImport.tabs.contracts' | translate }}
          </button>
        </div>

        @if (activeTab() === 'employees') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'bulkImport.employees.title' | translate }}</h2>
            <p >{{ 'bulkImport.employees.columns' | translate }}</p>
            <input type="file" accept=".csv" (change)="onFileSelected($event, 'employees')" />
            <div class="master-data-page__form-actions">
              <gl-button [loading]="uploading()" [disabled]="!selectedFile()" (pressed)="upload('employees')">
                {{ 'bulkImport.uploadButton' | translate }}
              </gl-button>
            </div>
          </section>
        }

        @if (activeTab() === 'leaveBalances') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'bulkImport.leaveBalances.title' | translate }}</h2>
            <p >{{ 'bulkImport.leaveBalances.columns' | translate }}</p>
            <input type="file" accept=".csv" (change)="onFileSelected($event, 'leaveBalances')" />
            <div class="master-data-page__form-actions">
              <gl-button [loading]="uploading()" [disabled]="!selectedFile()" (pressed)="upload('leaveBalances')">
                {{ 'bulkImport.uploadButton' | translate }}
              </gl-button>
            </div>
          </section>
        }

        @if (activeTab() === 'contracts') {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'bulkImport.contracts.title' | translate }}</h2>
            <p >{{ 'bulkImport.contracts.columns' | translate }}</p>
            <input type="file" accept=".csv" (change)="onFileSelected($event, 'contracts')" />
            <div class="master-data-page__form-actions">
              <gl-button [loading]="uploading()" [disabled]="!selectedFile()" (pressed)="upload('contracts')">
                {{ 'bulkImport.uploadButton' | translate }}
              </gl-button>
            </div>
          </section>
        }

        @if (result(); as r) {
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'bulkImport.resultsTitle' | translate }}</h2>
            <p>
              {{ 'bulkImport.resultsSummary' | translate: { total: r.totalRows, success: r.successCount, failed: r.failureCount } }}
            </p>
            <div class="master-data-page__table-wrap">
              <table class="master-data-page__table">
                <thead>
                  <tr>
                    <th>{{ 'bulkImport.columns.row' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'bulkImport.columns.detail' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of r.rows; track row.rowNumber) {
                    <tr>
                      <td>{{ row.rowNumber }}</td>
                      <td>
                        <span [class.master-data-page__cell--danger]="!row.success">
                          {{ (row.success ? 'bulkImport.success' : 'bulkImport.failed') | translate }}
                        </span>
                      </td>
                      <td>{{ row.success ? row.createdId : row.error }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </section>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrls: ['../privileges/privileges.page.scss', '../multi-hospital-settings/multi-hospital-settings.page.scss'],
})
export class BulkImportPage {
  private readonly bulkImportService = inject(BulkImportService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly activeTab = signal<BulkImportTab>('employees');
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly uploading = signal(false);
  protected readonly result = signal<BulkImportResult | null>(null);

  protected onFileSelected(event: Event, tab: BulkImportTab): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile.set(input.files?.[0] ?? null);
    this.activeTab.set(tab);
  }

  protected upload(tab: BulkImportTab): void {
    const file = this.selectedFile();

    if (!file) {
      return;
    }

    this.uploading.set(true);
    this.result.set(null);

    const request$ =
      tab === 'employees'
        ? this.bulkImportService.importEmployees(file)
        : tab === 'leaveBalances'
          ? this.bulkImportService.importLeaveBalances(file)
          : this.bulkImportService.importContracts(file);

    request$.subscribe({
      next: (result) => {
        this.result.set(result);
        this.uploading.set(false);
        this.selectedFile.set(null);

        if (result.failureCount === 0) {
          this.toastService.success(this.translate.instant('bulkImport.toast.allSucceeded'));
        } else {
          this.toastService.error(this.translate.instant('bulkImport.toast.someFailed', { count: result.failureCount }));
        }
      },
      error: () => {
        this.toastService.error(this.translate.instant('bulkImport.toast.uploadFailed'));
        this.uploading.set(false);
      },
    });
  }
}
