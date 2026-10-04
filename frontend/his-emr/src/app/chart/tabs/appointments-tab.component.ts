import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { AppointmentService } from '../../appointments/appointment.service';
import { Appointment, localDateKey, localTime, statusKey } from '../../appointments/appointment.models';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

/**
 * The patient's clinic bookings, seen from the chart: what is coming up (move or cancel it here) and
 * how earlier ones ended. Check-in and no-show stay on the day board, where the front desk works.
 */
@Component({
  selector: 'his-emr-appointments-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, NgTemplateOutlet, RouterLink, ButtonComponent, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="appt-tab">
      <his-emr-section [heading]="'emr.s.upcomingAppointments' | translate" icon="pi-calendar" [count]="loading() ? null : upcoming().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" routerLink="/appointments/book" [queryParams]="{ patientId: patientId }">
            {{ 'emr.s.bookAppointment' | translate }}
          </gl-button>
        }

        @if (cancelling(); as appointment) {
          <div class="appt-tab__cancel" role="dialog" [attr.aria-label]="'emr.s.cancelAppointment' | translate">
            <p class="appt-tab__cancel-title">
              {{ 'emr.s.cancelAppointmentOn' | translate: { date: appointment.clinicDate, time: time(appointment.startAt) } }}
            </p>
            <his-emr-clinical-lookup
              [source]="cancelReasonSource"
              [label]="'emr.s.cancellationReason' | translate"
              [required]="true"
              [item]="cancelReason()"
              (itemChange)="cancelReason.set($event)"
            />
            <div class="appt-tab__cancel-actions">
              <gl-button variant="secondary" (pressed)="cancelling.set(null)">{{ 'emr.s.keepAppointment' | translate }}</gl-button>
              <gl-button variant="danger" [loading]="busy()" [disabled]="!cancelReason() || busy()" (pressed)="confirmCancel(appointment)">
                {{ 'emr.s.cancelAppointment' | translate }}
              </gl-button>
            </div>
          </div>
        }

        @if (loading()) {
          <p class="appt-tab__meta">{{ 'emr.s.loading' | translate }}</p>
        } @else if (failed()) {
          <his-emr-empty
            [message]="'emr.s.appointmentsLoadFailed' | translate"
            [actionLabel]="'emr.s.tryAgain' | translate"
            (action)="load()"
          />
        } @else if (upcoming().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noUpcomingAppointments' | translate"
            [actionLabel]="canWrite() ? ('emr.s.bookAppointment' | translate) : null"
            (action)="book()"
          />
        } @else {
          <ul class="appt-tab__list" role="list">
            @for (appointment of upcoming(); track appointment.id) {
              <li class="appt-tab__row">
                <ng-container *ngTemplateOutlet="row; context: { $implicit: appointment }" />
                <div class="appt-tab__actions">
                  <a class="appt-tab__link" routerLink="/appointments" [queryParams]="{ date: appointment.clinicDate }">
                    <i class="pi pi-th-large" aria-hidden="true"></i>{{ 'emr.s.openDayBoard' | translate }}
                  </a>
                  @if (canWrite() && appointment.status === 'Booked') {
                    <a class="appt-tab__link" routerLink="/appointments/book" [queryParams]="{ reschedule: appointment.id }">
                      <i class="pi pi-calendar-plus" aria-hidden="true"></i>{{ 'emr.s.move' | translate }}
                    </a>
                  }
                  @if (canWrite()) {
                    <button type="button" class="appt-tab__link appt-tab__link--danger" (click)="startCancel(appointment)">
                      <i class="pi pi-times" aria-hidden="true"></i>{{ 'emr.s.cancel' | translate }}
                    </button>
                  }
                </div>
              </li>
            }
          </ul>
        }
      </his-emr-section>

      @if (!loading() && past().length > 0) {
        <his-emr-section [heading]="'emr.s.pastAppointments' | translate" icon="pi-history" [count]="past().length">
          <ul class="appt-tab__list" role="list">
            @for (appointment of past(); track appointment.id) {
              <li class="appt-tab__row appt-tab__row--past">
                <ng-container *ngTemplateOutlet="row; context: { $implicit: appointment }" />
                <div class="appt-tab__actions">
                  @if (appointment.status === 'Completed' && appointment.encounterId) {
                    <a class="appt-tab__link" [routerLink]="[]" [queryParams]="{ tab: 'encounters' }" queryParamsHandling="merge">
                      <i class="pi pi-file" aria-hidden="true"></i>{{ 'emr.s.viewVisit' | translate }}
                    </a>
                  }
                  @if (appointment.status === 'Booked') {
                    <a class="appt-tab__link" routerLink="/appointments" [queryParams]="{ date: appointment.clinicDate }">
                      <i class="pi pi-th-large" aria-hidden="true"></i>{{ 'emr.s.openDayBoard' | translate }}
                    </a>
                  }
                </div>
              </li>
            }
          </ul>
        </his-emr-section>
      }
    </div>

    <ng-template #row let-appointment>
      <div class="appt-tab__when">
        <strong dir="ltr">{{ appointment.clinicDate }}</strong>
        <span dir="ltr">{{ time(appointment.startAt) }}–{{ time(appointment.endAt) }}</span>
      </div>
      <div class="appt-tab__what">
        <span class="appt-tab__doctor"><i class="pi pi-user" aria-hidden="true"></i>{{ appointment.providerName }}</span>
        <span class="appt-tab__meta">{{ appointment.department }}@if (appointment.reason) { · {{ appointment.reason }} }</span>
        @if (appointment.status === 'Cancelled' && appointment.cancellationReason) {
          <span class="appt-tab__meta">{{ 'emr.s.cancellationReason' | translate }}: {{ appointment.cancellationReason }}</span>
        }
      </div>
      <span class="appt-tab__status" [class]="'appt-tab__status appt-tab__status--' + appointment.status">
        {{ statusKey(appointment.status) | translate }}
        @if (appointment.queueNumber) { · #{{ appointment.queueNumber }} }
      </span>
    </ng-template>
  `,
  styles: `
    .appt-tab { display: grid; gap: 16px; }
    .appt-tab__meta { color: var(--gl-color-text-muted); font-size: 13px; }
    .appt-tab__list { display: grid; gap: 8px; margin: 0; padding: 0; list-style: none; }
    .appt-tab__row {
      display: grid;
      grid-template-columns: 120px minmax(0, 1fr) auto;
      grid-template-areas: 'when what status' 'actions actions actions';
      align-items: center;
      gap: 6px 16px;
      padding: 12px 14px;
      border: 1px solid var(--gl-color-border);
      border-radius: 10px;
      background: var(--gl-color-bg);
    }
    .appt-tab__row--past { background: var(--gl-color-surface-subtle, var(--gl-color-bg)); }
    .appt-tab__when { grid-area: when; display: grid; gap: 2px; font-size: 13px; }
    .appt-tab__when span { color: var(--gl-color-text-muted); }
    .appt-tab__what { grid-area: what; display: grid; gap: 2px; min-width: 0; }
    .appt-tab__doctor { display: inline-flex; align-items: center; gap: 6px; font-weight: 600; }
    .appt-tab__doctor .pi { font-size: 12px; color: var(--gl-color-text-muted); }
    .appt-tab__status {
      grid-area: status;
      justify-self: end;
      padding: 3px 10px;
      border: 1px solid var(--gl-color-neutral-border);
      border-radius: 50px;
      background: var(--gl-color-neutral-bg);
      color: var(--gl-color-neutral-fg);
      font-size: 12px;
      font-weight: 700;
      white-space: nowrap;
    }
    .appt-tab__status--Booked { border-color: var(--gl-color-info-border); background: var(--gl-color-info-bg); color: var(--gl-color-info-fg); }
    .appt-tab__status--CheckedIn { border-color: var(--gl-color-warning-border); background: var(--gl-color-warning-bg); color: var(--gl-color-warning-fg); }
    .appt-tab__status--Completed { border-color: var(--gl-color-success-border); background: var(--gl-color-success-bg); color: var(--gl-color-success-fg); }
    .appt-tab__status--NoShow { border-color: var(--gl-color-danger-border); background: var(--gl-color-danger-bg); color: var(--gl-color-danger-fg); }
    .appt-tab__actions { grid-area: actions; display: flex; flex-wrap: wrap; gap: 6px; }
    .appt-tab__actions:empty { display: none; }
    .appt-tab__link {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      min-height: 32px;
      padding: 0 10px;
      border: 1px solid var(--gl-color-border);
      border-radius: 8px;
      background: var(--gl-color-bg);
      color: var(--gl-color-text);
      font: inherit;
      font-size: 13px;
      font-weight: 600;
      text-decoration: none;
      cursor: pointer;
    }
    .appt-tab__link .pi { font-size: 12px; }
    .appt-tab__link:hover { border-color: var(--gl-color-accent); }
    .appt-tab__link--danger { color: var(--gl-color-danger-fg); }
    .appt-tab__cancel {
      display: grid;
      gap: 10px;
      margin-bottom: 12px;
      padding: 14px;
      border: 1px solid var(--gl-color-danger-border);
      border-radius: 10px;
      background: var(--gl-color-danger-bg);
    }
    .appt-tab__cancel-title { margin: 0; font-weight: 600; }
    .appt-tab__cancel-actions { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 8px; }
    @media (max-width: 640px) {
      .appt-tab__row {
        grid-template-columns: minmax(0, 1fr) auto;
        grid-template-areas: 'when status' 'what what' 'actions actions';
      }
      .appt-tab__link { min-height: 40px; }
    }
  `,
})
export class AppointmentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly appointmentService = inject(AppointmentService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  protected readonly statusKey = statusKey;
  protected readonly time = localTime;

  protected readonly appointments = signal<Appointment[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly cancelling = signal<Appointment | null>(null);
  protected readonly cancelReason = signal<ClinicalLookupItem | null>(null);

  protected readonly cancelReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-appointment-cancellation' };
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:appointments:write'));

  /**
   * Still to happen: booked for today or later, or checked in and waiting. A booking whose day has
   * passed without check-in belongs with the past ones -- it is a no-show waiting to be recorded.
   */
  protected readonly upcoming = computed(() => {
    const today = localDateKey(new Date());
    return this.appointments()
      .filter((a) => a.status === 'CheckedIn' || (a.status === 'Booked' && a.clinicDate >= today))
      .sort((a, b) => a.startAt.localeCompare(b.startAt));
  });

  protected readonly past = computed(() => {
    const upcoming = new Set(this.upcoming().map((a) => a.id));
    return this.appointments().filter((a) => !upcoming.has(a.id));
  });

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.appointmentService.listForPatient(this.patientId).subscribe({
      next: (appointments) => {
        this.appointments.set(appointments);
        this.loading.set(false);
      },
      error: () => {
        this.appointments.set([]);
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected book(): void {
    this.router.navigate(['/appointments/book'], { queryParams: { patientId: this.patientId } });
  }

  protected startCancel(appointment: Appointment): void {
    this.cancelReason.set(null);
    this.cancelling.set(appointment);
  }

  protected confirmCancel(appointment: Appointment): void {
    const reason = this.cancelReason();
    if (!reason || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.appointmentService.cancel(appointment.id, reason.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.cancelling.set(null);
        this.toastService.success(this.translate.instant('emr.s.appointmentCancelled'));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }
}
