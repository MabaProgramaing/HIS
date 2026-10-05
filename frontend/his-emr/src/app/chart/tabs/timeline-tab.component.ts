import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { ClinicalTimelineEvent } from '../../timeline/timeline.models';
import { TIMELINE_CATEGORIES, timelineCategoryFor } from '../../timeline/timeline-categories';
import { TimelineService } from '../../timeline/timeline.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { TimelineSummaryPipe } from '../../timeline/timeline-summary';

/**
 * Screen 05 -- one chronological record of everything that has happened to this patient. The raw
 * event vocabulary is dotted and machine-shaped (`emr.medication.prescribed`), so the screen
 * groups it into the categories a clinician thinks in and filters server-side by prefix and date
 * range rather than hiding rows the client happens to have loaded (spec §11).
 *
 * Expanding an event shows its detail in place and offers the chart tab that owns it, so
 * following a thread never means losing the timeline.
 */
@Component({
  selector: 'his-emr-timeline-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TimelineSummaryPipe, EmrEnumPipe, TranslatePipe, 
    ButtonComponent,
    DatePipe,
    FormsModule,
    SelectModule,
    InputTextModule,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="timeline-tab">
      <his-emr-section [heading]="'emr.s.clinicalTimeline' | translate" [count]="loading() && events().length === 0 ? null : events().length">
        <div section-actions class="timeline-tab__filters">
          <p-select
            [ngModel]="category()"
            (ngModelChange)="onCategoryChange($event)"
            [options]="categoryOptions"
            optionLabel="label"
            optionValue="value"
            [placeholder]="'emr.s.allEvents' | translate"
          />
          <input pInputText type="date" [ngModel]="fromDate()" (ngModelChange)="onFromChange($event)" [attr.aria-label]="'emr.s.fromDate' | translate" />
          <input pInputText type="date" [ngModel]="toDate()" (ngModelChange)="onToChange($event)" [attr.aria-label]="'emr.s.toDate' | translate" />
          @if (category() || fromDate() || toDate()) {
            <gl-button variant="secondary" (pressed)="clearFilters()">{{ 'emr.s.clear' | translate }}</gl-button>
          }
        </div>

        @if (loading() && events().length === 0) {
          <p class="timeline-tab__meta">{{ 'emr.s.loadingTheClinicalTimeline' | translate }}</p>
        } @else if (events().length === 0) {
          <his-emr-empty
            [message]="(hasFilters() ? 'emr.s.noEventsMatchTheseFilters' : 'emr.s.noClinicalHistoryRecordedYet') | translate"
            [hint]="'emr.s.theTimelineIsWrittenAutomaticallyAsClinicalW' | translate"
          />
        } @else {
          <ol class="timeline-tab__list">
            @for (event of events(); track event.id) {
              <li class="timeline-tab__item">
                <span class="timeline-tab__time">{{ event.eventTime | date: 'medium' }}</span>
                <button type="button" class="timeline-tab__summary-button" (click)="toggle(event.id)">
                  <span class="timeline-tab__summary">{{ event | emrTimelineSummary }}</span>
                  <span class="timeline-tab__category">{{ categoryLabel(event) }}</span>
                </button>
                @if (expanded() === event.id) {
                  <div class="timeline-tab__detail">
                    <dl class="timeline-tab__detail-list">
                      <div><dt>{{ 'emr.s.event' | translate }}</dt><dd>{{ event.eventType | emrEnum }}</dd></div>
                      <div><dt>{{ 'emr.s.recordedAgainst' | translate }}</dt><dd>{{ event.sourceEntityType }}</dd></div>
                      @if (event.facility) {
                        <div><dt>{{ 'emr.s.facility' | translate }}</dt><dd>{{ event.facility }}</dd></div>
                      }
                      @if (event.department) {
                        <div><dt>{{ 'emr.s.department' | translate }}</dt><dd>{{ event.department }}</dd></div>
                      }
                    </dl>
                    @if (tabFor(event); as tab) {
                      <gl-button variant="secondary" (pressed)="openTab.emit(tab)">{{ 'emr.s.openCategory' | translate: { category: categoryLabel(event) } }}</gl-button>
                    }
                  </div>
                }
              </li>
            }
          </ol>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderEvents' | translate }}</gl-button>
          }
        }
      </his-emr-section>
    </div>
  `,
})
export class TimelineTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  readonly openTab = output<string>();

  private readonly timelineService = inject(TimelineService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly events = signal<ClinicalTimelineEvent[]>([]);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly expanded = signal<string | null>(null);

  protected readonly category = signal<string | null>(null);
  protected readonly fromDate = signal('');
  protected readonly toDate = signal('');

  protected readonly categoryOptions = [
    { label: this.translate.instant('emr.s.allEvents'), value: null },
    ...TIMELINE_CATEGORIES.map((entry) => ({ label: entry.label, value: entry.prefix })),
  ];

  protected readonly hasFilters = computed(() => this.category() !== null || this.fromDate() !== '' || this.toDate() !== '');

  private nextCursor: string | null = null;

  ngOnInit(): void {
    this.load(true);
  }

  protected categoryLabel(event: ClinicalTimelineEvent): string {
    return timelineCategoryFor(event.eventType)?.label ?? this.translate.instant('emr.s.clinicalEvent');
  }

  protected tabFor(event: ClinicalTimelineEvent): string | null {
    return timelineCategoryFor(event.eventType)?.tab ?? null;
  }

  protected toggle(id: string): void {
    this.expanded.set(this.expanded() === id ? null : id);
  }

  protected onCategoryChange(prefix: string | null): void {
    this.category.set(prefix);
    this.load(true);
  }

  protected onFromChange(value: string): void {
    this.fromDate.set(value);
    this.load(true);
  }

  protected onToChange(value: string): void {
    this.toDate.set(value);
    this.load(true);
  }

  protected clearFilters(): void {
    this.category.set(null);
    this.fromDate.set('');
    this.toDate.set('');
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.events.set([]);
      this.expanded.set(null);
    }

    this.loading.set(true);

    this.timelineService
      .getForPatient(this.patientId, this.nextCursor, 20, {
        eventTypePrefix: this.category(),
        fromDate: this.fromDate() ? `${this.fromDate()}T00:00:00Z` : null,
        toDate: this.toDate() ? `${this.toDate()}T23:59:59Z` : null,
      })
      .subscribe({
        next: (page) => {
          this.events.update((current) => [...current, ...page.items]);
          this.nextCursor = page.nextCursor;
          this.hasMore.set(page.hasMore);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToLoadClinicalTimeline'));
          this.loading.set(false);
        },
      });
  }
}
