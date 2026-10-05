import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputNumberModule } from 'primeng/inputnumber';
import { CheckboxModule } from 'primeng/checkbox';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TriageAssessment, TriageService } from '../../triage/triage.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

const ACUITY_LABELS: Record<number, string> = {
  1: 'emr.s.acuityResuscitation',
  2: 'emr.s.acuityEmergent',
  3: 'emr.s.acuityUrgent',
  4: 'emr.s.acuityLessUrgent',
  5: 'emr.s.acuityNonUrgent',
};

/**
 * Screen 44 -- emergency triage. Optimised for speed: acuity is picked from five large buttons
 * rather than a dropdown, the current triage stays visible at the top, and nothing is asked for
 * that does not change the immediate decision (spec §50).
 *
 * Acuity is the whole point of the screen, so it is the loudest thing on it -- a level 1 or 2 is
 * unmistakable in the current-triage panel and in the history.
 */
@Component({
  selector: 'his-emr-triage-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    ReactiveFormsModule,
    ButtonComponent,
    InputComponent,
    SlicePipe,
    SelectModule,
    InputNumberModule,
    CheckboxModule,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="triage-tab">
      <his-emr-section [heading]="'emr.s.currentTriage' | translate">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordTriage' | translate) }}
          </gl-button>
        }

        @if (loading()) {
          <p class="triage-tab__meta">{{ 'emr.s.loadingTriageAssessments' | translate }}</p>
        } @else if (latest(); as triage) {
          <div class="triage-tab__current" [class]="'triage-tab__current--acuity-' + triage.acuityLevel">
            <div class="triage-tab__acuity-badge">
              <span class="triage-tab__acuity-number">{{ triage.acuityLevel }}</span>
              <span class="triage-tab__acuity-label">{{ acuityLabel(triage.acuityLevel) }}</span>
            </div>
            <dl class="triage-tab__detail">
              <div><dt>{{ 'emr.s.presentingComplaint' | translate }}</dt><dd>{{ triage.presentingComplaint }}</dd></div>
              <div><dt>{{ 'emr.s.triaged' | translate }}</dt><dd>{{ triage.triagedAt | slice: 0 : 16 }}</dd></div>
              <div><dt>{{ 'emr.s.pain' | translate }}</dt><dd>{{ triage.painScore !== null ? triage.painScore + '/10' : '—' }}</dd></div>
              <div><dt>{{ 'emr.s.consciousness' | translate }}</dt><dd>{{ triage.consciousnessLevel || '—' }}</dd></div>
              <div><dt>{{ 'emr.s.immediateRisks' | translate }}</dt><dd>{{ triage.immediateRisks || ('emr.s.noneRecorded' | translate) }}</dd></div>
              <div>
                <dt>{{ 'emr.s.isolation' | translate }}</dt>
                <dd>{{ triage.isolationRequired ? triage.isolationReason || ('emr.s.required' | translate) : ('emr.s.notRequired' | translate) }}</dd>
              </div>
            </dl>
          </div>
        } @else {
          <his-emr-empty
            [message]="'emr.s.thisPatientHasNotBeenTriaged' | translate"
            [hint]="'emr.s.triageSetsTheAcuityThatDrivesWhoIsSeenFirst' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordTriage' | translate) : null"
            (action)="formOpen.set(true)"
          />
        }

        @if (formOpen()) {
          @if (encounters().length === 0) {
            <p class="triage-tab__gap-notice">
              {{ 'emr.s.triageIsRecordedAgainstAnEncounterOpenAnEmer' | translate }}
            </p>
          } @else {
            <form class="triage-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
              <label class="triage-tab__field" for="triage-tab-encounter">
                {{ 'emr.s.encounter' | translate }}
                <p-select
                  inputId="triage-tab-encounter"
                  formControlName="encounterId"
                  [options]="encounterOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectEncounter' | translate"
                />
              </label>

              <fieldset class="triage-tab__acuity-picker">
                <legend>{{ 'emr.s.acuity' | translate }}</legend>
                @for (level of acuityOptions; track level) {
                  <button
                    type="button"
                    class="triage-tab__acuity-option"
                    [class]="'triage-tab__acuity-option--' + level"
                    [class.triage-tab__acuity-option--selected]="form.value.acuityLevel === level"
                    [attr.aria-pressed]="form.value.acuityLevel === level"
                    (click)="form.patchValue({ acuityLevel: level })"
                  >
                    <span class="triage-tab__acuity-number">{{ level }}</span>
                    <span class="triage-tab__acuity-label">{{ acuityLabel(level) }}</span>
                  </button>
                }
              </fieldset>

              <his-emr-clinical-lookup
                [source]="symptomSource"
                [label]="'emr.s.presentingComplaint' | translate"
                [required]="true"
                [item]="complaintItem()"
                (itemChange)="complaintItem.set($event)"
              />
              @if (!complaintItem()) {
                <gl-input [label]="'emr.s.presentingComplaintOtherFreeText' | translate" formControlName="presentingComplaint" />
              }

              <label class="triage-tab__field" for="triage-tab-pain">
                {{ 'emr.s.painScore010' | translate }}
                <p-inputnumber inputId="triage-tab-pain" formControlName="painScore" [min]="0" [max]="10" />
              </label>

              <his-emr-clinical-lookup
                [source]="consciousnessSource"
                [label]="'emr.s.consciousnessLevel' | translate"
                [item]="consciousnessItem()"
                (itemChange)="consciousnessItem.set($event)"
              />

              <gl-input [label]="'emr.s.immediateRisks' | translate" formControlName="immediateRisks" />

              <label class="triage-tab__field triage-tab__field--inline" for="triage-tab-isolation">
                <p-checkbox inputId="triage-tab-isolation" formControlName="isolationRequired" [binary]="true" />
                {{ 'emr.s.isolationRequired' | translate }}
              </label>

              @if (form.value.isolationRequired) {
                <gl-input [label]="'emr.s.isolationReason' | translate" formControlName="isolationReason" />
              }

              <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordTriage' | translate }}</gl-button>
            </form>
          }
        }
      </his-emr-section>

      @if (history().length > 0) {
        <his-emr-section [heading]="'emr.s.triageHistory' | translate" [count]="history().length">
          <p-table [value]="history()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.time' | translate }}</th>
                <th>{{ 'emr.s.acuity' | translate }}</th>
                <th>{{ 'emr.s.complaint' | translate }}</th>
                <th>{{ 'emr.s.pain' | translate }}</th>
                <th>{{ 'emr.s.consciousness' | translate }}</th>
                <th>{{ 'emr.s.isolation' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-triage>
              <tr [class.gl-row--critical]="triage.acuityLevel <= 2" [class.gl-row--warning]="triage.acuityLevel === 3">
                <td>{{ triage.triagedAt | slice: 0 : 16 }}</td>
                <td class="triage-tab__acuity-cell">{{ triage.acuityLevel }} · {{ acuityLabel(triage.acuityLevel) }}</td>
                <td>{{ triage.presentingComplaint }}</td>
                <td class="gl-numeric">{{ triage.painScore ?? '—' }}</td>
                <td>{{ triage.consciousnessLevel ?? '—' }}</td>
                <td>{{ triage.isolationRequired ? (triage.isolationReason ?? ('emr.s.required' | translate)) : ('emr.s.no' | translate) }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }
    </div>
  `,
})
export class TriageTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly triageService = inject(TriageService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly assessments = signal<TriageAssessment[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly formOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:triage:write'));

  private readonly sortedAssessments = computed(() =>
    [...this.assessments()].sort((a, b) => b.triagedAt.localeCompare(a.triagedAt)),
  );

  protected readonly latest = computed(() => this.sortedAssessments()[0] ?? null);
  protected readonly history = computed(() => this.sortedAssessments().slice(1));

  protected readonly acuityOptions = [1, 2, 3, 4, 5];
  protected readonly symptomSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'symptom' };
  protected readonly consciousnessSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'consciousness-level' };
  protected readonly complaintItem = signal<ClinicalLookupItem | null>(null);
  protected readonly consciousnessItem = signal<ClinicalLookupItem | null>(null);

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({
      label:
        encounter.status === 'InProgress'
          ? this.translate.instant('emr.s.openEncounterOption', { date: encounter.startedAt.slice(0, 10), reason: encounter.reason })
          : `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`,
      value: encounter.id,
    })),
  );

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    acuityLevel: [3, Validators.required],
    presentingComplaint: [''],
    painScore: [null as number | null],
    immediateRisks: [''],
    isolationRequired: [false],
    isolationReason: [''],
  });

  ngOnInit(): void {
    this.load();

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      const encounters = [...page.items];
      this.encounters.set(encounters);

      const openEncounter = encounters.find((encounter) => encounter.status === 'InProgress');

      if (openEncounter && !this.form.getRawValue().encounterId) {
        this.form.patchValue({ encounterId: openEncounter.id });
      }
    });
  }

  protected acuityLabel(level: number): string {
    return this.translate.instant(ACUITY_LABELS[level] ?? 'emr.s.sexUnknown');
  }

  protected canRecord(): boolean {
    const value = this.form.getRawValue();
    const hasComplaint = this.complaintItem() !== null || value.presentingComplaint.trim().length > 0;
    const isolationOk = !value.isolationRequired || value.isolationReason.trim().length > 0;
    return this.form.valid && hasComplaint && isolationOk;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.recording.set(true);

    this.triageService
      .record({
        patientId: this.patientId,
        encounterId: value.encounterId,
        acuityLevel: value.acuityLevel,
        presentingComplaint: this.complaintItem() ? null : value.presentingComplaint,
        presentingComplaintItemId: this.complaintItem()?.id ?? null,
        painScore: value.painScore,
        consciousnessLevelItemId: this.consciousnessItem()?.id ?? null,
        immediateRisks: value.immediateRisks || null,
        isolationRequired: value.isolationRequired,
        isolationReason: value.isolationRequired ? value.isolationReason : null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.triageRecorded'));
          this.complaintItem.set(null);
          this.consciousnessItem.set(null);
          this.form.reset({
            encounterId: value.encounterId,
            acuityLevel: 3,
            presentingComplaint: '',
            painScore: null,
            immediateRisks: '',
            isolationRequired: false,
            isolationReason: '',
          });
          this.recording.set(false);
          this.formOpen.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordTriage'));
          this.recording.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.triageService.listForPatient(this.patientId).subscribe({
      next: (assessments) => {
        this.assessments.set(assessments);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadTriageAssessments'));
        this.loading.set(false);
      },
    });
  }
}
