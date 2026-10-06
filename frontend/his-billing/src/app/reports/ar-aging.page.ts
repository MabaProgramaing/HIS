import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { BillingExportService } from '../shared/billing-export.service';
import { AppShellLayoutComponent, localDateKey } from '@greenland/his-shared';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { Company, CompanyService } from '../shared/company.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { ArAgingReport } from './ar-aging.models';
import { ArAgingService } from './ar-aging.service';

function today(): string {
  return localDateKey();
}

@Component({
  selector: 'his-billing-ar-aging-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, BillingNavComponent, ButtonModule, DecimalPipe, FormsModule, CardModule, InputTextModule, SelectModule, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="ag-page">
        <header class="ag-page__header">
          <div>
            <h1>{{ 'reports.arAging.title' | translate }}</h1>
            <p class="ag-page__subtitle">{{ 'reports.arAging.subtitle' | translate }}</p>
          </div>
          @if (exporter.canExport()) {
            <p-button [label]="'common.exportCsv' | translate" icon="pi pi-download" severity="secondary" [loading]="exporter.exporting()" [disabled]="false" (onClick)="exportCsv()" />
          }
        </header>

        <p-card>
          <label class="ag-page__field">
            {{ 'reports.shared.asOf' | translate }}
            <input pInputText [ngModel]="asOfDate()" (ngModelChange)="onAsOfDateChange($event)" placeholder="YYYY-MM-DD" />
          </label>
          @if (companies().length > 0) {
            <label class="ag-page__field">
              {{ 'reports.shared.company' | translate }}
              <p-select [options]="companies()" optionLabel="code" optionValue="id" [showClear]="true" [placeholder]="'reports.shared.allCompanies' | translate" [ngModel]="companyId()" (ngModelChange)="onCompanyChange($event)" />
            </label>
          }
        </p-card>

        @if (loading()) {
          <p-card>
            <p class="ag-page__subtitle">{{ 'common.loading' | translate }}</p>
          </p-card>
        } @else if (report() === null || report()!.lines.length === 0) {
          <p-card>
            <div class="ag-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-users" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'reports.arAging.emptyTitle' | translate }}</p>
              <p class="billing-empty__subtitle">{{ 'reports.shared.agingEmptySubtitle' | translate }}</p>
            </div>
          </p-card>
        } @else {
          <p-card [header]="'reports.shared.asOfDate' | translate: { date: report()!.asOfDate }">
            <div class="ag-page__table-wrap">
              <table class="ag-page__table">
                <thead>
                  <tr>
                    <th>{{ 'common.customer' | translate }}</th>
                    <th class="ag-page__amount">{{ 'reports.shared.current' | translate }}</th>
                    <th class="ag-page__amount">{{ 'reports.shared.days1To30' | translate }}</th>
                    <th class="ag-page__amount">{{ 'reports.shared.days31To60' | translate }}</th>
                    <th class="ag-page__amount">{{ 'reports.shared.days61To90' | translate }}</th>
                    <th class="ag-page__amount">{{ 'reports.shared.days90Plus' | translate }}</th>
                    <th class="ag-page__amount">{{ 'common.total' | translate }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (line of report()!.lines; track line.customerId) {
                    <tr>
                      <td>{{ line.customerCode }} -- {{ line.customerName }}</td>
                      <td class="ag-page__amount">{{ line.buckets.current | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.days1To30 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.days31To60 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.days61To90 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.over90 | number: '1.2-2' }}</td>
                      <td class="ag-page__amount">{{ line.buckets.total | number: '1.2-2' }}</td>
                    </tr>
                  }
                  <tr class="ag-page__totals-row">
                    <td>{{ 'common.total' | translate }}</td>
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
  styleUrl: './ar-aging.page.scss',
})
export class ArAgingPage {
  private readonly arAgingService = inject(ArAgingService);

  protected readonly exporter = inject(BillingExportService);

  protected exportCsv(): void {
    this.exporter.download('/billing/reports/ar-aging', { asOfDate: this.asOfDate(), companyId: this.companyId() ?? undefined }, 'ar-aging');
  }

  protected readonly asOfDate = signal(today());
  protected readonly report = signal<ArAgingReport | null>(null);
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
    this.arAgingService.get(this.asOfDate(), this.companyId()).subscribe({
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
