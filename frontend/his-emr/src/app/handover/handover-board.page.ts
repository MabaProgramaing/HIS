import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { TextareaModule } from 'primeng/textarea';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { Ward } from '../adt/adt.models';
import { AdtService } from '../adt/adt.service';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { HandoverService } from './handover.service';
import { HandoverBoardItem, NURSING_SHIFT_OPTIONS, NursingShift, currentShift } from './handover.models';

/**
 * The nursing shift handover round (spec §37).
 *
 * Handover is the moment care is transferred, and it used to live in notes written for another
 * purpose. This is the round itself: every occupied bed on the ward, the safety counts pulled live
 * rather than from memory, and against each bed either the SBAR that was given or the fact that it
 * has not been. A handover is complete only when the incoming nurse acknowledges it, so the board
 * tracks who has and who has not.
 */
@Component({
  selector: 'his-emr-handover-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    ReactiveFormsModule,
    FormsModule,
    DatePipe,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SelectModule,
    TextareaModule,
    EmrNavComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="handover">
        <header class="handover__header">
          <h1>{{ 'emr.s.shiftHandover' | translate }}</h1>
        </header>
        <p class="handover__hint">
          {{ 'emr.s.everyOccupiedBedOnTheWardForThisShiftAHandov' | translate }}
        </p>

        <his-emr-section [heading]="'emr.s.shift' | translate" [subtitle]="progressLabel()">
          <div class="handover__filters">
            <label class="handover__field" for="handover-ward">
              {{ 'emr.s.ward' | translate }}
              <p-select
                inputId="handover-ward"
                [options]="wardOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'emr.s.allWards' | translate"
                [showClear]="true"
                [ngModel]="wardId()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="setWard($event)"
              />
            </label>

            <label class="handover__field" for="handover-date">
              {{ 'emr.s.date' | translate }}
              <input
                id="handover-date"
                type="date"
                class="handover__date"
                [value]="shiftDate()"
                (change)="setDate($any($event.target).value)"
              />
            </label>

            <label class="handover__field" for="handover-shift">
              {{ 'emr.s.shift' | translate }}
              <p-select
                inputId="handover-shift"
                [options]="shiftOptions"
                [ngModel]="shift()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="setShift($event)"
              />
            </label>
          </div>
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.beds' | translate" [count]="loading() ? null : items().length" [flush]="true">
          @if (loading()) {
            <p class="handover__meta">{{ 'emr.s.loadingTheRound' | translate }}</p>
          } @else if (items().length === 0) {
            <div class="handover__empty">
              <his-emr-empty
                [message]="'emr.s.noOccupiedBedsForThisWard' | translate"
                [hint]="'emr.s.admittedPatientsAppearHereAsSoonAsTheyAreAll' | translate"
              />
            </div>
          } @else {
            <ul class="handover__list">
              @for (item of items(); track item.patientId) {
                <li
                  class="handover__bed"
                  [class.handover__bed--outstanding]="!item.handover"
                  [class.handover__bed--critical]="item.unacknowledgedCriticalResultCount > 0"
                >
                  <div class="handover__bed-head">
                    <div>
                      <button type="button" class="handover__patient" (click)="openChart(item)">
                        {{ item.patientFirstName }} {{ item.patientLastName }}
                      </button>
                      <span class="handover__code">{{ item.mrn }}</span>
                      <span class="handover__place">{{ item.wardName }} · {{ item.roomCode }}/{{ item.bedCode }}</span>
                    </div>
                    <div class="handover__state">
                      @if (item.handover?.acknowledgedAt) {
                        <span class="handover__pill handover__pill--done">
                          Acknowledged by {{ item.handover?.acknowledgedByName ?? 'the incoming nurse' }}
                        </span>
                      } @else if (item.handover) {
                        <span class="handover__pill handover__pill--given">Given, not yet acknowledged</span>
                      } @else {
                        <span class="handover__pill handover__pill--missing">No handover</span>
                      }
                    </div>
                  </div>

                  <p class="handover__counts">
                    {{ item.admittingDiagnosis ?? 'No admitting diagnosis' }} ·
                    {{ item.unacknowledgedCriticalResultCount }} critical result(s) ·
                    {{ item.activeAlertCount }} alert(s) ·
                    {{ item.activeAllergyCount }} allergy(ies) ·
                    {{ item.openOrderCount }} open order(s) ·
                    {{ item.dueMedicationCount }} active medication(s)
                  </p>

                  @if (item.handover; as handover) {
                    <dl class="handover__sbar">
                      <div><dt>Situation</dt><dd>{{ handover.situation }}</dd></div>
                      @if (handover.background) {
                        <div><dt>Background</dt><dd>{{ handover.background }}</dd></div>
                      }
                      @if (handover.assessment) {
                        <div><dt>Assessment</dt><dd>{{ handover.assessment }}</dd></div>
                      }
                      @if (handover.recommendation) {
                        <div><dt>Recommendation</dt><dd>{{ handover.recommendation }}</dd></div>
                      }
                      @if (handover.watchItems) {
                        <div class="handover__watch"><dt>Watch</dt><dd>{{ handover.watchItems }}</dd></div>
                      }
                    </dl>
                    <p class="handover__byline">
                      Given by {{ handover.outgoingNurseName ?? 'unknown' }} at {{ handover.recordedAt | date: 'short' }}
                    </p>

                    @if (canWrite() && !handover.acknowledgedAt) {
                      <div class="handover__actions">
                        <gl-button variant="secondary" (pressed)="edit(item)">{{ 'emr.s.revise' | translate }}</gl-button>
                        <gl-button [loading]="acting()" (pressed)="acknowledge(handover.id)">{{ 'emr.s.acknowledgeReceipt' | translate }}</gl-button>
                      </div>
                    }
                  } @else if (canWrite()) {
                    <div class="handover__actions">
                      <gl-button variant="secondary" (pressed)="edit(item)">{{ 'emr.s.giveHandover' | translate }}</gl-button>
                    </div>
                  }

                  @if (editing() === item.patientId) {
                    <form class="handover__form" [formGroup]="form" (ngSubmit)="save(item)">
                      <label class="handover__field handover__field--wide" for="handover-situation">
                        {{ 'emr.s.situationWhyTheyAreHereAndWhatIsHappeningNow' | translate }}
                        <textarea id="handover-situation" pTextarea formControlName="situation" rows="2"></textarea>
                      </label>
                      <label class="handover__field handover__field--wide" for="handover-background">
                        {{ 'emr.s.background' | translate }}
                        <textarea id="handover-background" pTextarea formControlName="background" rows="2"></textarea>
                      </label>
                      <label class="handover__field handover__field--wide" for="handover-assessment">
                        {{ 'emr.s.assessment' | translate }}
                        <textarea id="handover-assessment" pTextarea formControlName="assessment" rows="2"></textarea>
                      </label>
                      <label class="handover__field handover__field--wide" for="handover-recommendation">
                        {{ 'emr.s.recommendationWhatTheNextShiftIsBeingAskedTo' | translate }}
                        <textarea id="handover-recommendation" pTextarea formControlName="recommendation" rows="2"></textarea>
                      </label>
                      <gl-input [label]="'emr.s.watchThisShift' | translate" formControlName="watchItems" />

                      <div class="handover__actions">
                        <gl-button [loading]="acting()" [disabled]="form.invalid" (pressed)="save(item)">{{ 'emr.s.saveHandover' | translate }}</gl-button>
                        <gl-button variant="secondary" (pressed)="editing.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
                      </div>
                    </form>
                  }
                </li>
              }
            </ul>
          }
        </his-emr-section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class HandoverBoardPage {
  private readonly handoverService = inject(HandoverService);
  private readonly adtService = inject(AdtService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly items = signal<HandoverBoardItem[]>([]);
  protected readonly wards = signal<Ward[]>([]);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly editing = signal<string | null>(null);

  protected readonly wardId = signal<string | null>(null);
  protected readonly shiftDate = signal(today());
  protected readonly shift = signal<NursingShift>(currentShift(new Date()));

  protected readonly shiftOptions = NURSING_SHIFT_OPTIONS;

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:handover:write'));

  protected readonly wardOptions = computed(() =>
    this.wards().map((ward) => ({ label: ward.nameEn, value: ward.id })),
  );

  /** What the charge nurse actually wants to know before the round ends: how many beds are still outstanding. */
  protected readonly progressLabel = computed(() => {
    const total = this.items().length;

    if (total === 0) {
      return null;
    }

    const acknowledged = this.items().filter((item) => item.handover?.acknowledgedAt).length;
    const given = this.items().filter((item) => item.handover).length;

    return `${acknowledged} of ${total} acknowledged, ${given - acknowledged} awaiting acknowledgement, ${total - given} not yet given`;
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    situation: ['', Validators.required],
    background: [''],
    assessment: [''],
    recommendation: [''],
    watchItems: [''],
  });

  constructor() {
    this.adtService.listWards().subscribe({
      next: (wards) => this.wards.set(wards),
      error: () => this.wards.set([]),
    });

    this.load();
  }

  protected setWard(wardId: string | null): void {
    this.wardId.set(wardId);
    this.load();
  }

  protected setDate(value: string): void {
    if (value) {
      this.shiftDate.set(value);
      this.load();
    }
  }

  protected setShift(shift: NursingShift): void {
    this.shift.set(shift);
    this.load();
  }

  protected openChart(item: HandoverBoardItem): void {
    this.router.navigate(['/patients', item.patientId]);
  }

  protected edit(item: HandoverBoardItem): void {
    this.form.reset({
      situation: item.handover?.situation ?? '',
      background: item.handover?.background ?? '',
      assessment: item.handover?.assessment ?? '',
      recommendation: item.handover?.recommendation ?? '',
      watchItems: item.handover?.watchItems ?? '',
    });

    this.editing.set(item.patientId);
  }

  protected save(item: HandoverBoardItem): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    const content = {
      situation: value.situation,
      background: value.background || null,
      assessment: value.assessment || null,
      recommendation: value.recommendation || null,
      watchItems: value.watchItems || null,
    };

    this.acting.set(true);

    const request$: Observable<unknown> = item.handover
      ? this.handoverService.update(item.handover.id, content)
      : this.handoverService.record({
          patientId: item.patientId,
          shiftDate: this.shiftDate(),
          shift: this.shift(),
          admissionId: item.admissionId,
          encounterId: null,
          wardId: item.wardId,
          ...content,
        });

    request$.subscribe({
      next: () => {
        this.toastService.success('Handover saved.');
        this.acting.set(false);
        this.editing.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to save the handover. Nothing was recorded.');
        this.acting.set(false);
      },
    });
  }

  protected acknowledge(id: string): void {
    this.acting.set(true);

    this.handoverService.acknowledge(id).subscribe({
      next: () => {
        this.toastService.success('Handover acknowledged.');
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to acknowledge the handover. No change was saved.');
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.handoverService.getBoard(this.wardId(), this.shiftDate(), this.shift()).subscribe({
      next: (items) => {
        this.items.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load the handover board.');
        this.loading.set(false);
      },
    });
  }
}

function today(): string {
  return new Date().toISOString().slice(0, 10);
}
