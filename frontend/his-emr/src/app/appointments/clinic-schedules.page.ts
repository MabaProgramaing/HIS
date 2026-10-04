import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { AppointmentService } from './appointment.service';
import { CLINIC_DAYS, ClinicDay, ClinicSchedule, ClinicScheduleRequest, dayKey, SLOT_LENGTHS } from './appointment.models';

/**
 * Clinic sessions: which doctor sees patients for which department, on which weekday, between which
 * hours, in slots of what length. The booking screen offers exactly these slots, so this is where a
 * clinic's week is set up. Sessions are switched off rather than deleted, which keeps the appointments
 * already booked into them explained.
 */
@Component({
  selector: 'his-emr-clinic-schedules-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, ClinicalLookupComponent, SelectModule, FormsModule, RouterLink, TranslatePipe],
  styleUrl: './clinic-schedules.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="sched">
        <gl-page-header icon="pi-clock" [title]="'emr.nav.clinicSchedules' | translate" [subtitle]="'emr.s.clinicSchedulesSubtitle' | translate">
          <div gl-page-header-actions class="sched__header-actions">
            <gl-button variant="secondary" routerLink="/appointments">{{ 'emr.nav.appointments' | translate }}</gl-button>
            @if (!formOpen()) {
              <gl-button (pressed)="openNew()">{{ 'emr.s.addClinicSession' | translate }}</gl-button>
            }
          </div>
        </gl-page-header>

        @if (formOpen()) {
          <section class="sched__form pf-card" [attr.aria-label]="(editing() ? 'emr.s.editClinicSession' : 'emr.s.addClinicSession') | translate">
            <h2 class="sched__title">{{ (editing() ? 'emr.s.editClinicSession' : 'emr.s.addClinicSession') | translate }}</h2>
            <div class="sched__grid">
              @if (editing(); as session) {
                <div class="sched__field">
                  <span class="sched__label">{{ 'emr.s.doctor' | translate }}</span>
                  <span class="sched__locked">{{ session.providerName }}</span>
                </div>
              } @else {
                <his-emr-clinical-lookup
                  [source]="providerSource"
                  [label]="'emr.s.doctor' | translate"
                  [required]="true"
                  [item]="provider()"
                  (itemChange)="provider.set($event)"
                />
              }
              <his-emr-clinical-lookup
                [source]="departmentSource"
                [label]="'emr.s.department' | translate"
                [required]="true"
                [item]="department()"
                (itemChange)="department.set($event)"
              />
              <label class="sched__field" for="sched-day">
                <span class="sched__label">{{ 'emr.s.dayOfWeek' | translate }} <span class="sched__required">*</span></span>
                <p-select
                  inputId="sched-day"
                  [options]="dayOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="day()"
                  (ngModelChange)="day.set($event)"
                  appendTo="body"
                  fluid
                />
              </label>
              <label class="sched__field">
                <span class="sched__label">{{ 'emr.s.startTime' | translate }} <span class="sched__required">*</span></span>
                <input type="time" class="sched__input" [ngModel]="startTime()" (ngModelChange)="startTime.set($event)" />
              </label>
              <label class="sched__field">
                <span class="sched__label">{{ 'emr.s.endTime' | translate }} <span class="sched__required">*</span></span>
                <input type="time" class="sched__input" [ngModel]="endTime()" (ngModelChange)="endTime.set($event)" />
              </label>
              <label class="sched__field" for="sched-slot">
                <span class="sched__label">{{ 'emr.s.slotLength' | translate }} <span class="sched__required">*</span></span>
                <p-select
                  inputId="sched-slot"
                  [options]="slotOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="slotMinutes()"
                  (ngModelChange)="slotMinutes.set($event)"
                  appendTo="body"
                  fluid
                />
              </label>
              <label class="sched__field">
                <span class="sched__label">{{ 'emr.s.effectiveFrom' | translate }}</span>
                <input type="date" class="sched__input" [ngModel]="effectiveFrom()" (ngModelChange)="effectiveFrom.set($event)" />
              </label>
              <label class="sched__field">
                <span class="sched__label">{{ 'emr.s.effectiveTo' | translate }}</span>
                <input type="date" class="sched__input" [min]="effectiveFrom()" [ngModel]="effectiveTo()" (ngModelChange)="effectiveTo.set($event)" />
              </label>
            </div>

            @if (slotPreview(); as preview) {
              <p class="sched__preview"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ preview }}</p>
            } @else if (startTime() && endTime()) {
              <p class="sched__error">{{ 'emr.s.sessionTooShort' | translate }}</p>
            }

            <div class="sched__actions">
              <gl-button variant="secondary" (pressed)="closeForm()">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [disabled]="!canSave() || saving()" (pressed)="save()">{{ 'emr.s.save' | translate }}</gl-button>
            </div>
          </section>
        }

        <section class="sched__list pf-card">
          <div class="sched__list-head">
            <his-emr-clinical-lookup
              class="sched__filter"
              [source]="providerSource"
              [label]="'emr.s.doctor' | translate"
              [placeholder]="'emr.s.allDoctors' | translate"
              [item]="filterProvider()"
              (itemChange)="filterProvider.set($event); load()"
            />
            <button
              type="button"
              class="sched__toggle"
              [class.sched__toggle--on]="includeInactive()"
              [attr.aria-pressed]="includeInactive()"
              (click)="includeInactive.set(!includeInactive()); load()"
            >
              <i class="pi" [class.pi-eye]="includeInactive()" [class.pi-eye-slash]="!includeInactive()" aria-hidden="true"></i>
              {{ 'emr.s.showInactive' | translate }}
            </button>
          </div>

          @if (loading()) {
            <p class="sched__empty">{{ 'emr.s.loading' | translate }}</p>
          } @else if (sessions().length === 0) {
            <div class="sched__empty">
              <i class="pi pi-calendar-times" aria-hidden="true"></i>
              <p>{{ 'emr.s.noClinicSessions' | translate }}</p>
            </div>
          } @else {
            <div class="sched__table-wrap">
              <table class="sched__table">
                <thead>
                  <tr>
                    <th scope="col">{{ 'emr.s.doctor' | translate }}</th>
                    <th scope="col">{{ 'emr.s.department' | translate }}</th>
                    <th scope="col">{{ 'emr.s.dayOfWeek' | translate }}</th>
                    <th scope="col">{{ 'emr.s.hours' | translate }}</th>
                    <th scope="col">{{ 'emr.s.slotLength' | translate }}</th>
                    <th scope="col">{{ 'emr.s.effective' | translate }}</th>
                    <th scope="col">{{ 'emr.s.status' | translate }}</th>
                    <th scope="col"><span class="sched__sr">{{ 'emr.s.actions' | translate }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (session of sessions(); track session.id) {
                    <tr [class.sched__row--off]="!session.isActive">
                      <td class="sched__strong">{{ session.providerName }}</td>
                      <td>{{ session.department }}</td>
                      <td><span class="sched__day">{{ dayKey(session.dayOfWeek) | translate }}</span></td>
                      <td dir="ltr" class="sched__hours">{{ hhmm(session.startTime) }} – {{ hhmm(session.endTime) }}</td>
                      <td>{{ 'emr.s.minutesCount' | translate: { count: session.slotMinutes } }}</td>
                      <td class="sched__muted" dir="ltr">
                        @if (session.effectiveFrom || session.effectiveTo) {
                          {{ session.effectiveFrom ?? '…' }} → {{ session.effectiveTo ?? '…' }}
                        } @else {
                          <span dir="auto">{{ 'emr.s.ongoing' | translate }}</span>
                        }
                      </td>
                      <td>
                        <span class="sched__status" [class.sched__status--on]="session.isActive">
                          {{ (session.isActive ? 'emr.s.active' : 'emr.s.inactive') | translate }}
                        </span>
                      </td>
                      <td class="sched__row-actions">
                        <button type="button" class="sched__btn" (click)="openEdit(session)">
                          <i class="pi pi-pencil" aria-hidden="true"></i>{{ 'emr.s.edit' | translate }}
                        </button>
                        <button type="button" class="sched__btn" [disabled]="saving()" (click)="toggleActive(session)">
                          <i class="pi" [class.pi-ban]="session.isActive" [class.pi-check]="!session.isActive" aria-hidden="true"></i>
                          {{ (session.isActive ? 'emr.s.deactivate' : 'emr.s.activate') | translate }}
                        </button>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class ClinicSchedulesPage {
  private readonly appointmentService = inject(AppointmentService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly dayKey = dayKey;
  protected readonly providerSource: ClinicalLookupSource = { kind: 'users' };
  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };

  protected readonly sessions = signal<ClinicSchedule[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly includeInactive = signal(false);
  protected readonly filterProvider = signal<ClinicalLookupItem | null>(null);

  // --- form ---------------------------------------------------------------------------------------
  protected readonly formOpen = signal(false);
  protected readonly editing = signal<ClinicSchedule | null>(null);
  protected readonly provider = signal<ClinicalLookupItem | null>(null);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly day = signal<ClinicDay>('Saturday');
  protected readonly startTime = signal('08:00');
  protected readonly endTime = signal('14:00');
  protected readonly slotMinutes = signal(15);
  protected readonly effectiveFrom = signal('');
  protected readonly effectiveTo = signal('');

  protected readonly dayOptions = computed(() => {
    this.translate.currentLang();
    return CLINIC_DAYS.map((value) => ({ value, label: this.translate.instant(dayKey(value)) }));
  });

  protected readonly slotOptions = computed(() => {
    this.translate.currentLang();
    return SLOT_LENGTHS.map((value) => ({ value, label: this.translate.instant('emr.s.minutesCount', { count: value }) }));
  });

  private readonly sessionMinutes = computed(() => minutesOf(this.endTime()) - minutesOf(this.startTime()));

  /** "24 slots of 15 minutes" -- the session as the booking screen will offer it. */
  protected readonly slotPreview = computed(() => {
    const minutes = this.sessionMinutes();
    const slot = this.slotMinutes();
    if (!this.startTime() || !this.endTime() || minutes < slot) {
      return null;
    }
    return this.translate.instant('emr.s.sessionSlotsPreview', { count: Math.floor(minutes / slot), minutes: slot });
  });

  protected readonly canSave = computed(
    () =>
      (this.editing() !== null || this.provider() !== null) &&
      this.department() !== null &&
      this.slotPreview() !== null &&
      (!this.effectiveFrom() || !this.effectiveTo() || this.effectiveTo() >= this.effectiveFrom()),
  );

  constructor() {
    this.load();
  }

  protected hhmm(time: string): string {
    return time.slice(0, 5);
  }

  protected load(): void {
    this.loading.set(true);
    this.appointmentService
      .listSchedules({ providerId: this.filterProvider()?.id ?? null, includeInactive: this.includeInactive() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (sessions) => {
          this.sessions.set(sessions);
          this.loading.set(false);
        },
        error: () => {
          this.sessions.set([]);
          this.loading.set(false);
          this.toastService.error(this.translate.instant('emr.s.clinicSessionsLoadFailed'));
        },
      });
  }

  protected openNew(): void {
    this.editing.set(null);
    this.provider.set(this.filterProvider());
    this.department.set(null);
    this.day.set('Saturday');
    this.startTime.set('08:00');
    this.endTime.set('14:00');
    this.slotMinutes.set(15);
    this.effectiveFrom.set('');
    this.effectiveTo.set('');
    this.formOpen.set(true);
  }

  protected openEdit(session: ClinicSchedule): void {
    this.editing.set(session);
    // The lookup only needs id and a display name to show the current department.
    this.department.set({ id: session.departmentItemId, code: '', nameEn: session.department, nameAr: null, detail: null });
    this.day.set(session.dayOfWeek);
    this.startTime.set(this.hhmm(session.startTime));
    this.endTime.set(this.hhmm(session.endTime));
    this.slotMinutes.set(session.slotMinutes);
    this.effectiveFrom.set(session.effectiveFrom ?? '');
    this.effectiveTo.set(session.effectiveTo ?? '');
    this.formOpen.set(true);
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    this.editing.set(null);
  }

  protected save(): void {
    const department = this.department();
    if (!this.canSave() || !department || this.saving()) {
      return;
    }

    const request: ClinicScheduleRequest = {
      departmentItemId: department.id,
      dayOfWeek: this.day(),
      // TimeOnly binds from "HH:mm:ss".
      startTime: `${this.startTime()}:00`,
      endTime: `${this.endTime()}:00`,
      slotMinutes: this.slotMinutes(),
      effectiveFrom: this.effectiveFrom() || null,
      effectiveTo: this.effectiveTo() || null,
    };

    const editing = this.editing();
    const providerId = this.provider()?.id ?? '';
    this.run(
      editing ? this.appointmentService.updateSchedule(editing.id, request) : this.appointmentService.createSchedule({ ...request, providerId }),
      'emr.s.clinicSessionSaved',
      () => this.closeForm(),
    );
  }

  protected toggleActive(session: ClinicSchedule): void {
    this.run(
      this.appointmentService.setScheduleActive(session.id, !session.isActive),
      session.isActive ? 'emr.s.clinicSessionDeactivated' : 'emr.s.clinicSessionActivated',
    );
  }

  private run(request: Observable<unknown>, successKey: string, after?: () => void): void {
    this.saving.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.saving.set(false);
        this.toastService.success(this.translate.instant(successKey));
        after?.();
        this.load();
      },
      error: (error: { message?: string }) => {
        this.saving.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }
}

function minutesOf(time: string): number {
  const [hours, minutes] = time.split(':').map(Number);
  return (hours || 0) * 60 + (minutes || 0);
}
