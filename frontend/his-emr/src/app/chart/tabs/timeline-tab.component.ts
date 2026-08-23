import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { ClinicalTimelineEvent } from '../../timeline/timeline.models';
import { TimelineService } from '../../timeline/timeline.service';

@Component({
  selector: 'his-emr-timeline-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonComponent, DatePipe],
  template: `
    <div class="timeline-tab">
      <h2>Clinical Timeline</h2>
      @if (loading() && events().length === 0) {
        <p>Loading...</p>
      } @else if (events().length === 0) {
        <p class="timeline-tab__empty">No clinical history recorded yet.</p>
      } @else {
        <ol class="timeline-tab__list">
          @for (event of events(); track event.id) {
            <li class="timeline-tab__item">
              <span class="timeline-tab__time">{{ event.eventTime | date: 'medium' }}</span>
              <span class="timeline-tab__summary">{{ event.summary }}</span>
              @if (event.facility) {
                <span class="timeline-tab__meta">{{ event.facility }}</span>
              }
            </li>
          }
        </ol>
        @if (hasMore()) {
          <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
        }
      }
    </div>
  `,
})
export class TimelineTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly timelineService = inject(TimelineService);
  private readonly toastService = inject(ToastService);

  protected readonly events = signal<ClinicalTimelineEvent[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);

  private nextCursor: string | null = null;

  ngOnInit(): void {
    this.load();
  }

  protected loadMore(): void {
    this.load();
  }

  private load(): void {
    this.loading.set(true);

    this.timelineService.getForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.events.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the clinical timeline.');
        this.loading.set(false);
      },
    });
  }
}
