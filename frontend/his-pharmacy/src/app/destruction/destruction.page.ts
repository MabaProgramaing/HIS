import { DecimalPipe } from '@angular/common';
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
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  DISPOSAL_METHODS,
  DISPOSAL_REASONS,
  DestructionBatch,
  DestructionBatchLine,
  DestructionBatchStatus,
  DestructionNextStep,
  DisposalMethod,
  DisposalReason,
  destructionNextStep,
} from './destruction.models';
import { DestructionService } from './destruction.service';

/**
 * The destruction register (spec §28; HIS-124 built the endpoints, HIS-167 the screen).
 *
 * <p>
 * The spine is <b>open → add lines → authorise → destroy → file the certificate</b>, and the register is
 * built around <em>what each batch is waiting for</em> rather than around its status. The two are not the
 * same thing: a destroyed batch still owes its certificate, which is the document a regulator asks for and
 * the one most easily forgotten once the stock has gone.
 * </p>
 *
 * <p>
 * Authorising and destroying are deliberately separate actions with separate permissions, and the witness
 * is named at authorisation. Whether a witness is <em>required</em> is the server's decision — it refuses
 * an authoriser who names themselves — so this page collects the name and shows the refusal rather than
 * re-implementing the rule where it could drift.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-destruction-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    AutoCompleteModule,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="destruction">
        <header class="destruction__header">
          <div>
            <h1>{{ 'destruction.title' | translate }}</h1>
            <p class="destruction__subtitle">{{ 'destruction.subtitle' | translate }}</p>
          </div>
          <div class="destruction__header-actions">
            <p-select
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusFilterChange($event)"
              [options]="statusOptions"
              [placeholder]="'destruction.allStatuses' | translate"
              [showClear]="true"
              optionLabel="label"
              optionValue="value"
              styleClass="destruction__filter"
            />
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
            @if (canWrite()) {
              <p-button icon="pi pi-plus" [label]="'destruction.open' | translate" (onClick)="openCreate()" />
            }
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <gl-data-table [items]="batches()" [columns]="columns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'" [rowActions]="rowActions()">
          <ng-template glCell="batch" let-batch>
            {{ batch.number }}
            <div class="destruction__meta">{{ batch.createdOn.slice(0, 10) }} · {{ batch.createdByName }}</div>
          </ng-template>
          <ng-template glCell="status" let-batch>
            <p-tag [severity]="statusSeverity(batch.status)" [value]="'destruction.statuses.' + batch.status | translate" />
            @if (batch.witnessName) {
              <div class="destruction__meta">{{ 'returns.witness' | translate }} {{ batch.witnessName }}</div>
            }
          </ng-template>
          <ng-template glCell="waitingFor" let-batch>
            <span [class.destruction__alert]="nextStep(batch) === 'FileCertificate'">
              {{ 'destruction.steps.' + nextStep(batch) | translate }}
            </span>
          </ng-template>
        </gl-data-table>
      </div>

      <!-- Raising a batch: the location decides which warehouse the stock leaves. -->
      <p-dialog
        [visible]="creating()"
        (visibleChange)="$event ? null : closeCreate()"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'destruction.open' | translate"
      >
        <div class="destruction__dialog">
          <label class="destruction__field" for="destruction-location">
            <span>{{ 'destruction.location' | translate }} <span aria-hidden="true">*</span></span>
            <p-select
              inputId="destruction-location"
              [ngModel]="newLocationId()"
              (ngModelChange)="newLocationId.set($event)"
              [options]="locations()"
              optionLabel="nameEn"
              optionValue="id"
              [filter]="true"
              filterBy="nameEn,code"
              fluid
            />
          </label>

          <label class="destruction__field" for="destruction-method">
            <span>{{ 'destruction.method' | translate }} <span aria-hidden="true">*</span></span>
            <p-select
              inputId="destruction-method"
              [ngModel]="newMethod()"
              (ngModelChange)="newMethod.set($event)"
              [options]="methodOptions"
              optionLabel="label"
              optionValue="value"
              fluid
            />
            <span class="destruction__hint">{{ 'destruction.methodHint' | translate }}</span>
          </label>

          <label class="destruction__field" for="destruction-notes">
            {{ 'common.notes' | translate }}
            <textarea
              pTextarea
              id="destruction-notes"
              rows="2"
              [ngModel]="newNotes()"
              (ngModelChange)="newNotes.set($event)"
            ></textarea>
          </label>

          @if (dialogError(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }
        </div>

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeCreate()" />
          <p-button [label]="'destruction.open' | translate" [disabled]="submitting() || !newLocationId()" (onClick)="open()" />
        </ng-template>
      </p-dialog>

      <!-- One batch, its lines, and whichever of the four actions it is currently owed. -->
      <p-dialog
        [visible]="!!selected()"
        (visibleChange)="$event ? null : close()"
        [modal]="true"
        [style]="{ width: '60rem' }"
        [header]="selected()?.number ?? ''"
      >
        @if (selected(); as batch) {
          <div class="destruction__dialog">
            <p class="destruction__meta">
              {{ batch.locationName }} · {{ 'destruction.methods.' + batch.method | translate }} ·
              {{ 'destruction.statuses.' + batch.status | translate }}
            </p>

            @if (batch.destroyedAt) {
              <p class="destruction__meta">
                {{ 'destruction.destroyedBy' | translate }} {{ batch.destroyedByName }} ·
                {{ batch.destroyedAt.slice(0, 16).replace('T', ' ') }}
              </p>
            }

            <gl-data-table [items]="batch.lines" [columns]="lineColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="lot" let-line>
                {{ line.lotNumber ?? '—' }}
                @if (line.expiryDate) {
                  <div class="destruction__meta">{{ line.expiryDate }}</div>
                }
              </ng-template>
              <ng-template glCell="reason" let-line>
                {{ 'destruction.reasons.' + line.reason | translate }}
                @if (line.reasonName) {
                  <div class="destruction__meta">{{ line.reasonName }}</div>
                }
              </ng-template>
              <ng-template glCell="posted" let-line>
                <!-- The ledger row is the evidence the stock actually left, which is not the same as the
                     batch saying Destroyed. -->
                @if (line.inventoryTransactionId) {
                  <i class="pi pi-check" aria-hidden="true"></i>
                } @else {
                  —
                }
              </ng-template>
            </gl-data-table>

            @if (batch.status === 'Draft' && canWrite()) {
              <section class="destruction__add">
                <h2>{{ 'destruction.addLine' | translate }}</h2>
                <div class="destruction__add-grid">
                  <label class="destruction__field" for="destruction-product">
                    <span>{{ 'products.medication' | translate }} <span aria-hidden="true">*</span></span>
                    <p-autocomplete
                      inputId="destruction-product"
                      [ngModel]="lineProduct()"
                      (ngModelChange)="lineProduct.set($event)"
                      [suggestions]="productSuggestions()"
                      (completeMethod)="searchProducts($event)"
                      [forceSelection]="true"
                      [delay]="250"
                      [showClear]="true"
                      optionLabel="brandNameEn"
                      fluid
                    />
                  </label>

                  <label class="destruction__field" for="destruction-quantity">
                    <span>{{ 'destruction.quantity' | translate }} <span aria-hidden="true">*</span></span>
                    <p-inputnumber
                      inputId="destruction-quantity"
                      [ngModel]="lineQuantity()"
                      (ngModelChange)="lineQuantity.set($event)"
                      [min]="0"
                      [maxFractionDigits]="4"
                      fluid
                    />
                  </label>

                  <label class="destruction__field" for="destruction-reason">
                    <span>{{ 'destruction.reason' | translate }} <span aria-hidden="true">*</span></span>
                    <p-select
                      inputId="destruction-reason"
                      [ngModel]="lineReason()"
                      (ngModelChange)="lineReason.set($event)"
                      [options]="reasonOptions"
                      optionLabel="label"
                      optionValue="value"
                      fluid
                    />
                  </label>
                </div>
                <p-button
                  [label]="'destruction.addLine' | translate"
                  [disabled]="submitting() || !lineProduct() || !lineQuantity()"
                  (onClick)="addLine()"
                />
              </section>
            }

            @if (batch.status === 'Draft' && batch.lineCount > 0 && canAuthorise()) {
              <section class="destruction__add">
                <h2>{{ 'destruction.authorise' | translate }}</h2>
                <label class="destruction__field" for="destruction-witness">
                  {{ 'returns.witness' | translate }}
                  <p-autocomplete
                    inputId="destruction-witness"
                    [ngModel]="witness()"
                    (ngModelChange)="witness.set($event)"
                    [suggestions]="staffSuggestions()"
                    (completeMethod)="searchStaff($event)"
                    [forceSelection]="true"
                    [delay]="250"
                    [showClear]="true"
                    optionLabel="name"
                    fluid
                  />
                  <!-- Says what the server enforces rather than enforcing it here as well. -->
                  <span class="destruction__hint">{{ 'destruction.witnessHint' | translate }}</span>
                </label>
                <p-button
                  [label]="'destruction.authorise' | translate"
                  [disabled]="submitting()"
                  (onClick)="authorise()"
                />
              </section>
            }

            @if (batch.status === 'Authorised' && canAuthorise()) {
              <section class="destruction__add">
                <h2>{{ 'destruction.destroy' | translate }}</h2>
                <p class="destruction__warning">{{ 'destruction.destroyWarning' | translate }}</p>
                <p-button
                  severity="danger"
                  [label]="'destruction.destroy' | translate"
                  [disabled]="submitting()"
                  (onClick)="destroy()"
                />
              </section>
            }

            @if (batch.status === 'Destroyed' && canWrite()) {
              <section class="destruction__add">
                <h2>{{ 'destruction.certificate' | translate }}</h2>
                @if (batch.certificateAttachmentId) {
                  <p class="destruction__meta">
                    {{ 'destruction.certificateFiled' | translate }} {{ batch.certificateReference ?? batch.certificateAttachmentId }}
                  </p>
                } @else {
                  <!-- Deliberately an identifier rather than a file picker. See the LOG: the attachment
                       owner enum has no waste-destruction member, so the document cannot be uploaded
                       against this batch without a backend change, which this task may not make. -->
                  <p class="destruction__hint">{{ 'destruction.certificateHint' | translate }}</p>
                  <label class="destruction__field" for="destruction-certificate">
                    {{ 'destruction.certificateId' | translate }}
                    <input
                      pInputText
                      id="destruction-certificate"
                      [ngModel]="certificateId()"
                      (ngModelChange)="certificateId.set($event)"
                    />
                  </label>
                  <p-button
                    [label]="'destruction.fileCertificate' | translate"
                    [disabled]="submitting() || !certificateId()"
                    (onClick)="attachCertificate()"
                  />
                }
              </section>
            }

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'destruction.close' | translate" (onClick)="close()" />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './destruction.page.scss',
  providers: [DecimalPipe],
})
export class DestructionPage {
  private readonly destructionService = inject(DestructionService);
  private readonly locationService = inject(LocationService);
  private readonly productService = inject(ProductService);
  private readonly queueService = inject(QueueService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly batches = signal<DestructionBatch[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly selected = signal<DestructionBatch | null>(null);
  protected readonly statusFilter = signal<DestructionBatchStatus | null>(null);

  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly creating = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly newLocationId = signal<string | null>(null);
  protected readonly newMethod = signal<DisposalMethod>('Incineration');
  protected readonly newNotes = signal<string | null>(null);

  protected readonly lineProduct = signal<MedicationProduct | null>(null);
  protected readonly lineQuantity = signal<number | null>(null);
  protected readonly lineReason = signal<DisposalReason>('Expired');
  protected readonly productSuggestions = signal<MedicationProduct[]>([]);

  protected readonly witness = signal<PharmacyStaffMember | null>(null);
  protected readonly staffSuggestions = signal<PharmacyStaffMember[]>([]);
  protected readonly certificateId = signal<string | null>(null);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:destruction:write'));

  /** Authorising and destroying are one permission, and it is not the one that raises a batch. */
  protected readonly canAuthorise = computed(() =>
    this.permissionService.hasPermission('pharmacy:destruction:authorise'),
  );

  protected readonly statusOptions: { label: string; value: DestructionBatchStatus }[] = (
    ['Draft', 'Authorised', 'Destroyed', 'Cancelled'] as DestructionBatchStatus[]
  ).map((value) => ({ label: `destruction.statuses.${value}`, value }));

  protected readonly methodOptions: { label: string; value: DisposalMethod }[] = DISPOSAL_METHODS.map((value) => ({
    label: `destruction.methods.${value}`,
    value,
  }));

  protected readonly reasonOptions: { label: string; value: DisposalReason }[] = DISPOSAL_REASONS.map((value) => ({
    label: `destruction.reasons.${value}`,
    value,
  }));

  protected readonly columns = computed<DataTableColumn<DestructionBatch>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'batch', header: this.translate.instant('destruction.batch'), alwaysVisible: true, exportable: false },
      { key: 'location', header: this.translate.instant('destruction.location'), cell: (row) => row.locationName },
      { key: 'method', header: this.translate.instant('destruction.method'), cell: (row) => this.translate.instant('destruction.methods.' + row.method) },
      { key: 'lines', header: this.translate.instant('destruction.lines'), cell: (row) => String(row.lineCount) },
      { key: 'quantity', header: this.translate.instant('destruction.quantity'), cell: (row) => this.decimalPipe.transform(row.totalQuantity, '1.0-2') ?? '' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'waitingFor', header: this.translate.instant('destruction.waitingFor'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<DestructionBatch>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-eye',
        label: this.translate.instant('destruction.review'),
        onClick: (row) => this.select(row),
      },
    ];
  });

  protected readonly lineColumns = computed<DataTableColumn<DestructionBatchLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('products.medication'), alwaysVisible: true, cell: (row) => row.productName },
      { key: 'lot', header: this.translate.instant('review.lot'), exportable: false },
      { key: 'quantity', header: this.translate.instant('destruction.quantity'), cell: (row) => this.decimalPipe.transform(row.quantity, '1.0-2') ?? '' },
      { key: 'reason', header: this.translate.instant('destruction.reason'), exportable: false },
      { key: 'posted', header: this.translate.instant('destruction.posted'), exportable: false },
    ];
  });

  constructor() {
    this.load();

    this.locationService.list({ isActive: true }).subscribe({
      next: (locations) => this.locations.set(locations),
      error: () => this.locations.set([]),
    });
  }

  protected nextStep(batch: DestructionBatch): DestructionNextStep {
    return destructionNextStep(batch);
  }

  protected statusSeverity(status: DestructionBatchStatus): 'success' | 'danger' | 'warn' | 'secondary' {
    switch (status) {
      case 'Destroyed':
        return 'success';
      case 'Authorised':
        return 'warn';
      case 'Cancelled':
        return 'secondary';
      default:
        return 'danger';
    }
  }

  protected onStatusFilterChange(status: DestructionBatchStatus | null): void {
    this.statusFilter.set(status);
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.destructionService.batches({ status: this.statusFilter() }).subscribe({
      next: (batches) => {
        this.batches.set(batches);
        this.loading.set(false);

        // Keep the open dialog on the refreshed row rather than on the copy it was opened with, so an
        // action's result is visible without closing and reopening.
        const open = this.selected();

        if (open) {
          this.selected.set(batches.find((batch) => batch.id === open.id) ?? null);
        }
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('destruction.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected openCreate(): void {
    this.creating.set(true);
    this.dialogError.set(null);
    this.newLocationId.set(null);
    this.newMethod.set('Incineration');
    this.newNotes.set(null);
  }

  protected closeCreate(): void {
    this.creating.set(false);
    this.dialogError.set(null);
  }

  protected select(batch: DestructionBatch): void {
    this.selected.set(batch);
    this.dialogError.set(null);
    this.lineProduct.set(null);
    this.lineQuantity.set(null);
    this.lineReason.set('Expired');
    this.witness.set(null);
    this.certificateId.set(null);
  }

  protected close(): void {
    this.selected.set(null);
    this.dialogError.set(null);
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

  protected open(): void {
    const pharmacyLocationId = this.newLocationId();

    if (!pharmacyLocationId) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.destructionService
      .open(
        { pharmacyLocationId, method: this.newMethod(), notes: this.newNotes()?.trim() || null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('destruction.openedToast'));
          this.submitting.set(false);
          this.closeCreate();
          this.load();
        },
        error: (error: { message?: string }) => this.fail(error),
      });
  }

  protected addLine(): void {
    const batch = this.selected();
    const product = this.lineProduct();
    const quantity = this.lineQuantity();

    if (!batch || !product || !quantity) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.destructionService
      .addLine(batch.id, {
        medicationProductId: product.id,
        quantity,
        reason: this.lineReason(),
        stockLotId: null,
        reasonItemId: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('destruction.lineAddedToast'));
          this.submitting.set(false);
          this.lineProduct.set(null);
          this.lineQuantity.set(null);
          this.load();
        },
        error: (error: { message?: string }) => this.fail(error),
      });
  }

  protected authorise(): void {
    const batch = this.selected();

    if (!batch) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.destructionService.authorise(batch.id, this.witness()?.id ?? null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('destruction.authorisedToast'));
        this.submitting.set(false);
        this.load();
      },
      error: (error: { message?: string }) => this.fail(error),
    });
  }

  protected destroy(): void {
    const batch = this.selected();

    if (!batch) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.destructionService.destroy(batch.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('destruction.destroyedToast'));
        this.submitting.set(false);
        this.load();
      },
      error: (error: { message?: string }) => this.fail(error),
    });
  }

  protected attachCertificate(): void {
    const batch = this.selected();
    const attachmentId = this.certificateId()?.trim();

    if (!batch || !attachmentId) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.destructionService.attachCertificate(batch.id, attachmentId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('destruction.certificateFiledToast'));
        this.submitting.set(false);
        this.certificateId.set(null);
        this.load();
      },
      error: (error: { message?: string }) => this.fail(error),
    });
  }

  /**
   * Every action fails the same way: the server's own message in the dialog, unchanged.
   *
   * These endpoints refuse for reasons the client cannot and should not predict — a controlled
   * medication in a waste batch, an authoriser naming themselves as witness, a line appended to a batch
   * somebody else has already authorised. Rewording any of those would make the page's explanation drift
   * from the rule that produced it.
   */
  private fail(error: { message?: string }): void {
    this.dialogError.set(error?.message || this.translate.instant('destruction.actionError'));
    this.submitting.set(false);
  }
}
