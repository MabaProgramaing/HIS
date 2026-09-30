import { ChangeDetectionStrategy, Component, OnDestroy, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { PickupBoard } from './pickup.models';
import { PickupService } from './pickup.service';

/**
 * The waiting-area screen (spec §13; HIS-084). It shows ticket numbers and nothing else — no name,
 * no MRN, no medicine — because a screen in a public room is read by everybody in the room.
 *
 * Deliberately outside the app shell: this page is put on a display in the corner of a waiting area
 * and left there, so it has no navigation to wander into and nothing to click. It refreshes itself
 * every fifteen seconds; nobody is going to press a button on it.
 */
@Component({
  selector: 'his-pharmacy-pickup-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <div class="board-screen">
      <header class="board-screen__header">
        <h1>{{ board()?.locationName || ('pickup.board.title' | translate) }}</h1>
        <p class="board-screen__subtitle">{{ 'pickup.board.subtitle' | translate }}</p>
      </header>

      @if (error()) {
        <p class="board-screen__error">{{ 'pickup.board.error' | translate }}</p>
      }

      <div class="board-screen__columns">
        <section class="board-screen__column board-screen__column--ready">
          <h2>{{ 'pickup.board.ready' | translate }}</h2>
          @if (board()?.ready?.length) {
            <ul class="board-screen__tickets">
              @for (entry of board()!.ready; track entry.ticketNumber) {
                <li class="board-screen__ticket" [class.board-screen__ticket--called]="entry.isCalled">
                  {{ entry.ticketNumber }}
                </li>
              }
            </ul>
          } @else {
            <p class="board-screen__empty">{{ 'pickup.board.noneReady' | translate }}</p>
          }
        </section>

        <section class="board-screen__column">
          <h2>{{ 'pickup.board.preparing' | translate }}</h2>
          @if (board()?.preparing?.length) {
            <ul class="board-screen__tickets board-screen__tickets--muted">
              @for (entry of board()!.preparing; track entry.ticketNumber) {
                <li class="board-screen__ticket">{{ entry.ticketNumber }}</li>
              }
            </ul>
          } @else {
            <p class="board-screen__empty">{{ 'pickup.board.nonePreparing' | translate }}</p>
          }
        </section>
      </div>
    </div>
  `,
  styleUrl: './pickup-board.page.scss',
})
export class PickupBoardPage implements OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly pickupService = inject(PickupService);

  protected readonly board = signal<PickupBoard | null>(null);
  protected readonly error = signal(false);

  private readonly locationId = this.route.snapshot.paramMap.get('locationId') ?? '';
  private readonly timer: ReturnType<typeof setInterval>;

  constructor() {
    this.load();
    this.timer = setInterval(() => this.load(), 15_000);
  }

  ngOnDestroy(): void {
    clearInterval(this.timer);
  }

  private load(): void {
    if (!this.locationId) {
      this.error.set(true);
      return;
    }

    this.pickupService.board(this.locationId).subscribe({
      next: (board) => {
        this.board.set(board);
        this.error.set(false);
      },
      error: () => this.error.set(true),
    });
  }
}
