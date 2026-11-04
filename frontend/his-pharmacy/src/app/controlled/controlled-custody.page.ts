import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyLookupItem, PharmacyReferenceService } from '../shared/pharmacy-reference.service';
import {
  ControlledAccessRecord,
  ControlledAuthorization,
  ControlledDestruction,
  destructionNextStep,
  destructionTone,
} from './controlled.models';
import { ControlledDrugService } from './controlled.service';

/**
 * Controlled-drug custody (spec §22, §47; HIS-090).
 *
 * Three things a regulator asks for and one a diversion investigation starts from: who is authorized
 * where, where every quantity destined for destruction currently is, and who has been reading or
 * exporting the register. The access log is the unusual one — it records reads, which the ordinary
 * action audit never sees, and which is exactly what somebody taking the whole register home looks
 * like.
 */
@Component({
  selector: 'his-pharmacy-controlled-custody-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AutoCompleteModule,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    InputNumberModule,
    SelectModule,
    TextareaModule,
    DatePipe,
    FormsModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    TabsModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="custody">
        <header class="custody__header">
          <div>
            <h1>{{ 'custody.title' | translate }}</h1>
            <p class="custody__subtitle">{{ 'custody.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-tabs value="matrix">
          <p-tablist>
            <p-tab value="matrix">{{ 'custody.matrixTab' | translate }}</p-tab>
            <p-tab value="destructions">{{ 'custody.destructionsTab' | translate }}</p-tab>
            <p-tab value="access">{{ 'custody.accessTab' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="matrix">
              <p-message severity="info" [closable]="false">
                {{ (authorizations().length ? 'custody.matrixInForce' : 'custody.matrixEmpty') | translate }}
              </p-message>

              <gl-data-table [items]="authorizations()" [columns]="authorizationColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'" [rowActions]="authorizationRowActions()" />
            </p-tabpanel>

            <p-tabpanel value="destructions">
              @if (canDestroy()) {
                <div class="custody__actions">
                  <p-button icon="pi pi-plus" [label]="'custody.collectForDestruction' | translate" (onClick)="openDialog('collect')" />
                </div>
              }
              <gl-data-table [items]="destructions()" [columns]="destructionColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'">
                <ng-template glCell="medication" let-row>
                  {{ row.medicationName }}
                  <span class="custody__meta">{{ row.pharmacyLocationName }}</span>
                </ng-template>
                <ng-template glCell="status" let-row>
                  <p-tag [severity]="toneOf(row.status)" [value]="'custody.statuses.' + row.status | translate" />
                </ng-template>
                <ng-template glCell="collected" let-row>
                  {{ row.collectedAt | date: 'yyyy-MM-dd HH:mm' }}
                  <span class="custody__meta">
                    {{ row.collectedByName }} · {{ 'custody.witnessed' | translate }} {{ row.collectionWitnessName }}
                  </span>
                </ng-template>
                <ng-template glCell="destroyed" let-row>
                  @if (row.destroyedAt) {
                    {{ row.destroyedAt | date: 'yyyy-MM-dd HH:mm' }}
                    <span class="custody__meta">
                      {{ row.destroyedByName }} · {{ 'custody.witnessed' | translate }} {{ row.destructionWitnessName }}
                    </span>
                  } @else {
                    —
                  }
                </ng-template>
                <ng-template glCell="nextStep" let-row>
                  @if (nextStepOf(row); as step) {
                    @if (canDestroy()) {
                      <p-button
                        size="small"
                        [severity]="step === 'destroy' ? 'danger' : 'secondary'"
                        [label]="'custody.nextSteps.' + step | translate"
                        (onClick)="openDialog(step === 'destroy' ? 'destroy' : 'hold', row)"
                      />
                    } @else {
                      <p-tag severity="warn" [value]="'custody.nextSteps.' + step | translate" />
                    }
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>

            <p-tabpanel value="access">
              <p-message severity="info" [closable]="false">{{ 'custody.accessNotice' | translate }}</p-message>

              <gl-data-table [items]="accessLog()" [columns]="accessColumns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'">
                <ng-template glCell="what" let-row>
                  {{ 'custody.kinds.' + row.kind | translate }}
                  @if (row.patientName) {
                    <span class="custody__meta">{{ row.patientName }}</span>
                  } @else if (row.pharmacyLocationName) {
                    <span class="custody__meta">{{ row.pharmacyLocationName }}</span>
                  }
                </ng-template>
                <ng-template glCell="range" let-row>
                  @if (row.fromDate && row.toDate) {
                    {{ row.fromDate | date: 'yyyy-MM-dd' }} – {{ row.toDate | date: 'yyyy-MM-dd' }}
                  } @else {
                    —
                  }
                </ng-template>
              </gl-data-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>

      <p-dialog
        [visible]="dialog() !== null"
        (visibleChange)="$event ? null : closeDialog()"
        [modal]="true"
        [header]="dialogTitle() | translate"
        [style]="{ width: 'min(36rem, 95vw)' }"
      >
        <div class="custody__dialog">
          @if (dialogError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          @if (dialog() === 'collect') {
            <label class="custody__field" for="custody-location">
              <span>{{ 'destruction.location' | translate }} <span aria-hidden="true">*</span></span>
              <p-select inputId="custody-location" [ngModel]="locationId()" (ngModelChange)="locationId.set($event)" [options]="locations()"
                optionLabel="nameEn" optionValue="id" [filter]="true" filterBy="nameEn,code" appendTo="body" fluid />
            </label>
            <label class="custody__field" for="custody-product">
              <span>{{ 'products.medication' | translate }} <span aria-hidden="true">*</span></span>
              <p-autocomplete inputId="custody-product" [ngModel]="product()" (ngModelChange)="product.set($event)" [suggestions]="productSuggestions()"
                (completeMethod)="searchProducts($event)" [forceSelection]="true" [delay]="250" [showClear]="true" optionLabel="brandNameEn" appendTo="body" fluid />
            </label>
            <label class="custody__field" for="custody-quantity">
              <span>{{ 'custody.quantity' | translate }} <span aria-hidden="true">*</span></span>
              <p-inputnumber inputId="custody-quantity" [ngModel]="quantity()" (ngModelChange)="quantity.set($event)" [min]="0" [maxFractionDigits]="4" fluid />
            </label>
            <label class="custody__field" for="custody-reason">
              <span>{{ 'destruction.reason' | translate }} <span aria-hidden="true">*</span></span>
              <p-select inputId="custody-reason" [ngModel]="reasonId()" (ngModelChange)="reasonId.set($event)" [options]="reasons()"
                optionLabel="nameEn" optionValue="id" appendTo="body" fluid />
            </label>
          }

          @if (dialog() === 'collect' || dialog() === 'destroy') {
            <label class="custody__field" for="custody-witness">
              <span>{{ 'returns.witness' | translate }} <span aria-hidden="true">*</span></span>
              <p-autocomplete inputId="custody-witness" [ngModel]="witness()" (ngModelChange)="witness.set($event)" [suggestions]="staffSuggestions()"
                (completeMethod)="searchStaff($event)" [forceSelection]="true" [delay]="250" [showClear]="true" optionLabel="name" appendTo="body" fluid />
              <span class="custody__meta">{{ (dialog() === 'destroy' ? 'custody.destructionWitnessHint' : 'custody.collectionWitnessHint') | translate }}</span>
            </label>
          }

          @if (dialog() === 'hold') {
            <label class="custody__field" for="custody-store">
              {{ 'custody.destructionStoreReference' | translate }}
              <input pInputText id="custody-store" [ngModel]="storeReference()" (ngModelChange)="storeReference.set($event)" />
            </label>
          }

          @if (dialog() === 'destroy') {
            <label class="custody__field" for="custody-method">
              {{ 'destruction.method' | translate }}
              <p-select inputId="custody-method" [ngModel]="methodId()" (ngModelChange)="methodId.set($event)" [options]="methods()"
                optionLabel="nameEn" optionValue="id" [showClear]="true" appendTo="body" fluid />
            </label>
            <label class="custody__field" for="custody-certificate">
              {{ 'custody.certificate' | translate }}
              <input pInputText id="custody-certificate" [ngModel]="certificate()" (ngModelChange)="certificate.set($event)" />
            </label>
          }

          @if (dialog() === 'collect') {
            <label class="custody__field" for="custody-notes">
              {{ 'custody.notes' | translate }}
              <textarea pTextarea id="custody-notes" rows="2" [ngModel]="notes()" (ngModelChange)="notes.set($event)"></textarea>
            </label>
          }
        </div>

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeDialog()" />
          <p-button
            [severity]="dialog() === 'destroy' ? 'danger' : 'primary'"
            [label]="dialogTitle() | translate"
            [loading]="submitting()"
            [disabled]="!canSubmit()"
            (onClick)="submit()"
          />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './controlled-custody.page.scss',
  providers: [DatePipe],
})
export class ControlledCustodyPage {
  private readonly controlled = inject(ControlledDrugService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  protected readonly authorizations = signal<ControlledAuthorization[]>([]);
  protected readonly destructions = signal<ControlledDestruction[]>([]);
  protected readonly accessLog = signal<ControlledAccessRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly canAuthorize = computed(() => this.permissions.hasPermission('pharmacy:controlled:authorize'));
  protected readonly canDestroy = computed(() => this.permissions.hasPermission('pharmacy:controlled:destroy'));

  private readonly locationService = inject(LocationService);
  private readonly productService = inject(ProductService);
  private readonly queueService = inject(QueueService);
  private readonly reference = inject(PharmacyReferenceService);

  /** Which step of the custody chain the dialog records; null when closed. */
  protected readonly dialog = signal<'collect' | 'hold' | 'destroy' | null>(null);
  protected readonly target = signal<ControlledDestruction | null>(null);
  protected readonly submitting = signal(false);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly reasons = signal<PharmacyLookupItem[]>([]);
  protected readonly methods = signal<PharmacyLookupItem[]>([]);
  protected readonly productSuggestions = signal<MedicationProduct[]>([]);
  protected readonly staffSuggestions = signal<PharmacyStaffMember[]>([]);

  protected readonly locationId = signal<string | null>(null);
  protected readonly product = signal<MedicationProduct | null>(null);
  protected readonly quantity = signal<number | null>(null);
  protected readonly reasonId = signal<string | null>(null);
  protected readonly witness = signal<PharmacyStaffMember | null>(null);
  protected readonly notes = signal('');
  protected readonly storeReference = signal('');
  protected readonly methodId = signal<string | null>(null);
  protected readonly certificate = signal('');

  protected readonly dialogTitle = computed(() => {
    switch (this.dialog()) {
      case 'hold':
        return 'custody.nextSteps.moveToStore';
      case 'destroy':
        return 'custody.nextSteps.destroy';
      default:
        return 'custody.collectForDestruction';
    }
  });

  /** Mirrors the server's required fields so the button says what is missing; the server still decides. */
  protected readonly canSubmit = computed(() => {
    if (this.submitting()) {
      return false;
    }
    switch (this.dialog()) {
      case 'collect':
        return !!this.locationId() && !!this.product() && (this.quantity() ?? 0) > 0 && !!this.reasonId() && !!this.witness();
      case 'hold':
        return true;
      case 'destroy':
        return !!this.witness();
      default:
        return false;
    }
  });

  protected readonly toneOf = destructionTone;
  protected readonly nextStepOf = destructionNextStep;

  protected readonly authorizationColumns = computed<DataTableColumn<ControlledAuthorization>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'role', header: this.translate.instant('custody.role'), alwaysVisible: true, cell: (row) => row.roleName },
      { key: 'location', header: this.translate.instant('custody.location'), cell: (row) => row.pharmacyLocationName || this.translate.instant('custody.everyLocation') },
      { key: 'schedule', header: this.translate.instant('custody.schedule'), cell: (row) => row.controlledCategoryName || this.translate.instant('custody.everySchedule') },
      { key: 'effectiveFrom', header: this.translate.instant('custody.effectiveFrom'), cell: (row) => this.datePipe.transform(row.effectiveFrom, 'yyyy-MM-dd') ?? '' },
      { key: 'effectiveTo', header: this.translate.instant('custody.effectiveTo'), cell: (row) => (row.effectiveTo ? this.datePipe.transform(row.effectiveTo, 'yyyy-MM-dd') ?? '' : this.translate.instant('custody.openEnded')) },
    ];
  });

  protected readonly authorizationRowActions = computed<DataTableRowAction<ControlledAuthorization>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('custody.withdraw'),
        severity: 'danger',
        disabled: () => !this.canAuthorize(),
        onClick: (row) => this.withdraw(row),
      },
    ];
  });

  protected readonly destructionColumns = computed<DataTableColumn<ControlledDestruction>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('custody.medication'), alwaysVisible: true, exportable: false },
      { key: 'quantity', header: this.translate.instant('custody.quantity'), cell: (row) => String(row.quantity) },
      { key: 'status', header: this.translate.instant('custody.status'), exportable: false },
      { key: 'collected', header: this.translate.instant('custody.collected'), exportable: false },
      { key: 'destroyed', header: this.translate.instant('custody.destroyed'), exportable: false },
      { key: 'certificate', header: this.translate.instant('custody.certificate'), cell: (row) => row.certificateReference || '—' },
      { key: 'nextStep', header: '', exportable: false },
    ];
  });

  protected readonly accessColumns = computed<DataTableColumn<ControlledAccessRecord>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'when', header: this.translate.instant('custody.when'), alwaysVisible: true, cell: (row) => this.datePipe.transform(row.accessedAt, 'yyyy-MM-dd HH:mm') ?? '' },
      { key: 'who', header: this.translate.instant('custody.who'), cell: (row) => row.userName },
      { key: 'what', header: this.translate.instant('custody.what'), exportable: false },
      { key: 'range', header: this.translate.instant('custody.range'), exportable: false },
      { key: 'rows', header: this.translate.instant('custody.rows'), cell: (row) => `${row.rowCount}${row.format ? ' · ' + row.format : ''}` },
    ];
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.controlled.authorizations().subscribe({
      next: (rows) => {
        this.authorizations.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('custody.loadError'));
        this.loading.set(false);
      },
    });

    this.controlled.destructions().subscribe({
      next: (rows) => this.destructions.set(rows),
      error: () => this.destructions.set([]),
    });

    this.controlled.accessLog().subscribe({
      next: (rows) => this.accessLog.set(rows),
      error: () => this.accessLog.set([]),
    });
  }

  protected openDialog(kind: 'collect' | 'hold' | 'destroy', row: ControlledDestruction | null = null): void {
    this.target.set(row);
    this.dialogError.set(null);
    this.locationId.set(null);
    this.product.set(null);
    this.quantity.set(null);
    this.reasonId.set(null);
    this.witness.set(null);
    this.notes.set('');
    this.storeReference.set('');
    this.methodId.set(null);
    this.certificate.set('');
    this.dialog.set(kind);

    if (kind === 'collect') {
      this.locationService.list({ isActive: true }).subscribe({ next: (rows) => this.locations.set(rows), error: () => this.locations.set([]) });
      this.reference.lookup('reason-pharmacy-waste', null, 50).subscribe({ next: (rows) => this.reasons.set(rows), error: () => this.reasons.set([]) });
    }
    if (kind === 'destroy') {
      this.reference.lookup('controlled-destruction-method', null, 50).subscribe({ next: (rows) => this.methods.set(rows), error: () => this.methods.set([]) });
    }
  }

  protected closeDialog(): void {
    this.dialog.set(null);
    this.target.set(null);
  }

  protected searchProducts(event: { query: string }): void {
    this.productService.list({ search: event.query, isActive: true, limit: 20 }).subscribe({
      next: (products) => this.productSuggestions.set(products),
      error: () => this.productSuggestions.set([]),
    });
  }

  protected searchStaff(event: { query: string }): void {
    this.queueService.searchStaff(event.query).subscribe({
      next: (staff) => this.staffSuggestions.set(staff),
      error: () => this.staffSuggestions.set([]),
    });
  }

  /**
   * Each step of the chain is a separate, separately witnessed act (HIS-090): collection takes the
   * quantity off the shelf into quarantine, holding records the destruction store, destruction posts the
   * disposal with a second, independent witness. The server enforces authorization and witness rules.
   */
  protected submit(): void {
    if (!this.canSubmit()) {
      return;
    }
    const kind = this.dialog();
    const row = this.target();
    this.submitting.set(true);
    this.dialogError.set(null);

    const request =
      kind === 'collect'
        ? this.controlled.collectForDestruction({
            pharmacyLocationId: this.locationId() as string,
            medicationProductId: (this.product() as MedicationProduct).id,
            quantity: this.quantity() as number,
            witnessUserId: (this.witness() as PharmacyStaffMember).id,
            reasonItemId: this.reasonId() as string,
            notes: this.notes().trim() || null,
          })
        : kind === 'hold' && row
          ? this.controlled.holdForDestruction(row.id, this.storeReference().trim() || null)
          : row
            ? this.controlled.destroy(row.id, (this.witness() as PharmacyStaffMember).id, this.methodId(), this.certificate().trim() || null)
            : null;

    if (!request) {
      this.submitting.set(false);
      return;
    }

    request.subscribe({
      next: () => {
        this.submitting.set(false);
        this.toastService.success(this.translate.instant(`custody.done.${kind}`));
        this.closeDialog();
        this.load();
      },
      error: (error: { message?: string }) => {
        this.submitting.set(false);
        this.dialogError.set(error?.message || this.translate.instant('custody.actionFailed'));
      },
    });
  }

  protected withdraw(row: ControlledAuthorization): void {
    this.controlled.withdrawAuthorization(row.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('custody.withdrawn'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('custody.withdrawError')),
    });
  }
}
