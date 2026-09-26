import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { writeErrorMessage } from '../shared/write-conflict';
import {
  ControlledDiscrepancy,
  ControlledReconciliation,
  ControlledRegister,
} from './controlled.models';
import { ControlledDrugService } from './controlled.service';

/**
 * The controlled-drug register, shift counts and discrepancy investigations (spec §22).
 *
 * The expected balance is never an input on this screen: it comes from the register. Letting the
 * person counting type both numbers would make a variance impossible to have, which is the opposite
 * of what a controlled register is for.
 */
@Component({
  selector: 'his-pharmacy-controlled-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    AutoCompleteModule,
    ButtonModule,
    DatePickerModule,
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="controlled">
        <header class="controlled__header">
          <div>
            <h1>{{ 'controlled.title' | translate }}</h1>
            <p class="controlled__subtitle">{{ 'controlled.subtitle' | translate }}</p>
          </div>
        </header>

        <p-message severity="info" [closable]="false">{{ 'controlled.custodyNotice' | translate }}</p-message>

        <div class="controlled__filters">
          <label class="controlled__field" for="controlled-location">
            {{ 'locations.title' | translate }}
            <p-select
              inputId="controlled-location"
              [ngModel]="locationId()"
              (ngModelChange)="onLocationChange($event)"
              [options]="controlledLocations()"
              optionLabel="nameEn"
              optionValue="id"
              appendTo="body"
            />
          </label>
          <label class="controlled__field" for="controlled-product">
            {{ 'products.title' | translate }}
            <p-select
              inputId="controlled-product"
              [ngModel]="productId()"
              (ngModelChange)="onProductChange($event)"
              [options]="products()"
              optionLabel="brandNameEn"
              optionValue="id"
              appendTo="body"
            />
          </label>
          <label class="controlled__field" for="controlled-from">
            {{ 'controlled.periodStart' | translate }}
            <p-datepicker inputId="controlled-from" [ngModel]="periodStart()" (ngModelChange)="onPeriodChange('start', $event)" dateFormat="yy-mm-dd" appendTo="body" />
          </label>
          <label class="controlled__field" for="controlled-to">
            {{ 'controlled.periodEnd' | translate }}
            <p-datepicker inputId="controlled-to" [ngModel]="periodEnd()" (ngModelChange)="onPeriodChange('end', $event)" dateFormat="yy-mm-dd" appendTo="body" />
          </label>

          <!-- Exporting is a recorded event (spec §22, §47; HIS-090): who pulled which range, and
               how many rows left the building. -->
          @if (canExport()) {
            <p-button
              icon="pi pi-download"
              [text]="true"
              [label]="'controlled.export' | translate"
              [loading]="exporting()"
              [disabled]="!locationId()"
              (onClick)="exportRegister()"
            />
          }
        </div>

        <p-tabs value="register">
          <p-tablist>
            <p-tab value="register">{{ 'controlled.registerTab' | translate }}</p-tab>
            <p-tab value="counts">{{ 'controlled.countsTab' | translate }}</p-tab>
            <p-tab value="discrepancies">{{ 'controlled.discrepanciesTab' | translate }}</p-tab>
          </p-tablist>
          <p-tabpanels>
            <p-tabpanel value="register">
              @if (register(); as reg) {
                <div class="controlled__balances">
                  <div>
                    <span class="controlled__label">{{ 'controlled.openingBalance' | translate }}</span>
                    <div>{{ reg.openingBalance }}</div>
                  </div>
                  <div>
                    <span class="controlled__label">{{ 'controlled.closingBalance' | translate }}</span>
                    <div>{{ reg.closingBalance }}</div>
                  </div>
                </div>

                <p-table [value]="reg.entries" dataKey="id" styleClass="pharmacy-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'controlled.occurredAt' | translate }}</th>
                      <th>{{ 'controlled.entryType' | translate }}</th>
                      <th>{{ 'review.quantity' | translate }}</th>
                      <th>{{ 'controlled.balance' | translate }}</th>
                      <th>{{ 'review.lot' | translate }}</th>
                      <th>{{ 'controlled.performedBy' | translate }}</th>
                      <th>{{ 'returns.witness' | translate }}</th>
                      <th>{{ 'controlled.stockLink' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-entry>
                    <tr>
                      <td>{{ entry.occurredAt }}</td>
                      <td>{{ 'controlled.entryTypes.' + entry.entryType | translate }}</td>
                      <td [class.controlled__outbound]="entry.signedQuantity < 0">{{ entry.signedQuantity }}</td>
                      <td>{{ entry.runningBalance }}</td>
                      <td>{{ entry.lotNumber || '—' }}</td>
                      <td>{{ entry.performedByName }}</td>
                      <td>{{ entry.witnessName || '—' }}</td>
                      <td>
                        @if (entry.inventoryTransactionId) {
                          <p-tag severity="success" [value]="'controlled.reconciled' | translate" />
                        } @else {
                          <span class="controlled__meta">—</span>
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="8" class="controlled__empty">{{ 'controlled.registerEmpty' | translate }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              } @else {
                <p-message severity="info" [closable]="false">{{ 'controlled.selectPrompt' | translate }}</p-message>
              }
            </p-tabpanel>

            <p-tabpanel value="counts">
              @if (canReconcile() && locationId() && productId()) {
                <p-button icon="pi pi-plus" [label]="'controlled.recordCount' | translate" (onClick)="openCount()" />
              }

              <p-table [value]="reconciliations()" dataKey="id" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'returns.number' | translate }}</th>
                    <th>{{ 'controlled.periodEnd' | translate }}</th>
                    <th>{{ 'controlled.expected' | translate }}</th>
                    <th>{{ 'controlled.counted' | translate }}</th>
                    <th>{{ 'controlled.variance' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'returns.witness' | translate }}</th>
                    <th>{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-count>
                  <tr>
                    <td>{{ count.number }}</td>
                    <td>{{ count.periodEnd }}</td>
                    <td>{{ count.expectedClosingBalance }}</td>
                    <td>{{ count.countedClosingBalance }}</td>
                    <td [class.controlled__outbound]="count.variance !== 0">{{ count.variance }}</td>
                    <td>
                      <p-tag
                        [severity]="reconciliationTone(count.status)"
                        [value]="'controlled.reconciliationStatuses.' + count.status | translate"
                      />
                    </td>
                    <td>{{ count.witnessName }}</td>
                    <td>
                      @if (count.status !== 'Closed' && canReconcile()) {
                        <p-button [text]="true" [label]="'controlled.close' | translate" (onClick)="closeCount(count)" />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="8" class="controlled__empty">{{ 'controlled.countsEmpty' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-tabpanel>

            <p-tabpanel value="discrepancies">
              <p-table [value]="discrepancies()" dataKey="id" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'returns.number' | translate }}</th>
                    <th>{{ 'products.medication' | translate }}</th>
                    <th>{{ 'controlled.variance' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'controlled.owner' | translate }}</th>
                    <th>{{ 'controlled.findings' | translate }}</th>
                    <th>{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-discrepancy>
                  <tr>
                    <td>{{ discrepancy.number }}</td>
                    <td>{{ discrepancy.medicationName }}</td>
                    <td class="controlled__outbound">
                      {{ discrepancy.variance }}
                      @if (discrepancy.isShortfall) {
                        <p-tag severity="danger" [value]="'controlled.shortfall' | translate" />
                      }
                    </td>
                    <td>
                      <p-tag
                        [severity]="discrepancyTone(discrepancy.status)"
                        [value]="'controlled.discrepancyStatuses.' + discrepancy.status | translate"
                      />
                    </td>
                    <td>{{ discrepancy.ownerName || '—' }}</td>
                    <td>{{ discrepancy.findings || '—' }}</td>
                    <td>
                      @if (!discrepancy.resolvedAt && canInvestigate()) {
                        <p-button [text]="true" [label]="'controlled.escalate' | translate" (onClick)="escalate(discrepancy)" />
                        <p-button [text]="true" [label]="'controlled.resolve' | translate" (onClick)="openResolve(discrepancy)" />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="7" class="controlled__empty">{{ 'controlled.discrepanciesEmpty' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>

        <p-dialog
          [(visible)]="countVisible"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'controlled.recordCount' | translate"
        >
          <form [formGroup]="countForm" (ngSubmit)="saveCount()" class="controlled__form">
            <p-message severity="info" [closable]="false">{{ 'controlled.countHint' | translate }}</p-message>

            <label class="controlled__field" for="count-balance">
              {{ 'controlled.counted' | translate }} <span aria-hidden="true">*</span>
              <p-inputnumber inputId="count-balance" formControlName="countedClosingBalance" [min]="0" [maxFractionDigits]="4" />
            </label>

            <label class="controlled__field" for="count-witness">
              {{ 'returns.witness' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="count-witness"
                [ngModel]="witness()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onWitnessChange($event)"
                [suggestions]="staffSuggestions()"
                (completeMethod)="searchStaff($event)"
                [forceSelection]="true"
                [delay]="250"
                [showClear]="true"
                fluid
                optionLabel="name"
              />
              <span class="controlled__hint">{{ 'controlled.witnessHint' | translate }}</span>
            </label>

            <label class="controlled__field" for="count-notes">
              {{ 'common.notes' | translate }}
              <textarea id="count-notes" pTextarea rows="2" formControlName="notes"></textarea>
            </label>

            @if (countError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="controlled__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="countVisible.set(false)" />
              <p-button type="submit" [disabled]="countForm.invalid || !witness()" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-dialog
          [(visible)]="resolveVisible"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'controlled.resolve' | translate"
        >
          <form [formGroup]="resolveForm" (ngSubmit)="saveResolution()" class="controlled__form">
            <his-pharmacy-lookup
              catalog="reason-controlled-discrepancy"
              [label]="'controlled.resolutionReason' | translate"
              [required]="true"
              [(selected)]="resolutionReason"
            />
            <label class="controlled__field" for="resolve-findings">
              {{ 'controlled.findings' | translate }} <span aria-hidden="true">*</span>
              <textarea id="resolve-findings" pTextarea rows="3" formControlName="findings"></textarea>
            </label>
            <label class="controlled__field" for="resolve-evidence">
              {{ 'controlled.evidence' | translate }}
              <input id="resolve-evidence" pInputText formControlName="evidenceReference" />
            </label>
            <p class="controlled__hint">{{ 'controlled.resolveHint' | translate }}</p>

            @if (resolveError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="controlled__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="resolveVisible.set(false)" />
              <p-button type="submit" [disabled]="resolveForm.invalid || !resolutionReason()" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './controlled.page.scss',
})
export class ControlledDrugsPage {
  private readonly controlledService = inject(ControlledDrugService);
  private readonly locationService = inject(LocationService);
  private readonly productService = inject(ProductService);
  private readonly queueService = inject(QueueService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly controlledLocations = signal<PharmacyLocation[]>([]);
  protected readonly products = signal<MedicationProduct[]>([]);
  protected readonly register = signal<ControlledRegister | null>(null);
  protected readonly reconciliations = signal<ControlledReconciliation[]>([]);
  protected readonly discrepancies = signal<ControlledDiscrepancy[]>([]);

  protected readonly locationId = signal<string | null>(null);
  protected readonly productId = signal<string | null>(null);
  protected readonly periodStart = signal<Date>(startOfToday());
  protected readonly periodEnd = signal<Date>(endOfToday());

  /** Exporting the register is permissioned separately: it is a disclosure, not a read (HIS-090). */
  protected readonly canExport = computed(() => this.permissionService.hasPermission('pharmacy:controlled:export'));

  protected readonly exporting = signal(false);

  protected exportRegister(): void {
    const locationId = this.locationId();

    if (!locationId) {
      return;
    }

    this.exporting.set(true);

    this.controlledService
      .exportRegister(
        locationId,
        this.periodStart().toISOString(),
        this.periodEnd().toISOString(),
        this.productId())
      .subscribe({
        next: (result) => {
          this.exporting.set(false);
          this.toastService.success(this.translate.instant('controlled.exported', { rows: result.rowCount }));
        },
        error: (error: { message?: string }) => {
          this.exporting.set(false);
          this.toastService.error(error?.message || this.translate.instant('controlled.exportError'));
        },
      });
  }

  protected readonly countVisible = signal(false);
  protected readonly resolveVisible = signal(false);
  protected readonly countError = signal<string | null>(null);
  protected readonly resolveError = signal<string | null>(null);
  protected readonly witness = signal<PharmacyStaffMember | null>(null);
  protected readonly staffSuggestions = signal<PharmacyStaffMember[]>([]);
  protected readonly resolutionReason = signal<PharmacyLookupItem | null>(null);

  private readonly resolvingId = signal<string | null>(null);

  protected readonly canReconcile = computed(() => this.permissionService.hasPermission('pharmacy:controlled:reconcile'));
  protected readonly canInvestigate = computed(() => this.permissionService.hasPermission('pharmacy:controlled:investigate'));

  protected readonly countForm = this.formBuilder.nonNullable.group({
    countedClosingBalance: [0, [Validators.required, Validators.min(0)]],
    notes: [''],
  });

  protected readonly resolveForm = this.formBuilder.nonNullable.group({
    findings: ['', Validators.required],
    evidenceReference: [''],
  });

  constructor() {
    // Only locations authorized to hold controlled drugs are offered: a count at an unauthorized
    // cupboard is a question the server would refuse anyway.
    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => {
        const authorized = rows.filter((row) => row.allowsControlledDrugs);
        this.controlledLocations.set(authorized);

        if (authorized.length === 1) {
          this.locationId.set(authorized[0].id);
          this.loadRegister();
        }
      },
      error: () => this.controlledLocations.set([]),
    });

    this.productService.list({ isActive: true, limit: 200 }).subscribe({
      next: (rows) => this.products.set(rows),
      error: () => this.products.set([]),
    });

    this.loadDiscrepancies();
  }

  protected onLocationChange(value: string | null): void {
    this.locationId.set(value);
    this.loadRegister();
    this.loadReconciliations();
  }

  protected onProductChange(value: string | null): void {
    this.productId.set(value);
    this.loadRegister();
    this.loadReconciliations();
  }

  protected onPeriodChange(which: 'start' | 'end', value: Date | null): void {
    if (!value) {
      return;
    }

    if (which === 'start') {
      this.periodStart.set(value);
    } else {
      this.periodEnd.set(value);
    }

    this.loadRegister();
  }

  protected reconciliationTone(status: string): 'success' | 'danger' | 'secondary' {
    switch (status) {
      case 'Balanced':
      case 'Closed':
        return 'success';
      case 'Discrepant':
        return 'danger';
      default:
        return 'secondary';
    }
  }

  protected discrepancyTone(status: string): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (status) {
      case 'Resolved':
        return 'success';
      case 'Escalated':
        return 'danger';
      case 'UnderInvestigation':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected searchStaff(event: AutoCompleteCompleteEvent): void {
    this.queueService.searchStaff(event.query).subscribe({
      next: (rows) => this.staffSuggestions.set(rows),
      error: () => this.staffSuggestions.set([]),
    });
  }

  protected onWitnessChange(value: PharmacyStaffMember | string | null): void {
    this.witness.set(typeof value === 'string' ? null : value);
  }

  protected openCount(): void {
    this.countError.set(null);
    this.witness.set(null);
    this.countForm.reset({ countedClosingBalance: 0, notes: '' });
    this.countVisible.set(true);
  }

  protected saveCount(): void {
    const locationId = this.locationId();
    const productId = this.productId();
    const witness = this.witness();
    const value = this.countForm.getRawValue();

    if (!locationId || !productId || !witness) {
      return;
    }

    this.controlledService
      .recordReconciliation(
        {
          pharmacyLocationId: locationId,
          medicationProductId: productId,
          periodStart: this.periodStart().toISOString(),
          periodEnd: this.periodEnd().toISOString(),
          countedClosingBalance: value.countedClosingBalance,
          witnessUserId: witness.id,
          stockLotId: null,
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('controlled.countRecordedToast'));
          this.countVisible.set(false);
          this.loadReconciliations();
          this.loadDiscrepancies();
        },
        error: (error: { message?: string }) =>
          this.countError.set(writeErrorMessage(this.translate, error, this.translate.instant('controlled.countError'))),
      });
  }

  protected closeCount(reconciliation: ControlledReconciliation): void {
    this.controlledService.closeReconciliation(reconciliation.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('controlled.closedToast'));
        this.loadReconciliations();
      },
      // The server refuses while the variance is unresolved, and that refusal is the useful message.
      error: (error: { message?: string }) =>
        this.toastService.error(writeErrorMessage(this.translate, error, this.translate.instant('controlled.closeError')) ?? ''),
    });
  }

  protected escalate(discrepancy: ControlledDiscrepancy): void {
    this.controlledService.escalate(discrepancy.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('controlled.escalatedToast'));
        this.loadDiscrepancies();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(writeErrorMessage(this.translate, error, this.translate.instant('controlled.escalateError')) ?? ''),
    });
  }

  protected openResolve(discrepancy: ControlledDiscrepancy): void {
    this.resolvingId.set(discrepancy.id);
    this.resolveError.set(null);
    this.resolutionReason.set(null);
    this.resolveForm.reset({ findings: '', evidenceReference: '' });
    this.resolveVisible.set(true);
  }

  protected saveResolution(): void {
    const id = this.resolvingId();
    const reason = this.resolutionReason();
    const value = this.resolveForm.getRawValue();

    if (!id || !reason || this.resolveForm.invalid) {
      return;
    }

    this.controlledService.resolve(id, reason.id, value.findings, value.evidenceReference || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('controlled.resolvedToast'));
        this.resolveVisible.set(false);
        this.loadDiscrepancies();
        this.loadReconciliations();
      },
      error: (error: { message?: string }) =>
        this.resolveError.set(writeErrorMessage(this.translate, error, this.translate.instant('controlled.resolveError'))),
    });
  }

  private loadRegister(): void {
    const locationId = this.locationId();
    const productId = this.productId();

    if (!locationId || !productId) {
      this.register.set(null);
      return;
    }

    this.controlledService
      .register(locationId, productId, this.periodStart().toISOString(), this.periodEnd().toISOString())
      .subscribe({
        next: (register) => this.register.set(register),
        error: () => this.register.set(null),
      });
  }

  private loadReconciliations(): void {
    this.controlledService
      .reconciliations({
        pharmacyLocationId: this.locationId() ?? undefined,
        medicationProductId: this.productId() ?? undefined,
      })
      .subscribe({
        next: (rows) => this.reconciliations.set(rows),
        error: () => this.reconciliations.set([]),
      });
  }

  private loadDiscrepancies(): void {
    this.controlledService.discrepancies().subscribe({
      next: (rows) => this.discrepancies.set(rows),
      error: () => this.discrepancies.set([]),
    });
  }
}

function startOfToday(): Date {
  const now = new Date();
  return new Date(now.getFullYear(), now.getMonth(), now.getDate());
}

function endOfToday(): Date {
  const now = new Date();
  return new Date(now.getFullYear(), now.getMonth(), now.getDate(), 23, 59, 59);
}
