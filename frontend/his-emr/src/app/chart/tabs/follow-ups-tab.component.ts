import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, output, signal } from '@angular/core';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService, localDateKey } from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { FollowUp, FollowUpService } from '../../follow-ups/follow-up.service';
import { AppointmentService } from '../../appointments/appointment.service';
import { Appointment, localDateKey as clinicDateKey, localTime } from '../../appointments/appointment.models';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { InstrumentPickerComponent } from '../../outcome-measures/instrument-picker.component';
import { OutcomeInstrument } from '../../outcome-measures/outcome-measure.models';
import { OutcomeMeasureService } from '../../outcome-measures/outcome-measure.service';
import { OutcomeRecordRequests } from '../../outcome-measures/outcome-record-request.service';

@Component({
  selector: 'his-emr-follow-ups-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, FormsModule, SelectModule, InputTextModule, DynamicFormComponent, ButtonComponent, TableModule, ClinicalLookupComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent, InstrumentPickerComponent],
  template: `
    <div class="follow-ups-tab">
      <his-emr-section [heading]="'emr.s.plannedFollowUp' | translate" [count]="loading() ? null : openFollowUps().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.planFollowUp2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="follow-ups-tab__inline-form" (ngSubmit)="create()">
          <his-emr-clinical-lookup [source]="specialtySource" [label]="'emr.s.specialty' | translate" [required]="true"
            [item]="specialtyItem()" (itemChange)="specialtyItem.set($event)" />

          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          @if (instruments().length > 0) {
            <div class="follow-ups-tab__field follow-ups-tab__measures">
              {{ 'emr.om.requiredAtFollowUp' | translate }}
              <his-emr-instrument-picker
                [instruments]="instruments()"
                [selected]="requiredInstruments()"
                [label]="'emr.om.requiredAtFollowUp' | translate"
                (selectedChange)="requiredInstruments.set($event)"
              />
            </div>
          }

          <gl-button [loading]="acting()" [disabled]="!canCreate()" (pressed)="create()">{{ 'emr.s.planFollowUp' | translate }}</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="follow-ups-tab__meta">{{ 'emr.s.loadingFollowUp' | translate }}</p>
        } @else if (openFollowUps().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noFollowUpIsPlanned' | translate"
            [hint]="'emr.s.aPatientLeavingWithoutPlannedFollowUpIsHowCo' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.planFollowUp2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="openFollowUps()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.due' | translate }}</th>
                <th>{{ 'emr.s.specialty' | translate }}</th>
                <th>{{ 'emr.s.reason' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.appointment' | translate }}</th>
                <th>{{ 'emr.om.outcomeMeasures' | translate }}</th>
                <th class="follow-ups-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-followUp>
              <tr [class.gl-row--warning]="isOverdue(followUp.recommendedDate)">
                <td>{{ followUp.recommendedDate }}</td>
                <td class="follow-ups-tab__name">{{ followUp.specialty }}</td>
                <td>{{ followUp.reason ?? '—' }}</td>
                <td><his-emr-status-badge [value]="followUp.status" /></td>
                <td>
                  @if (followUp.appointmentId && followUp.appointmentStartAt) {
                    <span class="follow-ups-tab__appt" dir="ltr">{{ appointmentWhen(followUp.appointmentStartAt) }}</span>
                    <span class="follow-ups-tab__meta">{{ followUp.appointmentDepartment }}</span>
                  } @else if (followUp.appointmentReference) {
                    <span>{{ followUp.appointmentReference }}</span>
                  } @else {
                    {{ 'emr.s.notBooked' | translate }}
                  }
                </td>
                <td>
                  <div class="follow-ups-tab__measure-list">
                    @for (code of followUp.requiredOutcomeInstruments ?? []; track code) {
                      @let done = isRecorded(followUp, code);
                      <span class="follow-ups-tab__measure" [class.follow-ups-tab__measure--done]="done" [attr.data-measure]="code">
                        @if (done) {
                          <i class="pi pi-check" aria-hidden="true"></i>
                        }
                        {{ shortName(code) }}
                        @if (!done && canRecordOutcome()) {
                          <button type="button" class="follow-ups-tab__measure-record" (click)="recordMeasure(followUp, code)">
                            {{ 'emr.om.record' | translate }}
                          </button>
                        }
                      </span>
                    } @empty {
                      <span class="follow-ups-tab__meta">—</span>
                    }
                    @if (canWrite() && instruments().length > 0) {
                      <button type="button" class="follow-ups-tab__measure-edit" (click)="editMeasures(followUp)">{{ 'emr.om.editRequired' | translate }}</button>
                    }
                  </div>
                </td>
                <td class="follow-ups-tab__actions-col">
                  @if (canWrite()) {
                    @if (followUp.status === 'Planned') {
                      <gl-button (pressed)="book(followUp)">{{ 'emr.s.bookAppointmentForFollowUp' | translate }}</gl-button>
                      <gl-button variant="secondary" (pressed)="openLinkForm(followUp)">{{ 'emr.s.linkExistingAppointment' | translate }}</gl-button>
                    }
                    <gl-button variant="secondary" (pressed)="complete(followUp)">{{ 'emr.s.complete' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="cancel(followUp)">{{ 'emr.s.cancel' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (closedFollowUps().length > 0) {
        <his-emr-section [heading]="'emr.s.completedCancelled' | translate" [count]="closedFollowUps().length">
          <p-table [value]="closedFollowUps()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.due' | translate }}</th>
                <th>{{ 'emr.s.specialty' | translate }}</th>
                <th>{{ 'emr.s.reason' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-followUp>
              <tr class="gl-row--inactive">
                <td>{{ followUp.recommendedDate }}</td>
                <td>{{ followUp.specialty }}</td>
                <td>{{ followUp.reason ?? '—' }}</td>
                <td><his-emr-status-badge [value]="followUp.status" /></td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      @if (editingMeasures(); as followUp) {
        <his-emr-section [heading]="'emr.om.requiredHeading' | translate: { specialty: followUp.specialty }">
          <div class="follow-ups-tab__inline-form">
            <his-emr-instrument-picker
              [instruments]="instruments()"
              [selected]="editedInstruments()"
              [label]="'emr.om.requiredAtFollowUp' | translate"
              (selectedChange)="editedInstruments.set($event)"
            />
            <gl-button [loading]="acting()" (pressed)="saveMeasures(followUp)">{{ 'emr.s.save' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="editingMeasures.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </div>
        </his-emr-section>
      }

      @if (linkingTarget(); as followUp) {
        <his-emr-section [heading]="'emr.s.scheduleFollowUpHeading' | translate: { specialty: followUp.specialty }">
          @if (linkableAppointments().length === 0) {
            <his-emr-empty [message]="'emr.s.noUpcomingAppointmentsToLink' | translate" />
            <gl-button variant="secondary" (pressed)="linkingTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          } @else {
            <div class="follow-ups-tab__inline-form">
              <label class="follow-ups-tab__field" for="follow-ups-link">
                {{ 'emr.s.appointment' | translate }}
                <p-select
                  inputId="follow-ups-link"
                  [options]="linkOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="linkAppointmentId()"
                  (ngModelChange)="linkAppointmentId.set($event)"
                  [placeholder]="'emr.s.chooseAppointment' | translate"
                  appendTo="body"
                />
              </label>
              <gl-button [loading]="acting()" [disabled]="!linkAppointmentId()" (pressed)="submitLink(followUp.id)">{{ 'emr.s.link' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="linkingTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </div>
          }
        </his-emr-section>
      }
    </div>
  `,
})
export class FollowUpsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  /** Asks the chart to open another tab (the outcome measures tab, to take a measure the follow-up asks for). */
  readonly openTab = output<string>();

  private readonly followUpService = inject(FollowUpService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly appointmentService = inject(AppointmentService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly outcomeMeasureService = inject(OutcomeMeasureService);
  private readonly outcomeRequests = inject(OutcomeRecordRequests);

  /** The outcome instruments the hospital offers (none when the user cannot read outcome measures). */
  protected readonly instruments = signal<OutcomeInstrument[]>([]);
  protected readonly requiredInstruments = signal<string[]>([]);
  protected readonly editingMeasures = signal<FollowUp | null>(null);
  protected readonly editedInstruments = signal<string[]>([]);
  protected readonly canRecordOutcome = computed(() => this.permissionService.hasPermission('emr:outcome-measures:write'));

  protected readonly followUps = signal<FollowUp[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:follow-ups:write'));

  protected readonly openFollowUps = computed(() =>
    this.followUps().filter((followUp) => followUp.status === 'Planned' || followUp.status === 'Scheduled'),
  );

  protected readonly closedFollowUps = computed(() =>
    this.followUps().filter((followUp) => followUp.status !== 'Planned' && followUp.status !== 'Scheduled'),
  );

  private readonly today = localDateKey();

  protected isOverdue(recommendedDate: string): boolean {
    return recommendedDate < this.today;
  }
  protected readonly acting = signal(false);
  protected readonly linkingTarget = signal<FollowUp | null>(null);
  protected readonly linkableAppointments = signal<Appointment[]>([]);
  protected readonly linkAppointmentId = signal<string | null>(null);

  /** The patient's booked appointments not already serving another follow-up. */
  protected readonly linkOptions = computed(() =>
    this.linkableAppointments().map((a) => ({
      value: a.id,
      label: `${this.appointmentWhen(a.startAt)} · ${a.department} · ${a.providerName}`,
    })),
  );

  protected readonly specialtySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'specialty' };
  protected readonly specialtyItem = signal<ClinicalLookupItem | null>(null);

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'specialty', fieldType: 'text' },
    { key: 'recommendedDate', fieldType: 'date', required: true },
    { key: 'reason', fieldType: 'text' },
    { key: 'instructions', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'follow-up-create', fields: FollowUpsTabComponent.FORM_FIELDS }, { specialty: '' });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const fieldsByKey: Record<string, FieldDefinition> = {
      specialty: { ...FollowUpsTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.specialtyOtherFreeText') },
      recommendedDate: { ...FollowUpsTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.recommendedDate') },
      reason: { ...FollowUpsTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.reason') },
      instructions: { ...FollowUpsTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.instructions') },
    };

    const keys = this.specialtyItem() ? ['recommendedDate', 'reason', 'instructions'] : ['specialty', 'recommendedDate', 'reason', 'instructions'];

    return { id: 'follow-up-create', fields: keys.map((key) => fieldsByKey[key]) };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load();

    if (this.permissionService.hasPermission('emr:outcome-measures:read')) {
      this.outcomeMeasureService.instruments().subscribe({
        next: (entries) => this.instruments.set(entries.filter((e) => e.isActive).map((e) => e.definition)),
        error: () => this.instruments.set([]),
      });
    }
  }

  protected shortName(code: string): string {
    return this.instruments().find((i) => i.code === code)?.shortName ?? code;
  }

  protected isRecorded(followUp: FollowUp, code: string): boolean {
    return (followUp.recordedOutcomeInstruments ?? []).includes(code);
  }

  /** Opens the outcome measures tab on this instrument, taken at this follow-up. */
  protected recordMeasure(followUp: FollowUp, code: string): void {
    this.outcomeRequests.request({ instrumentCode: code, timepoint: 'FollowUp', followUpId: followUp.id });
    this.openTab.emit('outcomeMeasures');
  }

  protected editMeasures(followUp: FollowUp): void {
    this.editedInstruments.set([...(followUp.requiredOutcomeInstruments ?? [])]);
    this.editingMeasures.set(followUp);
  }

  protected saveMeasures(followUp: FollowUp): void {
    this.acting.set(true);
    this.followUpService.setOutcomeMeasures(followUp.id, this.editedInstruments()).subscribe({
      next: () => {
        this.acting.set(false);
        this.editingMeasures.set(null);
        this.toastService.success(this.translate.instant('emr.om.requiredSaved'));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.acting.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }

  protected canCreate(): boolean {
    const hasSpecialty = this.specialtyItem() !== null || this.form.getRawValue().specialty.trim().length > 0;
    return this.form.valid && hasSpecialty;
  }

  protected create(): void {
    if (!this.canCreate()) {
      return;
    }

    const value = this.form.getRawValue();
    this.acting.set(true);

    this.followUpService
      .create({
        patientId: this.patientId,
        specialty: this.specialtyItem() ? null : value.specialty,
        recommendedDate: value.recommendedDate,
        specialtyItemId: this.specialtyItem()?.id ?? null,
        reason: value.reason || null,
        instructions: value.instructions || null,
        requiredOutcomeInstruments: this.requiredInstruments(),
      })
      .subscribe({
        next: () => {
          this.toastService.success('Follow-up planned.');
          this.specialtyItem.set(null);
          this.requiredInstruments.set([]);
          this.form.reset({ specialty: '', recommendedDate: '', reason: '', instructions: '' });
          this.acting.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to plan follow-up.');
          this.acting.set(false);
        },
      });
  }

  protected appointmentWhen(startAt: string): string {
    return `${clinicDateKey(new Date(startAt))} ${localTime(startAt)}`;
  }

  /** Books in the appointment screen, carrying the follow-up so the booking schedules it. */
  protected book(followUp: FollowUp): void {
    this.router.navigate(['/appointments/book'], {
      queryParams: {
        patientId: this.patientId,
        followUpId: followUp.id,
        date: followUp.recommendedDate > this.today ? followUp.recommendedDate : this.today,
      },
    });
  }

  protected openLinkForm(followUp: FollowUp): void {
    this.linkAppointmentId.set(null);
    this.linkingTarget.set(followUp);
    const taken = new Set(this.followUps().map((f) => f.appointmentId).filter((id): id is string => !!id));
    this.appointmentService.listForPatient(this.patientId).subscribe({
      next: (appointments) =>
        this.linkableAppointments.set(
          appointments.filter((a) => (a.status === 'Booked' || a.status === 'CheckedIn') && !taken.has(a.id)),
        ),
      error: () => this.linkableAppointments.set([]),
    });
  }

  protected submitLink(id: string): void {
    const appointmentId = this.linkAppointmentId();
    if (!appointmentId) {
      return;
    }

    this.acting.set(true);

    this.followUpService.linkAppointment(id, appointmentId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.followUpScheduledToast'));
        this.linkingTarget.set(null);
        this.acting.set(false);
        this.load();
      },
      error: (error: { message?: string }) => {
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        this.acting.set(false);
      },
    });
  }

  protected complete(followUp: FollowUp): void {
    this.followUpService.complete(followUp.id).subscribe({
      next: () => {
        this.toastService.success('Follow-up completed.');
        this.load();
      },
      error: () => this.toastService.error('Failed to complete follow-up.'),
    });
  }

  protected cancel(followUp: FollowUp): void {
    this.followUpService.cancel(followUp.id).subscribe({
      next: () => {
        this.toastService.success('Follow-up cancelled.');
        this.load();
      },
      error: () => this.toastService.error('Failed to cancel follow-up.'),
    });
  }

  private load(): void {
    this.loading.set(true);

    this.followUpService.listForPatient(this.patientId).subscribe({
      next: (followUps) => {
        this.followUps.set(followUps);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load follow-ups.');
        this.loading.set(false);
      },
    });
  }
}
