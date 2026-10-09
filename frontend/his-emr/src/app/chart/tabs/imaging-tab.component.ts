import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { ButtonComponent, InputComponent, ApiClient, PermissionService, ToastService } from '@greenland/his-shared';
import {
  IMAGING_MODALITY_OPTIONS,
  ImagingModality,
  ImagingStudy,
  ImagingStudyStatus,
  LATERALITY_OPTIONS,
  Laterality,
} from '../../imaging-studies/imaging-study.models';
import { ImagingStudyService } from '../../imaging-studies/imaging-study.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe } from '../../shared/local-time';

/**
 * Screens 20 and 21 -- radiology worklist and report viewer. Studies that have been performed but
 * not yet reported are separated out, because "done" and "read" are different clinical states and
 * only the second one answers the question. Selecting a study opens its report beside the list --
 * indication, findings, impression, radiologist -- with the image link where a PACS reference
 * exists (spec §26).
 */
@Component({
  selector: 'his-emr-imaging-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, 
    ReactiveFormsModule,
    ButtonComponent,
    InputComponent,
    SlicePipe,
    SelectModule,
    TableModule,
    CheckboxModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="imaging-tab">
      @if (awaitingReport().length > 0) {
        <his-emr-section [heading]="'emr.s.performedAwaitingReport' | translate" [count]="awaitingReport().length">
          <p-table [value]="awaitingReport()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.study' | translate }}</th>
                <th>{{ 'emr.s.performed' | translate }}</th>
                <th>{{ 'emr.s.indication' | translate }}</th>
                <th class="imaging-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-study>
              <tr class="gl-row--warning">
                <td class="imaging-tab__name">{{ study.modality | emrEnum }} — {{ study.bodyPart }}</td>
                <td>{{ study.performedAt ? (study.performedAt | emrWhen) : '—' }}</td>
                <td>{{ study.indication }}</td>
                <td class="imaging-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="openReportForm(study)">{{ 'emr.s.recordReport' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.imagingStudies' | translate" [count]="loading() ? null : studies().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.orderStudy2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
          <form class="imaging-tab__inline-form" [formGroup]="form" (ngSubmit)="order()">
            <label class="imaging-tab__field" for="imaging-tab-modality">
              {{ 'emr.s.modality' | translate }}
              <p-select inputId="imaging-tab-modality" formControlName="modality" [options]="modalityOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <his-emr-clinical-lookup
              [source]="studySource()"
              [label]="'emr.s.studyCatalog' | translate"
              [item]="studyItem()"
              (itemChange)="studyItem.set($event)"
            />

            <gl-input [label]="'emr.s.bodyPart' | translate" formControlName="bodyPart" />

            <label class="imaging-tab__field" for="imaging-tab-laterality">
              {{ 'emr.s.laterality' | translate }}
              <p-select inputId="imaging-tab-laterality" formControlName="laterality" [options]="lateralityOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <gl-input [label]="'emr.s.indication' | translate" formControlName="indication" />

            <label class="imaging-tab__field imaging-tab__field--inline" for="imaging-tab-external">
              <p-checkbox inputId="imaging-tab-external" formControlName="isExternal" [binary]="true" />
              {{ 'emr.s.externalStudyPerformedAtAnotherFacility' | translate }}
            </label>

            @if (form.value.isExternal) {
              <gl-input [label]="'emr.s.sourceFacility' | translate" formControlName="sourceFacility" />
              <gl-input [label]="'emr.s.externalImageReferencePacsUrlAccessionNumber' | translate" formControlName="externalImageReference" />
              <gl-input [label]="'emr.s.dicomStudyInstanceUid' | translate" formControlName="studyInstanceUid" />
              <gl-input [label]="'emr.s.dicomSeriesInstanceUid' | translate" formControlName="seriesInstanceUid" />
              <gl-input [label]="'emr.s.dicomSopInstanceUid' | translate" formControlName="sopInstanceUid" />
            }

            <gl-button [loading]="ordering()" [disabled]="form.invalid" (pressed)="order()">{{ 'emr.s.orderStudy' | translate }}</gl-button>
          </form>
        }

        @if (loading() && studies().length === 0) {
          <p class="imaging-tab__meta">{{ 'emr.s.loadingImagingStudies' | translate }}</p>
        } @else if (studies().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noImagingStudiesRecorded' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.orderStudy2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="studies()" styleClass="gl-dense" [rowHover]="true">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.study' | translate }}</th>
                <th>{{ 'emr.s.region' | translate }}</th>
                <th>{{ 'emr.s.ordered' | translate }}</th>
                <th>{{ 'emr.s.performed' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.report' | translate }}</th>
                <th>{{ 'emr.s.source' | translate }}</th>
                <th class="imaging-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-study>
              <tr
                [class.imaging-tab__row--selected]="selectedStudy()?.id === study.id"
                (click)="selectedStudy.set(study)"
              >
                <td class="imaging-tab__name">{{ study.modality | emrEnum }}</td>
                <td>{{ study.bodyPart }}{{ study.laterality !== 'NotApplicable' ? ' (' + study.laterality + ')' : '' }}</td>
                <td>{{ study.requestedAt ? (study.requestedAt | slice: 0 : 10) : '—' }}</td>
                <td>{{ study.performedAt ? (study.performedAt | slice: 0 : 10) : '—' }}</td>
                <td><his-emr-status-badge [value]="study.status" /></td>
                <td>
                  @if (study.report) {
                    <his-emr-status-badge value="Final" />
                  } @else {
                    <span class="imaging-tab__meta">{{ 'emr.s.notReported' | translate }}</span>
                  }
                </td>
                <td>{{ study.isExternal ? study.sourceFacility || ('emr.s.externalSource' | translate) : ('emr.s.inHouse' | translate) }}</td>
                <td class="imaging-tab__actions-col">
                  @if (canWrite()) {
                    @switch (study.status) {
                      @case ('Ordered') {
                        <gl-button variant="secondary" (pressed)="changeStatus(study, 'Scheduled')">{{ 'emr.s.schedule' | translate }}</gl-button>
                      }
                      @case ('Scheduled') {
                        <gl-button variant="secondary" (pressed)="changeStatus(study, 'InProgress')">{{ 'emr.s.start' | translate }}</gl-button>
                      }
                      @case ('InProgress') {
                        <gl-button variant="secondary" (pressed)="changeStatus(study, 'Completed')">{{ 'emr.s.complete' | translate }}</gl-button>
                      }
                    }
                    @if (study.status !== 'Reported' && study.status !== 'Cancelled') {
                      <gl-button variant="secondary" (pressed)="openReportForm(study)">{{ 'emr.s.recordReport' | translate }}</gl-button>
                      <gl-button variant="danger" (pressed)="changeStatus(study, 'Cancelled')">{{ 'emr.s.cancel' | translate }}</gl-button>
                    }
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderStudies' | translate }}</gl-button>
          }
        }
      </his-emr-section>

      @if (selectedStudy(); as study) {
        <his-emr-section [heading]="study.modality + ' — ' + study.bodyPart" [subtitle]="reportSubtitle(study)">
          <div section-actions class="imaging-tab__report-actions">
            @if (study.externalImageReference) {
              @if (pacsLink(study.externalImageReference); as link) {
                <a class="imaging-tab__image-link" [href]="link" target="_blank" rel="noopener">
                  {{ 'emr.s.openInSystem' | translate: { system: pacs()?.displayName || 'PACS' } }}
                </a>
              }
              <a class="imaging-tab__image-link" [href]="study.externalImageReference" target="_blank" rel="noopener">{{ 'emr.s.viewImages' | translate }}</a>
            }
            <gl-button variant="secondary" (pressed)="selectedStudy.set(null)">{{ 'emr.s.close' | translate }}</gl-button>
          </div>

          <dl class="imaging-tab__report-meta">
            <div><dt>{{ 'emr.s.status' | translate }}</dt><dd>{{ study.status | emrEnum }}</dd></div>
            <div><dt>{{ 'emr.s.clinicalIndicationField' | translate }}</dt><dd>{{ study.indication }}</dd></div>
            <div><dt>{{ 'emr.s.ordered' | translate }}</dt><dd>{{ study.requestedAt ? (study.requestedAt | emrWhen) : '—' }}</dd></div>
            <div><dt>{{ 'emr.s.performed' | translate }}</dt><dd>{{ study.performedAt ? (study.performedAt | emrWhen) : '—' }}</dd></div>
            @if (study.studyInstanceUid) {
              <div><dt>{{ 'emr.s.studyUid' | translate }}</dt><dd class="imaging-tab__code">{{ study.studyInstanceUid }}</dd></div>
            }
          </dl>

          @if (study.report) {
            @if (study.findings) {
              <h3>{{ 'emr.s.findings' | translate }}</h3>
              <p class="imaging-tab__report-text">{{ study.findings }}</p>
            }
            @if (study.impression) {
              <h3>{{ 'emr.s.impression' | translate }}</h3>
              <p class="imaging-tab__report-text">{{ study.impression }}</p>
            }
            <h3>{{ 'emr.s.report' | translate }}</h3>
            <p class="imaging-tab__report-text">{{ study.report }}</p>
          } @else {
            <his-emr-empty
              [message]="'emr.s.thisStudyHasNotBeenReportedYet' | translate"
              [hint]="'emr.s.theImagesMayExistButNoRadiologistInterpretat' | translate"
              [actionLabel]="canWrite() && study.status !== 'Cancelled' ? ('emr.s.recordReport' | translate) : null"
              (action)="openReportForm(study)"
            />
          }
        </his-emr-section>
      }

      @if (reportingStudy(); as study) {
        <his-emr-section [heading]="('emr.s.recordReport' | translate) + ' — ' + study.modality + ' ' + study.bodyPart">
          <form class="imaging-tab__inline-form" [formGroup]="reportForm" (ngSubmit)="submitReport(study.id)">
            <gl-input [label]="'emr.s.findings' | translate" formControlName="findings" />
            <gl-input [label]="'emr.s.impression' | translate" formControlName="impression" />
            <gl-input [label]="'emr.s.report' | translate" formControlName="report" />
            <gl-button [loading]="reporting()" [disabled]="reportForm.invalid" (pressed)="submitReport(study.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="reportingStudy.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class ImagingTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly studyService = inject(ImagingStudyService);
  private readonly apiClient = inject(ApiClient);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly studies = signal<ImagingStudy[]>([]);
  protected readonly loading = signal(false);
  protected readonly ordering = signal(false);
  protected readonly reporting = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly reportingStudy = signal<ImagingStudy | null>(null);
  protected readonly selectedStudy = signal<ImagingStudy | null>(null);
  protected readonly formOpen = signal(false);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:imaging:write'));

  protected readonly awaitingReport = computed(() =>
    this.studies().filter((study) => study.status === 'Completed' && !study.report),
  );

  protected readonly modalityOptions = IMAGING_MODALITY_OPTIONS;
  protected readonly lateralityOptions = LATERALITY_OPTIONS;

  protected readonly studyItem = signal<ClinicalLookupItem | null>(null);
  protected readonly selectedModality = signal<ImagingModality>('XRay');
  protected readonly studySource = computed<ClinicalLookupSource>(() => ({
    kind: 'radiology-studies',
    modality: this.selectedModality(),
  }));

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    modality: ['XRay' as ImagingModality, Validators.required],
    bodyPart: ['', Validators.required],
    laterality: ['NotApplicable' as Laterality, Validators.required],
    indication: ['', Validators.required],
    isExternal: [false],
    sourceFacility: [''],
    externalImageReference: [''],
    studyInstanceUid: [''],
    seriesInstanceUid: [''],
    sopInstanceUid: [''],
  });

  protected readonly reportForm = this.formBuilder.nonNullable.group({
    report: ['', Validators.required],
    impression: [''],
    findings: [''],
  });

  protected readonly pacs = signal<{ urlTemplate: string; displayName: string | null; isEnabled: boolean } | null>(null);

  /** The configured viewer link for a study, or null when no PACS is configured -- the seam's honest state. */
  protected pacsLink(reference: string): string | null {
    const configuration = this.pacs();

    if (!configuration?.isEnabled || !reference) {
      return null;
    }

    // A reference that is already a URL is the link itself; the template serves bare accession numbers.
    if (/^https?:\/\//i.test(reference)) {
      return null;
    }

    return configuration.urlTemplate.replace('{reference}', encodeURIComponent(reference));
  }

  ngOnInit(): void {
    this.apiClient.get<{ urlTemplate: string; displayName: string | null; isEnabled: boolean } | null>(
      '/emr/imaging-studies/pacs-configuration',
    ).subscribe({
      next: (configuration) => this.pacs.set(configuration),
      error: () => this.pacs.set(null),
    });

    this.load(true);

    this.form.controls.modality.valueChanges.subscribe((modality) => {
      this.selectedModality.set(modality);
      this.studyItem.set(null);
    });
  }

  protected reportSubtitle(study: ImagingStudy): string {
    return study.report ? this.translate.instant('emr.s.reportOnFile') : this.translate.instant('emr.s.noReportOnFile');
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected changeStatus(study: ImagingStudy, targetStatus: ImagingStudyStatus): void {
    this.studyService.changeStatus(study.id, targetStatus).subscribe({
      next: () => {
        this.toastService.success(
          targetStatus === 'Cancelled'
            ? this.translate.instant('emr.s.studyCancelled')
            : this.translate.instant('emr.s.studyMarkedStatus', { status: targetStatus }),
        );
        this.load(true);
      },
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToUpdateStudyStatusNoChange')),
    });
  }

  protected order(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.ordering.set(true);

    this.studyService
      .order({
        patientId: this.patientId,
        modality: value.modality,
        bodyPart: value.bodyPart,
        laterality: value.laterality,
        indication: value.indication,
        encounterId: null,
        clinicalOrderId: null,
        requestedAt: new Date().toISOString(),
        relatedDiagnosisId: null,
        radiologyStudyDefinitionId: this.studyItem()?.id ?? null,
        externalImageReference: value.isExternal ? value.externalImageReference || null : null,
        isExternal: value.isExternal,
        sourceFacility: value.isExternal ? value.sourceFacility || null : null,
        studyInstanceUid: value.isExternal ? value.studyInstanceUid || null : null,
        seriesInstanceUid: value.isExternal ? value.seriesInstanceUid || null : null,
        sopInstanceUid: value.isExternal ? value.sopInstanceUid || null : null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.imagingStudyOrdered'));
          this.form.reset({
            modality: value.modality,
            bodyPart: '',
            laterality: 'NotApplicable',
            indication: '',
            isExternal: false,
            sourceFacility: '',
            externalImageReference: '',
            studyInstanceUid: '',
            seriesInstanceUid: '',
            sopInstanceUid: '',
          });
          this.ordering.set(false);
          this.formOpen.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToOrderStudyCheckDetails'));
          this.ordering.set(false);
        },
      });
  }

  protected openReportForm(study: ImagingStudy): void {
    this.reportForm.reset({
      report: study.report ?? '',
      impression: study.impression ?? '',
      findings: study.findings ?? '',
    });
    this.reportingStudy.set(study);
  }

  protected submitReport(id: string): void {
    if (this.reportForm.invalid) {
      return;
    }

    const value = this.reportForm.getRawValue();
    this.reporting.set(true);

    this.studyService.recordReport(id, value.report, value.impression || null, value.findings || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.reportRecorded'));
        this.reporting.set(false);
        this.reportingStudy.set(null);
        this.selectedStudy.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToRecordReportNothingSaved'));
        this.reporting.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.studies.set([]);
    }

    this.loading.set(true);

    this.studyService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.studies.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadImagingStudies'));
        this.loading.set(false);
      },
    });
  }
}
