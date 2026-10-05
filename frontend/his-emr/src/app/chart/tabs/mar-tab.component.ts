import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, input, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { ButtonComponent, ConfirmDialogService, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import {
  MedicationAdministration,
  MedicationAdministrationService,
  MedicationAdministrationStatus,
  NOT_GIVEN_STATUS_OPTIONS,
} from '../../medication-administrations/medication-administration.service';
import { MedicationOrder } from '../../medication-orders/medication-order.models';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { WristbandCheckComponent } from '../../shared/wristband-check.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';

interface MarRow {
  key: string;
  medicationName: string;
  dose: string | null;
  route: string | null;
  cells: (MedicationAdministration | null)[];
}

function localDate(value: string): string {
  const date = new Date(value);
  const offsetMs = date.getTimezoneOffset() * 60_000;
  return new Date(date.getTime() - offsetMs).toISOString().slice(0, 10);
}

function localTime(value: string): string {
  const date = new Date(value);
  return `${`${date.getHours()}`.padStart(2, '0')}:${`${date.getMinutes()}`.padStart(2, '0')}`;
}

/**
 * Screen 28 -- the electronic medication administration record. Laid out the way a drug chart is
 * read: one row per medication, one column per administration time, one cell per dose, for a
 * single day at a time (spec §34).
 *
 * Nothing is marked given in one click: the cell opens the dose, and giving it is confirmed
 * against the drug, dose, route and time, because a mis-click on a grid is a medication error
 * (spec §34, §85). Not giving a dose always records a reason.
 */
@Component({
  selector: 'his-emr-mar-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, 
    InputTextModule,
    ReactiveFormsModule,
    FormsModule,
    ButtonComponent,
    InputComponent,
    SlicePipe,
    SelectModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    WristbandCheckComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="mar-tab">
      <his-emr-section [heading]="'emr.s.medicationAdministrationRecord' | translate" [subtitle]="selectedDateLabel()">
        <div section-actions class="mar-tab__day-controls">
          <gl-button variant="secondary" (pressed)="shiftDay(-1)">{{ 'emr.s.previousDay' | translate }}</gl-button>
          <input
            class="mar-tab__date-input"
            pInputText
            type="date"
            [ngModel]="selectedDate()"
            (ngModelChange)="selectedDate.set($event)"
          />
          <gl-button variant="secondary" (pressed)="shiftDay(1)">{{ 'emr.s.nextDay' | translate }}</gl-button>
          @if (canWrite()) {
            <gl-button variant="secondary" (pressed)="scheduleOpen.set(!scheduleOpen())">
              {{ scheduleOpen() ? ('emr.s.cancel' | translate) : ('emr.s.scheduleDose' | translate) }}
            </gl-button>
          }
        </div>

        @if (scheduleOpen()) {
          @if (activeOrders().length === 0) {
            <p class="mar-tab__gap-notice">{{ 'emr.s.thereAreNoActiveMedicationOrdersToScheduleAD' | translate }}</p>
          } @else {
            <form class="mar-tab__inline-form" [formGroup]="scheduleForm" (ngSubmit)="schedule()">
              <label class="mar-tab__field" for="mar-tab-order">
                {{ 'emr.s.medicationOrder' | translate }}
                <p-select
                  inputId="mar-tab-order"
                  formControlName="medicationOrderId"
                  [options]="orderOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectOrder' | translate"
                />
              </label>
              <label class="mar-tab__field">
                {{ 'emr.s.scheduledTime' | translate }}
                <input pInputText type="datetime-local" formControlName="scheduledAt" />
              </label>
              <gl-button [loading]="acting()" [disabled]="scheduleForm.invalid" (pressed)="schedule()">{{ 'emr.s.schedule' | translate }}</gl-button>
            </form>
          }
        }

        @if (loading()) {
          <p class="mar-tab__meta">{{ 'emr.s.loadingTheMedicationRecord' | translate }}</p>
        } @else if (rows().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noDosesScheduledForThisDay' | translate"
            [hint]="'emr.s.useTheDayControlsToLookAtAnotherDateOrSchedu' | translate"
          />
        } @else {
          <div class="mar-tab__grid-scroll">
            <table class="mar-tab__grid">
              <thead>
                <tr>
                  <th class="mar-tab__grid-medication">{{ 'emr.s.medication' | translate }}</th>
                  @for (slot of timeSlots(); track slot) {
                    <th class="mar-tab__grid-time">{{ slot }}</th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (row of rows(); track row.key) {
                  <tr>
                    <th class="mar-tab__grid-medication" scope="row">
                      <span class="mar-tab__name">{{ row.medicationName }}</span>
                      <span class="mar-tab__meta">{{ row.dose || '—' }} · {{ row.route || '—' }}</span>
                    </th>
                    @for (cell of row.cells; track $index) {
                      <td class="mar-tab__grid-cell">
                        @if (cell) {
                          <button
                            type="button"
                            class="mar-tab__dose"
                            [class]="doseClass(cell)"
                            [attr.aria-label]="
                              'emr.s.marDoseAriaLabel'
                                | translate
                                  : {
                                      medication: row.medicationName,
                                      time: timeSlots()[$index],
                                      status: ('emr.s.marStatus' + cell.status | translate)
                                    }
                            "
                            (click)="select(cell)"
                          >
                            {{ doseGlyph(cell) }}
                          </button>
                        }
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>

          <p class="mar-tab__legend">
            <span class="mar-tab__dose mar-tab__dose--due">●</span> {{ 'emr.s.marLegendDue' | translate }}
            <span class="mar-tab__dose mar-tab__dose--late">●</span> {{ 'emr.s.marLegendLate' | translate }}
            <span class="mar-tab__dose mar-tab__dose--given">✓</span> {{ 'emr.s.marLegendGiven' | translate }}
            <span class="mar-tab__dose mar-tab__dose--not-given">✕</span> {{ 'emr.s.marLegendNotGiven' | translate }}
          </p>
        }
      </his-emr-section>

      @if (selected(); as administration) {
        <his-emr-section [heading]="'emr.s.doseDetail' | translate">
          <gl-button section-actions variant="secondary" (pressed)="select(null)">{{ 'emr.s.close' | translate }}</gl-button>

          <dl class="mar-tab__detail">
            <div><dt>{{ 'emr.s.medication' | translate }}</dt><dd>{{ administration.medicationName }}</dd></div>
            <div><dt>{{ 'emr.s.dose' | translate }}</dt><dd>{{ administration.dose || '—' }}</dd></div>
            <div><dt>{{ 'emr.s.route' | translate }}</dt><dd>{{ administration.route || '—' }}</dd></div>
            <div><dt>{{ 'emr.s.scheduled' | translate }}</dt><dd>{{ administration.scheduledAt | slice: 0 : 16 }}</dd></div>
            <div><dt>{{ 'emr.s.status' | translate }}</dt><dd><his-emr-status-badge [value]="administration.status" /></dd></div>
            <div>
              <dt>{{ 'emr.s.pharmacy' | translate }}</dt>
              <dd>
                @if (administration.isDispensed) {
                  {{ 'emr.s.dispensedQuantity' | translate: { quantity: administration.dispensedQuantity } }}
                } @else if (administration.pharmacyStatus) {
                  {{ 'emr.s.pharmacyStatusNotYetDispensed' | translate: { status: administration.pharmacyStatus } }}
                } @else {
                  {{ 'emr.s.noPharmacyRecord' | translate }}
                }
              </dd>
            </div>
            @if (administration.administeredAt) {
              <div><dt>{{ 'emr.s.administered' | translate }}</dt><dd>{{ administration.administeredAt | slice: 0 : 16 }}</dd></div>
            }
            @if (administration.notGivenReason) {
              <div><dt>{{ 'emr.s.reasonNotGiven' | translate }}</dt><dd>{{ administration.notGivenReason }}</dd></div>
            }
          </dl>

          @if (correctionHistory().length > 0) {
            <div class="mar-tab__history">
              <p class="mar-tab__history-title">{{ 'emr.s.marCorrectionOf' | translate }}</p>
              <ul>
                @for (previous of correctionHistory(); track previous.id) {
                  <li>
                    <his-emr-status-badge [value]="previous.status" />
                    @if (previous.administeredAt) {
                      <span dir="ltr">{{ previous.administeredAt | slice: 0 : 16 }}</span>
                    }
                    @if (previous.notGivenReason) {
                      <span>· {{ previous.notGivenReason }}</span>
                    }
                    @if (previous.notes) {
                      <span>· {{ previous.notes }}</span>
                    }
                  </li>
                }
              </ul>
            </div>
          }

          @if (administration.status !== 'Scheduled' && canWrite()) {
            <div class="mar-tab__actions">
              <gl-button variant="secondary" [loading]="acting()" (pressed)="correct(administration)">
                {{ 'emr.s.correctThisEntry' | translate }}
              </gl-button>
            </div>
          }

          @if (administration.status === 'Scheduled' && canWrite()) {
            @if (patientMrn()) {
              <his-emr-wristband-check
                [expectedMrn]="patientMrn()"
                [patientLabel]="patientLabel()"
                (verifiedChange)="identityVerified.set($event)"
              />
            }

            <div class="mar-tab__actions">
              <gl-button
                [loading]="acting()"
                [disabled]="!!patientMrn() && !identityVerified()"
                (pressed)="confirmGiven(administration)"
              >{{ 'emr.s.recordAsGiven' | translate }}</gl-button>
              <gl-button variant="danger" (pressed)="openNotGivenForm(administration)">{{ 'emr.s.notGiven' | translate }}</gl-button>
            </div>
          }

          @if (notGivenTarget()?.id === administration.id) {
            <form class="mar-tab__inline-form" [formGroup]="notGivenForm" (ngSubmit)="submitNotGiven(administration.id)">
              <label class="mar-tab__field" for="mar-tab-not-given-status">
                {{ 'emr.s.outcome' | translate }}
                <p-select inputId="mar-tab-not-given-status" formControlName="status" [options]="notGivenStatusOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>
              <his-emr-clinical-lookup
                [source]="reasonSource"
                [label]="'emr.s.reason' | translate"
                [required]="true"
                [item]="reasonItem()"
                (itemChange)="reasonItem.set($event)"
              />
              @if (!reasonItem()) {
                <gl-input [label]="'emr.s.reasonOtherFreeText' | translate" formControlName="reason" />
              }
              <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />
              <gl-button
                variant="danger"
                [loading]="acting()"
                [disabled]="!canSubmitNotGiven()"
                (pressed)="submitNotGiven(administration.id)"
              >{{ 'emr.s.recordOutcome' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="notGivenTarget.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }
        </his-emr-section>
      }
    </div>
  `,
})
export class MarTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  /** Used in the give-dose confirmation so the identity check is on the dialog, not just the banner. */
  readonly patientLabel = input<string>('');

  /** Empty when the chart has no MRN to check against, in which case the wristband check is not shown. */
  readonly patientMrn = input<string>('');

  private readonly marService = inject(MedicationAdministrationService);
  private readonly medicationService = inject(MedicationOrderService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly administrations = signal<MedicationAdministration[]>([]);
  protected readonly activeOrders = signal<MedicationOrder[]>([]);
  protected readonly loading = signal(false);
  protected readonly acting = signal(false);
  protected readonly scheduleOpen = signal(false);
  protected readonly notGivenTarget = signal<MedicationAdministration | null>(null);
  protected readonly identityVerified = signal(false);
  protected readonly selected = signal<MedicationAdministration | null>(null);
  protected readonly selectedDate = signal(localDate(new Date().toISOString()));

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:mar:write'));

  protected readonly selectedDateLabel = computed(() => {
    const today = localDate(new Date().toISOString());
    this.translate.currentLang();
    return this.selectedDate() === today ? this.translate.instant('emr.s.dateToday', { date: this.selectedDate() }) : this.selectedDate();
  });

  /** Entries a later correction replaced: kept in the record, but no longer the dose's current state. */
  private readonly supersededIds = computed(
    () => new Set(this.administrations().map((a) => a.correctsAdministrationId).filter((id): id is string => id !== null)),
  );

  private readonly dayAdministrations = computed(() =>
    this.administrations().filter(
      (administration) =>
        localDate(administration.scheduledAt) === this.selectedDate() && !this.supersededIds().has(administration.id),
    ),
  );

  /** The chain of entries the selected one replaced, newest first, so a correction never hides what was charted. */
  protected readonly correctionHistory = computed(() => {
    const byId = new Map(this.administrations().map((a) => [a.id, a]));
    const history: MedicationAdministration[] = [];
    const seen = new Set<string>();
    let previousId = this.selected()?.correctsAdministrationId ?? null;
    while (previousId && !seen.has(previousId)) {
      seen.add(previousId);
      const previous = byId.get(previousId);
      if (!previous) {
        break;
      }
      history.push(previous);
      previousId = previous.correctsAdministrationId;
    }
    return history;
  });

  protected readonly timeSlots = computed(() =>
    [...new Set(this.dayAdministrations().map((administration) => localTime(administration.scheduledAt)))].sort(),
  );

  protected readonly rows = computed<MarRow[]>(() => {
    const slots = this.timeSlots();
    const byMedication = new Map<string, MedicationAdministration[]>();

    for (const administration of this.dayAdministrations()) {
      const key = administration.medicationOrderId;
      byMedication.set(key, [...(byMedication.get(key) ?? []), administration]);
    }

    return [...byMedication.entries()]
      .map(([key, doses]) => ({
        key,
        medicationName: doses[0].medicationName,
        dose: doses[0].dose,
        route: doses[0].route,
        cells: slots.map((slot) => doses.find((dose) => localTime(dose.scheduledAt) === slot) ?? null),
      }))
      .sort((a, b) => a.medicationName.localeCompare(b.medicationName));
  });

  protected readonly notGivenStatusOptions = NOT_GIVEN_STATUS_OPTIONS;
  protected readonly reasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-not-administered' };
  protected readonly reasonItem = signal<ClinicalLookupItem | null>(null);

  protected readonly orderOptions = computed(() =>
    this.activeOrders().map((order) => ({
      label: `${order.medicationName} — ${order.dose}, ${order.frequency}`,
      value: order.id,
    })),
  );

  protected readonly scheduleForm = this.formBuilder.nonNullable.group({
    medicationOrderId: [null as string | null, Validators.required],
    scheduledAt: ['', Validators.required],
  });

  protected readonly notGivenForm = this.formBuilder.nonNullable.group({
    status: ['NotGiven' as MedicationAdministrationStatus, Validators.required],
    reason: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
    this.medicationService.listForPatient(this.patientId, null, 50, 'Active').subscribe((page) => {
      this.activeOrders.set([...page.items]);
    });
  }

  protected shiftDay(days: number): void {
    const date = new Date(`${this.selectedDate()}T00:00:00`);
    date.setDate(date.getDate() + days);
    this.selectedDate.set(localDate(date.toISOString()));
    this.selected.set(null);
  }

  protected doseClass(administration: MedicationAdministration): string {
    switch (administration.status) {
      case 'Given':
        return 'mar-tab__dose--given';
      case 'Scheduled':
        return new Date(administration.scheduledAt).getTime() < Date.now() ? 'mar-tab__dose--late' : 'mar-tab__dose--due';
      default:
        return 'mar-tab__dose--not-given';
    }
  }

  protected doseGlyph(administration: MedicationAdministration): string {
    switch (administration.status) {
      case 'Given':
        return '✓';
      case 'Scheduled':
        return '●';
      default:
        return '✕';
    }
  }

  protected schedule(): void {
    const value = this.scheduleForm.getRawValue();

    if (this.scheduleForm.invalid || !value.medicationOrderId) {
      return;
    }

    this.acting.set(true);

    this.marService.schedule(value.medicationOrderId, new Date(value.scheduledAt).toISOString()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.doseScheduled'));
        this.scheduleForm.reset({ medicationOrderId: null, scheduledAt: '' });
        this.acting.set(false);
        this.scheduleOpen.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToScheduleDoseNothingSaved'));
        this.acting.set(false);
      },
    });
  }

  /**
   * A recorded outcome is never rewritten: the correction is a new Scheduled entry for the same slot,
   * which the nurse then records properly. The original stays visible under the correction.
   */
  protected correct(administration: MedicationAdministration): void {
    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.correctThisEntryTitle'),
        message: this.translate.instant('emr.s.correctThisEntryMessage', { medication: administration.medicationName }),
        confirmLabel: this.translate.instant('emr.s.correctThisEntry'),
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);
        this.marService.correct(administration.id).subscribe({
          next: (correctionId) => {
            this.acting.set(false);
            this.toastService.success(this.translate.instant('emr.s.marCorrectionCreated'));
            this.load(correctionId);
          },
          error: (error: { message?: string }) => {
            this.acting.set(false);
            this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
          },
        });
      });
  }

  /** A new dose is a new "right patient" check -- the previous scan does not carry over. */
  protected select(administration: MedicationAdministration | null): void {
    this.identityVerified.set(false);
    this.selected.set(administration);
  }

  protected confirmGiven(administration: MedicationAdministration): void {
    // The five rights include the right drug FROM PHARMACY. A dose pharmacy never dispensed can
    // still be recorded -- ward stock exists -- but the nurse says so knowingly, not by accident.
    const dispenseWarning = administration.isDispensed
      ? ''
      : administration.pharmacyStatus
        ? ` ${this.translate.instant('emr.s.pharmacyNotDispensedWarning', { status: administration.pharmacyStatus })}`
        : ` ${this.translate.instant('emr.s.pharmacyNoRecordWarning')}`;

    this.confirmDialogService
      .confirm({
        title: this.translate.instant('emr.s.recordDoseAsGivenTitle'),
        message:
          this.translate.instant('emr.s.recordDoseAsGivenMessage', {
            medication: administration.medicationName,
            dose: administration.dose ?? '',
            route: administration.route ?? '',
            time: administration.scheduledAt.slice(11, 16),
            patient: this.patientLabel() || this.translate.instant('emr.s.thisPatient'),
          }) + dispenseWarning,
        confirmLabel: this.translate.instant('emr.s.recordAsGiven'),
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.marService.recordGiven(administration.id, null).subscribe({
          next: () => {
            this.toastService.success(this.translate.instant('emr.s.doseRecordedAsGiven'));
            this.acting.set(false);
            this.selected.set(null);
            this.load();
          },
          error: () => {
            this.toastService.error(this.translate.instant('emr.s.failedToRecordDoseCheckMar'));
            this.acting.set(false);
          },
        });
      });
  }

  protected openNotGivenForm(administration: MedicationAdministration): void {
    this.notGivenForm.reset({ status: 'NotGiven', reason: '', notes: '' });
    this.reasonItem.set(null);
    this.notGivenTarget.set(administration);
  }

  protected canSubmitNotGiven(): boolean {
    return this.reasonItem() !== null || this.notGivenForm.getRawValue().reason.trim().length > 0;
  }

  protected submitNotGiven(id: string): void {
    if (!this.canSubmitNotGiven()) {
      return;
    }

    const value = this.notGivenForm.getRawValue();
    this.acting.set(true);

    const item = this.reasonItem();

    this.marService.recordNotGiven(id, value.status, item ? null : value.reason, item?.id ?? null, value.notes || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.doseOutcomeRecorded'));
        this.notGivenTarget.set(null);
        this.selected.set(null);
        this.acting.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToRecordOutcomeNothingSaved'));
        this.acting.set(false);
      },
    });
  }

  /** `selectId` reopens the detail on that entry once the list is fresh (a just-created correction). */
  private load(selectId: string | null = null): void {
    this.loading.set(true);

    this.marService.listForPatient(this.patientId).subscribe({
      next: (administrations) => {
        this.administrations.set(administrations);
        this.loading.set(false);
        if (selectId) {
          this.select(administrations.find((a) => a.id === selectId) ?? null);
        }
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadMedicationAdministrationRecord'));
        this.loading.set(false);
      },
    });
  }
}
