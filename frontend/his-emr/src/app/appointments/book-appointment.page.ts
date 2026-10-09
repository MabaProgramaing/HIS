import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { PatientService } from '../patients/patient.service';
import { PatientSearchResult } from '../patients/patient.models';
import { AppointmentService } from './appointment.service';
import { FollowUp, FollowUpService } from '../follow-ups/follow-up.service';
import { addDays, Appointment, AppointmentSlot, localDateKey, localTime, SLOT_LENGTHS } from './appointment.models';

interface PatientOption extends PatientSearchResult {
  fullName: string;
}

/** The patient being booked, as far as this screen needs to show them. */
interface BookedPatient {
  id: string;
  name: string;
  mrn: string;
  phone: string | null;
}

/**
 * Books a clinic appointment, or moves one (`?reschedule=<id>`).
 *
 * Patient, doctor and day first; then the doctor's slots for that day, each free, taken or already
 * past. On a day the doctor holds no clinic there are no slots to offer, so the desk books an extra
 * appointment at a stated time and length instead. Moving keeps the patient, doctor and clinic and
 * changes only the time.
 */
@Component({
  selector: 'his-emr-book-appointment-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    PageHeaderComponent,
    EmrNavComponent,
    ClinicalLookupComponent,
    AutoCompleteModule,
    SelectModule,
    FormsModule,
    RouterLink,
    TranslatePipe,
  ],
  styleUrl: './book-appointment.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="book">
        <gl-page-header
          icon="pi-calendar-plus"
          [title]="(moving() ? 'emr.s.moveAppointment' : 'emr.s.bookAppointment') | translate"
          [subtitle]="(moving() ? 'emr.s.moveAppointmentSubtitle' : 'emr.s.bookAppointmentSubtitle') | translate"
        >
          <div gl-page-header-actions>
            <gl-button variant="secondary" routerLink="/appointments">{{ 'emr.s.backToAppointments' | translate }}</gl-button>
          </div>
        </gl-page-header>

        <!-- 1. Who, with whom -->
        <section class="book__card pf-card">
          <h2 class="book__title"><span class="book__step">1</span>{{ 'emr.s.patientAndDoctor' | translate }}</h2>

          @if (followUp(); as f) {
            <p class="book__follow-up">
              <i class="pi pi-calendar-plus" aria-hidden="true"></i>
              {{ 'emr.s.bookingFollowUp' | translate: { specialty: f.specialty, date: f.recommendedDate } }}
            </p>
          }

          @if (moving(); as appointment) {
            <dl class="book__locked">
              <div>
                <dt>{{ 'emr.s.patient' | translate }}</dt>
                <dd>{{ appointment.patientName }} <span class="book__muted">{{ appointment.patientMrn }}</span></dd>
              </div>
              <div>
                <dt>{{ 'emr.s.doctor' | translate }}</dt>
                <dd>{{ appointment.providerName }}</dd>
              </div>
              <div>
                <dt>{{ 'emr.s.department' | translate }}</dt>
                <dd>{{ appointment.department }}</dd>
              </div>
              <div>
                <dt>{{ 'emr.s.currentTime' | translate }}</dt>
                <dd dir="ltr">{{ appointment.clinicDate }} · {{ time(appointment.startAt) }}</dd>
              </div>
            </dl>
          } @else {
            <div class="book__grid">
              <div class="book__field book__field--wide">
                <span class="book__label">{{ 'emr.s.patient' | translate }}<span class="book__required"> *</span></span>
                @if (patient(); as chosen) {
                  <div class="book__patient">
                    <span class="book__avatar" aria-hidden="true">{{ initials(chosen.name) }}</span>
                    <span class="book__patient-body">
                      <strong>{{ chosen.name }}</strong>
                      <span class="book__muted">
                        MRN {{ chosen.mrn }}@if (chosen.phone) { · <span dir="ltr">{{ chosen.phone }}</span>}
                      </span>
                    </span>
                    <button type="button" class="book__link" (click)="patient.set(null)">{{ 'emr.s.change' | translate }}</button>
                  </div>
                } @else {
                  <p-autocomplete
                    inputId="book-patient"
                    [ariaLabel]="'emr.s.searchPatient' | translate"
                    [ngModel]="null"
                    (ngModelChange)="pickPatient($event)"
                    [suggestions]="patientSuggestions()"
                    (completeMethod)="searchPatients($event)"
                    [forceSelection]="true"
                    [delay]="250"
                    [placeholder]="'emr.s.searchPatient' | translate"
                    optionLabel="fullName"
                    appendTo="body"
                    fluid
                  >
                    <ng-template let-option #item>
                      <div class="book__option">
                        <span>{{ option.fullName }}</span>
                        <span class="book__muted">MRN {{ option.mrn }} · {{ option.dateOfBirth }}</span>
                      </div>
                    </ng-template>
                  </p-autocomplete>
                }
              </div>

              <his-emr-clinical-lookup
                [source]="providerSource"
                [label]="'emr.s.doctor' | translate"
                [required]="true"
                [item]="provider()"
                (itemChange)="provider.set($event); loadSlots()"
              />
              <his-emr-clinical-lookup
                [source]="departmentSource"
                [label]="'emr.s.department' | translate"
                [placeholder]="'emr.s.anyClinicOfDoctor' | translate"
                [item]="department()"
                (itemChange)="changeDepartment($event)"
              />
            </div>
          }
        </section>

        <!-- 2. When -->
        <section class="book__card pf-card">
          <div class="book__when-head">
            <h2 class="book__title"><span class="book__step">2</span>{{ 'emr.s.dayAndTime' | translate }}</h2>
            <div class="book__date">
              <button type="button" class="book__nav" [attr.aria-label]="'emr.s.previousDay' | translate" [disabled]="date() <= today" (click)="shiftDay(-1)">
                <i class="pi pi-chevron-left" aria-hidden="true"></i>
              </button>
              <input type="date" class="book__date-input" [attr.aria-label]="'emr.s.date' | translate" [min]="today" [value]="date()" (change)="setDate($any($event.target).value)" />
              <button type="button" class="book__nav" [attr.aria-label]="'emr.s.nextDay' | translate" (click)="shiftDay(1)">
                <i class="pi pi-chevron-right" aria-hidden="true"></i>
              </button>
            </div>
          </div>

          @if (!providerId()) {
            <p class="book__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.chooseDoctorForSlots' | translate }}</p>
          } @else if (loadingSlots()) {
            <p class="book__hint">{{ 'emr.s.loading' | translate }}</p>
          } @else if (slots().length > 0) {
            <div class="book__legend">
              <span><i class="book__dot book__dot--free"></i>{{ 'emr.s.slotFree' | translate }}</span>
              <span><i class="book__dot book__dot--taken"></i>{{ 'emr.s.slotTaken' | translate }}</span>
              <span class="book__muted">{{ 'emr.s.freeSlotsCount' | translate: { count: freeCount() } }}</span>
            </div>
            @for (group of slotGroups(); track group.department) {
              <div class="book__session">
                @if (slotGroups().length > 1) {
                  <h3 class="book__session-title">{{ group.department }}</h3>
                }
                <div class="book__slots" role="listbox" [attr.aria-label]="'emr.s.dayAndTime' | translate">
                  @for (slot of group.slots; track slot.startAt) {
                    <button
                      type="button"
                      role="option"
                      class="book__slot"
                      dir="ltr"
                      [class.book__slot--taken]="!slot.isAvailable && !slot.isPast"
                      [class.book__slot--past]="slot.isPast"
                      [class.book__slot--on]="slot.startAt === selectedSlot()?.startAt"
                      [attr.aria-selected]="slot.startAt === selectedSlot()?.startAt"
                      [disabled]="!slot.isAvailable"
                      (click)="selectedSlot.set(slot)"
                    >
                      {{ time(slot.startAt) }}
                    </button>
                  }
                </div>
              </div>
            }
          } @else {
            <div class="book__extra">
              <p class="book__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.noClinicThisDay' | translate }}</p>
              <div class="book__extra-fields">
                <label class="book__field">
                  <span class="book__label">{{ 'emr.s.time' | translate }}<span class="book__required"> *</span></span>
                  <input type="time" class="book__input" [ngModel]="extraTime()" (ngModelChange)="extraTime.set($event)" />
                </label>
                <label class="book__field" for="book-duration">
                  <span class="book__label">{{ 'emr.s.duration' | translate }}</span>
                  <p-select
                    inputId="book-duration"
                    [options]="durationOptions()"
                    optionLabel="label"
                    optionValue="value"
                    [ngModel]="extraMinutes()"
                    (ngModelChange)="extraMinutes.set($event)"
                    appendTo="body"
                    fluid
                  />
                </label>
              </div>
              @if (!moving() && !department()) {
                <p class="book__warn">{{ 'emr.s.extraBookingNeedsDepartment' | translate }}</p>
              }
            </div>
          }
        </section>

        <!-- 3. Why -->
        @if (!moving()) {
          <section class="book__card pf-card">
            <h2 class="book__title"><span class="book__step">3</span>{{ 'emr.s.visitDetails' | translate }}</h2>
            <div class="book__grid">
              @if (reasonSource(); as source) {
                <his-emr-clinical-lookup
                  [source]="source"
                  [label]="'emr.s.reason' | translate"
                  [item]="reason()"
                  (itemChange)="reason.set($event)"
                />
              } @else {
                <p class="book__hint book__hint--inline">{{ 'emr.s.reasonNeedsDepartment' | translate }}</p>
              }
              <label class="book__field book__field--wide">
                <span class="book__label">{{ 'emr.s.notes' | translate }}</span>
                <textarea
                  class="book__input book__textarea"
                  rows="3"
                  [maxLength]="notesMax"
                  [ngModel]="notes()"
                  (ngModelChange)="notes.set($event)"
                ></textarea>
              </label>
            </div>
          </section>
        }

        <footer class="book__footer pf-card">
          <div class="book__summary">
            @if (summary(); as text) {
              <i class="pi pi-calendar" aria-hidden="true"></i><span>{{ text }}</span>
            } @else {
              <span class="book__muted">{{ 'emr.s.pickATime' | translate }}</span>
            }
          </div>
          <div class="book__actions">
            <gl-button variant="secondary" routerLink="/appointments">{{ 'emr.s.cancel' | translate }}</gl-button>
            <gl-button [disabled]="!canSubmit() || saving()" (pressed)="submit()">
              {{ (moving() ? 'emr.s.confirmMove' : 'emr.s.confirmBooking') | translate }}
            </gl-button>
          </div>
        </footer>
      </div>
    </gl-app-shell-layout>
  `,
})
export class BookAppointmentPage {
  private readonly appointmentService = inject(AppointmentService);
  private readonly patientService = inject(PatientService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly today = localDateKey(new Date());
  protected readonly durationOptions = computed(() => {
    this.translate.currentLang();
    return SLOT_LENGTHS.map((value) => ({ value, label: this.translate.instant('emr.s.minutesCount', { count: value }) }));
  });
  protected readonly notesMax = 1000;
  protected readonly time = localTime;

  protected readonly providerSource: ClinicalLookupSource = { kind: 'users' };
  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };

  /** The appointment being moved; null when booking a new one. */
  protected readonly moving = signal<Appointment | null>(null);

  /** Booking for a planned follow-up: the booking schedules it, and the desk returns to the chart. */
  protected readonly followUp = signal<FollowUp | null>(null);
  private readonly followUpService = inject(FollowUpService);
  protected readonly patient = signal<BookedPatient | null>(null);
  protected readonly patientSuggestions = signal<PatientOption[]>([]);
  protected readonly provider = signal<ClinicalLookupItem | null>(null);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly reason = signal<ClinicalLookupItem | null>(null);
  protected readonly notes = signal('');
  protected readonly date = signal(this.today);
  protected readonly slots = signal<AppointmentSlot[]>([]);
  protected readonly loadingSlots = signal(false);
  protected readonly selectedSlot = signal<AppointmentSlot | null>(null);
  protected readonly extraTime = signal('');
  protected readonly extraMinutes = signal(15);
  protected readonly saving = signal(false);

  protected readonly providerId = computed(() => this.moving()?.providerId ?? this.provider()?.id ?? null);
  private readonly departmentItemId = computed(() => this.moving()?.departmentItemId ?? this.department()?.id ?? null);

  /** Reasons are filed under the department that sees the patient, so there is no list before one is known. */
  protected readonly reasonSource = computed<ClinicalLookupSource | null>(() => {
    const code = this.department()?.code;
    return code ? { kind: 'catalog', catalog: 'visit-reason', parentCode: code } : null;
  });

  protected readonly freeCount = computed(() => this.slots().filter((s) => s.isAvailable).length);

  /** A doctor can hold two clinics in one day (say, a morning and an evening one); each gets its own row. */
  protected readonly slotGroups = computed(() => {
    const groups = new Map<string, AppointmentSlot[]>();
    for (const slot of this.slots()) {
      groups.set(slot.department, [...(groups.get(slot.department) ?? []), slot]);
    }
    return [...groups.entries()].map(([department, slots]) => ({ department, slots }));
  });

  /** The instant the booking lands on: the picked slot, or the stated time on a day with no clinic. */
  private readonly startAt = computed(() => {
    const slot = this.selectedSlot();
    if (slot) {
      return slot.startAt;
    }
    const time = this.extraTime();
    return this.slots().length === 0 && time ? new Date(`${this.date()}T${time}`).toISOString() : null;
  });

  protected readonly summary = computed(() => {
    const startAt = this.startAt();
    if (!startAt) {
      return null;
    }
    const doctor = this.moving()?.providerName ?? this.provider()?.nameEn ?? '';
    return `${this.date()} · ${localTime(startAt)} · ${doctor}`;
  });

  protected readonly canSubmit = computed(() => {
    const startAt = this.startAt();
    if (!startAt || new Date(startAt).getTime() < Date.now() - 5 * 60_000) {
      return false;
    }
    if (this.moving()) {
      return true;
    }
    const department = this.selectedSlot()?.departmentItemId ?? this.department()?.id;
    return this.patient() !== null && this.provider() !== null && !!department;
  });

  constructor() {
    const params = this.route.snapshot.queryParamMap;
    const date = params.get('date');
    if (date && date >= this.today) {
      this.date.set(date);
    }

    const rescheduleId = params.get('reschedule');
    const patientId = params.get('patientId');

    if (rescheduleId) {
      this.appointmentService
        .get(rescheduleId)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (appointment) => {
            this.moving.set(appointment);
            if (appointment.clinicDate > this.date()) {
              this.date.set(appointment.clinicDate);
            }
            this.loadSlots();
          },
          error: (error: { message?: string }) =>
            this.toastService.error(error?.message || this.translate.instant('emr.s.appointmentsLoadFailed')),
        });
    } else if (patientId) {
      const followUpId = params.get('followUpId');
      if (followUpId) {
        this.followUpService
          .listForPatient(patientId)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({ next: (followUps) => this.followUp.set(followUps.find((f) => f.id === followUpId && f.status === 'Planned') ?? null) });
      }
      this.patientService
        .getById(patientId)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (p) => this.patient.set({ id: p.id, name: `${p.firstName} ${p.lastName}`.trim(), mrn: p.mrn, phone: p.phoneNumber }),
          error: () => this.toastService.error(this.translate.instant('emr.s.patientLoadFailed')),
        });
    }
  }

  protected initials(name: string): string {
    return name
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0])
      .join('')
      .toUpperCase();
  }

  protected searchPatients(event: AutoCompleteCompleteEvent): void {
    const term = event.query.trim();
    if (term.length < 2) {
      this.patientSuggestions.set([]);
      return;
    }
    this.patientService.search(term, null, 10).subscribe({
      next: (page) =>
        this.patientSuggestions.set(page.items.map((p) => ({ ...p, fullName: `${p.firstName} ${p.lastName}`.trim() }))),
      error: () => this.patientSuggestions.set([]),
    });
  }

  protected pickPatient(value: PatientOption | string | null): void {
    // forceSelection still streams keystrokes through ngModel; only a real selection counts.
    if (value && typeof value !== 'string') {
      this.patient.set({ id: value.id, name: value.fullName, mrn: value.mrn, phone: value.phoneNumber ?? null });
    }
  }

  /** A reason belongs to one department, so it cannot survive a change of department. */
  protected changeDepartment(department: ClinicalLookupItem | null): void {
    this.department.set(department);
    this.reason.set(null);
    this.loadSlots();
  }

  protected setDate(value: string): void {
    if (value) {
      this.date.set(value < this.today ? this.today : value);
      this.loadSlots();
    }
  }

  protected shiftDay(days: number): void {
    this.setDate(addDays(this.date(), days));
  }

  protected loadSlots(): void {
    this.selectedSlot.set(null);
    const providerId = this.providerId();
    if (!providerId) {
      this.slots.set([]);
      return;
    }

    this.loadingSlots.set(true);
    this.appointmentService
      .slots(providerId, this.date(), this.departmentItemId())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (slots) => {
          this.slots.set(slots);
          this.loadingSlots.set(false);
        },
        error: () => {
          this.slots.set([]);
          this.loadingSlots.set(false);
        },
      });
  }

  protected submit(): void {
    const startAt = this.startAt();
    if (!startAt || !this.canSubmit() || this.saving()) {
      return;
    }

    // A slot carries its own length; only an extra booking states one.
    const durationMinutes = this.selectedSlot() ? null : this.extraMinutes();
    const moving = this.moving();
    this.saving.set(true);

    const patientId = this.patient()?.id ?? '';
    const providerId = this.provider()?.id ?? '';
    const departmentItemId = this.selectedSlot()?.departmentItemId ?? this.department()?.id ?? '';

    const request: Observable<unknown> = moving
      ? this.appointmentService.reschedule(moving.id, startAt, durationMinutes)
      : this.appointmentService.book({
          patientId,
          providerId,
          departmentItemId,
          startAt,
          durationMinutes,
          reasonItemId: this.reason()?.id ?? null,
          notes: this.notes().trim() || null,
          followUpId: this.followUp()?.id ?? null,
        });

    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.saving.set(false);
        this.toastService.success(this.translate.instant(moving ? 'emr.s.appointmentMoved' : 'emr.s.appointmentBooked'));
        if (this.followUp()) {
          this.router.navigate(['/patients', patientId], { queryParams: { tab: 'followUps' } });
        } else {
          this.router.navigate(['/appointments'], { queryParams: { date: this.date() } });
        }
      },
      error: (error: { message?: string }) => {
        this.saving.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        // The slot may just have gone to someone else; show the day as it is now.
        this.loadSlots();
      },
    });
  }
}
