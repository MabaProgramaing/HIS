import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { ColdChainDecision, ColdChainReview } from './cold-chain.models';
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
    DecimalPipe,
    DialogModule,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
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

        <p-table [value]="reviews()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'coldChain.excursion' | translate }}</th>
              <th>{{ 'coldChain.where' | translate }}</th>
              <th>{{ 'coldChain.peak' | translate }}</th>
              <th class="cold-chain__num">{{ 'coldChain.lotsAtRisk' | translate }}</th>
              <th class="cold-chain__num">{{ 'coldChain.dispensed' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-review>
            <tr>
              <td>
                {{ review.excursionNumber }}
                <div class="cold-chain__meta">{{ review.excursionStartedAt.slice(0, 16).replace('T', ' ') }}</div>
              </td>
              <td>{{ review.warehouseName }}</td>
              <td>
                {{ review.peakTemperatureCelsius | number: '1.0-1' }} &deg;C
                @if (review.minAllowedCelsius !== null && review.maxAllowedCelsius !== null) {
                  <div class="cold-chain__meta">
                    {{ 'coldChain.allowed' | translate }}
                    {{ review.minAllowedCelsius | number: '1.0-1' }}–{{ review.maxAllowedCelsius | number: '1.0-1' }} &deg;C
                  </div>
                }
              </td>
              <td class="cold-chain__num">{{ review.lots.length }}</td>
              <td class="cold-chain__num">
                <span [class.cold-chain__alert]="review.dispensesDuringExcursion > 0">
                  {{ review.dispensesDuringExcursion }}
                </span>
              </td>
              <td>
                <p-tag [severity]="decisionSeverity(review.decision)" [value]="'coldChain.decisions.' + review.decision | translate" />
                @if (review.decidedByName) {
                  <div class="cold-chain__meta">{{ review.decidedByName }}</div>
                }
                @if (review.decisionNotes) {
                  <div class="cold-chain__meta">{{ review.decisionNotes }}</div>
                }
              </td>
              <td>
                @if (review.decision === 'Pending' && canDecide()) {
                  <p-button [text]="true" [label]="'coldChain.judge' | translate" (onClick)="open(review)" />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="7" class="cold-chain__empty">{{ 'coldChain.none' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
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

            <p-table [value]="review.lots" dataKey="id" styleClass="pharmacy-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'products.medication' | translate }}</th>
                  <th>{{ 'review.lot' | translate }}</th>
                  <th class="cold-chain__num">{{ 'coldChain.atRisk' | translate }}</th>
                  <th class="cold-chain__num">{{ 'coldChain.dispensed' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-lot>
                <tr>
                  <td>
                    {{ lot.medicationGenericName ?? lot.itemCode }}
                    @if (lot.productCode) {
                      <div class="cold-chain__meta">{{ lot.productCode }}</div>
                    }
                  </td>
                  <td>
                    {{ lot.lotNumber ?? '—' }}
                    <div class="cold-chain__meta">{{ lot.expiryDate ?? '' }}</div>
                  </td>
                  <td class="cold-chain__num">{{ lot.quantityAtRisk | number: '1.0-2' }}</td>
                  <td class="cold-chain__num">{{ lot.dispensesDuringExcursion }}</td>
                </tr>
              </ng-template>
            </p-table>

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
})
export class ColdChainPage {
  private readonly coldChainService = inject(ColdChainService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly reviews = signal<ColdChainReview[]>([]);
  protected readonly selected = signal<ColdChainReview | null>(null);
  protected readonly includeDecided = signal(false);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);
  protected readonly notes = signal<string | null>(null);

  protected readonly canDecide = computed(() => this.permissionService.hasPermission('pharmacy:cold-chain:decide'));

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
