import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { BillingExportService } from '../shared/billing-export.service';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { Company, CompanyService } from '../shared/company.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ApAgingReport } from './ap-aging.models';
import { ApAgingService } from './ap-aging.service';

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

@Component({
  selector: 'his-billing-ap-aging-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, ButtonModule, DecimalPipe, FormsModule, CardModule, InputTextModule, SelectModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="ag-page">
        <header class="ag-page__header">
          <div>
            <h1>AP Aging</h1>
            <p class="ag-page__subtitle">Every Posted/PartiallyPaid Purchase Invoice's remaining balance owed to a supplier, bucketed by how many days past its due date (invoice date + the supplier's payment terms) it is as of the date below -- a snapshot, not tied to a fiscal period.</p>
          </div>
          @if (exporter.canExport()) {
            <p-button label="Export CSV" icon="pi pi-download" severity="secondary" [loading]="exporter.exporting()" [disabled]="false" (onClick)="exportCsv()" />
          }
        </header>

        <p-card>
          <label class="ag-page__field">
            As Of
            <input pInputText [ngModel]="asOfDate()" (ngModelChange)="onAsOfDateChange($event)" placeholder="YYYY-MM-DD" />
          </label>
          @if (companies().length > 0) {
            <label class="ag-page__field">
              Company
              <p-select [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" placeholder="All companies" [ngModel]="companyId()" (ngModelChange)="onCompanyChange($event)" />
            </label>
          }
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="ag-page__subtitle">Loading...</p>
          </p-card>
        } @else if (report() === null || report()!.lines.length === 0) {
          <p-card>
            <div class="ag-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-truck" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No outstanding supplier balances</p>
              <p class="billing-empty__subtitle">Nothing Posted or PartiallyPaid is owed as of this date.</p>
            </div>
          </p-card>
        } @else {
          <p-card [header]="'As of ' + report()!.asOfDate">
            <div class="ag-page__table-wrap">
              <table class="ag-page__table">
                <thead>
                  <tr>
                    <th>Supplier</th>
                    <th class="ag-page__amount">Current</th>
                    <th class="ag-page__amount">1-30 Days</th>
                    <th class="ag-page__amount">31-60 Days</th>
                    <th class="ag-page__amount">61-90 Days</th>
                    <th class="ag-page__amount">90+ Days</th>
                    <th class="ag-page__amount">Total</th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of report()!.lines; track line.supplierId) {
                    <tr>
                      <td>{{ line.supplierCode }} -- {{ line.supplierName }}</td>
                      <td class="ag-page__amount">{{ line.buckets.current | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.days1To30 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.days31To60 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.days61To90 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.over90 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.total | number: '1.2-2' }}</td>
                    </tr>
                  }
                  <tr class="ag-page__totals-row">
                    <td>Total</td>
                    <td class="ag-page__amount">{{ report()!.totals.current | number: '1.2-2' }}</td>
                    <td class="ag-page__amount">{{ report()!.totals.days1To30 | number: '1.2-2' }}</td>
                    <td class="ag-page__amount">{{ report()!.totals.days31To60 | number: '1.2-2' }}</td>
                    <td class="ag-page__amount">{{ report()!.totals.days61To90 | number: '1.2-2' }}</td>
                    <td class="ag-page__amount">{{ report()!.totals.over90 | number: '1.2-2' }}</td>
                    <td class="ag-page__amount">{{ report()!.totals.total | number: '1.2-2' }}</td>
                  </tr>
                </tbody>
              </table>
            </div>
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './ap-aging.page.scss',
})
export class ApAgingPage {
  private readonly apAgingService = inject(ApAgingService);

  protected readonly exporter = inject(BillingExportService);

  protected exportCsv(): void {
    this.exporter.download('/billing/reports/ap-aging', { asOfDate: this.asOfDate(), companyId: this.companyId() ?? undefined }, 'ap-aging');
  }

  protected readonly asOfDate = signal(today());
  protected readonly report = signal<ApAgingReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly companyId = signal<string | null>(null);
  private readonly allCompanies = signal<Company[]>([]);
  protected readonly companies = computed(() => this.allCompanies());

  constructor() {
    this.load();
    inject(CompanyService).list(true).subscribe((companies) => this.allCompanies.set(companies));
  }

  protected onCompanyChange(value: string | null): void {
    this.companyId.set(value);
    this.load();
  }

  protected onAsOfDateChange(value: string): void {
    this.asOfDate.set(value);
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.apAgingService.get(this.asOfDate(), this.companyId()).subscribe({
      next: (report) => {
        this.report.set(report);
        this.loading.set(false);
      },
      error: () => {
        this.report.set(null);
        this.loading.set(false);
      },
    });
  }
}
