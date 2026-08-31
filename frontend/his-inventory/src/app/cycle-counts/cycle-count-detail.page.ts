import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {LocalizedNamePipe, PermissionService, PrintableDocumentComponent, ToastService} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { CycleCount, CycleCountLine, CycleCountStatus } from './cycle-count.models';
import { CycleCountService } from './cycle-count.service';

const STATUS_SEVERITY: Record<CycleCountStatus, 'info' | 'warn' | 'success' | 'danger'> = {
  Planned: 'info',
  InProgress: 'warn',
  Completed: 'success',
  Cancelled: 'danger',
};

@Component({
  selector: 'his-inventory-cycle-count-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    MessageModule,
    DatePipe,
    FormsModule,
    ButtonModule,
    InputTextModule,
    TableModule,
    TagModule,
    PrintableDocumentComponent,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page bare>
      @if (cycleCount(); as cycleCount) {
        <div class="cycle-count-detail no-print">
          <his-inventory-detail-page
            [title]="cycleCount.number"
            backLink="/cycle-counts"
            [backLabel]="'cycleCounts.form.back' | translate"
          >
            <p-tag detail-status [severity]="statusSeverity(cycleCount.status)" [value]="statusLabel(cycleCount.status)" />

            <his-inventory-record-actions detail-actions [actions]="actions()" />

            <ng-container detail-facts>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'common.warehouse' | translate }}</span>
                <span class="inventory-facts__value">
                  {{ cycleCount.warehouseName | localizedName: cycleCount.warehouseArabicName }}
                </span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'cycleCounts.form.scheduledDate' | translate }}</span>
                <span class="inventory-facts__value">{{ cycleCount.scheduledDate | date: 'mediumDate' }}</span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'warehouseTransfers.detail.created' | translate }}</span>
                <span class="inventory-facts__value">{{ cycleCount.createdAt | date: 'medium' }}</span>
              </div>
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'cycleCounts.detail.countSheet' | translate }}</span>
                <span class="inventory-facts__value">{{ countedCount() }} / {{ lineRows().length }}</span>
              </div>
              @if (cycleCount.notes) {
                <div class="inventory-facts__item">
                  <span class="inventory-facts__label">{{ 'cycleCounts.form.notes' | translate }}</span>
                  <span class="inventory-facts__value">{{ cycleCount.notes }}</span>
                </div>
              }
            </ng-container>

            <!-- Why the primary is disabled, said out loud. Previously the button simply sat greyed
                 with the explanation in muted text three elements away. -->
            <ng-container detail-banners>
              @if (cycleCount.status === 'InProgress' && !allLinesCounted()) {
                <p-message severity="info" [closable]="false">
                  {{ 'cycleCounts.detail.allLinesRequiredHint' | translate }}
                </p-message>
              }
            </ng-container>

            <section class="inventory-section">
              <h2 class="inventory-section-title">{{ 'cycleCounts.detail.countSheet' | translate }}</h2>

              <p-table [value]="lineRows()" dataKey="id" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'common.item' | translate }}</th>
                    <th class="inventory-numeric">{{ 'cycleCounts.detail.expectedQuantity' | translate }}</th>
                    <th class="inventory-numeric">{{ 'cycleCounts.detail.countedQuantity' | translate }}</th>
                    <th class="inventory-numeric">{{ 'cycleCounts.detail.variance' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-line>
                  <tr>
                    <td>
                      <div class="inventory-identity">
                        <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                        <span class="inventory-identity__secondary">{{ line.itemName | localizedName: line.itemArabicName }}</span>
                      </div>
                    </td>
                    <td class="inventory-numeric">{{ line.expectedQuantity }}</td>
                    <td class="inventory-numeric">
                      @if (cycleCount.status === 'InProgress' && permissionService.hasPermission('inventory:cycle-counts:write')) {
                        <input
                          pInputText
                          type="number"
                          class="cycle-count-detail__counted-input"
                          [attr.aria-label]="'cycleCounts.detail.countedQuantity' | translate"
                          [ngModel]="countedInputs()[line.id]"
                          (ngModelChange)="onCountedChange(line.id, $event)"
                          [ngModelOptions]="{ standalone: true }"
                        />
                      } @else {
                        {{ line.countedQuantity ?? '&mdash;' }}
                      }
                    </td>
                    <td
                      class="inventory-numeric"
                      [class.cycle-count-detail__variance--positive]="(line.variance ?? 0) > 0"
                      [class.cycle-count-detail__variance--negative]="(line.variance ?? 0) < 0"
                    >
                      {{ line.variance ?? '&mdash;' }}
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </section>
          </his-inventory-detail-page>
        </div>

        <div class="print-only">
          <gl-printable-document
            [title]="printTitle(cycleCount)"
            [subtitle]="'cycleCounts.detail.printSubtitle' | translate"
          >
            <dl class="cycle-count-detail__print-meta">
              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ cycleCount.warehouseName | localizedName: cycleCount.warehouseArabicName }}</dd>
              <dt>{{ 'cycleCounts.form.scheduledDate' | translate }}</dt>
              <dd>{{ cycleCount.scheduledDate | date: 'mediumDate' }}</dd>
            </dl>

            <table class="cycle-count-detail__print-table">
              <thead>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.expectedQuantity' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.countedQuantity' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.variance' | translate }}</th>
                </tr>
              </thead>
              <tbody>
                @for (line of lineRows(); track line.id) {
                  <tr>
                    <td>{{ line.itemCode }}</td>
                    <td>{{ line.itemName | localizedName: line.itemArabicName }}</td>
                    <td>{{ line.expectedQuantity }}</td>
                    <td class="cycle-count-detail__print-blank"></td>
                    <td class="cycle-count-detail__print-blank"></td>
                  </tr>
                }
              </tbody>
            </table>
          </gl-printable-document>
        </div>
      } @else if (loadError()) {
        <div class="inventory-empty">
          <span class="inventory-empty__icon"><i class="pi pi-exclamation-triangle" aria-hidden="true"></i></span>
          <p class="inventory-empty__title">{{ 'cycleCounts.detail.loadFailedTitle' | translate }}</p>
          <p class="inventory-empty__subtitle">{{ loadError() }}</p>
          <p-button severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="retry()" />
        </div>
      } @else {
        <p>{{ 'common.loading' | translate }}</p>
      }
    </his-inventory-page>
  `,
  styleUrl: './cycle-count-detail.page.scss',
})
export class CycleCountDetailPage {
  private readonly cycleCountService = inject(CycleCountService);
  private readonly toastService = inject(ToastService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);
  protected readonly permissionService = inject(PermissionService);

  private readonly statusLabelKeyByValue: Record<CycleCountStatus, string> = {
    Planned: 'cycleCounts.list.statusPlanned',
    InProgress: 'cycleCounts.list.statusInProgress',
    Completed: 'cycleCounts.list.statusCompleted',
    Cancelled: 'cycleCounts.list.statusCancelled',
  };

  protected readonly cycleCount = signal<CycleCount | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly actionInFlight = signal(false);
  protected readonly countedInputs = signal<Record<string, number | null>>({});

  protected readonly lineRows = computed<CycleCountLine[]>(() => this.cycleCount()?.lines ?? []);

  protected readonly allLinesCounted = computed(() => {
    const inputs = this.countedInputs();
    return this.lineRows().every((line) => inputs[line.id] !== null && inputs[line.id] !== undefined);
  });

  protected readonly hasUnsavedChanges = computed(() => {
    const inputs = this.countedInputs();
    return this.lineRows().some((line) => (inputs[line.id] ?? null) !== line.countedQuantity);
  });

  private id: string | null = null;

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id');

    if (this.id) {
      this.load(this.id);
    }
  }

  protected statusSeverity(status: CycleCountStatus): 'info' | 'warn' | 'success' | 'danger' {
    return STATUS_SEVERITY[status];
  }

  protected statusLabel(status: CycleCountStatus): string {
    return this.translate.instant(this.statusLabelKeyByValue[status]);
  }

  protected printTitle(cycleCount: CycleCount): string {
    return `${this.translate.instant('cycleCounts.detail.printTitlePrefix')} ${cycleCount.number}`;
  }

  /** How much of the sheet is done, so the header can say so rather than only the disabled button. */
  protected readonly countedCount = computed(
    () => this.lineRows().filter((line) => line.countedQuantity !== null && line.countedQuantity !== undefined).length,
  );

  /**
   * Counting has one shape: start it, save as you go, complete when every line is done.
   *
   * The page previously showed five buttons at once on an in-progress count, two of them filled --
   * a primary Save and a green Complete -- so the two most consequential actions on the screen
   * competed with each other, with Cancel beside them. Save is the thing a counter does repeatedly
   * and Complete is the thing they do once, so Save is the secondary and Complete the primary.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const cycleCount = this.cycleCount();

    if (!cycleCount) {
      return { primary: null, overflow: [] };
    }

    const busy = this.actionInFlight();
    const canWrite = this.permissionService.hasPermission('inventory:cycle-counts:write');

    const print = {
      label: this.translate.instant('cycleCounts.detail.printCountSheet'),
      icon: 'pi pi-print',
      command: () => this.print(),
    };

    const cancel = {
      label: this.translate.instant('common.cancel'),
      icon: 'pi pi-times',
      styleClass: 'inventory-menu-item--danger',
      command: () => this.cancel(),
    };

    if (cycleCount.status === 'Planned' && canWrite) {
      return {
        primary: { labelKey: 'cycleCounts.detail.startCount', icon: 'pi pi-play', busy, run: () => this.start() },
        overflow: [print, cancel],
      };
    }

    if (cycleCount.status === 'InProgress' && canWrite) {
      return {
        primary: this.allLinesCounted()
          ? { labelKey: 'cycleCounts.detail.completeCount', icon: 'pi pi-check', busy, run: () => this.complete() }
          : null,
        secondary: this.hasUnsavedChanges()
          ? { labelKey: 'cycleCounts.detail.saveCounts', icon: 'pi pi-save', busy, run: () => this.saveCounts() }
          : undefined,
        overflow: [print, cancel],
      };
    }

    return { primary: null, overflow: [print] };
  });

  protected print(): void {
    window.print();
  }

  protected retry(): void {
    if (this.id) {
      this.loadError.set(null);
      this.load(this.id);
    }
  }

  protected onCountedChange(lineId: string, value: number | null): void {
    this.countedInputs.update((current) => ({ ...current, [lineId]: value }));
  }

  protected start(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.start(id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.startedToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.startError'));
        this.actionInFlight.set(false);
      },
    });
  }

  protected saveCounts(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    const inputs = this.countedInputs();
    const lines = this.lineRows()
      .filter((line) => inputs[line.id] !== null && inputs[line.id] !== undefined)
      .map((line) => ({ lineId: line.id, countedQuantity: inputs[line.id] as number }));

    if (lines.length === 0) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.recordLines(id, lines).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.savedToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.saveError'));
        this.actionInFlight.set(false);
      },
    });
  }

  protected complete(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.complete(id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.completedToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.completeError'));
        this.actionInFlight.set(false);
      },
    });
  }

  protected cancel(): void {
    const id = this.id;

    if (!id) {
      return;
    }

    this.actionInFlight.set(true);

    this.cycleCountService.cancel(id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('cycleCounts.detail.cancelledToast'));
        this.load(id);
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('cycleCounts.detail.cancelError'));
        this.actionInFlight.set(false);
      },
    });
  }

  private load(id: string): void {
    this.cycleCountService.getById(id).subscribe({
      next: (cycleCount) => {
        this.cycleCount.set(cycleCount);
        this.countedInputs.set(
          Object.fromEntries(cycleCount.lines.map((line) => [line.id, line.countedQuantity])),
        );
        this.actionInFlight.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('cycleCounts.detail.loadErrorToast'));
        this.actionInFlight.set(false);
        this.loadError.set(this.translate.instant('cycleCounts.detail.loadErrorDetail'));
      },
    });
  }
}
