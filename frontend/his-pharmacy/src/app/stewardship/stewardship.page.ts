import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  AntimicrobialPolicy,
  AntimicrobialRestrictionLevel,
  AntimicrobialStopReason,
  StewardshipAgentUse,
  StewardshipDashboard,
  StewardshipWorklistRow,
  flagTone,
  primaryFlag,
} from './stewardship.models';
import { StewardshipService } from './stewardship.service';

/**
 * The stewardship round (spec §23; HIS-089).
 *
 * A round is not a report: it is a list of patients and, for each, the one question worth asking
 * today. The flag column says that one question — an agent nobody approved, a course past its plan,
 * a culture back that nobody has narrowed against, a drip that could be a tablet — and the row
 * carries the rest for whoever wants it. Flagging all four at once would make the list a wall of
 * warnings, which is how a stewardship worklist stops being read.
 */
@Component({
  selector: 'his-pharmacy-stewardship-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DatePipe,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TabsModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="stewardship">
        <header class="stewardship__header">
          <div>
            <h1>{{ 'stewardship.title' | translate }}</h1>
            <p class="stewardship__subtitle">{{ 'stewardship.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-tabs value="worklist">
          <p-tablist>
            <p-tab value="worklist">{{ 'stewardship.worklistTab' | translate }}</p-tab>
            <p-tab value="dashboard">{{ 'stewardship.dashboardTab' | translate }}</p-tab>
            <p-tab value="policy">{{ 'stewardship.policyTab' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="worklist">
              <gl-data-table
                [items]="rows()"
                [columns]="worklistColumns()"
                [loading]="loading()"
                [lazy]="false"
                [rowKey]="'courseId'"
                [rowActions]="worklistActions()"
              >
                <ng-template glCell="patient" let-row>
                  {{ row.patientName }}
                  @if (row.mrn) {
                    <span class="stewardship__meta">{{ row.mrn }}</span>
                  }
                </ng-template>
                <ng-template glCell="agent" let-row>
                  {{ row.medicationDisplay }}
                  <span class="stewardship__meta">
                    {{ 'stewardship.levels.' + row.antimicrobialLevel | translate }} · {{ row.route }}
                  </span>
                </ng-template>
                <ng-template glCell="reviewDue" let-row>
                  {{ row.reviewDueDate | date: 'yyyy-MM-dd' }}
                  @if (row.reviewDue) {
                    <p-tag severity="warn" [value]="'stewardship.due' | translate" />
                  }
                </ng-template>
                <ng-template glCell="flag" let-row>
                  @if (flagOf(row); as flag) {
                    <p-tag [severity]="toneOf(flag)" [value]="'stewardship.flags.' + flag | translate" />
                  } @else {
                    —
                  }
                </ng-template>
              </gl-data-table>

              <div class="stewardship__stop">
                <label for="stop-reason">{{ 'stewardship.stopReason' | translate }}</label>
                <p-select
                  inputId="stop-reason"
                  [options]="stopReasons"
                  [(ngModel)]="stopReason"
                  optionLabel="label"
                  optionValue="value"
                />
              </div>
            </p-tabpanel>

            <p-tabpanel value="dashboard">
              @if (dashboard(); as board) {
                <div class="stewardship__cards">
                  <div class="stewardship__card">
                    <span class="stewardship__label">{{ 'stewardship.dotPerThousand' | translate }}</span>
                    <strong>{{ board.daysOfTherapyPerThousandPatientDays }}</strong>
                    <span class="stewardship__meta">
                      {{ 'stewardship.dotBasis' | translate: { dot: board.totalDaysOfTherapy, days: board.patientDays } }}
                    </span>
                  </div>
                  <div class="stewardship__card">
                    <span class="stewardship__label">{{ 'stewardship.restrictedShare' | translate }}</span>
                    <strong>{{ board.restrictedSharePercent }}%</strong>
                    <span class="stewardship__meta">
                      {{ 'stewardship.restrictedBasis' | translate: { restricted: board.restrictedCourseCount, total: board.courseCount } }}
                    </span>
                  </div>
                  <div class="stewardship__card">
                    <span class="stewardship__label">{{ 'stewardship.turnaround' | translate }}</span>
                    <strong>
                      @if (board.medianAuthorizationHours !== null) {
                        {{ board.medianAuthorizationHours }} h
                      } @else {
                        —
                      }
                    </strong>
                    <span class="stewardship__meta">
                      {{ 'stewardship.turnaroundBasis' | translate: { count: board.authorizationCount } }}
                    </span>
                  </div>
                  <div class="stewardship__card">
                    <span class="stewardship__label">{{ 'stewardship.acceptance' | translate }}</span>
                    <strong>
                      @if (board.interventionAcceptancePercent !== null) {
                        {{ board.interventionAcceptancePercent }}%
                      } @else {
                        —
                      }
                    </strong>
                    <span class="stewardship__meta">
                      {{ 'stewardship.acceptanceBasis' | translate: { accepted: board.acceptedInterventionCount, total: board.stewardshipInterventionCount } }}
                    </span>
                  </div>
                </div>

                <gl-data-table [items]="board.byAgent" [columns]="byAgentColumns()" [lazy]="false" [rowKey]="'medicationDisplay'">
                  <ng-template glCell="level" let-agent>
                    {{ 'stewardship.levels.' + agent.antimicrobialLevel | translate }}
                  </ng-template>
                </gl-data-table>
              } @else {
                <p class="stewardship__meta">{{ 'stewardship.noDashboard' | translate }}</p>
              }
            </p-tabpanel>

            <p-tabpanel value="policy">
              @if (policy(); as current) {
                <p-message severity="info" [closable]="false">{{ 'stewardship.policyNotice' | translate }}</p-message>

                <div class="stewardship__policy">
                  <label for="threshold">{{ 'stewardship.threshold' | translate }}</label>
                  <p-select
                    inputId="threshold"
                    [options]="thresholds"
                    [ngModel]="current.authorizationThreshold"
                    (ngModelChange)="savePolicy(current, { threshold: $event })"
                    [disabled]="!canGovern()"
                    optionLabel="label"
                    optionValue="value"
                  />

                  <label for="review-interval">{{ 'stewardship.reviewInterval' | translate }}</label>
                  <p-inputnumber
                    inputId="review-interval"
                    [ngModel]="current.reviewIntervalDays"
                    (ngModelChange)="savePolicy(current, { review: $event })"
                    [min]="1"
                    [max]="30"
                    [disabled]="!canGovern()"
                  />

                  <label for="max-duration">{{ 'stewardship.maxDuration' | translate }}</label>
                  <p-inputnumber
                    inputId="max-duration"
                    [ngModel]="current.maxDurationDays"
                    (ngModelChange)="savePolicy(current, { maxDuration: $event })"
                    [min]="1"
                    [max]="365"
                    [disabled]="!canGovern()"
                  />

                  <label for="require-indication">{{ 'stewardship.requireIndication' | translate }}</label>
                  <p-checkbox
                    inputId="require-indication"
                    [binary]="true"
                    [ngModel]="current.requireIndication"
                    (ngModelChange)="savePolicy(current, { requireIndication: $event })"
                    [disabled]="!canGovern()"
                  />

                  <span class="stewardship__meta">{{ 'highAlert.source' | translate }}: {{ current.scopeSource }}</span>
                </div>
              }
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './stewardship.page.scss',
})
export class StewardshipPage {
  private readonly stewardship = inject(StewardshipService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);

  protected readonly rows = signal<StewardshipWorklistRow[]>([]);
  protected readonly dashboard = signal<StewardshipDashboard | null>(null);
  protected readonly policy = signal<AntimicrobialPolicy | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected stopReason: AntimicrobialStopReason = 'CourseCompleted';

  protected readonly canRecord = computed(() => this.permissions.hasPermission('pharmacy:stewardship:record'));
  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:stewardship:govern'));

  protected readonly flagOf = primaryFlag;
  protected readonly toneOf = flagTone;

  protected readonly stopReasons: { label: string; value: AntimicrobialStopReason }[] = [
    { label: 'Course completed', value: 'CourseCompleted' },
    { label: 'De-escalated', value: 'DeEscalated' },
    { label: 'Escalated', value: 'Escalated' },
    { label: 'Switched to oral', value: 'SwitchedToOral' },
    { label: 'Infection excluded', value: 'InfectionExcluded' },
    { label: 'Adverse reaction', value: 'AdverseReaction' },
    { label: 'No longer applicable', value: 'NoLongerApplicable' },
  ];

  protected readonly thresholds: { label: string; value: AntimicrobialRestrictionLevel }[] = [
    { label: 'Monitored and above', value: 'Monitored' },
    { label: 'Restricted and above', value: 'Restricted' },
    { label: 'Approval-required only', value: 'ApprovalRequired' },
  ];

  protected readonly worklistColumns = computed<DataTableColumn<StewardshipWorklistRow>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'patient', header: this.translate.instant('stewardship.patient'), alwaysVisible: true },
      { key: 'wardName', header: this.translate.instant('stewardship.ward'), cell: (row) => row.wardName || '—' },
      { key: 'agent', header: this.translate.instant('stewardship.agent') },
      { key: 'daysOfTherapy', header: this.translate.instant('stewardship.dot'), cell: (row) => String(row.daysOfTherapy) },
      { key: 'reviewDue', header: this.translate.instant('stewardship.reviewDue') },
      {
        key: 'indicationName',
        header: this.translate.instant('stewardship.indication'),
        cell: (row) => row.indicationName || this.translate.instant('stewardship.noIndication'),
      },
      { key: 'flag', header: this.translate.instant('stewardship.flag') },
    ];
  });

  protected readonly worklistActions = computed<DataTableRowAction<StewardshipWorklistRow>[]>(() => [
    {
      icon: 'pi pi-external-link',
      label: this.translate.instant('stewardship.openOrder'),
      onClick: (row) => void this.router.navigate(['/queue', row.pharmacyOrderId]),
    },
    {
      icon: 'pi pi-stop-circle',
      label: this.translate.instant('stewardship.stop'),
      disabled: () => !this.canRecord(),
      onClick: (row) => this.stop(row),
    },
  ]);

  protected readonly byAgentColumns = computed<DataTableColumn<StewardshipAgentUse>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medicationDisplay', header: this.translate.instant('stewardship.agent'), alwaysVisible: true },
      { key: 'level', header: this.translate.instant('stewardship.level') },
      { key: 'daysOfTherapy', header: this.translate.instant('stewardship.dot'), cell: (row) => String(row.daysOfTherapy) },
      { key: 'perThousandPatientDays', header: this.translate.instant('stewardship.dotPerThousand'), cell: (row) => String(row.perThousandPatientDays) },
    ];
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.stewardship.worklist().subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('stewardship.loadError'));
        this.loading.set(false);
      },
    });

    this.stewardship.dashboard().subscribe({
      next: (board) => this.dashboard.set(board),
      error: () => this.dashboard.set(null),
    });

    this.stewardship.policy().subscribe({
      next: (policy) => this.policy.set(policy),
      error: () => this.policy.set(null),
    });
  }

  protected stop(row: StewardshipWorklistRow): void {
    this.stewardship.stopCourse(row.courseId, this.stopReason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('stewardship.stopped'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('stewardship.stopError')),
    });
  }

  protected savePolicy(
    current: AntimicrobialPolicy,
    change: {
      threshold?: AntimicrobialRestrictionLevel;
      review?: number;
      maxDuration?: number;
      requireIndication?: boolean;
    },
  ): void {
    this.stewardship
      .savePolicy({
        facilityId: current.facilityId,
        authorizationThreshold: change.threshold ?? current.authorizationThreshold,
        reviewIntervalDays: change.review ?? current.reviewIntervalDays,
        maxDurationDays: change.maxDuration ?? current.maxDurationDays,
        requireIndication: change.requireIndication ?? current.requireIndication,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('stewardship.policySaved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('stewardship.policySaveError'));
          this.load();
        },
      });
  }
}
