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
import { ColdChainDecision, ColdChainReview, ColdChainReviewLot } from './cold-chain.models';
import { ColdChainService } from './cold-chain.service';

/**
 * Cold-chain reviews (spec §37; HIS-080): the excursions waiting on a pharmacist, the lots they hold
 * out of use, and how many patients already received stock from that fridge.
 *
 * The decision is deliberately two-sided and unequal: releasing needs no justification beyond the
 * pharmacist's name, withdrawing stock needs the assessment that supports it — because that is the
 * one somebody will read in a year.
 */
@Component({
  selector: 'his-pharmacy-cold-chain-page',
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

      <div class="cold-chain">
        <header class="cold-chain__header">
          <div>
            <h1>{{ 'coldChain.title' | translate }}</h1>
            <p class="cold-chain__subtitle">{{ 'coldChain.subtitle' | translate }}</p>
          </div>
          <div class="cold-chain__header-actions">
            <label class="cold-chain__check" for="cold-chain-decided">
              <p-checkbox inputId="cold-chain-decided" [binary]="true" [ngModel]="includeDecided()" (ngModelChange)="onIncludeDecidedChange($event)" />
              {{ 'coldChain.includeDecided' | translate }}
            </label>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <gl-data-table [items]="reviews()" [columns]="columns()" [loading]="loading()" [lazy]="false" [rowKey]="'id'" [rowActions]="rowActions()">
          <ng-template glCell="excursion" let-review>
            {{ review.excursionNumber }}
            <div class="cold-chain__meta">{{ review.excursionStartedAt.slice(0, 16).replace('T', ' ') }}</div>
          </ng-template>
          <ng-template glCell="peak" let-review>
            {{ review.peakTemperatureCelsius | number: '1.0-1' }} &deg;C
            @if (review.minAllowedCelsius !== null && review.maxAllowedCelsius !== null) {
              <div class="cold-chain__meta">
                {{ 'coldChain.allowed' | translate }}
                {{ review.minAllowedCelsius | number: '1.0-1' }}–{{ review.maxAllowedCelsius | number: '1.0-1' }} &deg;C
              </div>
            }
          </ng-template>
          <ng-template glCell="dispensed" let-review>
            <span [class.cold-chain__alert]="review.dispensesDuringExcursion > 0">
              {{ review.dispensesDuringExcursion }}
            </span>
          </ng-template>
          <ng-template glCell="status" let-review>
            <p-tag [severity]="decisionSeverity(review.decision)" [value]="'coldChain.decisions.' + review.decision | translate" />
            @if (review.decidedByName) {
              <div class="cold-chain__meta">{{ review.decidedByName }}</div>
            }
            @if (review.decisionNotes) {
              <div class="cold-chain__meta">{{ review.decisionNotes }}</div>
            }
          </ng-template>
        </gl-data-table>
      </div>

      <p-dialog
        [visible]="!!selected()"
        (visibleChange)="$event ? null : close()"
        [modal]="true"
        [style]="{ width: '44rem' }"
        [header]="'coldChain.judge' | translate"
      >
        @if (selected(); as review) {
          <div class="cold-chain__dialog">
            <p class="cold-chain__meta">
              {{ review.excursionNumber }} · {{ review.warehouseName }} ·
              {{ 'coldChain.peak' | translate }} {{ review.peakTemperatureCelsius | number: '1.0-1' }} &deg;C
            </p>

            <gl-data-table [items]="review.lots" [columns]="lotColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="medication" let-lot>
                {{ lot.medicationGenericName ?? lot.itemCode }}
                @if (lot.productCode) {
                  <div class="cold-chain__meta">{{ lot.productCode }}</div>
                }
              </ng-template>
              <ng-template glCell="lot" let-lot>
                {{ lot.lotNumber ?? '—' }}
                <div class="cold-chain__meta">{{ lot.expiryDate ?? '' }}</div>
              </ng-template>
            </gl-data-table>

            <label class="cold-chain__field" for="cold-chain-notes">
              {{ 'coldChain.assessment' | translate }}
              <textarea
                pTextarea
                id="cold-chain-notes"
                rows="3"
                [ngModel]="notes()"
                (ngModelChange)="notes.set($event)"
                [placeholder]="'coldChain.assessmentHint' | translate"
              ></textarea>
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
            [label]="'coldChain.withdraw' | translate"
            [disabled]="submitting() || !notes()"
            (onClick)="decide('Destroyed')"
          />
          <p-button
            severity="warn"
            [label]="'coldChain.quarantine' | translate"
            [disabled]="submitting() || !notes()"
            (onClick)="decide('Quarantined')"
          />
          <p-button [label]="'coldChain.release' | translate" [disabled]="submitting()" (onClick)="decide('Released')" />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './cold-chain.page.scss',
  providers: [DecimalPipe],
})
export class ColdChainPage {
  private readonly coldChainService = inject(ColdChainService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly reviews = signal<ColdChainReview[]>([]);
  protected readonly selected = signal<ColdChainReview | null>(null);
  protected readonly includeDecided = signal(false);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);
  protected readonly notes = signal<string | null>(null);

  protected readonly canDecide = computed(() => this.permissionService.hasPermission('pharmacy:cold-chain:decide'));

  protected readonly columns = computed<DataTableColumn<ColdChainReview>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'excursion', header: this.translate.instant('coldChain.excursion'), alwaysVisible: true, exportable: false },
      { key: 'where', header: this.translate.instant('coldChain.where'), cell: (row) => row.warehouseName },
      { key: 'peak', header: this.translate.instant('coldChain.peak'), exportable: false },
      { key: 'lotsAtRisk', header: this.translate.instant('coldChain.lotsAtRisk'), cell: (row) => String(row.lots.length) },
      { key: 'dispensed', header: this.translate.instant('coldChain.dispensed'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<ColdChainReview>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-gavel',
        label: this.translate.instant('coldChain.judge'),
        visible: (row) => row.decision === 'Pending' && this.canDecide(),
        onClick: (row) => this.open(row),
      },
    ];
  });

  protected readonly lotColumns = computed<DataTableColumn<ColdChainReviewLot>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('products.medication'), alwaysVisible: true, exportable: false },
      { key: 'lot', header: this.translate.instant('review.lot'), exportable: false },
      { key: 'atRisk', header: this.translate.instant('coldChain.atRisk'), cell: (row) => this.decimalPipe.transform(row.quantityAtRisk, '1.0-2') ?? '' },
      { key: 'dispensed', header: this.translate.instant('coldChain.dispensed'), cell: (row) => String(row.dispensesDuringExcursion) },
    ];
  });

  constructor() {
    this.load();
  }

  protected decisionSeverity(decision: ColdChainDecision): 'success' | 'danger' | 'warn' {
    if (decision === 'Released') {
      return 'success';
    }

    return decision === 'Pending' ? 'warn' : 'danger';
  }

  protected onIncludeDecidedChange(value: boolean): void {
    this.includeDecided.set(value);
    this.load();
  }

  protected open(review: ColdChainReview): void {
    this.selected.set(review);
    this.notes.set(null);
    this.dialogError.set(null);
  }

  protected close(): void {
    this.selected.set(null);
    this.dialogError.set(null);
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.coldChainService.reviews({ pendingOnly: !this.includeDecided() }).subscribe({
      next: (reviews) => {
        this.reviews.set(reviews);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('coldChain.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected decide(decision: 'Released' | 'Quarantined' | 'Destroyed'): void {
    const review = this.selected();

    if (!review) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.coldChainService.decide(review.id, { decision, notes: this.notes() }).subscribe({
      next: () => {
        this.toastService.success(
          this.translate.instant(decision === 'Released' ? 'coldChain.releasedToast' : 'coldChain.withdrawnToast'),
        );
        this.submitting.set(false);
        this.close();
        this.load();
      },
      error: (error: { message?: string }) => {
        this.dialogError.set(error?.message || this.translate.instant('coldChain.decisionError'));
        this.submitting.set(false);
      },
    });
  }
}
