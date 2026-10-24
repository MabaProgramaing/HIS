import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {PermissionService, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { InputTextModule } from 'primeng/inputtext';
import { DatePickerModule } from 'primeng/datepicker';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { MessageModule } from 'primeng/message';
import { SkeletonModule } from 'primeng/skeleton';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { Observable } from 'rxjs';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryRowActionsComponent } from '../shared/inventory-row-actions.component';
import {
  CaptureQuotationLineInput,
  QuotationComparison,
  QuotationComparisonCell,
  Rfq,
  RFQ_INVITATION_RESPONSES,
  RfqInvitation,
  SupplierQuotation,
} from './rfq.models';
import { RfqService } from './rfq.service';

/**
 * P52: RFQ detail — lines, invited suppliers and their responses, the captured quotations, and the
 * side-by-side award comparison grid (spec §6.4). Awarding a line is done from the comparison cell.
 */
@Component({
  selector: 'his-inventory-rfq-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    InventoryFormDialogComponent,
    InventoryRowActionsComponent,
    ReactiveFormsModule,
    FormsModule,
    InputTextModule,
    DatePickerModule,
    CheckboxModule,
    SelectModule,
    MessageModule,
    SkeletonModule,
    TabsModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    CardModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (rfq(); as r) {
        <his-inventory-detail-page
          [title]="r.number"
          backLink="/rfqs"
          [backLabel]="'rfqs.backToList' | translate"
        >
          <ng-container detail-status>
            <p-tag severity="secondary" [value]="'rfqStatus.' + r.status | translate" />
            <p-tag severity="secondary" [value]="'v' + r.version" />
          </ng-container>

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'rfqs.responseDue' | translate }}</span>
              <span class="inventory-facts__value">
                {{ r.responseDueDate ? (r.responseDueDate | date: 'yyyy-MM-dd') : '&mdash;' }}
              </span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.createdAt' | translate }}</span>
              <span class="inventory-facts__value">{{ r.createdAt | date: 'medium' }}</span>
            </div>
            @if (r.sentAt) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'rfqs.sentAt' | translate }}</span>
                <span class="inventory-facts__value">{{ r.sentAt | date: 'medium' }}</span>
              </div>
            }
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'rfqs.invitedSuppliers' | translate }}</span>
              <span class="inventory-facts__value">{{ r.invitations.length }}</span>
            </div>
          </ng-container>

          <ng-container detail-banners>
            @if (r.notes) {
              <p-message severity="info" [closable]="false">{{ r.notes }}</p-message>
            }
          </ng-container>

          <!-- Comparison leads when there is one: everything else on this page is preparation, and
               the comparison is where the buying decision is actually made. It used to be the third
               of four stacked cards. -->
          <p-tabs [value]="hasComparison() ? 'comparison' : 'lines'">
            <p-tablist>
              @if (hasComparison()) {
                <p-tab value="comparison">{{ 'rfqs.comparison' | translate }}</p-tab>
              }
              <p-tab value="lines">
                {{ 'rfqs.lines' | translate }}
                <span class="inventory-tab-count">{{ r.lines.length }}</span>
              </p-tab>
              <p-tab value="suppliers">
                {{ 'rfqs.invitedSuppliers' | translate }}
                <span class="inventory-tab-count">{{ r.invitations.length }}</span>
              </p-tab>
              @if (quotations().length) {
                <p-tab value="quotations">
                  {{ 'rfqs.quotations' | translate }}
                  <span class="inventory-tab-count">{{ quotations().length }}</span>
                </p-tab>
              }
            </p-tablist>

            <p-tabpanels>
              @if (comparison(); as c) {
                @if (c.rows.length > 0) {
                  <p-tabpanel value="comparison">
                    <p class="inventory-section-hint">{{ 'rfqs.comparisonHint' | translate }}</p>

                    <div class="rfq-detail__comparison">
                      @for (row of c.rows; track row.rfqLineId) {
                        <div class="rfq-detail__comparison-row">
                          <h3 class="inventory-section-title">
                            {{ row.itemCode }} &mdash; {{ row.itemName }} ({{ row.quantity }})
                          </h3>
                          <p-table [value]="row.offers" styleClass="inventory-table">
                            <ng-template #header>
                              <tr>
                                <th>{{ 'rfqs.supplier' | translate }}</th>
                                <th class="inventory-numeric">{{ 'rfqs.unitPrice' | translate }}</th>
                                <th class="inventory-numeric">{{ 'rfqs.lineTotal' | translate }}</th>
                                <th class="inventory-numeric">{{ 'rfqs.leadTime' | translate }}</th>
                                <th>{{ 'rfqs.history' | translate }}</th>
                                <th>{{ 'rfqs.awardState' | translate }}</th>
                                <th></th>
                              </tr>
                            </ng-template>
                            <ng-template #body let-offer>
                              <tr [class.rfq-detail__offer--best]="isBestPrice(row.offers, offer)">
                                <td>
                                  {{ offer.supplierName }}
                                  @if (offer.isExpired) {
                                    <p-tag severity="danger" [value]="'rfqs.expired' | translate" />
                                  }
                                  @if (offer.isStaleVersion) {
                                    <p-tag severity="warn" [value]="'rfqs.staleVersion' | translate" />
                                  }
                                </td>
                                <td class="inventory-numeric">{{ offer.unitPrice | number: '1.2-4' }} {{ offer.currency }}</td>
                                <td class="inventory-numeric">{{ offer.lineTotal | number: '1.2-2' }}</td>
                                <td class="inventory-numeric">{{ offer.leadTimeDays !== null ? offer.leadTimeDays : '&mdash;' }}</td>
                                <td>
                                  @if (offer.onTimeDeliveryRate !== null) {
                                    {{ offer.onTimeDeliveryRate }}%
                                  } @else {
                                    <span class="inventory-identity__secondary">
                                      {{ 'rfqs.receiptsCount' | translate: { count: offer.priorReceiptCount } }}
                                    </span>
                                  }
                                </td>
                                <td><p-tag severity="secondary" [value]="'quotationAwardState.' + offer.awardState | translate" /></td>
                                <td>
                                  @if (
                                    offer.awardState === 'Pending' &&
                                    offer.isAvailable &&
                                    permissionService.hasPermission('inventory:quotations:award')
                                  ) {
                                    <p-button
                                      size="small"
                                      [label]="'rfqs.award' | translate"
                                      (onClick)="startAward(offer)"
                                      [loading]="acting()"
                                    />
                                  }
                                </td>
                              </tr>
                            </ng-template>
                          </p-table>
                        </div>
                      }
                    </div>
                  </p-tabpanel>
                }
              }

              <p-tabpanel value="lines">
                <p-table [value]="r.lines" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.item' | translate }}</th>
                      <th class="inventory-numeric">{{ 'rfqs.quantity' | translate }}</th>
                      <th>{{ 'rfqs.specNotes' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-line>
                    <tr>
                      <td>
                        <div class="inventory-identity">
                          <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                          <span class="inventory-identity__secondary">{{ line.itemName }}</span>
                        </div>
                      </td>
                      <td class="inventory-numeric">{{ line.quantity }}</td>
                      <td>{{ line.specNotes || '&mdash;' }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              <p-tabpanel value="suppliers">
                <p-table [value]="r.invitations" styleClass="inventory-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'common.name' | translate }}</th>
                      <th>{{ 'rfqs.response' | translate }}</th>
                      <th></th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-invitation>
                    <tr>
                      <td>
                        <div class="inventory-identity">
                          <span class="inventory-identity__primary">{{ invitation.supplierCode }}</span>
                          <span class="inventory-identity__secondary">{{ invitation.supplierName }}</span>
                        </div>
                      </td>
                      <td><p-tag severity="secondary" [value]="'rfqInvitationResponse.' + invitation.response | translate" /></td>
                      <td>
                        <!-- Until this existed every invitation read "Invited" forever, so a buyer
                             could not tell who had declined and the list's respondedCount was
                             permanently zero. -->
                        <his-inventory-row-actions [items]="invitationActions(invitation)" />
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              </p-tabpanel>

              @if (quotations().length > 0) {
                <p-tabpanel value="quotations">
                  <p-table [value]="quotations()" styleClass="inventory-table">
                    <ng-template #header>
                      <tr>
                        <th>{{ 'rfqs.number' | translate }}</th>
                        <th>{{ 'rfqs.supplier' | translate }}</th>
                        <th>{{ 'common.status' | translate }}</th>
                        <th>{{ 'rfqs.validUntil' | translate }}</th>
                        <th class="inventory-numeric">{{ 'rfqs.netTotal' | translate }}</th>
                      </tr>
                    </ng-template>
                    <ng-template #body let-q>
                      <tr>
                        <td>{{ q.number }}</td>
                        <td>{{ q.supplierName }}</td>
                        <td><p-tag severity="secondary" [value]="'quotationStatus.' + q.status | translate" /></td>
                        <td>{{ q.validUntil ? (q.validUntil | date: 'yyyy-MM-dd') : '&mdash;' }}</td>
                        <td class="inventory-numeric">{{ q.netTotal | number: '1.2-2' }} {{ q.currency }}</td>
                      </tr>
                    </ng-template>
                  </p-table>
                </p-tabpanel>
              }
            </p-tabpanels>
          </p-tabs>
        </his-inventory-detail-page>
      } @else if (loadError(); as error) {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ error }}</p>
          <a routerLink="/rfqs">{{ 'rfqs.backToList' | translate }}</a>
        </div>
      } @else {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      }

      <!-- Wide, because it is a grid rather than a field stack: the supplier's terms sit above one
           row per RFQ line. The rows come from the RFQ itself, so a supplier quotes against exactly
           what was asked for and cannot invent a line. -->
      <his-inventory-form-dialog
        [(visible)]="capturingQuotation"
        size="wide"
        [header]="'rfqs.captureQuotation' | translate"
        [saving]="acting()"
        [submitDisabled]="quotationForm.invalid || quotationIsIncomplete()"
        [submitLabel]="'rfqs.captureQuotation' | translate"
        (submitted)="submitQuotation()"
      >
        <div [formGroup]="quotationForm" class="inventory-control-grid">
          <label class="inventory-field" for="quotation-supplier">
            {{ 'rfqs.supplier' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="quotation-supplier"
              formControlName="supplierId"
              [options]="quotableSuppliers()"
              optionLabel="label"
              optionValue="value"
              [placeholder]="'rfqs.supplier' | translate"
            />
          </label>
          <label class="inventory-field" for="quotation-currency">
            {{ 'supplierContracts.currency' | translate }} <span aria-hidden="true">*</span>
            <input id="quotation-currency" pInputText formControlName="currency" maxlength="3" />
          </label>
          <label class="inventory-field" for="quotation-valid-from">
            {{ 'rfqs.validFrom' | translate }}
            <p-datepicker inputId="quotation-valid-from" formControlName="validFrom" dateFormat="yy-mm-dd" [showIcon]="true" />
          </label>
          <label class="inventory-field" for="quotation-valid-until">
            {{ 'rfqs.validUntil' | translate }}
            <p-datepicker inputId="quotation-valid-until" formControlName="validUntil" dateFormat="yy-mm-dd" [showIcon]="true" />
          </label>
          <label class="inventory-field" for="quotation-lead-time">
            {{ 'rfqs.leadTime' | translate }}
            <input id="quotation-lead-time" pInputText type="number" min="0" formControlName="leadTimeDays" />
          </label>
          <label class="inventory-field" for="quotation-reference">
            {{ 'rfqs.supplierReference' | translate }}
            <input id="quotation-reference" pInputText formControlName="supplierReference" />
          </label>
          <label class="inventory-field" for="quotation-payment-terms">
            {{ 'supplierContracts.paymentTerms' | translate }}
            <input id="quotation-payment-terms" pInputText formControlName="paymentTerms" />
          </label>
          <label class="inventory-field" for="quotation-delivery-terms">
            {{ 'supplierContracts.deliveryTerms' | translate }}
            <input id="quotation-delivery-terms" pInputText formControlName="deliveryTerms" />
          </label>
          <label class="inventory-field" for="quotation-tax">
            {{ 'rfqs.taxPercent' | translate }}
            <input id="quotation-tax" pInputText type="number" min="0" formControlName="taxPercent" />
          </label>
          <label class="inventory-field" for="quotation-discount">
            {{ 'rfqs.discountPercent' | translate }}
            <input id="quotation-discount" pInputText type="number" min="0" formControlName="discountPercent" />
          </label>
        </div>

        <section class="inventory-section">
          <h2 class="inventory-section-title">{{ 'rfqs.lines' | translate }}</h2>
          <p class="inventory-section-hint">{{ 'rfqs.captureQuotationHint' | translate }}</p>

          <p-table [value]="quotationLines()" dataKey="rfqLineId" styleClass="inventory-table">
            <ng-template #header>
              <tr>
                <th>{{ 'common.item' | translate }}</th>
                <th class="inventory-numeric">{{ 'rfqs.quantity' | translate }}</th>
                <th class="inventory-numeric">{{ 'rfqs.unitPrice' | translate }}</th>
                <th>{{ 'rfqs.available' | translate }}</th>
                <th>{{ 'common.notes' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-line>
              <tr>
                <td>
                  <div class="inventory-identity">
                    <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                    <span class="inventory-identity__secondary">{{ line.itemName }}</span>
                  </div>
                </td>
                <td class="inventory-numeric">{{ line.quantity }}</td>
                <td class="inventory-numeric">
                  <input
                    pInputText
                    type="number"
                    min="0"
                    step="0.0001"
                    class="rfq-detail__price-input"
                    [disabled]="!line.isAvailable"
                    [attr.aria-label]="'rfqs.unitPrice' | translate"
                    [ngModel]="line.unitPrice"
                    (ngModelChange)="updateQuotationLine(line.rfqLineId, { unitPrice: $event })"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </td>
                <td>
                  <p-checkbox
                    [binary]="true"
                    [ariaLabel]="'rfqs.available' | translate"
                    [ngModel]="line.isAvailable"
                    (ngModelChange)="updateQuotationLine(line.rfqLineId, { isAvailable: $event })"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </td>
                <td>
                  <input
                    pInputText
                    [attr.aria-label]="'common.notes' | translate"
                    [ngModel]="line.notes"
                    (ngModelChange)="updateQuotationLine(line.rfqLineId, { notes: $event })"
                    [ngModelOptions]="{ standalone: true }"
                  />
                </td>
              </tr>
            </ng-template>
          </p-table>
        </section>
      </his-inventory-form-dialog>

      <!-- Awarding used to send a null rationale. The reason to award one line to a dearer supplier
           is precisely that someone can explain it later, so the field is the point of the dialog. -->
      <his-inventory-form-dialog
        [visible]="awardTarget() !== null"
        (visibleChange)="!$event && awardTarget.set(null)"
        [header]="'rfqs.award' | translate"
        [saving]="acting()"
        [submitLabel]="'rfqs.award' | translate"
        (submitted)="confirmAward()"
      >
        <div [formGroup]="awardForm" class="inventory-control-grid">
          <label class="inventory-field" for="award-rationale">
            {{ 'rfqs.awardRationale' | translate }}
            <input id="award-rationale" pInputText formControlName="rationale" />
          </label>
          @if (canAwardExpired()) {
            <!-- Its own permission, so the override only exists for people who hold it. -->
            <label class="inventory-checkbox" for="award-allow-expired">
              <p-checkbox inputId="award-allow-expired" formControlName="allowExpired" [binary]="true" />
              {{ 'rfqs.allowExpired' | translate }}
            </label>
          }
        </div>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [(visible)]="amending"
        [header]="'rfqs.amend' | translate"
        [saving]="acting()"
        [submitLabel]="'rfqs.amend' | translate"
        (submitted)="submitAmend()"
      >
        <div [formGroup]="amendForm" class="inventory-control-grid">
          <label class="inventory-field" for="amend-due-date">
            {{ 'rfqs.responseDue' | translate }}
            <p-datepicker inputId="amend-due-date" formControlName="responseDueDate" dateFormat="yy-mm-dd" [showIcon]="true" />
          </label>
          <label class="inventory-field" for="amend-notes">
            {{ 'common.notes' | translate }}
            <input id="amend-notes" pInputText formControlName="notes" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>
        </div>
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
  styleUrl: './rfqs.page.scss',
})
export class RfqDetailPage {
  protected readonly rfqService = inject(RfqService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  protected readonly rfq = signal<Rfq | null>(null);
  protected readonly quotations = signal<SupplierQuotation[]>([]);
  protected readonly comparison = signal<QuotationComparison | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly acting = signal(false);

  private readonly formBuilder = inject(FormBuilder);

  // ---- Capture quotation ------------------------------------------------------------------------
  //
  // The dialog is wide because it is a grid: the header is eleven fields and then one row per RFQ
  // line. The lines are not free-form -- they come from the RFQ, so the supplier is quoting against
  // exactly what was asked for, and only price, availability and a note are editable per row.
  protected readonly capturingQuotation = signal(false);

  protected readonly quotationForm = this.formBuilder.nonNullable.group({
    supplierId: ['', Validators.required],
    currency: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(3)]],
    validFrom: [null as Date | null],
    validUntil: [null as Date | null],
    leadTimeDays: [null as number | null],
    paymentTerms: [''],
    deliveryTerms: [''],
    taxPercent: [null as number | null],
    discountPercent: [null as number | null],
    supplierReference: [''],
  });

  /** One editable row per RFQ line, keyed by line id. */
  protected readonly quotationLines = signal<
    { rfqLineId: string; itemId: string; itemCode: string; itemName: string; quantity: number; unitPrice: number | null; isAvailable: boolean; notes: string }[]
  >([]);

  /** Only suppliers actually invited can quote, so the picker is the invitation list. */
  protected readonly quotableSuppliers = computed(() =>
    (this.rfq()?.invitations ?? []).map((i) => ({ label: `${i.supplierCode} — ${i.supplierName}`, value: i.supplierId })),
  );

  // ---- Award --------------------------------------------------------------------------------------
  protected readonly awardTarget = signal<QuotationComparisonCell | null>(null);

  protected readonly awardForm = this.formBuilder.nonNullable.group({
    rationale: [''],
    allowExpired: [false],
  });

  /** The expired-award override is its own permission, so the checkbox only exists for holders. */
  protected readonly canAwardExpired = computed(() =>
    this.permissionService.hasPermission('inventory:quotations:award-expired'),
  );

  // ---- Amend --------------------------------------------------------------------------------------
  protected readonly amending = signal(false);

  protected readonly amendForm = this.formBuilder.nonNullable.group({
    responseDueDate: [null as Date | null],
    notes: [''],
  });


  private id = '';

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id') ?? '';
    if (this.id) {
      this.load();
    }
  }

  /** Highlights the cheapest available offer on a row so the buyer sees it at a glance. */
  protected isBestPrice(offers: QuotationComparisonCell[], offer: QuotationComparisonCell): boolean {
    if (!offer.isAvailable || offer.unitPrice === null) {
      return false;
    }
    const prices = offers.filter((o) => o.isAvailable && o.unitPrice !== null).map((o) => o.unitPrice as number);
    return prices.length > 0 && offer.unitPrice === Math.min(...prices);
  }

  /**
   * Opens the award dialog rather than awarding outright. The rationale used to be hardcoded null,
   * which defeats the point of split-sourcing: the whole reason to award one line to a dearer
   * supplier is that someone can say why afterwards.
   */
  protected startAward(offer: QuotationComparisonCell): void {
    if (!offer.quotationLineId) {
      return;
    }

    this.awardForm.reset({ rationale: '', allowExpired: false });
    this.awardTarget.set(offer);
  }

  protected confirmAward(): void {
    const offer = this.awardTarget();

    if (!offer?.quotationLineId) {
      return;
    }

    const { rationale, allowExpired } = this.awardForm.getRawValue();

    this.act(
      this.rfqService.awardLines(
        offer.quotationId,
        [{ quotationLineId: offer.quotationLineId, rationale: rationale || null }],
        this.translate.instant('rfqs.notAwardedDefaultReason'),
        allowExpired,
      ),
      () => this.awardTarget.set(null),
    );
  }

  // ---- Capture quotation --------------------------------------------------------------------------

  protected startCaptureQuotation(): void {
    const r = this.rfq();

    if (!r) {
      return;
    }

    this.quotationForm.reset({
      supplierId: '',
      currency: 'USD',
      validFrom: null,
      validUntil: null,
      leadTimeDays: null,
      paymentTerms: '',
      deliveryTerms: '',
      taxPercent: null,
      discountPercent: null,
      supplierReference: '',
    });

    // A supplier quotes the RFQ as issued, so the rows are the RFQ's own lines. Marking a line
    // unavailable is how a supplier says "I cannot supply this one", which is different from
    // quoting zero.
    this.quotationLines.set(
      r.lines.map((line) => ({
        rfqLineId: line.id,
        itemId: line.itemId,
        itemCode: line.itemCode,
        itemName: line.itemName,
        quantity: line.quantity,
        unitPrice: null,
        isAvailable: true,
        notes: '',
      })),
    );

    this.capturingQuotation.set(true);
  }

  /** Priced-and-available lines must carry a price; unavailable ones are quoted at nothing. */
  protected readonly quotationIsIncomplete = computed(() =>
    this.quotationLines().some((l) => l.isAvailable && (l.unitPrice === null || l.unitPrice < 0)),
  );

  protected updateQuotationLine(rfqLineId: string, patch: Partial<{ unitPrice: number | null; isAvailable: boolean; notes: string }>): void {
    this.quotationLines.update((lines) => lines.map((l) => (l.rfqLineId === rfqLineId ? { ...l, ...patch } : l)));
  }

  protected submitQuotation(): void {
    const r = this.rfq();

    if (!r || this.quotationForm.invalid || this.quotationIsIncomplete()) {
      return;
    }

    const value = this.quotationForm.getRawValue();

    const lines: CaptureQuotationLineInput[] = this.quotationLines().map((l) => ({
      rfqLineId: l.rfqLineId,
      itemId: l.itemId,
      quantity: l.quantity,
      unitPrice: l.isAvailable ? (l.unitPrice ?? 0) : 0,
      isAvailable: l.isAvailable,
      notes: l.notes || null,
    }));

    this.acting.set(true);

    this.rfqService
      .captureQuotation(
        {
          requestForQuotationId: r.id,
          supplierId: value.supplierId,
          currency: value.currency.toUpperCase(),
          validFrom: this.toIsoDate(value.validFrom),
          validUntil: this.toIsoDate(value.validUntil),
          leadTimeDays: value.leadTimeDays,
          paymentTerms: value.paymentTerms || null,
          deliveryTerms: value.deliveryTerms || null,
          taxPercent: value.taxPercent,
          discountPercent: value.discountPercent,
          supplierReference: value.supplierReference || null,
          lines,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('rfqs.quotationCaptured'));
          this.acting.set(false);
          this.capturingQuotation.set(false);
          this.load();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.toastService.error(error.error?.detail ?? this.translate.instant('rfqs.quotationCaptureError'));
          this.acting.set(false);
        },
      });
  }

  // ---- Amend --------------------------------------------------------------------------------------

  protected startAmend(): void {
    const r = this.rfq();

    this.amendForm.reset({
      responseDueDate: r?.responseDueDate ? new Date(r.responseDueDate) : null,
      notes: r?.notes ?? '',
    });

    this.amending.set(true);
  }

  protected submitAmend(): void {
    const r = this.rfq();

    if (!r) {
      return;
    }

    const value = this.amendForm.getRawValue();

    this.act(
      this.rfqService.amend(r.id, this.toIsoDate(value.responseDueDate), value.notes || null),
      () => this.amending.set(false),
    );
  }

  // ---- Invitation responses ------------------------------------------------------------------------

  /**
   * Recording what a supplier said back. Until this existed every invitation read "Invited" forever,
   * so respondedCount on the list was permanently zero and a buyer could not tell whether an RFQ was
   * still waiting on anyone.
   */
  protected invitationActions(invitation: RfqInvitation) {
    const r = this.rfq();

    if (!r || r.status !== 'Sent' || !this.permissionService.hasPermission('inventory:rfqs:write')) {
      return [];
    }

    return RFQ_INVITATION_RESPONSES.filter((response) => response !== invitation.response).map((response) => ({
      label: this.translate.instant(`rfqInvitationResponse.${response}`),
      command: () => this.act(this.rfqService.recordInvitationResponse(r.id, invitation.supplierId, response)),
    }));
  }

  /** The API takes a date, not an instant; the picker gives a Date in local time. */
  private toIsoDate(value: Date | null): string | null {
    if (!value) {
      return null;
    }

    const month = `${value.getMonth() + 1}`.padStart(2, '0');
    const day = `${value.getDate()}`.padStart(2, '0');

    return `${value.getFullYear()}-${month}-${day}`;
  }

  /** Whether there is anything to compare, so the tab can lead when there is and vanish when not. */
  protected readonly hasComparison = computed(() => (this.comparison()?.rows.length ?? 0) > 0);

  /**
   * An RFQ has one forward move at a time: a Draft is sent, a Sent one is closed. Cancelling a
   * draft is discarding it, so it belongs in the overflow rather than beside Send.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const r = this.rfq();

    // Either permission is enough to see something here: a buyer with quotations:write but not
    // rfqs:write can still capture a quote against someone else's RFQ.
    const canWriteRfq = this.permissionService.hasPermission('inventory:rfqs:write');
    const canWriteQuotation = this.permissionService.hasPermission('inventory:quotations:write');

    if (!r || (!canWriteRfq && !canWriteQuotation)) {
      return { primary: null, overflow: [] };
    }

    const busy = this.acting();

    switch (r.status) {
      case 'Draft':
        return {
          primary: canWriteRfq
            ? { labelKey: 'rfqs.send', busy, run: () => this.act(this.rfqService.send(r.id)) }
            : null,
          overflow: canWriteRfq
            ? [
                {
                  label: this.translate.instant('rfqs.cancel'),
                  icon: 'pi pi-times',
                  styleClass: 'inventory-menu-item--danger',
                  command: () => this.act(this.rfqService.cancel(r.id)),
                },
              ]
            : [],
        };

      case 'Sent':
        return {
          // Capturing what a supplier quoted is the expected next step on a sent RFQ: the whole
          // point of sending it. Closing is what you do once the quotes are in, so it stays
          // secondary.
          primary: canWriteQuotation
            ? { labelKey: 'rfqs.captureQuotation', icon: 'pi pi-plus', busy, run: () => this.startCaptureQuotation() }
            : null,
          secondary: canWriteRfq
            ? { labelKey: 'rfqs.close', busy, run: () => this.act(this.rfqService.close(r.id)) }
            : undefined,
          overflow: canWriteRfq
            ? [
                {
                  label: this.translate.instant('rfqs.amend'),
                  icon: 'pi pi-pencil',
                  command: () => this.startAmend(),
                },
                {
                  label: this.translate.instant('rfqs.cancel'),
                  icon: 'pi pi-times',
                  styleClass: 'inventory-menu-item--danger',
                  command: () => this.act(this.rfqService.cancel(r.id)),
                },
              ]
            : [],
        };

      default:
        return { primary: null, overflow: [] };
    }
  });

  protected act(call: Observable<void>, onSuccess?: () => void): void {
    this.acting.set(true);
    call.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('rfqs.actionSuccess'));
        this.acting.set(false);
        onSuccess?.();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('rfqs.actionError'));
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.rfqService.getById(this.id).subscribe({
      next: (r) => {
        this.rfq.set(r);
        this.loadError.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('rfqs.loadError'));
        this.loadError.set(this.translate.instant('rfqs.loadError'));
      },
    });

    this.rfqService.listQuotations(this.id).subscribe({
      next: (list) => this.quotations.set(list),
      error: () => this.quotations.set([]),
    });

    this.rfqService.getComparison(this.id).subscribe({
      next: (c) => this.comparison.set(c),
      error: () => this.comparison.set(null),
    });
  }
}
