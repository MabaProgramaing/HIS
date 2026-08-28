import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  Dispense,
  DispensableLot,
  PharmacyQueueItem,
  VerificationContext,
  VerificationIssueInput,
  VerificationIssueSeverity,
  VerificationIssueType,
  VerificationOutcome,
} from './queue.models';
import { QueueService } from './queue.service';

const OUTCOMES: VerificationOutcome[] = [
  'Verified',
  'VerifiedWithIntervention',
  'ClarificationRequired',
  'NotVerified',
  'OnHold',
];

const ISSUE_TYPES: VerificationIssueType[] = [
  'Allergy',
  'DrugInteraction',
  'DuplicateTherapy',
  'DoseOutOfRange',
  'RouteMismatch',
  'FrequencyConcern',
  'RenalAdjustment',
  'HepaticAdjustment',
  'PediatricDosing',
  'PregnancyOrLactation',
  'FormularyRestriction',
  'NonFormulary',
  'ControlledSubstance',
  'HighAlertMedication',
  'LasaRisk',
  'AntimicrobialStewardship',
  'MonitoringRequired',
  'IncompatibilityOrStability',
  'ProductUnavailable',
  'Other',
];

const SEVERITIES: VerificationIssueSeverity[] = ['Informational', 'Monitor', 'Significant', 'Contraindicated'];

interface IssueRow {
  issueType: VerificationIssueType;
  severity: VerificationIssueSeverity;
  detail: string;
  override: boolean;
  overrideReason: PharmacyLookupItem | null;
  overrideNotes: string;
}

/**
 * Pharmacist review of one order, end to end (spec §16, §24): the safety context, the decision and
 * its structured findings, the prescriber conversation, and -- once cleared -- the dispense itself.
 *
 * The dispense panel only appears when the order is actually dispensable, so the screen never offers
 * an action the server would refuse.
 */
@Component({
  selector: 'his-pharmacy-order-review-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    InputNumberModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="review">
        <header class="review__header">
          <div>
            <h1>{{ 'review.title' | translate }}</h1>
            <p class="review__subtitle">{{ order()?.medicationDisplay }}</p>
          </div>
          <p-button severity="secondary" [text]="true" [label]="'common.back' | translate" routerLink="/queue" />
        </header>

        @if (context(); as ctx) {
          <section class="review__section">
            <h2>{{ 'review.patientContext' | translate }}</h2>
            <div class="review__grid">
              <div>
                <span class="review__label">{{ 'queue.patient' | translate }}</span>
                <div>{{ ctx.patientName }} · {{ ctx.patientMrn }}</div>
              </div>
              <div>
                <span class="review__label">{{ 'review.dateOfBirth' | translate }}</span>
                <div>{{ ctx.dateOfBirth || '—' }}</div>
              </div>
              <div>
                <span class="review__label">{{ 'formulary.status' | translate }}</span>
                <div>
                  @if (ctx.formularyStatus) {
                    <p-tag [value]="'formulary.statuses.' + ctx.formularyStatus | translate" />
                  } @else {
                    {{ 'formulary.noDecision' | translate }}
                  }
                </div>
              </div>
            </div>

            <div class="review__flags">
              @if (ctx.isControlled) {
                <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
              }
              @if (ctx.isHighAlert) {
                <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
              }
              @if (ctx.isHazardous) {
                <p-tag severity="warn" [value]="'medications.flags.hazardous' | translate" />
              }
              @if (ctx.requiresRenalAdjustment) {
                <p-tag severity="info" [value]="'review.renalAdjustment' | translate" />
              }
              @if (ctx.requiresHepaticAdjustment) {
                <p-tag severity="info" [value]="'review.hepaticAdjustment' | translate" />
              }
            </div>

            @if (ctx.activeAllergies.length) {
              <p-message severity="warn" [closable]="false">
                {{ 'review.allergies' | translate }}: {{ ctx.activeAllergies.join(', ') }}
              </p-message>
            } @else {
              <p class="review__meta">{{ 'review.noKnownAllergies' | translate }}</p>
            }

            @if (ctx.otherActiveMedications.length) {
              <div>
                <span class="review__label">{{ 'review.otherMedications' | translate }}</span>
                <ul class="review__list">
                  @for (medication of ctx.otherActiveMedications; track medication) {
                    <li>{{ medication }}</li>
                  }
                </ul>
              </div>
            }
          </section>

          @if (!ctx.medicationConceptId) {
            <section class="review__section">
              <h2>{{ 'review.mapMedication' | translate }}</h2>
              <p-message severity="warn" [closable]="false">{{ 'review.unmappedNotice' | translate }}</p-message>
              <p class="review__meta">{{ 'review.unmappedHint' | translate }}</p>
            </section>
          }

          <section class="review__section">
            <h2>{{ 'review.verification' | translate }}</h2>

            @if (ctx.latestVerification; as latest) {
              <p-message [severity]="latest.appliesToCurrentOrderVersion ? 'info' : 'warn'" [closable]="false">
                {{ 'review.lastVerified' | translate }}: {{ 'review.outcomes.' + latest.outcome | translate }} —
                {{ latest.pharmacistName }} ({{ latest.verifiedAt }})
                @if (!latest.appliesToCurrentOrderVersion) {
                  · {{ 'review.staleVerification' | translate }}
                }
              </p-message>
            }

            @if (canVerify()) {
              <form [formGroup]="verifyForm" (ngSubmit)="verify()" class="review__form">
                <div class="review__grid">
                  <label class="review__field" for="verify-outcome">
                    {{ 'review.outcome' | translate }} <span aria-hidden="true">*</span>
                    <p-select
                      inputId="verify-outcome"
                      formControlName="outcome"
                      [options]="outcomeOptions()"
                      optionLabel="label"
                      optionValue="value"
                      appendTo="body"
                    />
                  </label>
                  <label class="review__check" for="verify-degraded">
                    <p-checkbox inputId="verify-degraded" formControlName="decisionSupportDegraded" [binary]="true" />
                    {{ 'review.decisionSupportDegraded' | translate }}
                  </label>
                </div>
                <p class="review__hint">{{ 'review.decisionSupportHint' | translate }}</p>

                <label class="review__field" for="verify-notes">
                  {{ 'review.notes' | translate }}
                  <textarea id="verify-notes" pTextarea rows="3" formControlName="notes"></textarea>
                </label>

                <h3>{{ 'review.findings' | translate }}</h3>
                <p class="review__hint">{{ 'review.findingsHint' | translate }}</p>

                @for (issue of issues(); track $index) {
                  <div class="review__issue">
                    <label class="review__field" [for]="'issue-type-' + $index">
                      {{ 'review.issueType' | translate }}
                      <p-select
                        [inputId]="'issue-type-' + $index"
                        [ngModel]="issue.issueType"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { issueType: $event })"
                        [options]="issueTypeOptions()"
                        optionLabel="label"
                        optionValue="value"
                        appendTo="body"
                      />
                    </label>
                    <label class="review__field" [for]="'issue-severity-' + $index">
                      {{ 'review.severity' | translate }}
                      <p-select
                        [inputId]="'issue-severity-' + $index"
                        [ngModel]="issue.severity"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { severity: $event })"
                        [options]="severityOptions()"
                        optionLabel="label"
                        optionValue="value"
                        appendTo="body"
                      />
                    </label>
                    <label class="review__field" [for]="'issue-detail-' + $index">
                      {{ 'review.detail' | translate }}
                      <textarea
                        [id]="'issue-detail-' + $index"
                        pTextarea
                        rows="2"
                        [ngModel]="issue.detail"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { detail: $event })"
                      ></textarea>
                    </label>
                    <label class="review__check" [for]="'issue-override-' + $index">
                      <p-checkbox
                        [inputId]="'issue-override-' + $index"
                        [ngModel]="issue.override"
                        [ngModelOptions]="{ standalone: true }"
                        (ngModelChange)="updateIssue($index, { override: $event })"
                        [binary]="true"
                      />
                      {{ 'review.override' | translate }}
                    </label>
                    @if (issue.override && requiresOverrideReason(issue.severity)) {
                      <his-pharmacy-lookup
                        catalog="reason-alert-override"
                        [label]="'review.overrideReason' | translate"
                        [required]="true"
                        [selected]="issue.overrideReason"
                        (selectedChange)="updateIssue($index, { overrideReason: $event })"
                      />
                    }
                    <p-button icon="pi pi-trash" severity="danger" [text]="true" (onClick)="removeIssue($index)" />
                  </div>
                }

                <p-button icon="pi pi-plus" [text]="true" [label]="'review.addFinding' | translate" (onClick)="addIssue()" />

                @if (verifyError(); as message) {
                  <p-message severity="error" [closable]="false">{{ message }}</p-message>
                }

                <div class="review__actions">
                  <p-button
                    type="submit"
                    [loading]="verifying()"
                    [disabled]="verifyForm.invalid || !ctx.medicationConceptId"
                    [label]="'review.recordVerification' | translate"
                  />
                </div>
              </form>
            }
          </section>

          <section class="review__section">
            <h2>{{ 'review.clarifications' | translate }}</h2>

            @if (ctx.openClarifications.length) {
              <p-table [value]="ctx.openClarifications" dataKey="id" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'review.issueType' | translate }}</th>
                    <th>{{ 'review.question' | translate }}</th>
                    <th>{{ 'review.raisedBy' | translate }}</th>
                    <th>{{ 'common.actions' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-clarification>
                  <tr>
                    <td>{{ 'review.issueTypes.' + clarification.issueType | translate }}</td>
                    <td>{{ clarification.question }}</td>
                    <td>{{ clarification.raisedByName }}</td>
                    <td>
                      @if (canVerify()) {
                        <p-button
                          [text]="true"
                          [label]="'review.answer' | translate"
                          (onClick)="openAnswer(clarification.id)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            } @else {
              <p class="review__meta">{{ 'review.noOpenClarifications' | translate }}</p>
            }

            @if (canVerify()) {
              <p-button icon="pi pi-question-circle" [text]="true" [label]="'review.raiseClarification' | translate" (onClick)="clarifyVisible.set(true)" />
            }
          </section>

          @if (order()?.isVerifiedForCurrentVersion && canDispense()) {
            <section class="review__section">
              <h2>{{ 'review.dispense' | translate }}</h2>

              <div class="review__grid">
                <label class="review__field" for="dispense-location">
                  {{ 'locations.title' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="dispense-location"
                    [ngModel]="selectedLocationId()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="onLocationChange($event)"
                    [options]="locations()"
                    optionLabel="nameEn"
                    optionValue="id"
                    appendTo="body"
                  />
                </label>
                <label class="review__field" for="dispense-product">
                  {{ 'products.title' | translate }} <span aria-hidden="true">*</span>
                  <p-select
                    inputId="dispense-product"
                    [ngModel]="selectedProductId()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="onProductChange($event)"
                    [options]="products()"
                    optionLabel="brandNameEn"
                    optionValue="id"
                    appendTo="body"
                  />
                </label>
                <label class="review__field" for="dispense-quantity">
                  {{ 'review.quantity' | translate }} <span aria-hidden="true">*</span>
                  <p-inputnumber
                    inputId="dispense-quantity"
                    [ngModel]="quantity()"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="quantity.set($event)"
                    [min]="0.0001"
                    [maxFractionDigits]="4"
                  />
                </label>
              </div>

              @if (lots().length) {
                <p-table [value]="lots()" dataKey="stockLotId" styleClass="pharmacy-table">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'review.lot' | translate }}</th>
                      <th>{{ 'review.expiry' | translate }}</th>
                      <th>{{ 'review.available' | translate }}</th>
                      <th>{{ 'common.actions' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-lot>
                    <tr>
                      <td>
                        {{ lot.lotNumber }}
                        @if (lot.isFefoSuggestion) {
                          <p-tag severity="success" [value]="'review.fefo' | translate" />
                        }
                      </td>
                      <td>{{ lot.expiryDate || '—' }}</td>
                      <td>{{ lot.availableQuantity }}</td>
                      <td>
                        <p-button
                          [text]="true"
                          [label]="(selectedLotId() === lot.stockLotId ? 'review.selected' : 'review.select') | translate"
                          (onClick)="selectedLotId.set(lot.stockLotId)"
                        />
                      </td>
                    </tr>
                  </ng-template>
                </p-table>
              } @else if (selectedProductId()) {
                <p-message severity="warn" [closable]="false">{{ 'review.noStock' | translate }}</p-message>
              }

              @if (dispenseError(); as message) {
                <p-message severity="error" [closable]="false">{{ message }}</p-message>
              }

              <div class="review__actions">
                <p-button
                  [loading]="dispensing()"
                  [disabled]="!canSubmitDispense()"
                  [label]="'review.finalizeDispense' | translate"
                  (onClick)="finalizeDispense()"
                />
              </div>
            </section>
          }

          @if (dispenses().length) {
            <section class="review__section">
              <h2>{{ 'review.dispenseHistory' | translate }}</h2>
              <p-table [value]="dispenses()" dataKey="id" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'review.dispenseNumber' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'review.quantity' | translate }}</th>
                    <th>{{ 'review.lot' | translate }}</th>
                    <th>{{ 'review.dispensedBy' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-dispense>
                  <tr>
                    <td>{{ dispense.number }}</td>
                    <td>{{ dispense.status }}</td>
                    <td>{{ totalQuantity(dispense) }}</td>
                    <td>{{ lotSummary(dispense) }}</td>
                    <td>{{ dispense.dispensedByName }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </section>
          }
        }

        <p-dialog [(visible)]="clarifyVisible" [modal]="true" [style]="{ width: '32rem' }" [header]="'review.raiseClarification' | translate">
          <form [formGroup]="clarifyForm" (ngSubmit)="raiseClarification()" class="review__form">
            <label class="review__field" for="clarify-type">
              {{ 'review.issueType' | translate }}
              <p-select
                inputId="clarify-type"
                formControlName="issueType"
                [options]="issueTypeOptions()"
                optionLabel="label"
                optionValue="value"
                appendTo="body"
              />
            </label>
            <label class="review__field" for="clarify-question">
              {{ 'review.question' | translate }} <span aria-hidden="true">*</span>
              <textarea id="clarify-question" pTextarea rows="3" formControlName="question"></textarea>
            </label>
            <div class="review__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="clarifyVisible.set(false)" />
              <p-button type="submit" [disabled]="clarifyForm.invalid" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>

        <p-dialog [(visible)]="answerVisible" [modal]="true" [style]="{ width: '32rem' }" [header]="'review.answer' | translate">
          <form [formGroup]="answerForm" (ngSubmit)="answerClarification()" class="review__form">
            <label class="review__field" for="answer-response">
              {{ 'review.response' | translate }} <span aria-hidden="true">*</span>
              <textarea id="answer-response" pTextarea rows="3" formControlName="response"></textarea>
            </label>
            <div class="review__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="answerVisible.set(false)" />
              <p-button type="submit" [disabled]="answerForm.invalid" [label]="'common.save' | translate" />
            </div>
          </form>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './order-review.page.scss',
})
export class OrderReviewPage {
  private readonly queueService = inject(QueueService);
  private readonly productService = inject(ProductService);
  private readonly locationService = inject(LocationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly permissionService = inject(PermissionService);

  private readonly orderId = this.route.snapshot.paramMap.get('id') ?? '';

  protected readonly order = signal<PharmacyQueueItem | null>(null);
  protected readonly context = signal<VerificationContext | null>(null);
  protected readonly issues = signal<IssueRow[]>([]);
  protected readonly products = signal<MedicationProduct[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly lots = signal<DispensableLot[]>([]);
  protected readonly dispenses = signal<Dispense[]>([]);

  protected readonly selectedLocationId = signal<string | null>(null);
  protected readonly selectedProductId = signal<string | null>(null);
  protected readonly selectedLotId = signal<string | null>(null);
  protected readonly quantity = signal<number | null>(null);

  protected readonly verifying = signal(false);
  protected readonly dispensing = signal(false);
  protected readonly verifyError = signal<string | null>(null);
  protected readonly dispenseError = signal<string | null>(null);
  protected readonly clarifyVisible = signal(false);
  protected readonly answerVisible = signal(false);

  private readonly answeringId = signal<string | null>(null);

  protected readonly canVerify = computed(() => this.permissionService.hasPermission('pharmacy:verification:perform'));
  protected readonly canDispense = computed(() => this.permissionService.hasPermission('pharmacy:dispensing:dispense'));

  protected readonly verifyForm = this.formBuilder.nonNullable.group({
    outcome: ['Verified' as VerificationOutcome, Validators.required],
    notes: [''],
    decisionSupportDegraded: [false],
  });

  protected readonly clarifyForm = this.formBuilder.nonNullable.group({
    issueType: ['DoseOutOfRange' as VerificationIssueType, Validators.required],
    question: ['', Validators.required],
  });

  protected readonly answerForm = this.formBuilder.nonNullable.group({
    response: ['', Validators.required],
  });

  protected readonly outcomeOptions = computed(() => {
    this.translate.currentLang();
    return OUTCOMES.map((value) => ({ value, label: this.translate.instant(`review.outcomes.${value}`) }));
  });

  protected readonly issueTypeOptions = computed(() => {
    this.translate.currentLang();
    return ISSUE_TYPES.map((value) => ({ value, label: this.translate.instant(`review.issueTypes.${value}`) }));
  });

  protected readonly severityOptions = computed(() => {
    this.translate.currentLang();
    return SEVERITIES.map((value) => ({ value, label: this.translate.instant(`review.severities.${value}`) }));
  });

  protected readonly canSubmitDispense = computed(
    () => !!this.selectedLocationId() && !!this.selectedProductId() && (this.quantity() ?? 0) > 0,
  );

  constructor() {
    this.load();

    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });
  }

  protected requiresOverrideReason(severity: VerificationIssueSeverity): boolean {
    return severity === 'Significant' || severity === 'Contraindicated';
  }

  protected addIssue(): void {
    this.issues.update((rows) => [
      ...rows,
      { issueType: 'Other', severity: 'Informational', detail: '', override: false, overrideReason: null, overrideNotes: '' },
    ]);
  }

  protected updateIssue(index: number, patch: Partial<IssueRow>): void {
    this.issues.update((rows) => rows.map((row, i) => (i === index ? { ...row, ...patch } : row)));
  }

  protected removeIssue(index: number): void {
    this.issues.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected onLocationChange(locationId: string | null): void {
    this.selectedLocationId.set(locationId);
    this.loadLots();
  }

  protected onProductChange(productId: string | null): void {
    this.selectedProductId.set(productId);
    this.selectedLotId.set(null);
    this.loadLots();
  }

  protected totalQuantity(dispense: Dispense): number {
    return dispense.lines.reduce((sum, line) => sum + line.quantity, 0);
  }

  protected lotSummary(dispense: Dispense): string {
    return dispense.lines.map((line) => line.lotNumber ?? '—').join(', ');
  }

  protected verify(): void {
    const order = this.order();
    if (!order) {
      return;
    }

    const value = this.verifyForm.getRawValue();
    const issues: VerificationIssueInput[] = this.issues().map((row) => ({
      issueType: row.issueType,
      severity: row.severity,
      detail: row.detail || null,
      relatedMedicationConceptId: null,
      override: row.override,
      overrideReasonItemId: row.overrideReason?.id ?? null,
      overrideNotes: row.overrideNotes || null,
    }));

    this.verifyError.set(null);
    this.verifying.set(true);

    this.queueService
      .verify(
        {
          pharmacyOrderId: order.id,
          // Sent back so the server can refuse a review of text that changed underneath us.
          orderVersion: order.orderVersion,
          outcome: value.outcome,
          notes: value.notes || null,
          decisionSupportDegraded: value.decisionSupportDegraded,
          issues,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('review.verifiedToast'));
          this.verifying.set(false);
          this.issues.set([]);
          this.load();
        },
        error: (error: { message?: string }) => {
          this.verifyError.set(error?.message || this.translate.instant('review.verifyError'));
          this.verifying.set(false);
        },
      });
  }

  protected raiseClarification(): void {
    const order = this.order();
    const value = this.clarifyForm.getRawValue();

    if (!order || this.clarifyForm.invalid) {
      return;
    }

    this.queueService.raiseClarification(order.id, value.issueType, value.question, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('review.clarificationRaisedToast'));
        this.clarifyVisible.set(false);
        this.clarifyForm.reset({ issueType: 'DoseOutOfRange', question: '' });
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('review.clarificationError')),
    });
  }

  protected openAnswer(clarificationId: string): void {
    this.answeringId.set(clarificationId);
    this.answerForm.reset({ response: '' });
    this.answerVisible.set(true);
  }

  protected answerClarification(): void {
    const id = this.answeringId();
    const value = this.answerForm.getRawValue();

    if (!id || this.answerForm.invalid) {
      return;
    }

    this.queueService.answerClarification(id, value.response).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('review.clarificationAnsweredToast'));
        this.answerVisible.set(false);
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('review.clarificationError')),
    });
  }

  protected finalizeDispense(): void {
    const order = this.order();
    const locationId = this.selectedLocationId();
    const productId = this.selectedProductId();
    const quantity = this.quantity();

    if (!order || !locationId || !productId || !quantity) {
      return;
    }

    this.dispenseError.set(null);
    this.dispensing.set(true);

    this.queueService
      .finalizeDispense(
        {
          pharmacyOrderId: order.id,
          pharmacyLocationId: locationId,
          lines: [{ medicationProductId: productId, quantity, stockLotId: this.selectedLotId(), lotOverrideReasonItemId: null }],
          checkedByUserId: null,
          notes: null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('review.dispensedToast'));
          this.dispensing.set(false);
          this.quantity.set(null);
          this.selectedLotId.set(null);
          this.load();
        },
        error: (error: { message?: string }) => {
          // The server's refusal names the actual blocker -- expired lot, no stock, stale
          // verification -- and that is exactly what the pharmacist needs to read.
          this.dispenseError.set(error?.message || this.translate.instant('review.dispenseError'));
          this.dispensing.set(false);
        },
      });
  }

  private load(): void {
    this.queueService.get(this.orderId).subscribe({
      next: (order) => {
        this.order.set(order);

        if (order.medicationConceptId) {
          this.productService.list({ medicationConceptId: order.medicationConceptId, isActive: true }).subscribe({
            next: (rows) => {
              this.products.set(rows);
              const preferred = rows.find((row) => row.isPreferred) ?? rows[0];
              if (preferred && !this.selectedProductId()) {
                this.selectedProductId.set(preferred.id);
                this.loadLots();
              }
            },
            error: () => this.products.set([]),
          });
        }

        if (order.pharmacyLocationId && !this.selectedLocationId()) {
          this.selectedLocationId.set(order.pharmacyLocationId);
          this.loadLots();
        }
      },
      error: () => this.toastService.error(this.translate.instant('review.loadError')),
    });

    this.queueService.verificationContext(this.orderId).subscribe({
      next: (context) => this.context.set(context),
      error: () => this.toastService.error(this.translate.instant('review.loadError')),
    });

    this.queueService.dispenses({ pharmacyOrderId: this.orderId }).subscribe({
      next: (rows) => this.dispenses.set(rows),
      error: () => this.dispenses.set([]),
    });
  }

  private loadLots(): void {
    const productId = this.selectedProductId();
    const locationId = this.selectedLocationId();

    if (!productId || !locationId) {
      this.lots.set([]);
      return;
    }

    this.queueService.dispensableLots(productId, locationId).subscribe({
      next: (rows) => {
        this.lots.set(rows);
        // Pre-select the FEFO suggestion so the default action is the safe one; the pharmacist can
        // still pick another lot deliberately (spec §10).
        const suggestion = rows.find((row) => row.isFefoSuggestion);
        if (suggestion && !this.selectedLotId()) {
          this.selectedLotId.set(suggestion.stockLotId);
        }
      },
      error: () => this.lots.set([]),
    });
  }
}
