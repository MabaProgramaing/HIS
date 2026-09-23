import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { QueueService } from '../queue/queue.service';
import { PharmacyStaffMember, WardSummary } from '../queue/queue.models';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { FloorStockList, FloorStockReplenishment, FloorStockStatus } from './floor-stock.models';
import { FloorStockService } from './floor-stock.service';

/**
 * Ward floor stock (spec §38; HIS-078): what a ward is approved to hold, what it holds right now —
 * read from Inventory's balances, never a pharmacy-side number — and the top-ups sent to it.
 *
 * A run creates a real Inventory transfer, so the page never claims stock has moved: it says what was
 * sent and waits for the ward to sign. A delivery carrying controlled or high-alert stock cannot be
 * signed for without naming a witness, which is the rule the controlled register is built on.
 */
@Component({
  selector: 'his-pharmacy-floor-stock-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DecimalPipe,
    DialogModule,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="floor-stock">
        <header class="floor-stock__header">
          <div>
            <h1>{{ 'floorStock.title' | translate }}</h1>
            <p class="floor-stock__subtitle">{{ 'floorStock.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        <div class="floor-stock__filters">
          <label class="floor-stock__field" for="floor-stock-ward">
            {{ 'cycleFill.ward' | translate }}
            <p-select
              inputId="floor-stock-ward"
              [ngModel]="selectedListId()"
              (ngModelChange)="onListChange($event)"
              [options]="lists()"
              optionLabel="wardNameEn"
              optionValue="id"
              [placeholder]="'floorStock.chooseWard' | translate"
              appendTo="body"
            />
          </label>
          @if (selected(); as list) {
            <span class="floor-stock__meta">
              {{ 'floorStock.servedBy' | translate: { pharmacy: list.pharmacyLocationName } }} ·
              {{ 'floorStock.methods.' + list.method | translate }}
              @if (list.method === 'ConsumptionBased') {
                ({{ 'floorStock.windowDays' | translate: { days: list.consumptionWindowDays } }})
              }
              @if (list.responsibleNurseManagerName) {
                · {{ list.responsibleNurseManagerName }}
              }
            </span>
            <p-button
              icon="pi pi-send"
              [label]="'floorStock.runReplenishment' | translate"
              [disabled]="running() || !canReplenish()"
              (onClick)="runReplenishment()"
            />
          }
        </div>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        @if (status(); as current) {
          <h2 class="floor-stock__section">{{ 'floorStock.onTheWard' | translate }}</h2>

          <p-table [value]="current.lines" dataKey="floorStockListLineId" [rowHover]="true" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'products.medication' | translate }}</th>
                <th class="floor-stock__num">{{ 'floorStock.onHand' | translate }}</th>
                <th class="floor-stock__num">{{ 'floorStock.par' | translate }}</th>
                <th class="floor-stock__num">{{ 'floorStock.max' | translate }}</th>
                <th class="floor-stock__num">{{ 'floorStock.variance' | translate }}</th>
                <th class="floor-stock__num">{{ 'floorStock.used' | translate }}</th>
                <th class="floor-stock__num">{{ 'floorStock.suggested' | translate }}</th>
                <th>{{ 'review.expiry' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>
                  {{ row.medicationGenericName }}
                  <div class="floor-stock__meta">{{ row.productCode }} · {{ row.brandNameEn }}</div>
                  <div class="floor-stock__flags">
                    @if (row.isControlled) {
                      <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
                    }
                    @if (row.isHighAlert) {
                      <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
                    }
                  </div>
                </td>
                <td class="floor-stock__num">{{ row.onHandQuantity | number: '1.0-2' }}</td>
                <td class="floor-stock__num">{{ row.parQuantity | number: '1.0-2' }}</td>
                <td class="floor-stock__num">{{ row.maxQuantity | number: '1.0-2' }}</td>
                <td class="floor-stock__num">
                  <span [class.floor-stock__short]="row.isBelowPar">{{ row.varianceToPar | number: '1.0-2' }}</span>
                </td>
                <td class="floor-stock__num">{{ row.consumedInWindow | number: '1.0-2' }}</td>
                <td class="floor-stock__num"><strong>{{ row.suggestedQuantity | number: '1.0-2' }}</strong></td>
                <td>{{ row.earliestExpiry ?? '—' }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="8" class="floor-stock__empty">{{ 'floorStock.noLines' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }

        @if (selectedListId()) {
          <h2 class="floor-stock__section">{{ 'floorStock.topUps' | translate }}</h2>

          <p-table [value]="replenishments()" dataKey="id" [rowHover]="true" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'floorStock.transfer' | translate }}</th>
                <th>{{ 'floorStock.method' | translate }}</th>
                <th class="floor-stock__num">{{ 'floorStock.lines' | translate }}</th>
                <th>{{ 'common.status' | translate }}</th>
                <th>{{ 'floorStock.signedFor' | translate }}</th>
                <th>{{ 'common.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-run>
              <tr>
                <td>
                  {{ run.stockTransferNumber }}
                  <div class="floor-stock__meta">{{ run.requestedAt.slice(0, 16).replace('T', ' ') }}</div>
                </td>
                <td>{{ 'floorStock.methods.' + run.method | translate }}</td>
                <td class="floor-stock__num">{{ run.lines.length }}</td>
                <td>
                  <p-tag [severity]="statusSeverity(run.status)" [value]="'floorStock.statuses.' + run.status | translate" />
                  @if (run.requiresWitness) {
                    <p-tag severity="danger" [value]="'floorStock.witnessRequired' | translate" />
                  }
                </td>
                <td>
                  {{ run.receivedByName ?? '—' }}
                  @if (run.witnessName) {
                    <div class="floor-stock__meta">{{ 'floorStock.witnessedBy' | translate: { name: run.witnessName } }}</div>
                  }
                </td>
                <td>
                  @if (run.status === 'Dispatched' && canReplenish()) {
                    <p-button [text]="true" [label]="'floorStock.confirmReceipt' | translate" (onClick)="openReceipt(run)" />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6" class="floor-stock__empty">{{ 'floorStock.noTopUps' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </div>

      <p-dialog
        [visible]="!!receiving()"
        (visibleChange)="$event ? null : closeReceipt()"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'floorStock.confirmReceipt' | translate"
      >
        @if (receiving(); as run) {
          <div class="floor-stock__dialog">
            <p class="floor-stock__meta">{{ run.stockTransferNumber }} · {{ run.lines.length }} {{ 'floorStock.lines' | translate }}</p>

            @if (run.requiresWitness) {
              <label class="floor-stock__field" for="floor-stock-witness">
                {{ 'floorStock.witness' | translate }}
                <p-select
                  inputId="floor-stock-witness"
                  [ngModel]="witnessUserId()"
                  (ngModelChange)="witnessUserId.set($event)"
                  [options]="staff()"
                  optionLabel="name"
                  optionValue="id"
                  [showClear]="true"
                  [placeholder]="'floorStock.witnessHint' | translate"
                  appendTo="body"
                />
              </label>
            }

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeReceipt()" />
          <p-button [label]="'floorStock.sign' | translate" [disabled]="submitting()" (onClick)="confirmReceipt()" />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './floor-stock.page.scss',
})
export class FloorStockPage {
  private readonly floorStockService = inject(FloorStockService);
  private readonly queueService = inject(QueueService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly lists = signal<FloorStockList[]>([]);
  protected readonly wards = signal<WardSummary[]>([]);
  protected readonly staff = signal<PharmacyStaffMember[]>([]);
  protected readonly status = signal<FloorStockStatus | null>(null);
  protected readonly replenishments = signal<FloorStockReplenishment[]>([]);
  protected readonly selectedListId = signal<string | null>(null);
  protected readonly receiving = signal<FloorStockReplenishment | null>(null);
  protected readonly witnessUserId = signal<string | null>(null);
  protected readonly running = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly canReplenish = computed(() => this.permissionService.hasPermission('pharmacy:floor-stock:replenish'));

  protected readonly selected = computed(() => this.lists().find((list) => list.id === this.selectedListId()) ?? null);

  constructor() {
    this.load();

    this.queueService.wards().subscribe({
      next: (wards) => this.wards.set(wards),
      error: () => this.wards.set([]),
    });

    this.queueService.searchStaff(null).subscribe({
      next: (staff) => this.staff.set(staff),
      error: () => this.staff.set([]),
    });
  }

  protected statusSeverity(status: FloorStockReplenishment['status']): 'success' | 'warn' | 'secondary' {
    if (status === 'Received') {
      return 'success';
    }

    return status === 'Dispatched' ? 'warn' : 'secondary';
  }

  protected onListChange(id: string | null): void {
    this.selectedListId.set(id);
    this.loadSelected();
  }

  protected load(): void {
    this.error.set(null);

    this.floorStockService.lists().subscribe({
      next: (lists) => {
        this.lists.set(lists);

        if (!this.selectedListId() && lists.length) {
          this.selectedListId.set(lists[0].id);
        }

        this.loadSelected();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('floorStock.loadError')),
    });
  }

  protected runReplenishment(): void {
    const listId = this.selectedListId();

    if (!listId) {
      return;
    }

    this.running.set(true);
    this.error.set(null);

    this.floorStockService.replenish(listId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('floorStock.sentToast'));
        this.running.set(false);
        this.loadSelected();
      },
      error: (error: { message?: string }) => {
        // The server says why: nothing below par, or the pharmacy has no eligible stock for the
        // lines that are. Both are things the pharmacist needs to read, not a generic failure.
        this.error.set(error?.message || this.translate.instant('floorStock.runError'));
        this.running.set(false);
      },
    });
  }

  protected openReceipt(run: FloorStockReplenishment): void {
    this.receiving.set(run);
    this.witnessUserId.set(null);
    this.dialogError.set(null);
  }

  protected closeReceipt(): void {
    this.receiving.set(null);
    this.dialogError.set(null);
  }

  protected confirmReceipt(): void {
    const run = this.receiving();

    if (!run) {
      return;
    }

    this.submitting.set(true);
    this.dialogError.set(null);

    this.floorStockService.confirmReceipt(run.id, { witnessUserId: this.witnessUserId() }).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('floorStock.receivedToast'));
        this.submitting.set(false);
        this.closeReceipt();
        this.loadSelected();
      },
      error: (error: { message?: string }) => {
        this.dialogError.set(error?.message || this.translate.instant('floorStock.receiptError'));
        this.submitting.set(false);
      },
    });
  }

  private loadSelected(): void {
    const listId = this.selectedListId();

    if (!listId) {
      this.status.set(null);
      this.replenishments.set([]);
      return;
    }

    this.floorStockService.status(listId).subscribe({
      next: (status) => this.status.set(status),
      error: () => this.status.set(null),
    });

    this.floorStockService.replenishments({ floorStockListId: listId }).subscribe({
      next: (rows) => this.replenishments.set(rows),
      error: () => this.replenishments.set([]),
    });
  }
}
