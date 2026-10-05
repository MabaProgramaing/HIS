import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { MedicationProduct } from '../products/product.models';
import { ProductService } from '../products/product.service';
import { DispensableLot, PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { writeErrorMessage } from '../shared/write-conflict';
import { CaseSupply, CaseSupplyLine } from './case-supply.models';
import { CaseSupplyService } from './case-supply.service';
import { PharmacyScanFrameComponent } from './scan-frame.component';

/**
 * The count back at the end of a surgical case (spec §14; HIS-126).
 *
 * <p>
 * One line at a time: what was used, what was wasted, what came back. The three numbers are
 * <b>counted, never inferred from each other</b> — inferring one would make the variance always
 * zero, which is the one thing this screen must never do.
 * </p>
 *
 * <p>
 * A controlled line makes the two signatures mandatory and the witness can never be the person
 * counting. The close is refused while any variance is unexplained, because a case that closes with
 * medicine unaccounted for is exactly what this record exists to prevent.
 * </p>
 */
@Component({
  selector: 'his-pharmacy-case-supply-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AutoCompleteModule,
    ButtonModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    PharmacyScanFrameComponent,
    RouterLink,
    SelectModule,
    TranslatePipe,
  ],
  styleUrls: ['./scan-line.scss', './case-supply.page.scss'],
  template: `
    <his-pharmacy-scan-frame
      [kind]="'handheld.caseSupply.title' | translate"
      [number]="supply()?.locationName ?? ''"
      [prompt]="'handheld.caseSupply.prompt' | translate"
      [done]="accountedCount()"
      [total]="supply()?.lines?.length ?? 0"
      [busy]="busy()"
      (scanned)="load($event)"
    >
      @if (error(); as message) {
        <p-message severity="error" [closable]="false">{{ message }}</p-message>
      }

      @if (notOpened() && canWrite()) {
        <!-- No record yet: pharmacy opens one before the case, against the store that supplies it. -->
        <section class="case-supply__form" [attr.aria-label]="'handheld.caseSupply.openTitle' | translate">
          <h2 class="case-supply__product">{{ 'handheld.caseSupply.openTitle' | translate }}</h2>
          <label class="case-supply__field" for="case-open-location">
            {{ 'handheld.caseSupply.location' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="case-open-location"
              [options]="locations()"
              optionLabel="nameEn"
              optionValue="id"
              appendTo="body"
              fluid
              [ngModel]="openLocationId()"
              (ngModelChange)="openLocationId.set($event)"
            />
          </label>
          <label class="case-supply__field" for="case-open-notes">
            {{ 'common.notes' | translate }}
            <input pInputText id="case-open-notes" maxlength="1000" [ngModel]="openNotes()" (ngModelChange)="openNotes.set($event)" />
          </label>
          <div class="case-supply__actions">
            <p-button [label]="'handheld.caseSupply.open' | translate" [disabled]="!openLocationId() || busy()" (onClick)="openSupply()" />
          </div>
        </section>
      }

      @if (supply(); as supply) {
        @if (supply.givenButNotIssued.length > 0) {
          <!-- A presence check, not a sum: the chart's dose is free text and is never parsed. -->
          <p-message severity="warn" [closable]="false">
            {{ 'handheld.caseSupply.givenNotIssued' | translate: { count: supply.givenButNotIssued.length } }}
          </p-message>

          <ul class="case-supply__unissued">
            @for (row of supply.givenButNotIssued; track row.anaesthesiaEventId) {
              <li>
                {{ row.description }}
                <span class="scan-line__meta">{{ row.dose }} {{ row.route }}</span>
              </li>
            }
          </ul>
        }

        @if (selected(); as line) {
          <section class="case-supply__form" [attr.aria-label]="'handheld.caseSupply.title' | translate">
            <h2 class="case-supply__product">
              {{ line.productName }}
              @if (line.isControlled) {
                <span class="case-supply__controlled">{{ 'analytics.controlled' | translate }}</span>
              }
            </h2>
            <p class="scan-line__meta">
              {{ 'handheld.caseSupply.issued' | translate }}: {{ line.issuedQuantity }}
              @if (line.lotNumber) { · {{ line.lotNumber }} }
            </p>

            <label class="case-supply__field" for="case-used">
              {{ 'handheld.caseSupply.used' | translate }}
              <p-inputnumber inputId="case-used" [ngModel]="used()" (ngModelChange)="used.set($event)" [min]="0" [maxFractionDigits]="4" inputmode="decimal" fluid />
            </label>

            <label class="case-supply__field" for="case-wasted">
              {{ 'handheld.caseSupply.wasted' | translate }}
              <p-inputnumber inputId="case-wasted" [ngModel]="wasted()" (ngModelChange)="wasted.set($event)" [min]="0" [maxFractionDigits]="4" inputmode="decimal" fluid />
            </label>

            <label class="case-supply__field" for="case-returned">
              {{ 'handheld.caseSupply.returned' | translate }}
              <p-inputnumber inputId="case-returned" [ngModel]="returned()" (ngModelChange)="returned.set($event)" [min]="0" [maxFractionDigits]="4" inputmode="decimal" fluid />
            </label>

            @if (variance() !== 0) {
              <!-- Shown the moment it appears, and a reason is required before the case can close. -->
              <p-message severity="warn" [closable]="false">
                {{ 'handheld.caseSupply.variance' | translate: { variance: variance() } }}
              </p-message>

              <label class="case-supply__field" for="case-variance-reason">
                {{ 'handheld.caseSupply.varianceReason' | translate }} <span aria-hidden="true">*</span>
                <input pInputText id="case-variance-reason" [ngModel]="varianceReason()" (ngModelChange)="varianceReason.set($event)" />
              </label>
            }

            <div class="case-supply__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="selected.set(null)" />
              <p-button [label]="'common.save' | translate" [disabled]="!canSaveLine()" (onClick)="saveLine()" />
            </div>
          </section>
        } @else {
          @if (supply.status === 'Open' && canWrite()) {
            <!-- Issue to the case: a second trip for the same product and lot adds to its line. -->
            <section class="case-supply__form" [attr.aria-label]="'handheld.caseSupply.issueTitle' | translate">
              <h2 class="case-supply__product">{{ 'handheld.caseSupply.issueTitle' | translate }}</h2>
              <label class="case-supply__field" for="case-issue-product">
                {{ 'products.title' | translate }} <span aria-hidden="true">*</span>
                <p-autocomplete
                  inputId="case-issue-product"
                  [ngModel]="issueProduct()"
                  (ngModelChange)="onIssueProduct($event)"
                  [suggestions]="productSuggestions()"
                  (completeMethod)="searchProducts($event)"
                  [forceSelection]="true"
                  [delay]="250"
                  optionLabel="brandNameEn"
                  fluid
                >
                  <ng-template let-product #item>
                    {{ product.brandNameEn }}
                    <span class="scan-line__meta">{{ product.medicationGenericName }} {{ product.medicationStrength }}</span>
                  </ng-template>
                </p-autocomplete>
              </label>
              <label class="case-supply__field" for="case-issue-quantity">
                {{ 'handheld.caseSupply.issueQuantity' | translate }} <span aria-hidden="true">*</span>
                <p-inputnumber inputId="case-issue-quantity" [ngModel]="issueQuantity()" (ngModelChange)="issueQuantity.set($event)" [min]="0" [maxFractionDigits]="4" inputmode="decimal" fluid />
              </label>
              @if (issueLots().length) {
                <label class="case-supply__field" for="case-issue-lot">
                  {{ 'handheld.caseSupply.lot' | translate }}
                  <p-select
                    inputId="case-issue-lot"
                    [options]="issueLots()"
                    optionLabel="lotNumber"
                    optionValue="stockLotId"
                    [showClear]="true"
                    appendTo="body"
                    fluid
                    [ngModel]="issueLotId()"
                    (ngModelChange)="issueLotId.set($event)"
                  />
                </label>
              }
              <div class="case-supply__actions">
                <p-button [label]="'handheld.caseSupply.issue' | translate" [disabled]="!canIssue() || busy()" (onClick)="issue()" />
              </div>
            </section>
          }
          <ul class="case-supply__lines">
            @for (line of supply.lines; track line.id) {
              <li>
                <button type="button" class="case-supply__line" (click)="pick(line)">
                  <span>
                    {{ line.productName }}
                    @if (line.isControlled) {
                      <span class="case-supply__controlled">{{ 'analytics.controlled' | translate }}</span>
                    }
                  </span>
                  <span class="scan-line__meta">
                    {{ line.issuedQuantity }} {{ 'handheld.caseSupply.issuedShort' | translate }}
                    @if (line.hasVariance) {
                      · <span class="case-supply__warning">{{ line.variance }}</span>
                    }
                  </span>
                </button>
              </li>
            }
          </ul>

          @if (supply.hasControlledLine) {
            <label class="case-supply__field" for="case-witness">
              {{ 'handheld.count.witness' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="case-witness"
                [ngModel]="witness()"
                (ngModelChange)="witness.set($event)"
                [suggestions]="staff()"
                (completeMethod)="searchStaff($event)"
                [forceSelection]="true"
                [delay]="250"
                optionLabel="name"
                fluid
              />
            </label>
          }

          <div class="case-supply__actions">
            <p-button
              [label]="'handheld.caseSupply.reconcile' | translate"
              [disabled]="!canReconcile()"
              (onClick)="reconcile()"
            />
            <p-button
              severity="success"
              [label]="'handheld.caseSupply.close' | translate"
              [disabled]="supply.status !== 'Reconciled'"
              (onClick)="close()"
            />
          </div>

          @if (supply.unexplainedVarianceCount > 0) {
            <p class="case-supply__warning">
              {{ 'handheld.caseSupply.blocked' | translate: { count: supply.unexplainedVarianceCount } }}
            </p>
          }
        }
      }

      <a class="case-supply__back" routerLink="/handheld">{{ 'common.back' | translate }}</a>
    </his-pharmacy-scan-frame>
  `,
})
export class CaseSupplyPage {
  private readonly caseSupplyService = inject(CaseSupplyService);
  private readonly queueService = inject(QueueService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);
  private readonly locationService = inject(LocationService);
  private readonly productService = inject(ProductService);
  private readonly permissions = inject(PermissionService);

  private readonly currentUserId = computed(() => this.auth.currentUser()?.userId ?? null);
  protected readonly canWrite = computed(() => this.permissions.hasPermission('pharmacy:case-supply:write'));

  /** The scanned case has no supply record yet; pharmacy may open one. */
  protected readonly notOpened = signal(false);
  private readonly caseId = signal<string | null>(null);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly openLocationId = signal<string | null>(null);
  protected readonly openNotes = signal('');

  protected readonly productSuggestions = signal<MedicationProduct[]>([]);
  protected readonly issueProduct = signal<MedicationProduct | null>(null);
  protected readonly issueQuantity = signal<number | null>(null);
  protected readonly issueLots = signal<DispensableLot[]>([]);
  protected readonly issueLotId = signal<string | null>(null);
  protected readonly canIssue = computed(() => !!this.issueProduct() && (this.issueQuantity() ?? 0) > 0);

  protected readonly supply = signal<CaseSupply | null>(null);
  protected readonly selected = signal<CaseSupplyLine | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly used = signal(0);
  protected readonly wasted = signal(0);
  protected readonly returned = signal(0);
  protected readonly varianceReason = signal('');

  protected readonly staff = signal<PharmacyStaffMember[]>([]);
  protected readonly witness = signal<PharmacyStaffMember | null>(null);

  /** Issued less everything accounted for. The same arithmetic the server does, shown live. */
  protected readonly variance = computed(() => {
    const line = this.selected();

    if (!line) {
      return 0;
    }

    return line.issuedQuantity - (this.used() + this.wasted() + this.returned());
  });

  protected readonly accountedCount = computed(
    () => this.supply()?.lines.filter((l) => l.usedQuantity + l.wastedQuantity + l.returnedQuantity > 0).length ?? 0,
  );

  constructor() {
    const surgeryCaseId = this.route.snapshot.paramMap.get('surgeryCaseId');

    if (surgeryCaseId) {
      this.load(surgeryCaseId);
    }
  }

  protected load(surgeryCaseId: string): void {
    this.busy.set(true);
    this.error.set(null);
    this.notOpened.set(false);
    this.caseId.set(surgeryCaseId);

    this.caseSupplyService.forCase(surgeryCaseId).subscribe({
      next: (supply) => {
        this.supply.set(supply);
        this.busy.set(false);
      },
      error: (error: { message?: string; title?: string }) => {
        this.supply.set(null);
        this.busy.set(false);

        // A case nobody has supplied yet is not an error to read; it is the next thing to do.
        if (error?.title === 'CaseSupply.NotFound' && this.canWrite()) {
          this.notOpened.set(true);
          this.loadLocations();
          return;
        }

        this.error.set(error?.message || this.translate.instant('handheld.caseSupply.notFound'));
      },
    });
  }

  private loadLocations(): void {
    if (this.locations().length) {
      return;
    }

    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });
  }

  protected openSupply(): void {
    const caseId = this.caseId();
    const locationId = this.openLocationId();

    if (!caseId || !locationId) {
      return;
    }

    this.busy.set(true);
    this.caseSupplyService.open(caseId, locationId, this.openNotes().trim() || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('handheld.caseSupply.openedToast'));
        this.load(caseId);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.error.set(writeErrorMessage(this.translate, error, null));
      },
    });
  }

  protected searchProducts(event: AutoCompleteCompleteEvent): void {
    this.productService.list({ search: event.query.trim() || null, isActive: true, limit: 20 }).subscribe({
      next: (rows) => this.productSuggestions.set(rows),
      error: () => this.productSuggestions.set([]),
    });
  }

  /** The lots this store holds of the product, FEFO first, so the issue can name which batch went. */
  protected onIssueProduct(value: MedicationProduct | string | null): void {
    const product = typeof value === 'string' ? null : value;
    this.issueProduct.set(product);
    this.issueLotId.set(null);
    this.issueLots.set([]);
    const supply = this.supply();

    if (!product || !supply) {
      return;
    }

    this.queueService.dispensableLots(product.id, supply.pharmacyLocationId).subscribe({
      next: (lots) => {
        this.issueLots.set(lots);
        this.issueLotId.set(lots.find((l) => l.isFefoSuggestion)?.stockLotId ?? null);
      },
      error: () => this.issueLots.set([]),
    });
  }

  protected issue(): void {
    const supply = this.supply();
    const product = this.issueProduct();
    const quantity = this.issueQuantity();

    if (!supply || !product || !quantity) {
      return;
    }

    this.busy.set(true);
    this.caseSupplyService.issue(supply.id, product.id, quantity, this.issueLotId()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('handheld.caseSupply.issuedToast'));
        this.issueProduct.set(null);
        this.issueQuantity.set(null);
        this.issueLots.set([]);
        this.issueLotId.set(null);
        this.load(supply.surgeryCaseId);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.error.set(writeErrorMessage(this.translate, error, null));
      },
    });
  }

  protected pick(line: CaseSupplyLine): void {
    this.selected.set(line);
    this.used.set(line.usedQuantity);
    this.wasted.set(line.wastedQuantity);
    this.returned.set(line.returnedQuantity);
    this.varianceReason.set(line.varianceReason ?? '');
  }

  protected canSaveLine(): boolean {
    // A variance needs a reason before it can be saved, which is what stops the case closing with
    // medicine unaccounted for later.
    return this.variance() === 0 || this.varianceReason().trim().length > 0;
  }

  protected saveLine(): void {
    const supply = this.supply();
    const line = this.selected();

    if (!supply || !line || !this.canSaveLine()) {
      return;
    }

    this.caseSupplyService
      .account(supply.id, line.id, {
        used: this.used(),
        wasted: this.wasted(),
        returned: this.returned(),
        varianceReason: this.varianceReason() || null,
      })
      .subscribe({
        next: () => {
          this.selected.set(null);
          this.load(supply.surgeryCaseId);
        },
        error: (error: unknown) => this.error.set(writeErrorMessage(this.translate, error, null)),
      });
  }

  protected searchStaff(event: AutoCompleteCompleteEvent): void {
    this.queueService.searchStaff(event.query).subscribe({
      // The witness is someone other than the person counting, so the counter is never offered.
      next: (rows: PharmacyStaffMember[]) => this.staff.set(rows.filter((r) => r.id !== this.currentUserId())),
      error: () => this.staff.set([]),
    });
  }

  protected canReconcile(): boolean {
    const supply = this.supply();

    if (!supply || supply.status !== 'Open') {
      return false;
    }

    // Mirrors the server rule rather than guessing at it: a controlled line needs a witness who is
    // not the person counting.
    return !supply.hasControlledLine || (this.witness() !== null && this.witness()?.id !== this.currentUserId());
  }

  protected reconcile(): void {
    const supply = this.supply();

    if (!supply || !this.canReconcile()) {
      return;
    }

    this.caseSupplyService
      // The person counting is the one signed in -- not whoever opened the record. The register
      // names this person as having performed the count.
      .reconcile(supply.id, supply.hasControlledLine ? this.currentUserId() : null, this.witness()?.id ?? null)
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('handheld.caseSupply.reconciledToast'));
          this.load(supply.surgeryCaseId);
        },
        error: (error: unknown) => this.error.set(writeErrorMessage(this.translate, error, null)),
      });
  }

  protected close(): void {
    const supply = this.supply();

    if (!supply) {
      return;
    }

    this.caseSupplyService.close(supply.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('handheld.caseSupply.closedToast'));
        this.load(supply.surgeryCaseId);
      },
      error: (error: unknown) => this.error.set(writeErrorMessage(this.translate, error, null)),
    });
  }
}
