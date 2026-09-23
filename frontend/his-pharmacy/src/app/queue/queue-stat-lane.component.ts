import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { QueueBoardCard, QueueBoardStage } from './queue.models';

/**
 * The STAT lane (spec §14; HIS-091): every open STAT order, whatever column it is also in, so
 * nobody has to scan five columns for the one that cannot wait.
 *
 * Its own component rather than more markup on the board, and so more rules on a stylesheet that is
 * already the largest in the app. The cards here are read-only on purpose: a card's real column is
 * the one it is dragged from, and a second drop target for the same order would be a way to move it
 * by accident.
 */
@Component({
  selector: 'his-pharmacy-queue-stat-lane',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <section class="stat-lane" aria-labelledby="board-stat-lane">
      <header class="stat-lane__header">
        <h2 id="board-stat-lane">{{ 'board.stages.Stat' | translate }}</h2>
        <span class="stat-lane__count">{{ lane().count }}</span>
        @if (lane().breachedCount > 0) {
          <span class="stat-lane__late" [title]="'board.legend.late' | translate">{{ lane().breachedCount }}</span>
        }
      </header>

      <div class="stat-lane__cards">
        @for (card of lane().cards; track card.id) {
          <button type="button" class="stat-lane__card" [attr.aria-label]="label()(card)" (click)="open.emit(card)">
            <strong>{{ card.patientName }}</strong>
            <span>{{ card.medicationDisplay }}</span>
            <span class="stat-lane__meta">
              {{ 'board.stages.' + card.stage | translate }} · {{ age()(card) }}
              @if (card.slaMinutes !== null) {
                / {{ card.slaMinutes }} {{ 'board.minutesShort' | translate }}
              }
            </span>
          </button>
        }
      </div>
    </section>
  `,
  styleUrl: './queue-stat-lane.component.scss',
})
export class QueueStatLaneComponent {
  readonly lane = input.required<QueueBoardStage>();

  /** The board owns how a card's age and label read; the lane borrows them rather than restating them. */
  readonly age = input.required<(card: QueueBoardCard) => string>();

  readonly label = input.required<(card: QueueBoardCard) => string>();

  readonly open = output<QueueBoardCard>();
}
