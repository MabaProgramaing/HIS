import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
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

@Component({
  selector: 'his-emr-imaging-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, CheckboxModule, ClinicalLookupComponent],
  template: `
    <div class="imaging-tab">
      <section class="imaging-tab__form">
        <h2>Order Imaging Study</h2>
        <form [formGroup]="form" (ngSubmit)="order()">
          <label class="imaging-tab__field" for="imaging-tab-modality">
            Modality
            <p-select inputId="imaging-tab-modality" formControlName="modality" [options]="modalityOptions" />
          </label>

          <his-emr-clinical-lookup [source]="studySource()" label="Study (catalog)"
            [item]="studyItem()" (itemChange)="studyItem.set($event)" />

          <gl-input label="Body Part" formControlName="bodyPart" />

          <label class="imaging-tab__field" for="imaging-tab-laterality">
            Laterality
            <p-select inputId="imaging-tab-laterality" formControlName="laterality" [options]="lateralityOptions" />
          </label>

          <gl-input label="Indication" formControlName="indication" />

          <label class="imaging-tab__field imaging-tab__field--inline" for="imaging-tab-external">
            <p-checkbox inputId="imaging-tab-external" formControlName="isExternal" [binary]="true" />
            External study (performed at another facility)
          </label>

          @if (form.value.isExternal) {
            <gl-input label="Source Facility" formControlName="sourceFacility" />
            <gl-input label="External Image Reference (PACS URL / accession number)" formControlName="externalImageReference" />
            <gl-input label="DICOM Study Instance UID" formControlName="studyInstanceUid" />
            <gl-input label="DICOM Series Instance UID" formControlName="seriesInstanceUid" />
            <gl-input label="DICOM SOP Instance UID" formControlName="sopInstanceUid" />
          }

          <gl-button [loading]="ordering()" [disabled]="form.invalid" (pressed)="order()">Order Study</gl-button>
        </form>
      </section>

      <section>
        <h2>Imaging Studies</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (studies().length === 0) {
          <p class="imaging-tab__empty">No imaging studies recorded.</p>
        } @else {
          <p-table [value]="studies()">
            <ng-template #header>
              <tr><th>Date</th><th>Modality</th><th>Body Part</th><th>Indication</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-study>
              <tr>
                <td>{{ (study.performedAt ?? study.requestedAt) ? ((study.performedAt ?? study.requestedAt) | slice: 0 : 10) : '—' }}</td>
                <td>{{ study.modality }}</td>
                <td>{{ study.bodyPart }} ({{ study.laterality }})</td>
                <td>{{ study.indication }}</td>
                <td>{{ study.status }}{{ study.isExternal ? ' — External (' + study.sourceFacility + ')' : '' }}</td>
                <td>
                  @switch (study.status) {
                    @case ('Ordered') {
                      <gl-button variant="secondary" (pressed)="changeStatus(study, 'Scheduled')">Schedule</gl-button>
                    }
                    @case ('Scheduled') {
                      <gl-button variant="secondary" (pressed)="changeStatus(study, 'InProgress')">Start</gl-button>
                    }
                    @case ('InProgress') {
                      <gl-button variant="secondary" (pressed)="changeStatus(study, 'Completed')">Complete</gl-button>
                    }
                  }
                  @if (study.status !== 'Reported' && study.status !== 'Cancelled') {
                    <gl-button variant="secondary" (pressed)="openReportForm(study)">Record Report</gl-button>
                    <gl-button variant="ghost" (pressed)="changeStatus(study, 'Cancelled')">Cancel</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (reportingStudy(); as study) {
        <section class="imaging-tab__inline-form">
          <h3>Record Report — {{ study.modality }} {{ study.bodyPart }}</h3>
          <form [formGroup]="reportForm" (ngSubmit)="submitReport(study.id)">
            <gl-input label="Report" formControlName="report" />
            <gl-input label="Impression" formControlName="impression" />
            <gl-input label="Findings" formControlName="findings" />
            <gl-button [loading]="reporting()" [disabled]="reportForm.invalid" (pressed)="submitReport(study.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="reportingStudy.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class ImagingTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly studyService = inject(ImagingStudyService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly studies = signal<ImagingStudy[]>([]);
  protected readonly loading = signal(false);
  protected readonly ordering = signal(false);
  protected readonly reporting = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly reportingStudy = signal<ImagingStudy | null>(null);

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

  ngOnInit(): void {
    this.load(true);

    this.form.controls.modality.valueChanges.subscribe((modality) => {
      this.selectedModality.set(modality);
      this.studyItem.set(null);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected changeStatus(study: ImagingStudy, targetStatus: ImagingStudyStatus): void {
    this.studyService.changeStatus(study.id, targetStatus).subscribe({
      next: () => {
        this.toastService.success(targetStatus === 'Cancelled' ? 'Study cancelled.' : `Study marked ${targetStatus}.`);
        this.load(true);
      },
      error: () => this.toastService.error('Failed to update the study status.'),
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
          this.toastService.success('Imaging study ordered.');
          this.form.reset({
            modality: 'XRay',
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
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to order imaging study.');
          this.ordering.set(false);
        },
      });
  }

  protected openReportForm(study: ImagingStudy): void {
    this.reportForm.reset({ report: '', impression: '', findings: '' });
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
        this.toastService.success('Report recorded.');
        this.reporting.set(false);
        this.reportingStudy.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to record report.');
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
        this.toastService.error('Failed to load imaging studies.');
        this.loading.set(false);
      },
    });
  }
}
