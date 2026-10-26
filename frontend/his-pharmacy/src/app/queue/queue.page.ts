import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Subject, debounceTime } from 'rxjs';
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
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { OrderPriority, PharmacyQueueItem } from './queue.models';
import { QueueService } from './queue.service';
import { queueViewRoute, readQueueView, writeQueueView } from './queue-view';

const PRIORITIES: OrderPriority[] = ['Stat', 'Urgent', 'Routine'];

/**
 * The pharmacy worklist (spec §12, §13, §46.1). Sorted STAT-first by the server; the columns are
 * chosen so a pharmacist can triage without opening anything -- what it is, who it is for, whether
 * it is verified, and what would stop it being dispensed. The same queue is also a board
 * (HIS-062, `/queue/board`); the toggle here remembers which face this person prefers.
 */
@Component({
  selector: 'his-pharmacy-queue-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    PharmacyNavComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="queue">
        <header class="queue__header">
          <div>
            <h1>{{ 'queue.title' | translate }}</h1>
            <p class="queue__subtitle">{{ 'queue.subtitle' | translate }}</p>
          </div>
          <div class="queue__header-actions">
            <div class="queue__view" role="group" [attr.aria-label]="'queue.view' | translate">
              <p-button
                icon="pi pi-th-large"
                [label]="'queue.viewBoard' | translate"
                size="small"
                [outlined]="true"
                severity="secondary"
                (onClick)="switchToBoard()"
              />
              <p-button
                icon="pi pi-list"
                [label]="'queue.viewTable' | translate"
                size="small"
                severity="secondary"
                [attr.aria-pressed]="true"
              />
            </div>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          </div>
        </header>

        <div class="queue__filters">
          <p-iconfield class="queue__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'queue.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <label class="queue__field" for="queue-priority">
            {{ 'queue.priority' | translate }}
            <p-select
              inputId="queue-priority"
              [ngModel]="priority()"
              (ngModelChange)="onPriorityChange($event)"
              [options]="priorityOptions()"
              optionLabel="label"
              optionValue="value"
              appendTo="body"
            />
          </label>

          <label class="queue__toggle" for="queue-awaiting">
            <p-checkbox
              inputId="queue-awaiting"
              [ngModel]="awaitingVerificationOnly()"
              (ngModelChange)="toggleAwaitingVerification()"
              [binary]="true"
            />
            {{ 'queue.awaitingVerification' | translate }}
          </label>

          <label class="queue__toggle" for="queue-unresolved">
            <p-checkbox
              inputId="queue-unresolved"
              [ngModel]="unresolvedOnly()"
              (ngModelChange)="toggleUnresolved()"
              [binary]="true"
            />
            {{ 'queue.unresolvedOnly' | translate }}
          </label>
        </div>

        <gl-data-table
          [items]="orders()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [rowActions]="rowActions()"
        >
          <ng-template glCell="priority" let-order>
            <p-tag [severity]="prioritySeverity(order.priority)" [value]="'queue.priorities.' + order.priority | translate" />
          </ng-template>
          <ng-template glCell="patient" let-order>
            {{ order.patientName }}
            <div class="queue__meta">{{ order.patientMrn }}</div>
          </ng-template>
          <ng-template glCell="medication" let-order>
            {{ order.medicationDisplay }}
            @if (!order.medicationConceptId) {
              <p-tag severity="danger" [value]="'queue.unmapped' | translate" />
            }
          </ng-template>
          <ng-template glCell="doseRoute" let-order>
            {{ order.doseDisplay || '—' }}
            <div class="queue__meta">{{ order.route }} · {{ order.frequencyDisplay }}</div>
          </ng-template>
          <ng-template glCell="status" let-order>
            <p-tag [severity]="statusSeverity(order.status)" [value]="'queue.statuses.' + order.status | translate" />
            @if (order.isVerifiedForCurrentVersion) {
              <p-tag severity="success" [value]="'queue.verified' | translate" />
            }
          </ng-template>
          <ng-template glCell="flags" let-order>
            <div class="queue__flags">
              @if (order.isControlled) {
                <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
              }
              @if (order.isHighAlert) {
                <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
              }
              @if (order.requiresFormularyApproval) {
                <p-tag severity="warn" [value]="'formulary.approvalRequiredShort' | translate" />
              }
              @if (order.openClarificationCount > 0) {
                <p-tag severity="info" [value]="('queue.clarifications' | translate) + ' ' + order.openClarificationCount" />
              }
            </div>
          </ng-template>
          <ng-template glCell="remaining" let-order>
            @if (order.remainingQuantity !== null) {
              {{ order.remainingQuantity }} / {{ order.requestedQuantity }}
            } @else {
              <span class="queue__meta">{{ 'queue.continuing' | translate }}</span>
            }
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './queue.page.scss',
})
export class QueuePage {
  private readonly queueService = inject(QueueService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  protected readonly permissionService = inject(PermissionService);
  protected readonly canPrintLabels = computed(() => this.permissionService.hasPermission('pharmacy:dispense:label'));

  protected readonly orders = signal<PharmacyQueueItem[]>([]);
  protected readonly search = signal('');
  protected readonly priority = signal<OrderPriority | null>(null);
  protected readonly awaitingVerificationOnly = signal(false);
  protected readonly unresolvedOnly = signal(false);
  protected readonly loading = signal(false);

  private readonly searchChanged = new Subject<string>();

  protected readonly priorityOptions = computed(() => {
    this.translate.currentLang();
    return [
      { value: null, label: this.translate.instant('common.all') },
      ...PRIORITIES.map((value) => ({ value, label: this.translate.instant(`queue.priorities.${value}`) })),
    ];
  });

  protected readonly columns = computed<DataTableColumn<PharmacyQueueItem>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'priority', header: this.translate.instant('queue.priorityShort'), alwaysVisible: true },
      { key: 'patient', header: this.translate.instant('queue.patient') },
      { key: 'medication', header: this.translate.instant('queue.medication') },
      { key: 'doseRoute', header: this.translate.instant('queue.doseRoute') },
      { key: 'status', header: this.translate.instant('queue.status') },
      { key: 'flags', header: this.translate.instant('queue.flags') },
      { key: 'remaining', header: this.translate.instant('queue.remaining') },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<PharmacyQueueItem>[]>(() => [
    {
      icon: 'pi pi-check-circle',
      label: this.translate.instant('queue.review'),
      onClick: (order) => void this.router.navigate(['/queue', order.id]),
    },
    {
      icon: 'pi pi-print',
      label: this.translate.instant('labels.print'),
      visible: (order) => this.canPrintLabels() && (order.status === 'Dispensed' || order.status === 'PartiallyDispensed'),
      onClick: (order) => void this.router.navigate(['/queue', order.id, 'labels']),
    },
  ]);

  constructor() {
    // Someone who last chose the board lands on the board; the toggle there brings them back.
    if (readQueueView() === 'board') {
      void this.router.navigateByUrl(queueViewRoute('board'), { replaceUrl: true });
      return;
    }

    this.load();
    this.searchChanged.pipe(debounceTime(300)).subscribe((term) => {
      this.search.set(term);
      this.load();
    });
  }

  protected onSearchChange(value: string): void {
    this.searchChanged.next(value);
  }

  protected switchToBoard(): void {
    writeQueueView('board');
    void this.router.navigateByUrl(queueViewRoute('board'));
  }

  protected onPriorityChange(value: OrderPriority | null): void {
    this.priority.set(value);
    this.load();
  }

  protected toggleAwaitingVerification(): void {
    this.awaitingVerificationOnly.set(!this.awaitingVerificationOnly());
    this.load();
  }

  protected toggleUnresolved(): void {
    this.unresolvedOnly.set(!this.unresolvedOnly());
    this.load();
  }

  protected prioritySeverity(priority: OrderPriority): 'danger' | 'warn' | 'secondary' {
    switch (priority) {
      case 'Stat':
        return 'danger';
      case 'Urgent':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected statusSeverity(status: string): 'success' | 'warn' | 'danger' | 'info' | 'secondary' {
    switch (status) {
      case 'ReadyForPreparation':
      case 'Prepared':
      case 'ReadyForPickup':
        return 'success';
      case 'WaitingForClarification':
      case 'OnHold':
      case 'PartiallyDispensed':
        return 'warn';
      case 'Rejected':
        return 'danger';
      case 'UnderReview':
        return 'info';
      default:
        return 'secondary';
    }
  }

  protected load(): void {
    this.loading.set(true);
    this.queueService
      .queue({
        search: this.search() || null,
        priority: this.priority() ?? undefined,
        awaitingVerificationOnly: this.awaitingVerificationOnly(),
        unresolvedMedicationOnly: this.unresolvedOnly(),
      })
      .subscribe({
        next: (rows) => {
          this.orders.set(rows);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('queue.loadError'));
          this.loading.set(false);
        },
      });
  }
}
