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
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLookupItem, PharmacyReferenceService } from '../shared/pharmacy-reference.service';
import { PharmaceuticalAcceptance } from './acceptance.models';
import { PharmaceuticalAcceptanceService } from './acceptance.service';

/**
 * Pharmaceutical acceptance (spec §11; HIS-077): the medication lots that have arrived and are
 * waiting for a pharmacist to say they may be dispensed. Until one does, lot selection will not
 * offer them; a rejection keeps them out and asks Inventory to quarantine what arrived.
 *
 * The checks are tick boxes, not a comment field, because "what did you actually verify" is the
 * question this record has to answer years later.
 */
@Component({
  selector: 'his-pharmacy-acceptance-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DecimalPipe,
    DialogModule,
    FormsModule,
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

      <div class="acceptance">
        <header class="acceptance__header">
          <div>
            <h1>{{ 'acceptance.title' | translate }}</h1>
            <p class="acceptance__subtitle">{{ 'acceptance.subtitle' | translate }}</p>
          </div>
          <div class="acceptance__header-actions">
            <label class="acceptance__check" for="acceptance-decided">
              <p-checkbox inputId="acceptance-decided" [binary]="true" [ngModel]="includeDecided()" (ngModelChange)="onIncludeDecidedChange($event)" />
              {{ 'acceptance.includeDecided' | translate }}
            </label>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <gl-data-table
          [items]="rows()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [rowActions]="rowActions()"
        >
          <ng-template glCell="receipt" let-row>
            {{ row.goodsReceiptNumber }}
            <div class="acceptance__meta">{{ row.warehouseName }}</div>
          </ng-template>
          <ng-template glCell="medication" let-row>
            {{ row.medicationGenericName }}
            <div class="acceptance__meta">{{ row.productCode }} · {{ row.brandNameEn }}</div>
            <div class="acceptance__flags">
              @if (row.isControlled) {
                <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
              }
              @if (row.isHighAlert) {
                <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
              }
            </div>
          </ng-template>
          <ng-template glCell="lot" let-row>
            {{ row.lotNumber ?? '—' }}
            <div class="acceptance__meta">{{ row.expiryDate ?? '' }}</div>
          </ng-template>
          <ng-template glCell="manufacturer" let-row>
            {{ row.receivedManufacturerName ?? '—' }}
            @if (!row.manufacturerMatches) {
              <div class="acceptance__meta acceptance__meta--warn">
                {{ 'acceptance.expectedManufacturer' | translate: { name: row.expectedManufacturerName ?? '' } }}
              </div>
            }
          </ng-template>
          <ng-template glCell="evidence" let-row>
            @if (row.requiresColdChainEvidence) {
              <p-tag severity="info" [value]="'acceptance.coldChainRequired' | translate" />
            }
            @if (row.requiresCertificateOfAnalysis) {
              <p-tag severity="info" [value]="'acceptance.coaRequired' | translate" />
            }
          </ng-template>
          <ng-template glCell="status" let-row>
            <p-tag [severity]="outcomeSeverity(row.outcome)" [value]="'acceptance.outcomes.' + row.outcome | translate" />
            @if (row.decidedByName) {
              <div class="acceptance__meta">{{ row.decidedByName }}</div>
            }
            @if (row.rejectionReasonName) {
              <div class="acceptance__meta">{{ row.rejectionReasonName }}</div>
            }
          </ng-template>
        </gl-data-table>
      </div>

      <p-dialog
        [visible]="!!selected()"
        (visibleChange)="$event ? null : close()"
        [modal]="true"
        [style]="{ width: '34rem' }"
        [header]="'acceptance.dialogTitle' | translate"
      >
        @if (selected(); as row) {
          <div class="acceptance__dialog">
            <p class="acceptance__meta">
              {{ row.medicationGenericName }} · {{ 'review.lot' | translate }} {{ row.lotNumber ?? '—' }} ·
              {{ row.receivedQuantity | number: '1.0-2' }}
            </p>

            <label class="acceptance__check" for="acceptance-manufacturer">
              <p-checkbox inputId="acceptance-manufacturer" [binary]="true" [ngModel]="manufacturerApproved()" (ngModelChange)="manufacturerApproved.set($event)" />
              {{ 'acceptance.checks.manufacturer' | translate }}
            </label>
            <label class="acceptance__check" for="acceptance-legible">
              <p-checkbox inputId="acceptance-legible" [binary]="true" [ngModel]="lotAndExpiryLegible()" (ngModelChange)="lotAndExpiryLegible.set($event)" />
              {{ 'acceptance.checks.legible' | translate }}
            </label>
            <label class="acceptance__check" for="acceptance-coldchain">
              <p-checkbox inputId="acceptance-coldchain" [binary]="true" [ngModel]="coldChainEvidenceSeen()" (ngModelChange)="coldChainEvidenceSeen.set($event)" />
              {{ 'acceptance.checks.coldChain' | translate }}
              @if (row.requiresColdChainEvidence) {
                <span class="acceptance__required">{{ 'acceptance.required' | translate }}</span>
              }
            </label>
            <label class="acceptance__check" for="acceptance-coa">
              <p-checkbox inputId="acceptance-coa" [binary]="true" [ngModel]="certificateOfAnalysisSeen()" (ngModelChange)="certificateOfAnalysisSeen.set($event)" />
              {{ 'acceptance.checks.coa' | translate }}
              @if (row.requiresCertificateOfAnalysis) {
                <span class="acceptance__required">{{ 'acceptance.required' | translate }}</span>
              }
            </label>

            <label class="acceptance__field" for="acceptance-reason">
              {{ 'acceptance.rejectionReason' | translate }}
              <p-select
                inputId="acceptance-reason"
                [ngModel]="rejectionReasonItemId()"
                (ngModelChange)="rejectionReasonItemId.set($event)"
                [options]="rejectionReasons()"
                optionLabel="nameEn"
                optionValue="id"
                [showClear]="true"
                [placeholder]="'acceptance.rejectionReasonHint' | translate"
                appendTo="body"
              />
            </label>

            <label class="acceptance__field" for="acceptance-comments">
              {{ 'acceptance.comments' | translate }}
              <textarea pTextarea id="acceptance-comments" rows="2" [ngModel]="comments()" (ngModelChange)="comments.set($event)"></textarea>
            </label>

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="close()" />
          <p-button
            severity="danger"
            [label]="'acceptance.reject' | translate"
            [disabled]="submitting() || !rejectionReasonItemId()"
            (onClick)="decide(false)"
          />
          <p-button [label]="'acceptance.accept' | translate" [disabled]="submitting()" (onClick)="decide(true)" />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './acceptance.page.scss',
  // DecimalPipe is also used from the `columns()` cell callback (not just the template).
  providers: [DecimalPipe],
})
export class PharmaceuticalAcceptancePage {
  private readonly acceptanceService = inject(PharmaceuticalAcceptanceService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly rows = signal<PharmaceuticalAcceptance[]>([]);
  protected readonly rejectionReasons = signal<PharmacyLookupItem[]>([]);
  protected readonly selected = signal<PharmaceuticalAcceptance | null>(null);
  protected readonly includeDecided = signal(false);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly manufacturerApproved = signal(false);
  protected readonly coldChainEvidenceSeen = signal(false);
  protected readonly certificateOfAnalysisSeen = signal(false);
  protected readonly lotAndExpiryLegible = signal(false);
  protected readonly rejectionReasonItemId = signal<string | null>(null);
  protected readonly comments = signal<string | null>(null);

  protected readonly canRecord = computed(() => this.permissionService.hasPermission('pharmacy:acceptance:record'));

  protected readonly columns = computed<DataTableColumn<PharmaceuticalAcceptance>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'receipt', header: this.translate.instant('acceptance.receipt'), alwaysVisible: true },
      { key: 'medication', header: this.translate.instant('products.medication') },
      { key: 'lot', header: this.translate.instant('review.lot') },
      { key: 'received', header: this.translate.instant('acceptance.received'), cell: (row) => this.decimalPipe.transform(row.receivedQuantity, '1.0-2') ?? '' },
      { key: 'manufacturer', header: this.translate.instant('acceptance.manufacturer') },
      { key: 'evidence', header: this.translate.instant('acceptance.evidence'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<PharmaceuticalAcceptance>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-pencil',
        label: this.translate.instant('acceptance.review'),
        visible: (row) => row.outcome === 'Pending' && this.canRecord(),
        onClick: (row) => this.open(row),
      },
    ];
  });

  constructor() {
    this.load();

    this.referenceService.lookup('reason-acceptance-rejection', null, 50).subscribe({
      next: (items) => this.rejectionReasons.set(items),
      error: () => this.rejectionReasons.set([]),
    });
  }

  protected onIncludeDecidedChange(value: boolean): void {
    this.includeDecided.set(value);
    this.load();
  }

  protected outcomeSeverity(outcome: PharmaceuticalAcceptance['outcome']): 'success' | 'danger' | 'warn' {
    if (outcome === 'Accepted') {
      return 'success';
    }

    return outcome === 'Rejected' ? 'danger' : 'warn';
  }

  protected open(row: PharmaceuticalAcceptance): void {
    this.selected.set(row);
    this.dialogError.set(null);
    // Nothing is ticked in advance: a pre-ticked check is one nobody looked at.
    this.manufacturerApproved.set(false);
    this.coldChainEvidenceSeen.set(false);
    this.certificateOfAnalysisSeen.set(false);
    this.lotAndExpiryLegible.set(false);
    this.rejectionReasonItemId.set(null);
    this.comments.set(null);
  }

  protected close(): void {
    this.selected.set(null);
    this.dialogError.set(null);
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.acceptanceService.list({ pendingOnly: !this.includeDecided() }).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('acceptance.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected decide(accept: boolean): void {
    const row = this.selected();

    if (!row) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.acceptanceService
      .decide(row.id, {
        accept,
        manufacturerApproved: this.manufacturerApproved(),
        coldChainEvidenceSeen: this.coldChainEvidenceSeen(),
        certificateOfAnalysisSeen: this.certificateOfAnalysisSeen(),
        lotAndExpiryLegible: this.lotAndExpiryLegible(),
        rejectionReasonItemId: accept ? null : this.rejectionReasonItemId(),
        comments: this.comments(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant(accept ? 'acceptance.acceptedToast' : 'acceptance.rejectedToast'));
          this.submitting.set(false);
          this.close();
          this.load();
        },
        error: (error: { message?: string }) => {
          // The server names the missing check -- cold-chain evidence, a legible expiry -- and that
          // is exactly what the pharmacist needs to read.
          this.dialogError.set(error?.message || this.translate.instant('acceptance.decisionError'));
          this.submitting.set(false);
        },
      });
  }
}
