import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { SkeletonComponent } from '@greenland/his-shared';
import { Problem } from '../../problems/problem.models';
import { ProblemService } from '../../problems/problem.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalTimelineEvent } from '../../timeline/timeline.models';
import { TimelineService } from '../../timeline/timeline.service';

/**
 * Overview shows only what's actually implemented (active problems, recent encounters, recent
 * timeline). Allergies/medications/vitals/labs sections are intentionally omitted until their
 * phases land -- spec explicitly forbids showing placeholder/disconnected data (Master Spec §5).
 */
@Component({
  selector: 'his-emr-overview-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SkeletonComponent, SlicePipe],
  template: `
    <div class="overview-tab">
      <section>
        <h2>Active Problems</h2>
        @if (loadingProblems()) {
          <gl-skeleton />
        } @else if (activeProblems().length === 0) {
          <p class="overview-tab__empty">No active problems recorded.</p>
        } @else {
          <ul class="overview-tab__list">
            @for (problem of activeProblems(); track problem.id) {
              <li>{{ problem.description }} <span class="overview-tab__meta">({{ problem.chronicity }})</span></li>
            }
          </ul>
        }
      </section>

      <section>
        <h2>Recent Encounters</h2>
        @if (loadingEncounters()) {
          <gl-skeleton />
        } @else if (recentEncounters().length === 0) {
          <p class="overview-tab__empty">No encounters recorded.</p>
        } @else {
          <ul class="overview-tab__list">
            @for (encounter of recentEncounters(); track encounter.id) {
              <li>
                {{ encounter.startedAt | slice: 0 : 10 }} — {{ encounter.encounterType }}: {{ encounter.reason }}
                <span class="overview-tab__meta">({{ encounter.status }})</span>
              </li>
            }
          </ul>
        }
      </section>

      <section>
        <h2>Recent Timeline</h2>
        @if (loadingTimeline()) {
          <gl-skeleton />
        } @else if (recentEvents().length === 0) {
          <p class="overview-tab__empty">No clinical history recorded yet.</p>
        } @else {
          <ul class="overview-tab__list">
            @for (event of recentEvents(); track event.id) {
              <li>{{ event.eventTime | slice: 0 : 10 }} — {{ event.summary }}</li>
            }
          </ul>
        }
      </section>
    </div>
  `,
})
export class OverviewTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly problemService = inject(ProblemService);
  private readonly encounterService = inject(EncounterService);
  private readonly timelineService = inject(TimelineService);

  protected readonly activeProblems = signal<Problem[]>([]);
  protected readonly recentEncounters = signal<Encounter[]>([]);
  protected readonly recentEvents = signal<ClinicalTimelineEvent[]>([]);

  protected readonly loadingProblems = signal(true);
  protected readonly loadingEncounters = signal(true);
  protected readonly loadingTimeline = signal(true);

  ngOnInit(): void {
    this.problemService.listForPatient(this.patientId, 'Active').subscribe((problems) => {
      this.activeProblems.set(problems);
      this.loadingProblems.set(false);
    });

    this.encounterService.listForPatient(this.patientId, null, 5).subscribe((page) => {
      this.recentEncounters.set([...page.items]);
      this.loadingEncounters.set(false);
    });

    this.timelineService.getForPatient(this.patientId, null, 5).subscribe((page) => {
      this.recentEvents.set([...page.items]);
      this.loadingTimeline.set(false);
    });
  }
}
