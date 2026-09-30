import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Subject, debounceTime, interval } from 'rxjs';
import { GlLiveRegionComponent, AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyAvailabilityComponent } from '../stock/availability.component';
import { QueueStatLaneComponent } from './queue-stat-lane.component';
import {
  QUEUE_STAGES,
  QueueBoard,
  QueueBoardActionResult,
  QueueBoardCard,
  QueueBoardStage,
  QueueStage,
  STAT_LANE,
} from './queue.models';
import { QueueService } from './queue.service';
import { queueViewRoute, writeQueueView } from './queue-view';

/** How often the board asks for the pipeline again while the tab is visible. */
export const BOARD_REFRESH_MS = 30_000;

/**
 * Which column a card can be dragged or sent to from where (HIS-062). Mirrors the server's table:
 * Preparing needs a verification and Delivered a dispense, so neither is offered as a drop; the
 * server refuses them anyway, this only keeps the board from inviting a move it will refuse.
 */
export function allowedTargets(stage: QueueStage): QueueStage[] {
  switch (stage) {
    case 'New':
      return ['Verifying'];
    case 'Verifying':
      return [];
    case 'Preparing':
      return ['Ready'];
    case 'Ready':
      return ['Ready'];
    // A rewritten order still has to be reviewed, and a held one is picked back up the same way
    // (HIS-082). Nothing moves *into* Modified or Discontinued from here: the prescriber decides
    // those in the clinical record, and the server refuses the drag.
    case 'Modified':
      return ['Verifying'];
    case 'Held':
      return ['Verifying'];
    default:
      return [];
  }
}

/**
 * The pharmacy queue as a board (HIS-062): one column per stage of the dispensing pipeline, a card
 * per order with who, what, how urgent and how long it has waited, red when the stage SLA for its
 * priority is breached. A drag is the corresponding command, refused with a toast when the state
 * machine says no; the same moves are on each card as buttons so the board is keyboard-operable.
 * A selection can be verified, marked ready or printed at once. Refreshes every 30 s while visible.
 */
@Component({
  selector: 'his-pharmacy-queue-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    GlLiveRegionComponent,
    QueueStatLaneComponent,
    PharmacyAvailabilityComponent,
    AppShellLayoutComponent,
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
    DatePipe,
    FormsModule,
    RouterLink,
    PharmacyNavComponent,
    ButtonModule,
    CheckboxModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="board">
        <header class="board__header">
          <div>
            <h1>{{ 'board.title' | translate }}</h1>
            <p class="board__subtitle">
              {{ 'board.subtitle' | translate }}
              @if (board(); as board) {
                · {{ 'board.updatedAt' | translate }} {{ board.generatedAt | date: 'HH:mm:ss' }}
              }
            </p>
          </div>
          <div class="board__header-actions">
            <div class="board__view" role="group" [attr.aria-label]="'queue.view' | translate">
              <p-button
                icon="pi pi-th-large"
                [label]="'queue.viewBoard' | translate"
                size="small"
                [outlined]="false"
                severity="secondary"
                [attr.aria-pressed]="true"
              />
              <p-button
                icon="pi pi-list"
                [label]="'queue.viewTable' | translate"
                size="small"
                [outlined]="true"
                severity="secondary"
                (onClick)="switchToTable()"
              />
            </div>
            <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" [loading]="loading()" (onClick)="load()" />

            <!--
              The board refreshes itself on a timer (HIS-130). A sighted user watches cards move; a
              keyboard or screen-reader user was told nothing at all, because this app had exactly one
              live region and it was the handheld scan frame. Announced politely and only when a stage
              count actually changed -- a sentence on every tick would be noise, and noise on this
              channel teaches people to ignore it.
            -->
            <gl-live-region [message]="boardAnnouncement()" />
          </div>
        </header>

        <div class="board__filters">
          <p-iconfield class="board__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'board.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>
          <p class="board__legend" aria-hidden="true">
            <span class="board__legend-item board__legend-item--breached">{{ 'board.legend.late' | translate }}</span>
            <span class="board__legend-item">{{ 'board.legend.onTime' | translate }}</span>
          </p>
        </div>

        <!-- The bulk bar appears only with a selection, above the columns so it is the same
             distance from every card. -->
        @if (selectedIds().size > 0) {
          <div class="board__bulk" role="region" [attr.aria-label]="'board.bulk.title' | translate">
            <span class="board__bulk-count">{{ selectedIds().size }} {{ 'board.bulk.selected' | translate }}</span>
            @if (canVerify()) {
              <p-button
                icon="pi pi-check-circle"
                size="small"
                [label]="'board.bulk.verify' | translate"
                [disabled]="busy() || !selectedIn('New', 'Verifying')"
                (onClick)="bulkVerify()"
              />
            }
            @if (canProgress()) {
              <p-button
                icon="pi pi-box"
                size="small"
                severity="secondary"
                [label]="'board.bulk.markReady' | translate"
                [disabled]="busy() || !selectedIn('Preparing', 'Ready')"
                (onClick)="bulkMove('Ready')"
              />
            }
            @if (canPrintLabels()) {
              <p-button
                icon="pi pi-print"
                size="small"
                severity="secondary"
                [label]="'board.bulk.printLabels' | translate"
                [disabled]="busy() || !selectedIn('Delivered')"
                (onClick)="printSelected()"
              />
            }
            <p-button icon="pi pi-times" size="small" [text]="true" [label]="'board.bulk.clear' | translate" (onClick)="clearSelection()" />
          </div>
        }

        @if (loadError()) {
          <div class="board__error">
            <i class="pi pi-exclamation-triangle" aria-hidden="true"></i>
            <span>{{ loadError() }}</span>
            <p-button size="small" severity="secondary" [outlined]="true" [label]="'common.retry' | translate" (onClick)="load()" />
          </div>
        }

        @if (statLane(); as lane) {
          <his-pharmacy-queue-stat-lane
            [lane]="lane"
            [age]="stageAgeFor"
            [label]="cardLabelFor"
            (open)="openReview($event)"
          />
        }

        <div class="board__columns" cdkDropListGroup>
          @for (column of columns(); track column.stage) {
            <section
              class="board__column"
              [class.board__column--drop-target]="dragFrom() !== null && canDrop(dragFrom()!, column.stage)"
              [attr.aria-labelledby]="'board-column-' + column.stage"
              cdkDropList
              [cdkDropListData]="column.stage"
              [cdkDropListEnterPredicate]="enterPredicate"
              (cdkDropListDropped)="onDrop($event)"
            >
              <header class="board__column-header">
                <h2 class="board__column-title" [id]="'board-column-' + column.stage">
                  {{ 'board.stages.' + column.stage | translate }}
                </h2>
                <span class="board__column-count" [attr.aria-label]="column.count + ' ' + ('board.inStage' | translate)">{{ column.count }}</span>
                @if (column.breachedCount > 0) {
                  <span class="board__column-late" [title]="'board.legend.late' | translate">{{ column.breachedCount }}</span>
                }
              </header>

              <div class="board__cards">
                @for (card of column.cards; track card.id) {
                  <article
                    class="board__card"
                    [class.board__card--breached]="card.isSlaBreached"
                    [class.board__card--selected]="selectedIds().has(card.id)"
                    [class]="'board__card board__card--' + card.priority.toLowerCase()"
                    cdkDrag
                    [cdkDragData]="card"
                    [cdkDragDisabled]="!canProgress() || allowedTargets(card.stage).length === 0"
                    (cdkDragStarted)="dragFrom.set(card.stage)"
                    (cdkDragEnded)="dragFrom.set(null)"
                    tabindex="0"
                    [attr.aria-label]="cardLabel(card)"
                    (keydown.enter)="openReview(card)"
                  >
                    <div class="board__card-top">
                      <p-checkbox
                        [binary]="true"
                        [ngModel]="selectedIds().has(card.id)"
                        (ngModelChange)="toggleSelected(card.id, $event)"
                        [inputId]="'board-select-' + card.id"
                        [ariaLabel]="('board.select' | translate) + ' ' + card.patientName"
                      />
                      <p-tag [severity]="prioritySeverity(card.priority)" [value]="'queue.priorities.' + card.priority | translate" />
                      <span class="board__card-timer" [class.board__card-timer--breached]="card.isSlaBreached">
                        <i class="pi pi-clock" aria-hidden="true"></i>
                        {{ stageAge(card) }}
                        @if (card.slaMinutes !== null) {
                          <span class="board__card-sla">/ {{ card.slaMinutes }} {{ 'board.minutesShort' | translate }}</span>
                        }
                      </span>
                    </div>

                    <a class="board__card-patient" [routerLink]="['/queue', card.id]">{{ card.patientName }}</a>
                    <div class="board__card-meta">{{ card.patientMrn }}</div>
                    <div class="board__card-medication">{{ card.medicationDisplay }}</div>
                    <div class="board__card-meta">
                      {{ card.doseDisplay || '—' }}@if (card.frequencyDisplay) { · {{ card.frequencyDisplay }}}
                    </div>

                    @if (card.amendment && !card.amendment.isEmpty) {
                      <div class="board__card-diff">
                        <strong>{{ 'board.amendment.title' | translate: { version: card.orderVersion } }}</strong>
                        @if (card.amendment.medicationChanged) {
                          <span >
                            {{ 'board.amendment.medication' | translate }}: <del>{{ card.amendment.previousMedicationDisplay }}</del>
                          </span>
                        }
                        @if (card.amendment.doseChanged) {
                          <span >
                            {{ 'board.amendment.dose' | translate }}: <del>{{ card.amendment.previousDoseDisplay || '—' }}</del> → {{ card.doseDisplay || '—' }}
                          </span>
                        }
                        @if (card.amendment.routeChanged) {
                          <span >
                            {{ 'board.amendment.route' | translate }}: <del>{{ card.amendment.previousRoute }}</del>
                          </span>
                        }
                        @if (card.amendment.frequencyChanged) {
                          <span >
                            {{ 'board.amendment.frequency' | translate }}: <del>{{ card.amendment.previousFrequencyDisplay || '—' }}</del> → {{ card.frequencyDisplay || '—' }}
                          </span>
                        }
                        @if (card.amendment.scheduleChanged) {
                          <span >{{ 'board.amendment.schedule' | translate }}</span>
                        }
                        @if (card.amendment.previousDispensedQuantity > 0) {
                          <p-tag
                            severity="danger"
                            [value]="'board.amendment.alreadyDispensed' | translate: { quantity: card.amendment.previousDispensedQuantity }"
                          />
                        }
                      </div>
                    }

                    @if (card.stage === 'Discontinued' && card.amendmentReason) {
                      <div class="board__card-diff">
                        <strong>{{ 'board.stopReason' | translate }}</strong>
                        <span>{{ card.amendmentReason }}</span>
                      </div>
                    }

                    @if (canSeeStock() && card.medicationConceptId && card.pharmacyLocationId) {
                      <his-pharmacy-availability
                        class="board__card-stock"
                        [locationId]="card.pharmacyLocationId"
                        [conceptId]="card.medicationConceptId"
                        [compact]="true"
                      />
                    }

                    <div class="board__card-flags">
                      <p-tag severity="secondary" [value]="'queue.statuses.' + card.status | translate" />
                      @if (!card.medicationConceptId) {
                        <p-tag severity="danger" [value]="'queue.unmapped' | translate" />
                      }
                      @if (card.isControlled) {
                        <p-tag severity="danger" [value]="'medications.flags.controlled' | translate" />
                      }
                      @if (card.stockReservationId) {
                        <p-tag severity="info" [value]="'queue.reserved' | translate" />
                      }
                      @if (card.stockIssuePendingDispenseId) {
                        <p-tag severity="danger" [value]="'queue.stockIssuePending' | translate" />
                      }
                      @if (card.isHighAlert) {
                        <p-tag severity="warn" [value]="'medications.flags.highAlert' | translate" />
                      }
                      @if (card.openClarificationCount > 0) {
                        <p-tag severity="info" [value]="('queue.clarifications' | translate) + ' ' + card.openClarificationCount" />
                      }
                    </div>

                    <div class="board__card-actions">
                      <p-button icon="pi pi-search" [text]="true" size="small" [label]="'queue.review' | translate" [routerLink]="['/queue', card.id]" />
                      @if (card.stockIssuePendingDispenseId && canDispense()) {
                        <p-button
                          icon="pi pi-replay"
                          [text]="true"
                          size="small"
                          severity="danger"
                          [label]="'queue.retryStockIssue' | translate"
                          [disabled]="busy()"
                          (onClick)="retryStockIssue(card.stockIssuePendingDispenseId)"
                        />
                      }
                      @if (canProgress()) {
                        @for (target of allowedTargets(card.stage); track target) {
                          <p-button
                            [icon]="target === 'Verifying' ? 'pi pi-eye' : 'pi pi-box'"
                            [text]="true"
                            size="small"
                            [label]="moveLabel(card, target) | translate"
                            [disabled]="busy()"
                            (onClick)="move([card.id], target)"
                          />
                        }
                      }
                      @if (canPrintLabels() && card.stage === 'Delivered') {
                        <p-button icon="pi pi-print" [text]="true" size="small" [label]="'labels.print' | translate" [routerLink]="['/queue', card.id, 'labels']" />
                      }
                    </div>
                  </article>
                }
                @if (column.cards.length === 0 && !loading()) {
                  <p class="board__column-empty">{{ 'board.emptyColumn' | translate }}</p>
                }
              </div>
            </section>
          }
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './queue-board.page.scss',
})
export class QueueBoardPage {
  private readonly queueService = inject(QueueService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly permissionService = inject(PermissionService);

  protected readonly canVerify = computed(() => this.permissionService.hasPermission('pharmacy:verification:perform'));
  protected readonly canProgress = computed(() => this.permissionService.hasPermission('pharmacy:orders:progress'));
  protected readonly canPrintLabels = computed(() => this.permissionService.hasPermission('pharmacy:dispense:label'));
  protected readonly canSeeStock = computed(() => this.permissionService.hasPermission('pharmacy:stock:read'));
  protected readonly canDispense = computed(() => this.permissionService.hasPermission('pharmacy:dispensing:dispense'));

  protected readonly board = signal<QueueBoard | null>(null);

  /** What changed on the last refresh, for the live region. Empty when nothing moved. */
  protected readonly boardAnnouncement = signal('');

  /** The counts the last announcement was measured against; null until the first board arrives. */
  private announcedCounts: Map<string, number> | null = null;
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly loadError = signal<string | null>(null);
  protected readonly search = signal('');
  protected readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  protected readonly dragFrom = signal<QueueStage | null>(null);

  protected readonly columns = computed<QueueBoardStage[]>(() => {
    const board = this.board();
    return QUEUE_STAGES.map(
      (stage) => board?.stages.find((s) => s.stage === stage) ?? { stage, count: 0, breachedCount: 0, cards: [] },
    );
  });

  /**
   * Every open STAT order, gathered (spec §14; HIS-091). Null when there are none: a lane that is
   * always on screen and usually empty is a lane people stop seeing, which is the opposite of what
   * a STAT lane is for.
   */
  protected readonly statLane = computed<QueueBoardStage | null>(() => {
    const lane = this.board()?.stages.find((s) => s.stage === STAT_LANE);

    return lane && lane.count > 0 ? lane : null;
  });

  protected readonly allowedTargets = allowedTargets;

  private readonly searchChanged = new Subject<string>();

  /** cdk asks this for every column while a card is over it: only a column the server would accept lights up. */
  protected readonly enterPredicate = (drag: CdkDrag<QueueBoardCard>, drop: CdkDropList<QueueStage>): boolean =>
    this.canDrop(drag.data.stage, drop.data);

  constructor() {
    this.load();

    this.searchChanged.pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef)).subscribe((term) => {
      this.search.set(term);
      this.load();
    });

    // Live refresh: a board that lies about the pipeline is worse than a table. Skipped while the
    // tab is hidden so a wall display does not hammer the API for nobody.
    interval(BOARD_REFRESH_MS)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (typeof document === 'undefined' || !document.hidden) {
          this.load(true);
        }
      });
  }

  protected onSearchChange(value: string): void {
    this.searchChanged.next(value);
  }

  protected switchToTable(): void {
    writeQueueView('table');
    void this.router.navigateByUrl(queueViewRoute('table'));
  }

  protected canDrop(from: QueueStage, to: QueueStage): boolean {
    return from !== to && allowedTargets(from).includes(to);
  }

  protected onDrop(event: CdkDragDrop<QueueStage, QueueStage, QueueBoardCard>): void {
    this.dragFrom.set(null);
    const card = event.item.data;
    const target = event.container.data;
    if (event.previousContainer === event.container || !this.canDrop(card.stage, target)) {
      return;
    }
    this.move([card.id], target);
  }

  protected openReview(card: QueueBoardCard): void {
    void this.router.navigate(['/queue', card.id]);
  }

  protected toggleSelected(id: string, selected: boolean): void {
    const next = new Set(this.selectedIds());
    if (selected) {
      next.add(id);
    } else {
      next.delete(id);
    }
    this.selectedIds.set(next);
  }

  protected clearSelection(): void {
    this.selectedIds.set(new Set());
  }

  /** Whether every selected card sits in one of the given stages -- the bulk buttons only act on a homogeneous selection. */
  protected selectedIn(...stages: QueueStage[]): boolean {
    const selected = this.selectedCards();
    return selected.length > 0 && selected.every((c) => stages.includes(c.stage));
  }

  protected selectedCards(): QueueBoardCard[] {
    const ids = this.selectedIds();
    return this.columns().flatMap((c) => c.cards).filter((c) => ids.has(c.id));
  }

  /** Re-sends a refused dispense's unissued lines to Inventory (HIS-075); the board reloads either way. */
  protected retryStockIssue(dispenseId: string): void {
    this.busy.set(true);
    this.queueService.retryStockIssue(dispenseId).subscribe({
      next: (dispense) => {
        this.busy.set(false);
        if (dispense.status === 'StockIssuePending') {
          this.toastService.warning(this.translate.instant('review.stockIssuePendingToast', { error: dispense.stockCommitError ?? '' }));
        } else {
          this.toastService.success(this.translate.instant('review.stockIssueRetried'));
        }
        this.load(true);
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('review.stockIssueRetryError'));
      },
    });
  }

  protected move(ids: string[], target: QueueStage): void {
    this.busy.set(true);
    this.queueService.moveOrders(ids, target).subscribe({
      next: (result) => this.finishAction(result, 'board.moved'),
      error: () => this.fail('board.moveError'),
    });
  }

  protected bulkMove(target: QueueStage): void {
    this.move([...this.selectedIds()], target);
  }

  protected bulkVerify(): void {
    this.busy.set(true);
    this.queueService.bulkVerify([...this.selectedIds()]).subscribe({
      next: (result) => this.finishAction(result, 'board.verified'),
      error: () => this.fail('board.verifyError'),
    });
  }

  /** Labels are per dispense: the first selected order opens its labels with the rest queued behind it. */
  protected printSelected(): void {
    const [first, ...rest] = this.selectedCards()
      .filter((c) => c.stage === 'Delivered')
      .map((c) => c.id);
    if (!first) {
      return;
    }
    void this.router.navigate(['/queue', first, 'labels'], { queryParams: rest.length ? { next: rest.join(',') } : {} });
  }

  protected moveLabel(card: QueueBoardCard, target: QueueStage): string {
    if (target === 'Verifying') {
      return 'board.actions.startReview';
    }
    return card.status === 'Prepared' ? 'board.actions.readyForPickup' : 'board.actions.markPrepared';
  }

  // Bound for the STAT lane, which is a child component and would otherwise call these with
  // the wrong `this`.
  protected readonly stageAgeFor = (card: QueueBoardCard): string => this.stageAge(card);

  protected readonly cardLabelFor = (card: QueueBoardCard): string => this.cardLabel(card);

  protected stageAge(card: QueueBoardCard): string {
    const minutes = card.stageMinutes;
    if (minutes < 60) {
      return `${minutes} ${this.translate.instant('board.minutesShort')}`;
    }
    const hours = Math.floor(minutes / 60);
    return `${hours} ${this.translate.instant('board.hoursShort')} ${minutes % 60} ${this.translate.instant('board.minutesShort')}`;
  }

  protected cardLabel(card: QueueBoardCard): string {
    const late = card.isSlaBreached ? `, ${this.translate.instant('board.legend.late')}` : '';
    return `${this.translate.instant('queue.priorities.' + card.priority)}: ${card.patientName}, ${card.medicationDisplay}, ${this.stageAge(card)}${late}`;
  }

  protected prioritySeverity(priority: QueueBoardCard['priority']): 'danger' | 'warn' | 'secondary' {
    switch (priority) {
      case 'Stat':
        return 'danger';
      case 'Urgent':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  /**
   * Says what moved, for anyone not watching the board (HIS-130).
   *
   * Only when a stage count actually changed, and never on the first load -- the first board is not
   * a change, and a sentence on every timer tick would train people to tune the channel out, which
   * is the same failure as a guard that is always red.
   */
  private announceStageChanges(board: QueueBoard): void {
    const counts = new Map(board.stages.map((stage) => [stage.stage as string, stage.count]));
    const previous = this.announcedCounts;
    this.announcedCounts = counts;

    if (previous === null) {
      return;
    }

    const moved = [...counts].filter(([stage, count]) => (previous.get(stage) ?? count) !== count);

    if (moved.length === 0) {
      return;
    }

    const changes = moved
      .map(([stage, count]) => this.translate.instant('board.stages.' + stage) + ': ' + count)
      .join(', ');

    this.boardAnnouncement.set(this.translate.instant('board.announce.changed', { changes }));
  }

  protected load(silent = false): void {
    if (!silent) {
      this.loading.set(true);
    }
    this.loadError.set(null);
    this.queueService.board({ search: this.search() || null }).subscribe({
      next: (board) => {
        this.board.set(board);
        // A card that left the board leaves the selection too.
        const present = new Set(board.stages.flatMap((s) => s.cards.map((c) => c.id)));
        this.selectedIds.set(new Set([...this.selectedIds()].filter((id) => present.has(id))));
        this.announceStageChanges(board);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('board.loadError'));
        this.loading.set(false);
      },
    });
  }

  /**
   * One toast for the outcome: a plain success, or the first refusal's reason with how many were
   * refused -- the server's message is the state machine's own words, so it is shown as is.
   */
  private finishAction(result: QueueBoardActionResult, successKey: string): void {
    this.busy.set(false);
    const refused = result.outcomes.filter((o) => !o.succeeded);
    if (refused.length === 0) {
      this.toastService.success(`${result.succeededCount} ${this.translate.instant(successKey)}`);
    } else {
      const summary = refused.length === 1 ? '' : ` (${refused.length} ${this.translate.instant('board.refusedCount')})`;
      const reason = refused[0].message ?? this.translate.instant('board.refused');
      if (result.succeededCount > 0) {
        this.toastService.info(`${result.succeededCount} ${this.translate.instant(successKey)} — ${reason}${summary}`);
      } else {
        this.toastService.error(`${reason}${summary}`);
      }
    }
    this.clearSelection();
    this.load(true);
  }

  private fail(key: string): void {
    this.busy.set(false);
    this.toastService.error(this.translate.instant(key));
  }
}
