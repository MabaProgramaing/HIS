import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { AppointmentService } from './appointment.service';
import {
  addDays,
  Appointment,
  AppointmentReminder,
  AppointmentReminderSummary,
  APPOINTMENT_STATUSES,
  AppointmentStatus,
  localDateKey,
  localTime,
  statusKey,
  WhatsAppReminder,
} from './appointment.models';

/**
 * The front desk's day: every appointment of a clinic date, earliest first, with what can be done to
 * each one next -- check the patient in, start the visit, move, cancel, or mark a no-show. The chips
 * above the list are the day at a glance and double as a status filter.
 */
@Component({
  selector: 'his-emr-appointments-board-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, ClinicalLookupComponent, RouterLink, TranslatePipe],
  styleUrl: './appointments-board.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="appt">
        <gl-page-header icon="pi-calendar-clock" [title]="'emr.nav.appointments' | translate" [subtitle]="'emr.s.appointmentsSubtitle' | translate">
          <div gl-page-header-actions class="appt__header-actions">
            <gl-button variant="secondary" routerLink="/queue">{{ 'emr.nav.waitingQueue' | translate }}</gl-button>
            @if (canManageSchedules()) {
              <gl-button variant="secondary" routerLink="/clinic-schedules">{{ 'emr.nav.clinicSchedules' | translate }}</gl-button>
            }
            @if (canWrite()) {
              <gl-button routerLink="/appointments/book">{{ 'emr.s.bookAppointment' | translate }}</gl-button>
            }
          </div>
        </gl-page-header>

        <section class="appt__toolbar pf-card">
          <div class="appt__date">
            <button type="button" class="appt__nav" [attr.aria-label]="'emr.s.previousDay' | translate" (click)="shiftDay(-1)">
              <i class="pi pi-chevron-left" aria-hidden="true"></i>
            </button>
            <input
              type="date"
              class="appt__date-input"
              [attr.aria-label]="'emr.s.date' | translate"
              [value]="date()"
              (change)="setDate($any($event.target).value)"
            />
            <button type="button" class="appt__nav" [attr.aria-label]="'emr.s.nextDay' | translate" (click)="shiftDay(1)">
              <i class="pi pi-chevron-right" aria-hidden="true"></i>
            </button>
            <button type="button" class="appt__today" [disabled]="date() === today" (click)="setDate(today)">
              {{ 'emr.s.today' | translate }}
            </button>
          </div>

          <his-emr-clinical-lookup
            class="appt__filter"
            [source]="departmentSource"
            [label]="'emr.s.department' | translate"
            [placeholder]="'emr.s.allDepartments' | translate"
            [item]="department()"
            (itemChange)="department.set($event); load()"
          />
          <his-emr-clinical-lookup
            class="appt__filter"
            [source]="providerSource"
            [label]="'emr.s.doctor' | translate"
            [placeholder]="'emr.s.allDoctors' | translate"
            [item]="provider()"
            (itemChange)="provider.set($event); load()"
          />
        </section>

        <div class="appt__chips" role="group" [attr.aria-label]="'emr.s.status' | translate">
          <button type="button" class="appt__chip" [class.appt__chip--on]="status() === null" (click)="status.set(null)">
            {{ 'emr.s.all' | translate }} <strong>{{ appointments().length }}</strong>
          </button>
          @for (option of statuses; track option) {
            <button
              type="button"
              class="appt__chip"
              [class]="'appt__chip appt__chip--' + option"
              [class.appt__chip--on]="status() === option"
              [attr.aria-pressed]="status() === option"
              (click)="status.set(status() === option ? null : option)"
            >
              {{ statusKey(option) | translate }} <strong>{{ counts()[option] }}</strong>
            </button>
          }
        </div>

        @if (cancelling(); as appointment) {
          <section class="appt__cancel pf-card" role="dialog" [attr.aria-label]="'emr.s.cancelAppointment' | translate">
            <p class="appt__cancel-title">
              {{ 'emr.s.cancelAppointmentFor' | translate: { patient: appointment.patientName, time: time(appointment.startAt) } }}
            </p>
            <his-emr-clinical-lookup
              [source]="cancelReasonSource"
              [label]="'emr.s.cancellationReason' | translate"
              [required]="true"
              [item]="cancelReason()"
              (itemChange)="cancelReason.set($event)"
            />
            <div class="appt__cancel-actions">
              <gl-button variant="secondary" (pressed)="cancelling.set(null)">{{ 'emr.s.keepAppointment' | translate }}</gl-button>
              <gl-button variant="danger" [disabled]="!cancelReason() || busy()" (pressed)="confirmCancel(appointment)">
                {{ 'emr.s.cancelAppointment' | translate }}
              </gl-button>
            </div>
          </section>
        }

        @if (reminding(); as appointment) {
          <section class="appt__remind pf-card" role="dialog" [attr.aria-label]="'emr.s.remindPatient' | translate">
            <div class="appt__remind-head">
              <p class="appt__cancel-title">
                <i class="pi pi-bell" aria-hidden="true"></i>
                {{ 'emr.s.remindPatientFor' | translate: { patient: appointment.patientName, time: time(appointment.startAt) } }}
              </p>
              <button type="button" class="appt-btn appt-btn--icon" [attr.aria-label]="'emr.s.close' | translate" (click)="closeReminder()">
                <i class="pi pi-times" aria-hidden="true"></i>
              </button>
            </div>

            @if (whatsApp(); as wa) {
              <blockquote class="appt__message" dir="auto">{{ wa.message }}</blockquote>
            } @else if (whatsAppError()) {
              <p class="appt__remind-note">{{ whatsAppError() }}</p>
            }

            <div class="appt__cancel-actions">
              <button type="button" class="appt-btn appt-btn--whatsapp" [disabled]="!whatsApp() || busy()" (click)="sendWhatsApp(appointment)">
                <i class="pi pi-whatsapp" aria-hidden="true"></i>{{ 'emr.s.sendViaWhatsApp' | translate }}
              </button>
              <button type="button" class="appt-btn appt-btn--primary" [disabled]="busy()" (click)="sendReminder(appointment)">
                <i class="pi pi-send" aria-hidden="true"></i>{{ 'emr.s.sendSmsEmail' | translate }}
              </button>
            </div>

            @if (reminderLog().length > 0) {
              <ul class="appt__log" role="list">
                @for (entry of reminderLog(); track entry.id) {
                  <li>
                    <span class="appt__log-dot" [class]="'appt__log-dot appt__log-dot--' + entry.status"></span>
                    <span class="appt__log-when" dir="ltr">{{ when(entry.attemptedAt) }}</span>
                    <span>{{ 'emr.s.reminderKind' + entry.kind | translate }} · {{ 'emr.s.reminderChannel' + entry.channel | translate }}</span>
                    <span class="appt__log-status">{{ 'emr.s.reminderStatus' + entry.status | translate }}</span>
                    @if (entry.recipient) {
                      <span class="appt-row__meta" dir="ltr">{{ entry.recipient }}</span>
                    }
                  </li>
                }
              </ul>
            } @else {
              <p class="appt__remind-note">{{ 'emr.s.noRemindersYet' | translate }}</p>
            }
          </section>
        }

        <section class="appt__list pf-card">
          @if (loading()) {
            <p class="appt__empty">{{ 'emr.s.loading' | translate }}</p>
          } @else if (visible().length === 0) {
            <div class="appt__empty">
              <i class="pi pi-calendar" aria-hidden="true"></i>
              <p>{{ 'emr.s.noAppointmentsThisDay' | translate }}</p>
              @if (canWrite()) {
                <gl-button routerLink="/appointments/book" [queryParams]="{ date: date() }">{{ 'emr.s.bookAppointment' | translate }}</gl-button>
              }
            </div>
          } @else {
            <ul class="appt__rows" role="list">
              @for (appointment of visible(); track appointment.id) {
                <li class="appt-row" [class]="'appt-row appt-row--' + appointment.status">
                  <div class="appt-row__time">
                    <strong dir="ltr">{{ time(appointment.startAt) }}</strong>
                    <span dir="ltr">{{ time(appointment.endAt) }}</span>
                  </div>

                  <div class="appt-row__who">
                    <a class="appt-row__name" [routerLink]="['/patients', appointment.patientId]">{{ appointment.patientName }}</a>
                    <span class="appt-row__meta">
                      <span class="appt-row__mrn">{{ appointment.patientMrn }}</span>
                      @if (appointment.patientPhone) {
                        <span dir="ltr">{{ appointment.patientPhone }}</span>
                      }
                    </span>
                  </div>

                  <div class="appt-row__clinic">
                    <span class="appt-row__doctor"><i class="pi pi-user" aria-hidden="true"></i>{{ appointment.providerName }}</span>
                    <span class="appt-row__meta">{{ appointment.department }}@if (appointment.reason) { · {{ appointment.reason }} }</span>
                  </div>

                  <div class="appt-row__state">
                    <span class="appt-status" [class]="'appt-status appt-status--' + appointment.status">
                      {{ statusKey(appointment.status) | translate }}
                    </span>
                    @if (appointment.lastReminder; as last) {
                      <span
                        class="appt-row__bell"
                        [class.appt-row__bell--sent]="last.status === 'Sent'"
                        [attr.title]="reminderTitle(last)"
                        [attr.aria-label]="reminderTitle(last)"
                        role="img"
                      >
                        <i class="pi" [class.pi-bell]="last.status === 'Sent'" [class.pi-bell-slash]="last.status !== 'Sent'" aria-hidden="true"></i>
                      </span>
                    }
                    @if (appointment.billingStatus; as billing) {
                      <a
                        class="appt-bill"
                        [class]="'appt-bill appt-bill--' + billing"
                        [routerLink]="['/patients', appointment.patientId]"
                        [queryParams]="{ tab: 'billing' }"
                        [attr.title]="'emr.s.openBilling' | translate"
                      >
                        <i class="pi pi-wallet" aria-hidden="true"></i>{{ 'emr.s.billingStatus' + billing | translate }}
                      </a>
                    }
                    @if (appointment.queueNumber) {
                      <span class="appt-row__queue" [attr.title]="'emr.s.queueNumber' | translate">#{{ appointment.queueNumber }}</span>
                    }
                  </div>

                  @if (canWrite()) {
                    <div class="appt-row__actions">
                      @if (appointment.status === 'Booked' && date() === today) {
                        <button type="button" class="appt-btn appt-btn--primary" [disabled]="busy()" (click)="checkIn(appointment)">
                          <i class="pi pi-sign-in" aria-hidden="true"></i>{{ 'emr.s.checkIn' | translate }}
                        </button>
                      }
                      @if (appointment.status === 'CheckedIn') {
                        <button type="button" class="appt-btn appt-btn--primary" (click)="startVisit(appointment)">
                          <i class="pi pi-play" aria-hidden="true"></i>{{ 'emr.s.startVisit' | translate }}
                        </button>
                      }
                      @if (appointment.status === 'Completed' && appointment.encounterId) {
                        <a class="appt-btn" [routerLink]="['/patients', appointment.patientId]" [queryParams]="{ tab: 'encounters' }">
                          <i class="pi pi-file" aria-hidden="true"></i>{{ 'emr.s.openChart' | translate }}
                        </a>
                      }
                      @if (appointment.status === 'Booked') {
                        <a class="appt-btn" routerLink="/appointments/book" [queryParams]="{ reschedule: appointment.id }">
                          <i class="pi pi-calendar-plus" aria-hidden="true"></i>{{ 'emr.s.move' | translate }}
                        </a>
                      }
                      @if (appointment.status === 'Booked' && !isPast(appointment)) {
                        <button type="button" class="appt-btn" (click)="openReminder(appointment)">
                          <i class="pi pi-bell" aria-hidden="true"></i>{{ 'emr.s.remind' | translate }}
                        </button>
                      }
                      @if (appointment.status === 'Booked' && isPast(appointment)) {
                        <button type="button" class="appt-btn" [disabled]="busy()" (click)="noShow(appointment)">
                          <i class="pi pi-user-minus" aria-hidden="true"></i>{{ 'emr.s.noShow' | translate }}
                        </button>
                      }
                      @if (appointment.status === 'Booked' || appointment.status === 'CheckedIn') {
                        <button
                          type="button"
                          class="appt-btn appt-btn--icon"
                          [attr.aria-label]="'emr.s.cancelAppointment' | translate"
                          [attr.title]="'emr.s.cancelAppointment' | translate"
                          (click)="startCancel(appointment)"
                        >
                          <i class="pi pi-times" aria-hidden="true"></i>
                        </button>
                      }
                    </div>
                  }
                </li>
              }
            </ul>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class AppointmentsBoardPage {
  private readonly appointmentService = inject(AppointmentService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly today = localDateKey(new Date());
  protected readonly statuses = APPOINTMENT_STATUSES;
  protected readonly statusKey = statusKey;
  protected readonly time = localTime;

  protected readonly date = signal(this.today);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly provider = signal<ClinicalLookupItem | null>(null);
  protected readonly status = signal<AppointmentStatus | null>(null);
  protected readonly appointments = signal<Appointment[]>([]);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly cancelling = signal<Appointment | null>(null);
  protected readonly cancelReason = signal<ClinicalLookupItem | null>(null);
  protected readonly reminding = signal<Appointment | null>(null);
  protected readonly whatsApp = signal<WhatsAppReminder | null>(null);
  protected readonly whatsAppError = signal<string | null>(null);
  protected readonly reminderLog = signal<AppointmentReminder[]>([]);

  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };
  protected readonly providerSource: ClinicalLookupSource = { kind: 'users' };
  protected readonly cancelReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-appointment-cancellation' };

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:appointments:write'));
  protected readonly canManageSchedules = computed(() => this.permissionService.hasPermission('emr:clinic-schedules:manage'));

  protected readonly counts = computed(() => {
    const counts = Object.fromEntries(APPOINTMENT_STATUSES.map((s) => [s, 0])) as Record<AppointmentStatus, number>;
    for (const appointment of this.appointments()) {
      counts[appointment.status] += 1;
    }
    return counts;
  });

  protected readonly visible = computed(() => {
    const status = this.status();
    return status ? this.appointments().filter((a) => a.status === status) : this.appointments();
  });

  constructor() {
    // Booking or moving returns here on the day it landed on.
    const date = this.route.snapshot.queryParamMap.get('date');
    if (date && /^\d{4}-\d{2}-\d{2}$/.test(date)) {
      this.date.set(date);
    }
    this.load();
  }

  protected setDate(value: string): void {
    if (value) {
      this.date.set(value);
      this.load();
    }
  }

  protected shiftDay(days: number): void {
    this.setDate(addDays(this.date(), days));
  }

  protected isPast(appointment: Appointment): boolean {
    return new Date(appointment.startAt).getTime() <= Date.now();
  }

  protected load(): void {
    this.loading.set(true);
    this.cancelling.set(null);
    this.reminding.set(null);
    this.appointmentService
      .list({
        from: this.date(),
        to: this.date(),
        providerId: this.provider()?.id ?? null,
        departmentItemId: this.department()?.id ?? null,
      })
      .subscribe({
        next: (appointments) => {
          this.appointments.set(appointments);
          this.loading.set(false);
        },
        error: () => {
          this.appointments.set([]);
          this.loading.set(false);
          this.toastService.error(this.translate.instant('emr.s.appointmentsLoadFailed'));
        },
      });
  }

  protected checkIn(appointment: Appointment): void {
    this.act(this.appointmentService.checkIn(appointment.id), (queue) =>
      this.translate.instant('emr.s.checkedInQueue', { patient: appointment.patientName, queue }),
    );
  }

  protected noShow(appointment: Appointment): void {
    this.act(this.appointmentService.markNoShow(appointment.id), () => this.translate.instant('emr.s.markedNoShow'));
  }

  protected startCancel(appointment: Appointment): void {
    this.closeReminder();
    this.cancelReason.set(null);
    this.cancelling.set(appointment);
  }

  protected confirmCancel(appointment: Appointment): void {
    const reason = this.cancelReason();
    if (reason) {
      this.act(this.appointmentService.cancel(appointment.id, reason.id), () => this.translate.instant('emr.s.appointmentCancelled'));
    }
  }

  protected reminderTitle(last: AppointmentReminderSummary): string {
    return this.translate.instant('emr.s.lastReminder', {
      channel: this.translate.instant(`emr.s.reminderChannel${last.channel}`),
      status: this.translate.instant(`emr.s.reminderStatus${last.status}`),
      when: this.when(last.attemptedAt),
    });
  }

  protected when(instant: string): string {
    const date = new Date(instant);
    return `${localDateKey(date)} ${localTime(instant)}`;
  }

  /** Opens the reminder panel: the WhatsApp text is fetched now, so the send click can open WhatsApp at once. */
  protected openReminder(appointment: Appointment): void {
    this.cancelling.set(null);
    this.reminding.set(appointment);
    this.whatsApp.set(null);
    this.whatsAppError.set(null);
    this.reminderLog.set([]);
    this.appointmentService.prepareWhatsApp(appointment.id).subscribe({
      next: (wa) => this.whatsApp.set(wa),
      error: (error: { message?: string }) => this.whatsAppError.set(error?.message || this.translate.instant('emr.s.actionFailed')),
    });
    this.loadReminderLog(appointment.id);
  }

  protected closeReminder(): void {
    this.reminding.set(null);
  }

  /**
   * WhatsApp click-to-chat: the desk's own WhatsApp opens with the text ready, and the reminder is logged.
   * The window is opened inside the click so no popup blocker stands in the way.
   */
  protected sendWhatsApp(appointment: Appointment): void {
    const wa = this.whatsApp();
    if (!wa) {
      return;
    }
    window.open(wa.url, '_blank', 'noopener');
    this.appointmentService.recordWhatsApp(appointment.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.whatsAppReminderLogged'));
        this.loadReminderLog(appointment.id);
        this.refreshQuietly();
      },
      error: (error: { message?: string }) => this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed')),
    });
  }

  protected sendReminder(appointment: Appointment): void {
    this.busy.set(true);
    this.appointmentService.sendReminder(appointment.id).subscribe({
      next: (results) => {
        this.busy.set(false);
        const sent = results.filter((r) => r.status === 'Sent').length;
        if (sent > 0) {
          this.toastService.success(this.translate.instant('emr.s.reminderSentCount', { count: sent }));
        } else {
          this.toastService.error(this.translate.instant('emr.s.reminderNotDelivered'));
        }
        this.loadReminderLog(appointment.id);
        this.refreshQuietly();
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }

  private loadReminderLog(id: string): void {
    this.appointmentService.reminders(id).subscribe({
      next: (log) => this.reminderLog.set(log),
      error: () => this.reminderLog.set([]),
    });
  }

  /** Re-reads the day without the loading state or closing the open panel, so the bell updates in place. */
  private refreshQuietly(): void {
    this.appointmentService
      .list({ from: this.date(), to: this.date(), providerId: this.provider()?.id ?? null, departmentItemId: this.department()?.id ?? null })
      .subscribe({ next: (appointments) => this.appointments.set(appointments), error: () => undefined });
  }

  /** The visit is opened on New Visit with this patient chosen; finishing it closes the appointment. */
  protected startVisit(appointment: Appointment): void {
    this.router.navigate(['/new-visit'], {
      queryParams: {
        patientId: appointment.patientId,
        appointmentId: appointment.id,
        departmentItemId: appointment.departmentItemId,
        providerId: appointment.providerId,
      },
    });
  }

  private act<T>(request: Observable<T>, success: (value: T) => string): void {
    this.busy.set(true);
    request.subscribe({
      next: (value) => {
        this.busy.set(false);
        this.toastService.success(success(value));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }
}
