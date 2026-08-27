import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, LocalizedNamePipe, PermissionService, PrintableDocumentComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { InventoryNavComponent } from '../shared/inventory-nav.component';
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
    AppShellLayoutComponent,
    RouterLink,
    InventoryNavComponent,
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
    <gl-app-shell-layout>
      <div gl-sidebar-nav class="no-print">
        <his-inventory-nav />
      </div>

      @if (cycleCount(); as cycleCount) {
        <div class="cycle-count-detail no-print">
          <p-button
            severity="secondary"
            [text]="true"
            icon="pi pi-arrow-left"
            [label]="'cycleCounts.form.back' | translate"
            routerLink="/cycle-counts"
          />

          <header class="cycle-count-detail__header">
            <div class="cycle-count-detail__title-row">
              <h1>{{ cycleCount.number }}</h1>
              <p-tag class="cycle-count-detail__status" [severity]="statusSeverity(cycleCount.status)" [value]="statusLabel(cycleCount.status)" />
            </div>

            <dl class="cycle-count-detail__meta">
              <dt>{{ 'common.warehouse' | translate }}</dt>
              <dd>{{ cycleCount.warehouseName | localizedName: cycleCount.warehouseArabicName }}</dd>
              <dt>{{ 'cycleCounts.form.scheduledDate' | translate }}</dt>
              <dd>{{ cycleCount.scheduledDate | date: 'mediumDate' }}</dd>
              <dt>{{ 'cycleCounts.form.notes' | translate }}</dt>
              <dd>{{ cycleCount.notes || '—' }}</dd>
              <dt>{{ 'warehouseTransfers.detail.created' | translate }}</dt>
              <dd>{{ cycleCount.createdAt | date: 'medium' }}</dd>
            </dl>

            <div class="cycle-count-detail__actions">
              <p-button
                severity="secondary"
                [outlined]="true"
                icon="pi pi-print"
                [label]="'cycleCounts.detail.printCountSheet' | translate"
                (onClick)="print()"
              />
              @if (cycleCount.status === 'Planned' && permissionService.hasPermission('inventory:cycle-counts:write')) {
                <p-button icon="pi pi-play" [label]="'cycleCounts.detail.startCount' | translate" [loading]="actionInFlight()" (onClick)="start()" />
                <p-button severity="danger" [outlined]="true" icon="pi pi-times" [label]="'common.cancel' | translate" [loading]="actionInFlight()" (onClick)="cancel()" />
              }
              @if (cycleCount.status === 'InProgress' && permissionService.hasPermission('inventory:cycle-counts:write')) {
                <p-button
                  icon="pi pi-save"
                  [label]="'cycleCounts.detail.saveCounts' | translate"
                  [loading]="actionInFlight()"
                  [disabled]="!hasUnsavedChanges()"
                  (onClick)="saveCounts()"
                />
                <p-button
                  severity="success"
                  icon="pi pi-check"
                  [label]="'cycleCounts.detail.completeCount' | translate"
                  [loading]="actionInFlight()"
                  [disabled]="!allLinesCounted()"
                  (onClick)="complete()"
                />
                <p-button severity="danger" [outlined]="true" icon="pi pi-times" [label]="'common.cancel' | translate" [loading]="actionInFlight()" (onClick)="cancel()" />
              }
            </div>

            @if (cycleCount.status === 'InProgress' && !allLinesCounted()) {
              <p class="cycle-count-detail__hint">{{ 'cycleCounts.detail.allLinesRequiredHint' | translate }}</p>
            }
          </header>

          <div class="cycle-count-detail__section-title">{{ 'cycleCounts.detail.countSheet' | translate }}</div>

          <div class="cycle-count-detail__card">
            <p-table [value]="lineRows()" dataKey="id" styleClass="inventory-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.item' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.expectedQuantity' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.countedQuantity' | translate }}</th>
                  <th>{{ 'cycleCounts.detail.variance' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-line>
                <tr>
                  <td>{{ line.itemCode }} — {{ line.itemName | localizedName: line.itemArabicName }}</td>
                  <td>{{ line.expectedQuantity }}</td>
                  <td>
                    @if (cycleCount.status === 'InProgress' && permissionService.hasPermission('inventory:cycle-counts:write')) {
                      <input
                        pInputText
                        type="number"
                        class="cycle-count-detail__counted-input"
                        [ngModel]="countedInputs()[line.id]"
                        (ngModelChange)="onCountedChange(line.id, $event)"
                        [ngModelOptions]="{ standalone: true }"
                      />
                    } @else {
                      {{ line.countedQuantity ?? '—' }}
                    }
                  </td>
                  <td [class.cycle-count-detail__variance--positive]="(line.variance ?? 0) > 0" [class.cycle-count-detail__variance--negative]="(line.variance ?? 0) < 0">
                    {{ line.variance ?? '—' }}
                  </td>
                </tr>
              </ng-template>
            </p-table>
          </div>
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
    </gl-app-shell-layout>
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
