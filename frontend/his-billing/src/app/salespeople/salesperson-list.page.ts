import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { FiscalPeriod, FiscalYear } from '../fiscal-years/fiscal-year.models';
import { FiscalYearService } from '../fiscal-years/fiscal-year.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { Salesperson, SalespersonPerformance } from './salesperson.models';
import { SalespersonService } from './salesperson.service';

@Component({
  selector: 'his-billing-salesperson-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    DecimalPipe,
    FormsModule,
    ReactiveFormsModule,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    InputTextModule,
    SelectModule,
    TableModule,
    TagModule,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="sp-page">
        <header class="sp-page__header">
          <div>
            <h1>Salespeople</h1>
            <p class="sp-page__subtitle">Attribute Sales Invoices to a salesperson from the Sales Invoices page, then look up revenue/commission here (spec §19). Revenue only counts invoices that have actually posted (Posted/PartiallyPaid/Paid) -- a Draft, Voided, or Cancelled invoice isn't revenue.</p>
          </div>
        </header>

        <p-card header="New Salesperson">
          <form [formGroup]="createForm" (ngSubmit)="createSalesperson()" class="sp-page__form">
            <div class="sp-page__row">
              <label class="sp-page__field">
                Code <span class="sp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="code" placeholder="SP1" />
              </label>
              <label class="sp-page__field">
                Name <span class="sp-page__required" aria-hidden="true">*</span>
                <input pInputText formControlName="name" />
              </label>
              <label class="sp-page__field">
                Email
                <input pInputText formControlName="email" />
              </label>
              <label class="sp-page__field">
                Commission % <span class="sp-page__required" aria-hidden="true">*</span>
                <input pInputText type="number" min="0" max="100" step="0.5" formControlName="commissionPercentage" />
              </label>
            </div>
            <div class="sp-page__form-actions">
              <span></span>
              <p-button type="submit" [loading]="creating()" [disabled]="createForm.invalid" label="Create Salesperson" />
            </div>
          </form>
        </p-card>

        <p-card header="Salespeople">
          @if (salespeople().length === 0) {
            <div class="sp-page__empty">
              <span class="billing-empty__icon"><i class="pi pi-users" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No salespeople yet</p>
              <p class="billing-empty__subtitle">Create one using the form above.</p>
            </div>
          } @else {
            <p-table [value]="salespeople()" dataKey="id" styleClass="billing-table" selectionMode="single" [(selection)]="selectedSalesperson" (onRowSelect)="onSelectSalesperson($event.data)">
              <ng-template #header>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Email</th>
                  <th>Commission %</th>
                  <th>Status</th>
                  <th></th>
                </tr>
              </ng-template>
              <ng-template #body let-salesperson>
                <tr [pSelectableRow]="salesperson">
                  <td class="sp-page__code">{{ salesperson.code }}</td>
                  <td>{{ salesperson.name }}</td>
                  <td>{{ salesperson.email || '—' }}</td>
                  <td>{{ salesperson.commissionPercentage | number: '1.0-2' }}%</td>
                  <td><p-tag [severity]="salesperson.isActive ? 'success' : 'danger'" [value]="salesperson.isActive ? 'Active' : 'Inactive'" /></td>
                  <td>
                    @if (salesperson.isActive) {
                      <p-button severity="secondary" [text]="true" label="Deactivate" (onClick)="toggleActive(salesperson)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

        @if (selectedSalesperson() !== null) {
          <p-card [header]="'Performance -- ' + selectedSalesperson()!.code">
            <div class="sp-page__row">
              <label class="sp-page__field">
                Fiscal Period <span class="sp-page__required" aria-hidden="true">*</span>
                <p-select [options]="fiscalPeriods()" optionLabel="name" optionValue="id" placeholder="Select period..." [ngModel]="selectedFiscalPeriodId()" (ngModelChange)="onFiscalPeriodChange($event)" [ngModelOptions]="{ standalone: true }" />
              </label>
            </div>

            @if (performance() !== null) {
              <div class="sp-page__performance">
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">Invoices</span>
                  <span class="sp-page__stat-value">{{ performance()!.invoiceCount }}</span>
                </div>
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">Revenue</span>
                  <span class="sp-page__stat-value">{{ performance()!.revenue | number: '1.2-2' }}</span>
                </div>
                <div class="sp-page__stat">
                  <span class="sp-page__stat-label">Commission ({{ performance()!.commissionPercentage }}%)</span>
                  <span class="sp-page__stat-value">{{ performance()!.commission | number: '1.2-2' }}</span>
                </div>
              </div>
            }
          </p-card>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './salesperson-list.page.scss',
})
export class SalespersonListPage {
  private readonly salespersonService = inject(SalespersonService);
  private readonly fiscalYearService = inject(FiscalYearService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly salespeople = signal<Salesperson[]>([]);
  protected readonly fiscalYears = signal<FiscalYear[]>([]);
  protected readonly fiscalPeriods = signal<FiscalPeriod[]>([]);
  protected readonly selectedSalesperson = signal<Salesperson | null>(null);
  protected readonly selectedFiscalPeriodId = signal<string | null>(null);
  protected readonly performance = signal<SalespersonPerformance | null>(null);
  protected readonly creating = signal(false);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    email: [''],
    commissionPercentage: [null as number | null, [Validators.required, Validators.min(0), Validators.max(100)]],
  });

  constructor() {
    this.loadSalespeople();
    this.fiscalYearService.list().subscribe((years) => {
      this.fiscalYears.set(years);
      if (years.length > 0) {
        this.fiscalYearService.listPeriods(years[0].id).subscribe((periods) => this.fiscalPeriods.set(periods));
      }
    });
  }

  protected onSelectSalesperson(salesperson: Salesperson | Salesperson[] | undefined): void {
    if (!salesperson || Array.isArray(salesperson)) {
      return;
    }

    this.selectedSalesperson.set(salesperson);
    this.performance.set(null);

    const fiscalPeriodId = this.selectedFiscalPeriodId();
    if (fiscalPeriodId !== null) {
      this.loadPerformance(salesperson.id, fiscalPeriodId);
    }
  }

  protected onFiscalPeriodChange(fiscalPeriodId: string | null): void {
    this.selectedFiscalPeriodId.set(fiscalPeriodId);
    this.performance.set(null);

    const salesperson = this.selectedSalesperson();
    if (salesperson !== null && fiscalPeriodId !== null) {
      this.loadPerformance(salesperson.id, fiscalPeriodId);
    }
  }

  protected toggleActive(salesperson: Salesperson): void {
    this.salespersonService.setActive(salesperson.id, false).subscribe({
      next: () => {
        this.toastService.success('Salesperson deactivated.');
        this.loadSalespeople();
      },
      error: (err) => this.toastService.error(err?.error?.detail ?? 'Failed to update salesperson.'),
    });
  }

  protected createSalesperson(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();

    if (value.commissionPercentage === null) {
      return;
    }

    this.creating.set(true);

    this.salespersonService
      .create({ code: value.code, name: value.name, email: value.email || null, commissionPercentage: value.commissionPercentage }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success('Salesperson created.');
          this.createForm.reset({ code: '', name: '', email: '', commissionPercentage: null });
          this.creating.set(false);
          this.loadSalespeople();
        },
        error: (err) => {
          this.toastService.error(err?.error?.detail ?? 'Failed to create salesperson.');
          this.creating.set(false);
        },
      });
  }

  private loadPerformance(salespersonId: string, fiscalPeriodId: string): void {
    this.salespersonService.getPerformance(salespersonId, fiscalPeriodId).subscribe({
      next: (performance) => this.performance.set(performance),
      error: () => this.toastService.error('Failed to load performance.'),
    });
  }

  private loadSalespeople(): void {
    this.salespersonService.list(true).subscribe((salespeople) => this.salespeople.set(salespeople));
  }
}
