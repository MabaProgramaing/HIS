import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
import { PatientConsumption } from './traceability.models';
import { TraceabilityService } from './traceability.service';

@Component({
  selector: 'his-inventory-consumption-report-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    InventoryNavComponent,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    TableModule,
    TagModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-inventory-nav />
      </div>

      <div class="consumption-report">
        <header class="consumption-report__header">
          <div>
            <h1>{{ 'nav.consumptionReport' | translate }}</h1>
            <p class="consumption-report__subtitle">{{ 'consumption.subtitle' | translate }}</p>
          </div>

          <a routerLink="/trace" class="consumption-report__trace-link">{{ 'consumption.openTrace' | translate }}</a>
        </header>

        <p-message severity="info" [closable]="false">
          {{ 'consumption.identifiersOnlyNotice' | translate }}
        </p-message>

        <div class="consumption-report__filters">
          <p-iconfield class="consumption-report__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'consumption.patientFilterPlaceholder' | translate"
              [ngModel]="patientFilter()"
              (ngModelChange)="onPatientFilterChange($event)"
            />
          </p-iconfield>
        </div>

        <div class="consumption-report__card">
          <p-table [value]="rows()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th>{{ 'expiringStock.lotNumber' | translate }}</th>
                <th>{{ 'common.quantity' | translate }}</th>
                <th>{{ 'common.warehouse' | translate }}</th>
                <th>{{ 'consumption.patient' | translate }}</th>
                <th>{{ 'consumption.source' | translate }}</th>
                <th>{{ 'consumption.consumedAt' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th></th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}</td>
                <td>{{ row.lotNumber || '—' }}</td>
                <td>{{ row.quantity | number: '1.0-4' }}</td>
                <td>{{ row.sourceWarehouseName | localizedName: row.sourceWarehouseArabicName }}</td>
                <td class="consumption-report__identifier">{{ row.patientId || '—' }}</td>
                <td>{{ 'consumption.sourceValue.' + row.source | translate }}</td>
                <td>{{ row.consumedAt | date: 'short' }}</td>
                <td>
                  <p-tag
                    [severity]="row.status === 'Reversed' ? 'secondary' : 'success'"
                    [value]="'consumption.statusValue.' + row.status | translate"
                  />
                  @if (row.reversalReason) {
                    <div class="consumption-report__reason">{{ row.reversalReason }}</div>
                  }
                </td>
                <td>
                  @if (row.status === 'Recorded' && permissionService.hasPermission('inventory:integration:consume')) {
                    <p-button [text]="true" [label]="'consumption.reverse' | translate" (onClick)="openReverse(row)" />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="9">
                  <div class="inventory-empty">
                    <span class="inventory-empty__icon"><i class="pi pi-user" aria-hidden="true"></i></span>
                    <p class="inventory-empty__title">{{ 'consumption.emptyTitle' | translate }}</p>
                    <p class="inventory-empty__subtitle">{{ 'consumption.emptySubtitle' | translate }}</p>
                  </div>
                </td>
              </tr>
            </ng-template>
          </p-table>
        </div>

        @if (hasMore()) {
          <div class="consumption-report__load-more">
            <p-button
              severity="secondary"
              [outlined]="true"
              [loading]="loading()"
              [label]="'items.list.loadMore' | translate"
              (onClick)="loadMore()"
            />
          </div>
        }
      </div>

      <p-dialog
        [visible]="!!reversing()"
        (visibleChange)="onReverseDialogVisibleChange($event)"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'consumption.reverseDialogTitle' | translate"
      >
        @if (reversing(); as row) {
          <form [formGroup]="reverseForm" (ngSubmit)="submitReverse(row)" class="consumption-report__form">
            <p class="consumption-report__target">
              {{ row.itemCode }} &times; {{ row.quantity | number: '1.0-4' }}
            </p>

            <label class="consumption-report__field" for="reverse-reason">
              {{ 'requisitions58.reason' | translate }}
              <input id="reverse-reason" pInputText formControlName="reason" />
            </label>

            <label class="consumption-report__checkbox" for="reverse-return">
              <p-checkbox inputId="reverse-return" formControlName="returnToStock" [binary]="true" />
              {{ 'consumption.returnToStock' | translate }}
            </label>

            <p-message severity="warn" [closable]="false">
              {{ 'consumption.returnToStockHint' | translate }}
            </p-message>

            <div class="consumption-report__dialog-actions">
              <p-button
                type="button"
                severity="secondary"
                [text]="true"
                [label]="'common.cancel' | translate"
                (onClick)="closeReverseDialog()"
              />
              <p-button
                type="submit"
                [loading]="submitting()"
                [disabled]="reverseForm.invalid"
                [label]="'consumption.reverse' | translate"
              />
            </div>
          </form>
        }
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './consumption-report.page.scss',
})
export class ConsumptionReportPage {
  private readonly traceabilityService = inject(TraceabilityService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  protected readonly rows = signal<PatientConsumption[]>([]);
  protected readonly patientFilter = signal('');
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly submitting = signal(false);
  protected readonly reversing = signal<PatientConsumption | null>(null);

  protected readonly reverseForm = this.formBuilder.nonNullable.group({
    reason: ['', [Validators.required, Validators.maxLength(512)]],
    // Defaults to false: assuming stock comes back is the dangerous default, since it silently
    // re-creates quantity that may have been discarded.
    returnToStock: [false],
  });

  private nextCursor: string | null = null;
  private searchDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load(true);
  }

  protected onPatientFilterChange(value: string): void {
    this.patientFilter.set(value);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(true), 300);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected openReverse(row: PatientConsumption): void {
    this.reverseForm.reset({ reason: '', returnToStock: false });
    this.reversing.set(row);
  }

  protected closeReverseDialog(): void {
    this.reversing.set(null);
  }

  protected onReverseDialogVisibleChange(visible: boolean): void {
    if (!visible) {
      this.closeReverseDialog();
    }
  }

  protected submitReverse(row: PatientConsumption): void {
    if (this.reverseForm.invalid) {
      return;
    }

    const value = this.reverseForm.getRawValue();
    this.submitting.set(true);

    this.traceabilityService
      .reverse(row.id, { reason: value.reason, returnToStock: value.returnToStock, messageId: null }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('consumption.reversedToast'));
          this.submitting.set(false);
          this.closeReverseDialog();
          this.load(true);
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('consumption.reverseError'));
          this.submitting.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.rows.set([]);
    }

    this.loading.set(true);

    const patientId = this.patientFilter().trim() || null;

    this.traceabilityService.listConsumption(this.nextCursor, { patientId }).subscribe({
      next: (page) => {
        this.rows.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('consumption.loadError'));
        this.loading.set(false);
      },
    });
  }
}
