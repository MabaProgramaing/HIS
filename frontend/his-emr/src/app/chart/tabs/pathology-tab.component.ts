import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import type { FieldDefinition, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { PathologyReport, PathologyReportSummary } from '../../pathology-reports/pathology-report.models';
import { PathologyReportService } from '../../pathology-reports/pathology-report.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrWhenPipe } from '../../shared/local-time';

@Component({
  selector: 'his-emr-pathology-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, TranslatePipe, DynamicFormComponent, ButtonComponent, TableModule, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="pathology-tab">
      <his-emr-section [heading]="'emr.s.pathologyReports' | translate" [count]="loading() ? null : reports().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordReport' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="pathology-tab__inline-form" (ngSubmit)="record()">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
          <gl-button [loading]="recording()" [disabled]="!formState.valid()" (pressed)="record()">{{ 'emr.s.recordReport2' | translate }}</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="pathology-tab__meta">{{ 'emr.s.loadingPathologyReports' | translate }}</p>
        } @else if (reports().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noPathologyReportsOnThisChart' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordReport' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="reports()" styleClass="gl-dense" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.reported' | translate }}</th>
                <th>{{ 'emr.s.specimen' | translate }}</th>
                <th>{{ 'emr.s.diagnosis' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="pathology-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-report>
              <tr [class.gl-row--warning]="report.status === 'Preliminary'">
                <td>{{ report.createdAt | emrWhen: 'date' }}</td>
                <td class="pathology-tab__name">{{ report.specimenDescription }}</td>
                <td>{{ report.diagnosis ?? ('emr.s.notYetReported' | translate) }}</td>
                <td><his-emr-status-badge [value]="report.status" /></td>
                <td class="pathology-tab__actions-col">
                  <gl-button variant="secondary" (pressed)="viewReport(report.id)">{{ 'emr.s.openReport' | translate }}</gl-button>
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (selectedReport(); as report) {
        <his-emr-section [heading]="report.specimenDescription" [subtitle]="report.status">
          <gl-button section-actions variant="secondary" (pressed)="selectedReport.set(null)">{{ 'emr.s.close' | translate }}</gl-button>

          @if (report.grossDescription) {
            <p><strong>{{ 'emr.s.gross' | translate }}:</strong> {{ report.grossDescription }}</p>
          }
          @if (report.microscopicDescription) {
            <p><strong>{{ 'emr.s.microscopic' | translate }}:</strong> {{ report.microscopicDescription }}</p>
          }
          @if (report.diagnosis) {
            <p><strong>{{ 'emr.s.diagnosis' | translate }}:</strong> {{ report.diagnosis }}</p>
          }
          @if (report.finalInterpretation) {
            <p><strong>{{ 'emr.s.interpretation' | translate }}:</strong> {{ report.finalInterpretation }}</p>
          }

          @if (report.amendments.length > 0) {
            <h3>{{ 'emr.s.amendments' | translate }}</h3>
            <ul class="pathology-tab__amendments">
              @for (amendment of report.amendments; track amendment.id) {
                <li>{{ amendment.amendedAt | emrWhen: 'date' }}: {{ amendment.amendedText }} <em>— {{ amendment.reason }}</em></li>
              }
            </ul>
          }

          <div class="pathology-tab__actions">
            @if (report.status === 'Preliminary') {
              <gl-button variant="secondary" (pressed)="openFinalizeForm()">{{ 'emr.s.finalize' | translate }}</gl-button>
            }
            @if (report.status === 'Final' || report.status === 'Amended') {
              <gl-button variant="secondary" (pressed)="openAmendForm()">{{ 'emr.s.amend' | translate }}</gl-button>
            }
          </div>

          @if (finalizing()) {
            <form class="pathology-tab__inline-form" (ngSubmit)="submitFinalize(report.id)">
              <pf-dynamic-form [definition]="finalizeFormDefinition()" [form]="finalizeForm" />
              <gl-button [loading]="transitioning()" [disabled]="!finalizeFormState.valid()" (pressed)="submitFinalize(report.id)">{{ 'emr.s.submit' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="finalizing.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }

          @if (amending()) {
            <form class="pathology-tab__inline-form" (ngSubmit)="submitAmend(report.id)">
              <pf-dynamic-form [definition]="amendFormDefinition()" [form]="amendForm" />
              <gl-button [loading]="transitioning()" [disabled]="!amendFormState.valid()" (pressed)="submitAmend(report.id)">{{ 'emr.s.submit' | translate }}</gl-button>
              <gl-button variant="secondary" (pressed)="amending.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
            </form>
          }
        </his-emr-section>
      }
    </div>
  `,
})
export class PathologyTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly reportService = inject(PathologyReportService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);

  protected readonly reports = signal<PathologyReportSummary[]>([]);
  protected readonly selectedReport = signal<PathologyReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:pathology:write'));
  protected readonly recording = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly finalizing = signal(false);
  protected readonly amending = signal(false);

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'specimenDescription', fieldType: 'text', required: true },
    { key: 'grossDescription', fieldType: 'text' },
    { key: 'microscopicDescription', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'pathology-record', fields: PathologyTabComponent.FORM_FIELDS }, {});
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'pathology-record',
      fields: [
        { ...PathologyTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.specimenDescription') },
        { ...PathologyTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.grossDescription') },
        { ...PathologyTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.microscopicDescription') },
      ],
    };
  });

  private static readonly FINALIZE_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'diagnosis', fieldType: 'text', required: true },
    { key: 'finalInterpretation', fieldType: 'text' },
  ];

  protected readonly finalizeForm = buildFormGroup({ id: 'pathology-finalize', fields: PathologyTabComponent.FINALIZE_FORM_FIELDS }, {});
  protected readonly finalizeFormState = trackFormInstanceState(this.finalizeForm);

  protected readonly finalizeFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'pathology-finalize',
      fields: [
        { ...PathologyTabComponent.FINALIZE_FORM_FIELDS[0], label: this.translate.instant('emr.s.diagnosis') },
        { ...PathologyTabComponent.FINALIZE_FORM_FIELDS[1], label: this.translate.instant('emr.s.finalInterpretation') },
      ],
    };
  });

  private static readonly AMEND_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'amendedText', fieldType: 'text', required: true },
    { key: 'reason', fieldType: 'text', required: true },
  ];

  protected readonly amendForm = buildFormGroup({ id: 'pathology-amend', fields: PathologyTabComponent.AMEND_FORM_FIELDS }, {});
  protected readonly amendFormState = trackFormInstanceState(this.amendForm);

  protected readonly amendFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'pathology-amend',
      fields: [
        { ...PathologyTabComponent.AMEND_FORM_FIELDS[0], label: this.translate.instant('emr.s.amendedText') },
        { ...PathologyTabComponent.AMEND_FORM_FIELDS[1], label: this.translate.instant('emr.s.reason') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load();
  }

  protected record(): void {
    if (!this.formState.valid()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.reportService
      .record({
        patientId: this.patientId,
        specimenDescription: value.specimenDescription,
        clinicalOrderId: null,
        collectedAt: null,
        grossDescription: value.grossDescription || null,
        microscopicDescription: value.microscopicDescription || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.pathologyReportRecorded'));
          this.form.reset({ specimenDescription: '', grossDescription: '', microscopicDescription: '' });
          this.recording.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToRecordPathologyReport'));
          this.recording.set(false);
        },
      });
  }

  protected viewReport(id: string): void {
    this.finalizing.set(false);
    this.amending.set(false);

    this.reportService.getById(id).subscribe({
      next: (report) => this.selectedReport.set(report),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToLoadPathologyReport')),
    });
  }

  protected openFinalizeForm(): void {
    this.finalizeForm.reset({ diagnosis: '', finalInterpretation: '' });
    this.finalizing.set(true);
    this.amending.set(false);
  }

  protected submitFinalize(id: string): void {
    if (!this.finalizeFormState.valid()) {
      return;
    }

    const value = this.finalizeForm.getRawValue();
    this.transitioning.set(true);

    this.reportService.finalize(id, value.diagnosis, value.finalInterpretation || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.reportFinalized'));
        this.transitioning.set(false);
        this.finalizing.set(false);
        this.viewReport(id);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToFinalizeReport'));
        this.transitioning.set(false);
      },
    });
  }

  protected openAmendForm(): void {
    this.amendForm.reset({ amendedText: '', reason: '' });
    this.amending.set(true);
    this.finalizing.set(false);
  }

  protected submitAmend(id: string): void {
    if (!this.amendFormState.valid()) {
      return;
    }

    const value = this.amendForm.getRawValue();
    this.transitioning.set(true);

    this.reportService.amend(id, value.amendedText, value.reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.amendmentRecorded'));
        this.transitioning.set(false);
        this.amending.set(false);
        this.viewReport(id);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToRecordAmendment'));
        this.transitioning.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.reportService.listForPatient(this.patientId).subscribe({
      next: (reports) => {
        this.reports.set(reports);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadPathologyReports'));
        this.loading.set(false);
      },
    });
  }
}
