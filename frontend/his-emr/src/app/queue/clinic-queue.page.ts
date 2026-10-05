import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { SelectModule } from 'primeng/select';
import { Observable, interval } from 'rxjs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { PatientService } from '../patients/patient.service';
import { PatientSearchResult } from '../patients/patient.models';
import { localTime } from '../appointments/appointment.models';
import { QueueService } from './queue.service';
import {
  ClinicQueue,
  QUEUE_PRIORITIES,
  QueueAction,
  QueueEntry,
  QueuePriority,
  queuePriorityKey,
  queueStatusKey,
} from './queue.models';

interface PatientOption extends PatientSearchResult {
  fullName: string;
}

/** How often the queue re-reads itself: the waiting room changes by the minute. */
const REFRESH_MS = 15_000;
const ROOM_STORAGE_KEY = 'emr.queue.room';

/**
 * The clinics' waiting queue for today: who is with each doctor, who has been called, who is waiting
 * and in what order, and how long they have waited. Front desk adds walk-ins and fixes priorities;
 * the doctor (or nurse) calls the next patient into a room, which the waiting-room screen announces.
 */
@Component({
  selector: 'his-emr-clinic-queue-page',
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
  styleUrl: './clinic-queue.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="q">
        <gl-page-header icon="pi-users" [title]="'emr.nav.waitingQueue' | translate" [subtitle]="'emr.s.waitingQueueSubtitle' | translate">
          <div gl-page-header-actions class="q__header-actions">
            <a class="q__screen-link" routerLink="/queue-display" [queryParams]="displayParams()" target="_blank" rel="noopener">
              <i class="pi pi-desktop" aria-hidden="true"></i>{{ 'emr.s.waitingRoomScreen' | translate }}
            </a>
            @if (canWrite() && !walkInOpen()) {
              <gl-button (pressed)="openWalkIn()">{{ 'emr.s.addWalkIn' | translate }}</gl-button>
            }
          </div>
        </gl-page-header>

        <!-- Walk-in -->
        @if (walkInOpen()) {
          <section class="q__walkin pf-card" [attr.aria-label]="'emr.s.addWalkIn' | translate">
            <h2 class="q__title">{{ 'emr.s.addWalkIn' | translate }}</h2>
            <div class="q__grid">
              <div class="q__field q__field--wide">
                <span class="q__label">{{ 'emr.s.patient' | translate }} <span class="q__required">*</span></span>
                @if (walkInPatient(); as p) {
                  <div class="q__chosen">
                    <strong>{{ p.fullName }}</strong>
                    <span class="q__muted">{{ 'emr.s.mrnValue' | translate: { mrn: p.mrn } }}</span>
                    <button type="button" class="q__link" (click)="walkInPatient.set(null)">{{ 'emr.s.change' | translate }}</button>
                  </div>
                } @else {
                  <p-autocomplete
                    inputId="q-walkin-patient"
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
                      <div class="q__option">
                        <span>{{ option.fullName }}</span>
                        <span class="q__muted">{{ 'emr.s.mrnValue' | translate: { mrn: option.mrn } }} · {{ option.dateOfBirth }}</span>
                      </div>
                    </ng-template>
                  </p-autocomplete>
                }
              </div>
              <his-emr-clinical-lookup
                [source]="providerSource"
                [label]="'emr.s.doctor' | translate"
                [required]="true"
                [item]="walkInDoctor()"
                (itemChange)="walkInDoctor.set($event)"
              />
              <his-emr-clinical-lookup
                [source]="departmentSource"
                [label]="'emr.s.department' | translate"
                [required]="true"
                [item]="walkInDepartment()"
                (itemChange)="walkInDepartment.set($event)"
              />
              <label class="q__field" for="q-walkin-priority">
                <span class="q__label">{{ 'emr.s.queuePriority' | translate }}</span>
                <p-select
                  inputId="q-walkin-priority"
                  [options]="priorityOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="walkInPriority()"
                  (ngModelChange)="walkInPriority.set($event)"
                  appendTo="body"
                  fluid
                />
              </label>
            </div>
            <div class="q__actions">
              <gl-button variant="secondary" (pressed)="walkInOpen.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [disabled]="!walkInReady() || busy()" (pressed)="addWalkIn()">{{ 'emr.s.issueTicket' | translate }}</gl-button>
            </div>
          </section>
        }

        <!-- Filters + call next -->
        <section class="q__toolbar pf-card">
          <his-emr-clinical-lookup
            class="q__filter"
            [source]="departmentSource"
            [label]="'emr.s.department' | translate"
            [placeholder]="'emr.s.allDepartments' | translate"
            [item]="department()"
            (itemChange)="department.set($event); load()"
          />
          <his-emr-clinical-lookup
            class="q__filter"
            [source]="providerSource"
            [label]="'emr.s.doctor' | translate"
            [placeholder]="'emr.s.allDoctors' | translate"
            [item]="doctor()"
            (itemChange)="doctor.set($event); load()"
          />
          @if (canWrite()) {
            <his-emr-clinical-lookup
              class="q__filter"
              [source]="roomSource"
              [label]="'emr.s.myRoom' | translate"
              [item]="room()"
              (itemChange)="setRoom($event)"
            />
            <div class="q__call">
              @if (doctor(); as doc) {
                <button type="button" class="q-btn q-btn--call" [disabled]="busy() || waitingFor(doc.id) === 0" (click)="callNext()">
                  <i class="pi pi-megaphone" aria-hidden="true"></i>
                  {{ (inConsultationFor(doc.id) ? 'emr.s.finishAndCallNext' : 'emr.s.callNext') | translate }}
                </button>
              } @else {
                <span class="q__muted">{{ 'emr.s.chooseDoctorToCall' | translate }}</span>
              }
            </div>
          }
        </section>

        <!-- Doctors at a glance -->
        @if (doctorCards().length) {
          <div class="q__doctors">
            @for (d of doctorCards(); track d.providerId) {
              <button type="button" class="q-doc" [class.q-doc--on]="doctor()?.id === d.providerId" (click)="focusDoctor(d.providerId, d.providerName)">
                <span class="q-doc__name"><i class="pi pi-user" aria-hidden="true"></i>{{ d.providerName }}</span>
                <span class="q-doc__serving">
                  <span class="q__muted">{{ 'emr.s.nowServing' | translate }}</span>
                  <strong>{{ d.nowServingTicket ?? '—' }}</strong>
                  @if (d.nowServingRoom) {
                    <span class="q__muted">{{ d.nowServingRoom }}</span>
                  }
                </span>
                <span class="q-doc__stats">
                  <span><strong>{{ d.waiting }}</strong> {{ 'emr.s.waitingCount' | translate }}</span>
                  <span><strong>{{ d.seen }}</strong> {{ 'emr.s.seenCount' | translate }}</span>
                  @if (d.averageWaitMinutes !== null) {
                    <span>{{ 'emr.s.avgWait' | translate: { minutes: d.averageWaitMinutes } }}</span>
                  }
                </span>
              </button>
            }
          </div>
        }

        <!-- The queue -->
        <section class="q__list pf-card">
          @if (loading()) {
            <p class="q__empty">{{ 'emr.s.loading' | translate }}</p>
          } @else if (entries().length === 0) {
            <div class="q__empty">
              <i class="pi pi-inbox" aria-hidden="true"></i>
              <p>{{ 'emr.s.queueEmpty' | translate }}</p>
            </div>
          } @else {
            <ul class="q__rows" role="list">
              @for (e of entries(); track e.id) {
                <li class="q-row" [class]="'q-row q-row--' + e.status">
                  <div class="q-row__ticket" [class]="'q-row__ticket q-row__ticket--' + e.priority">
                    <span class="q-row__ticket-num">{{ e.ticketNumber }}</span>
                    @if (e.position) {
                      <span class="q-row__pos">{{ 'emr.s.positionN' | translate: { n: e.position } }}</span>
                    }
                  </div>

                  <div class="q-row__who">
                    <a class="q-row__name" [routerLink]="['/patients', e.patientId]">{{ e.patientName }}</a>
                    <span class="q-row__meta">
                      <span class="q-row__mrn">{{ e.patientMrn }}</span>
                      @if (e.source === 'Appointment' && e.appointmentStartAt) {
                        <span><i class="pi pi-calendar" aria-hidden="true"></i> {{ 'emr.s.appointmentAt' | translate: { time: time(e.appointmentStartAt) } }}</span>
                      } @else {
                        <span><i class="pi pi-sign-in" aria-hidden="true"></i> {{ 'emr.s.walkIn' | translate }}</span>
                      }
                    </span>
                  </div>

                  <div class="q-row__clinic">
                    <span class="q-row__doctor">{{ e.providerName }}</span>
                    <span class="q-row__meta">{{ e.department }}@if (e.room) { · {{ e.room }} }</span>
                  </div>

                  <div class="q-row__state">
                    <span class="q-status" [class]="'q-status q-status--' + e.status">{{ statusKey(e.status) | translate }}</span>
                    @if (e.priority !== 'Normal') {
                      <span class="q-prio" [class]="'q-prio q-prio--' + e.priority">{{ priorityKey(e.priority) | translate }}</span>
                    }
                    <span class="q-row__wait" [class.q-row__wait--long]="e.status === 'Waiting' && e.waitingMinutes >= 30">
                      <i class="pi pi-clock" aria-hidden="true"></i>{{ 'emr.s.minutesShort' | translate: { count: e.waitingMinutes } }}
                    </span>
                  </div>

                  @if (canWrite()) {
                    <div class="q-row__actions">
                      @switch (e.status) {
                        @case ('Waiting') {
                          <button type="button" class="q-btn q-btn--primary" [disabled]="busy()" (click)="act(e, 'Call')">
                            <i class="pi pi-megaphone" aria-hidden="true"></i>{{ 'emr.s.call' | translate }}
                          </button>
                          <p-select
                            class="q-row__prio-select"
                            [options]="priorityOptions()"
                            optionLabel="label"
                            optionValue="value"
                            [ngModel]="e.priority"
                            (ngModelChange)="setPriority(e, $event)"
                            [ariaLabel]="'emr.s.queuePriority' | translate"
                            appendTo="body"
                          />
                        }
                        @case ('Called') {
                          <button type="button" class="q-btn q-btn--primary" (click)="startVisit(e)">
                            <i class="pi pi-play" aria-hidden="true"></i>{{ 'emr.s.startVisit' | translate }}
                          </button>
                          <button type="button" class="q-btn" [disabled]="busy()" (click)="act(e, 'Call')">
                            <i class="pi pi-replay" aria-hidden="true"></i>{{ 'emr.s.recall' | translate }}
                          </button>
                          <button type="button" class="q-btn" [disabled]="busy()" (click)="act(e, 'Skip')">
                            <i class="pi pi-forward" aria-hidden="true"></i>{{ 'emr.s.skip' | translate }}
                          </button>
                        }
                        @case ('InConsultation') {
                          @if (!e.encounterId) {
                            <button type="button" class="q-btn" (click)="startVisit(e)">
                              <i class="pi pi-file-edit" aria-hidden="true"></i>{{ 'emr.s.openVisit' | translate }}
                            </button>
                          } @else {
                            <a class="q-btn" [routerLink]="['/patients', e.patientId]" [queryParams]="{ tab: 'encounters' }">
                              <i class="pi pi-file" aria-hidden="true"></i>{{ 'emr.s.openChart' | translate }}
                            </a>
                          }
                          <button type="button" class="q-btn q-btn--primary" [disabled]="busy()" (click)="act(e, 'Complete')">
                            <i class="pi pi-check" aria-hidden="true"></i>{{ 'emr.s.finish' | translate }}
                          </button>
                        }
                        @case ('Skipped') {
                          <button type="button" class="q-btn q-btn--primary" [disabled]="busy()" (click)="act(e, 'Requeue')">
                            <i class="pi pi-undo" aria-hidden="true"></i>{{ 'emr.s.backToQueue' | translate }}
                          </button>
                        }
                      }
                      @if (e.status === 'Waiting' || e.status === 'Called' || e.status === 'Skipped') {
                        <button
                          type="button"
                          class="q-btn q-btn--icon"
                          [attr.aria-label]="'emr.s.leftWithoutBeingSeen' | translate"
                          [attr.title]="'emr.s.leftWithoutBeingSeen' | translate"
                          [disabled]="busy()"
                          (click)="act(e, 'Leave')"
                        >
                          <i class="pi pi-sign-out" aria-hidden="true"></i>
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
export class ClinicQueuePage {
  private readonly queueService = inject(QueueService);
  private readonly patientService = inject(PatientService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly statusKey = queueStatusKey;
  protected readonly priorityKey = queuePriorityKey;
  protected readonly time = localTime;

  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };
  protected readonly providerSource: ClinicalLookupSource = { kind: 'users' };
  protected readonly roomSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'clinic-room' };

  protected readonly queue = signal<ClinicQueue | null>(null);
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly doctor = signal<ClinicalLookupItem | null>(null);
  protected readonly room = signal<ClinicalLookupItem | null>(readRoom());

  protected readonly walkInOpen = signal(false);
  protected readonly walkInPatient = signal<PatientOption | null>(null);
  protected readonly walkInDoctor = signal<ClinicalLookupItem | null>(null);
  protected readonly walkInDepartment = signal<ClinicalLookupItem | null>(null);
  protected readonly walkInPriority = signal<QueuePriority>('Normal');
  protected readonly patientSuggestions = signal<PatientOption[]>([]);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:queue:write'));
  protected readonly entries = computed(() => this.queue()?.entries ?? []);
  protected readonly doctorCards = computed(() => this.queue()?.doctors ?? []);
  protected readonly walkInReady = computed(() => !!this.walkInPatient() && !!this.walkInDoctor() && !!this.walkInDepartment());
  protected readonly displayParams = computed(() => (this.department() ? { department: this.department()?.id } : {}));

  protected readonly priorityOptions = computed(() => {
    this.translate.currentLang();
    return QUEUE_PRIORITIES.map((value) => ({ value, label: this.translate.instant(queuePriorityKey(value)) }));
  });

  constructor() {
    this.load();
    interval(REFRESH_MS)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.load(true));
  }

  protected waitingFor(providerId: string): number {
    return this.entries().filter((e) => e.providerId === providerId && e.status === 'Waiting').length;
  }

  protected inConsultationFor(providerId: string): boolean {
    return this.entries().some((e) => e.providerId === providerId && e.status === 'InConsultation');
  }

  protected focusDoctor(id: string, name: string): void {
    this.doctor.set(this.doctor()?.id === id ? null : { id, code: '', nameEn: name, nameAr: null, detail: null });
    this.load();
  }

  protected setRoom(room: ClinicalLookupItem | null): void {
    this.room.set(room);
    try {
      if (room) {
        localStorage.setItem(ROOM_STORAGE_KEY, JSON.stringify(room));
      } else {
        localStorage.removeItem(ROOM_STORAGE_KEY);
      }
    } catch {
      // A blocked storage only means the room is chosen again next time.
    }
  }

  protected load(quiet = false): void {
    if (!quiet) {
      this.loading.set(true);
    }
    this.queueService
      .get({ departmentItemId: this.department()?.id ?? null, providerId: this.doctor()?.id ?? null })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (queue) => {
          this.queue.set(queue);
          this.loading.set(false);
        },
        error: () => {
          this.loading.set(false);
          if (!quiet) {
            this.toastService.error(this.translate.instant('emr.s.queueLoadFailed'));
          }
        },
      });
  }

  protected callNext(): void {
    const doctor = this.doctor();
    if (!doctor) {
      return;
    }
    this.run(this.queueService.callNext(doctor.id, this.room()?.id ?? null, this.inConsultationFor(doctor.id)), (called) =>
      this.translate.instant('emr.s.ticketCalled', { ticket: called.ticketNumber, patient: called.patientName }),
    );
  }

  protected act(entry: QueueEntry, action: QueueAction): void {
    const body = action === 'Call' ? { roomItemId: this.room()?.id ?? entry.roomItemId } : {};
    this.run(this.queueService.act(entry.id, action, body), () =>
      this.translate.instant(`emr.s.queueDone${action}`, { ticket: entry.ticketNumber }),
    );
  }

  protected setPriority(entry: QueueEntry, priority: QueuePriority): void {
    if (priority !== entry.priority) {
      this.run(this.queueService.act(entry.id, 'SetPriority', { priority }), () =>
        this.translate.instant('emr.s.queueDoneSetPriority', { ticket: entry.ticketNumber }),
      );
    }
  }

  /** The visit is opened on New Visit; opening it puts the patient "with the doctor" in the queue. */
  protected startVisit(entry: QueueEntry): void {
    this.router.navigate(['/new-visit'], {
      queryParams: {
        patientId: entry.patientId,
        departmentItemId: entry.departmentItemId,
        providerId: entry.providerId,
        appointmentId: entry.appointmentId ?? undefined,
        queueEntryId: entry.id,
      },
    });
  }

  protected openWalkIn(): void {
    this.walkInPatient.set(null);
    this.walkInDoctor.set(this.doctor());
    this.walkInDepartment.set(this.department());
    this.walkInPriority.set('Normal');
    this.walkInOpen.set(true);
  }

  protected searchPatients(event: AutoCompleteCompleteEvent): void {
    const term = event.query.trim();
    if (term.length < 2) {
      this.patientSuggestions.set([]);
      return;
    }
    this.patientService.search(term, null, 10).subscribe({
      next: (page) => this.patientSuggestions.set(page.items.map((p) => ({ ...p, fullName: `${p.firstName} ${p.lastName}`.trim() }))),
      error: () => this.patientSuggestions.set([]),
    });
  }

  protected pickPatient(value: PatientOption | string | null): void {
    if (value && typeof value !== 'string') {
      this.walkInPatient.set(value);
    }
  }

  protected addWalkIn(): void {
    const patient = this.walkInPatient();
    const doctor = this.walkInDoctor();
    const department = this.walkInDepartment();
    if (!patient || !doctor || !department) {
      return;
    }
    this.run(
      this.queueService.addWalkIn({ patientId: patient.id, providerId: doctor.id, departmentItemId: department.id, priority: this.walkInPriority() }),
      (ticket) => {
        this.walkInOpen.set(false);
        return this.translate.instant('emr.s.walkInTicket', { ticket: ticket.ticketNumber, patient: patient.fullName });
      },
    );
  }

  private run<T>(request: Observable<T>, success: (value: T) => string): void {
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (value) => {
        this.busy.set(false);
        this.toastService.success(success(value));
        this.load(true);
      },
      error: (error: { message?: string }) => {
        this.busy.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
        this.load(true);
      },
    });
  }
}

function readRoom(): ClinicalLookupItem | null {
  try {
    const raw = localStorage.getItem(ROOM_STORAGE_KEY);
    return raw ? (JSON.parse(raw) as ClinicalLookupItem) : null;
  } catch {
    return null;
  }
}
