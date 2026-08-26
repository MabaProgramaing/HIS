import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnInit, Output, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { SkeletonComponent } from '@greenland/his-shared';
import { Problem } from '../../problems/problem.models';
import { ProblemService } from '../../problems/problem.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalTimelineEvent } from '../../timeline/timeline.models';
import { TimelineService } from '../../timeline/timeline.service';
import { Allergy } from '../../allergies/allergy.models';
import { AllergyService } from '../../allergies/allergy.service';
import { MedicationOrder } from '../../medication-orders/medication-order.models';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { VitalSigns } from '../../vital-signs/vital-signs.models';
import { VitalSignsService } from '../../vital-signs/vital-signs.service';

/** The chart's landing dashboard: a card grid summarizing each major clinical area. */
@Component({
  selector: 'his-emr-overview-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SkeletonComponent, SlicePipe],
  template: `
    <div class="overview-tab">
      <section>
        <div class="overview-tab__card-header">
          <h2>Allergies</h2>
          <button type="button" class="overview-tab__view-all" (click)="openTab.emit('allergies')">View all</button>
        </div>
        @if (loadingAllergies()) {
          <gl-skeleton />
        } @else if (activeAllergies().length === 0) {
          <p class="overview-tab__empty">No known allergies recorded.</p>
        } @else {
          <ul class="overview-tab__list">
            @for (allergy of activeAllergies(); track allergy.id) {
              <li>
                {{ allergy.allergen }} — {{ allergy.reactionDescription }}
                <span class="overview-tab__meta">({{ allergy.severity }})</span>
              </li>
            }
          </ul>
        }
      </section>

      <section>
        <div class="overview-tab__card-header">
          <h2>Active Problems</h2>
          <button type="button" class="overview-tab__view-all" (click)="openTab.emit('problems')">View all</button>
        </div>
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
        <div class="overview-tab__card-header">
          <h2>Active Medications</h2>
          <button type="button" class="overview-tab__view-all" (click)="openTab.emit('medications')">View all</button>
        </div>
        @if (loadingMedications()) {
          <gl-skeleton />
        } @else if (activeMedications().length === 0) {
          <p class="overview-tab__empty">No active medications.</p>
        } @else {
          <ul class="overview-tab__list">
            @for (medication of activeMedications(); track medication.id) {
              <li>
                {{ medication.medicationName }}
                <span class="overview-tab__meta">{{ medication.dose }}, {{ medication.frequency }}</span>
              </li>
            }
          </ul>
        }
      </section>

      <section>
        <div class="overview-tab__card-header">
          <h2>Latest Vitals</h2>
          <button type="button" class="overview-tab__view-all" (click)="openTab.emit('vitals')">View all</button>
        </div>
        @if (loadingVitals()) {
          <gl-skeleton />
        } @else if (latestVitals(); as vitals) {
          <ul class="overview-tab__list">
            @if (vitals.systolicBloodPressure !== null) {
              <li>BP {{ vitals.systolicBloodPressure }}/{{ vitals.diastolicBloodPressure }} mmHg</li>
            }
            @if (vitals.heartRate !== null) {
              <li>HR {{ vitals.heartRate }} bpm</li>
            }
            @if (vitals.temperatureCelsius !== null) {
              <li>Temp {{ vitals.temperatureCelsius }} °C</li>
            }
            @if (vitals.respiratoryRate !== null) {
              <li>RR {{ vitals.respiratoryRate }} /min</li>
            }
            @if (vitals.oxygenSaturation !== null) {
              <li>SpO₂ {{ vitals.oxygenSaturation }}%</li>
            }
            <li><span class="overview-tab__meta">Recorded {{ vitals.recordedAt | slice: 0 : 16 }}</span></li>
          </ul>
        } @else {
          <p class="overview-tab__empty">No vital signs recorded.</p>
        }
      </section>

      <section>
        <div class="overview-tab__card-header">
          <h2>Recent Encounters</h2>
          <button type="button" class="overview-tab__view-all" (click)="openTab.emit('encounters')">View all</button>
        </div>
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
        <div class="overview-tab__card-header">
          <h2>Recent Timeline</h2>
          <button type="button" class="overview-tab__view-all" (click)="openTab.emit('timeline')">View all</button>
        </div>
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
  @Output() readonly openTab = new EventEmitter<string>();

  private readonly problemService = inject(ProblemService);
  private readonly encounterService = inject(EncounterService);
  private readonly timelineService = inject(TimelineService);
  private readonly allergyService = inject(AllergyService);
  private readonly medicationOrderService = inject(MedicationOrderService);
  private readonly vitalSignsService = inject(VitalSignsService);

  protected readonly activeProblems = signal<Problem[]>([]);
  protected readonly recentEncounters = signal<Encounter[]>([]);
  protected readonly recentEvents = signal<ClinicalTimelineEvent[]>([]);
  protected readonly activeAllergies = signal<Allergy[]>([]);
  protected readonly activeMedications = signal<MedicationOrder[]>([]);
  protected readonly latestVitals = signal<VitalSigns | null>(null);

  protected readonly loadingProblems = signal(true);
  protected readonly loadingEncounters = signal(true);
  protected readonly loadingTimeline = signal(true);
  protected readonly loadingAllergies = signal(true);
  protected readonly loadingMedications = signal(true);
  protected readonly loadingVitals = signal(true);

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

    this.allergyService.listForPatient(this.patientId, 'Active').subscribe((allergies) => {
      this.activeAllergies.set(allergies);
      this.loadingAllergies.set(false);
    });

    this.medicationOrderService.listForPatient(this.patientId, null, 5, 'Active').subscribe((page) => {
      this.activeMedications.set([...page.items]);
      this.loadingMedications.set(false);
    });

    this.vitalSignsService.getLatestForPatient(this.patientId).subscribe((vitals) => {
      this.latestVitals.set(vitals);
      this.loadingVitals.set(false);
    });
  }
}
