import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { Diagnosis } from '../../diagnoses/diagnosis.models';
import { DiagnosisService } from '../../diagnoses/diagnosis.service';
import { Allergy } from '../../allergies/allergy.models';
import { AllergyService } from '../../allergies/allergy.service';
import { MedicationOrder } from '../../medication-orders/medication-order.models';
import { MedicationOrderService } from '../../medication-orders/medication-order.service';
import { FhirExportService, FhirResourceType } from '../../interoperability/fhir-export.service';
import { SectionCardComponent } from '../../shared/section-card.component';

/**
 * Surfaces the read-only FHIR R4 export endpoints (spec §74/§75). Only the five mapped
 * resources are offered; the exported JSON is shown verbatim for copy/download.
 */
@Component({
  selector: 'his-emr-fhir-export-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, ButtonComponent, SlicePipe, TableModule, SectionCardComponent],
  template: `
    <div class="fhir-export-tab">
      <his-emr-section [heading]="'emr.s.patientRecord' | translate">
        <p class="fhir-export-tab__hint">
          Export this chart's data as FHIR R4 resources. Mapped: Patient, Encounter, Condition, AllergyIntolerance,
          MedicationRequest, Observation (vitals &amp; laboratory), Immunization, Procedure, DiagnosticReport
          (pathology &amp; imaging), MedicationAdministration and DocumentReference. The summary bundle assembles the
          chart into one FHIR Bundle: patient, recent encounters, diagnoses, allergies, medication orders,
          immunizations, procedures, latest vitals and recent laboratory results.
        </p>
        <div class="fhir-export-tab__actions">
          <gl-button (pressed)="exportSummaryBundle()">{{ 'emr.s.exportSummaryBundle' | translate }}</gl-button>
          <gl-button variant="secondary" (pressed)="exportResource('Patient', patientId, 'Patient record')">{{ 'emr.s.exportPatientResource' | translate }}</gl-button>
        </div>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.encounters' | translate">
        <p-table [value]="encounters()" styleClass="gl-dense" [rowHover]="true">
          <ng-template #header>
            <tr><th>{{ 'emr.s.date' | translate }}</th><th>{{ 'emr.s.type' | translate }}</th><th>{{ 'emr.s.reason' | translate }}</th><th>{{ 'emr.s.actions' | translate }}</th></tr>
          </ng-template>
          <ng-template #body let-encounter>
            <tr>
              <td>{{ encounter.startedAt | slice: 0 : 10 }}</td>
              <td>{{ encounter.encounterType }}</td>
              <td>{{ encounter.reason }}</td>
              <td>
                <gl-button variant="ghost" (pressed)="exportResource('Encounter', encounter.id, encounter.reason)">{{ 'emr.s.exportFhir' | translate }}</gl-button>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="4" class="fhir-export-tab__empty">No encounters recorded.</td></tr>
          </ng-template>
        </p-table>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.diagnosesCondition' | translate">
        <p-table [value]="diagnoses()" styleClass="gl-dense" [rowHover]="true">
          <ng-template #header>
            <tr><th>{{ 'emr.s.date' | translate }}</th><th>{{ 'emr.s.code' | translate }}</th><th>{{ 'emr.s.description' | translate }}</th><th>{{ 'emr.s.actions' | translate }}</th></tr>
          </ng-template>
          <ng-template #body let-diagnosis>
            <tr>
              <td>{{ diagnosis.diagnosedAt | slice: 0 : 10 }}</td>
              <td>{{ diagnosis.code }}</td>
              <td>{{ diagnosis.codeDisplay }}</td>
              <td>
                <gl-button variant="ghost" (pressed)="exportResource('Condition', diagnosis.id, diagnosis.codeDisplay)">{{ 'emr.s.exportFhir' | translate }}</gl-button>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="4" class="fhir-export-tab__empty">No diagnoses recorded.</td></tr>
          </ng-template>
        </p-table>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.allergiesAllergyintolerance' | translate">
        <p-table [value]="allergies()" styleClass="gl-dense" [rowHover]="true">
          <ng-template #header>
            <tr><th>{{ 'emr.s.allergen' | translate }}</th><th>{{ 'emr.s.severity' | translate }}</th><th>{{ 'emr.s.status' | translate }}</th><th>{{ 'emr.s.actions' | translate }}</th></tr>
          </ng-template>
          <ng-template #body let-allergy>
            <tr>
              <td>{{ allergy.allergen }}</td>
              <td>{{ allergy.severity }}</td>
              <td>{{ allergy.status }}</td>
              <td>
                <gl-button variant="ghost" (pressed)="exportResource('AllergyIntolerance', allergy.id, allergy.allergen)">{{ 'emr.s.exportFhir' | translate }}</gl-button>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="4" class="fhir-export-tab__empty">No allergies recorded.</td></tr>
          </ng-template>
        </p-table>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.medicationsMedicationrequest' | translate">
        <p-table [value]="medications()" styleClass="gl-dense" [rowHover]="true">
          <ng-template #header>
            <tr><th>{{ 'emr.s.medication' | translate }}</th><th>{{ 'emr.s.dose' | translate }}</th><th>{{ 'emr.s.status' | translate }}</th><th>{{ 'emr.s.actions' | translate }}</th></tr>
          </ng-template>
          <ng-template #body let-medication>
            <tr>
              <td>{{ medication.medicationName }}</td>
              <td>{{ medication.dose }}, {{ medication.frequency }}</td>
              <td>{{ medication.status }}</td>
              <td>
                <gl-button variant="ghost" (pressed)="exportResource('MedicationRequest', medication.id, medication.medicationName)">{{ 'emr.s.exportFhir' | translate }}</gl-button>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="4" class="fhir-export-tab__empty">No medication orders recorded.</td></tr>
          </ng-template>
        </p-table>
      </his-emr-section>

      @if (exportedJson(); as json) {
        <his-emr-section [heading]="exportedTitle()">
          <div class="fhir-export-tab__actions">
            <gl-button variant="secondary" (pressed)="copyJson()">{{ 'emr.s.copyJson' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="downloadJson()">{{ 'emr.s.download' | translate }}</gl-button>
          </div>
          <pre class="fhir-export-tab__json">{{ json }}</pre>
        </his-emr-section>
      }
    </div>
  `,
})
export class FhirExportTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly encounterService = inject(EncounterService);
  private readonly diagnosisService = inject(DiagnosisService);
  private readonly allergyService = inject(AllergyService);
  private readonly medicationOrderService = inject(MedicationOrderService);
  private readonly fhirExportService = inject(FhirExportService);
  private readonly toastService = inject(ToastService);

  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly diagnoses = signal<Diagnosis[]>([]);
  protected readonly allergies = signal<Allergy[]>([]);
  protected readonly medications = signal<MedicationOrder[]>([]);
  protected readonly exportedJson = signal<string | null>(null);
  protected readonly exportedTitle = signal('');

  private exportedFileName = 'fhir-resource.json';

  ngOnInit(): void {
    this.encounterService.listForPatient(this.patientId, null, 20).subscribe((page) => this.encounters.set([...page.items]));
    this.diagnosisService.listForPatient(this.patientId, null, 20).subscribe((page) => this.diagnoses.set([...page.items]));
    this.allergyService.listForPatient(this.patientId).subscribe((allergies) => this.allergies.set(allergies));
    this.medicationOrderService.listForPatient(this.patientId, null, 20).subscribe((page) => this.medications.set([...page.items]));
  }

  protected exportSummaryBundle(): void {
    this.fhirExportService.summaryBundle(this.patientId).subscribe({
      next: (bundle) => {
        this.exportedJson.set(JSON.stringify(bundle, null, 2));
        this.exportedTitle.set('FHIR Bundle — patient summary');
        this.exportedFileName = `fhir-bundle-${this.patientId}.json`;
      },
      error: () =>
        this.toastService.error('Failed to export the summary bundle. It needs read permission on every included resource type.'),
    });
  }

  protected exportResource(resourceType: FhirResourceType, id: string, label: string): void {
    this.fhirExportService.get(resourceType, id).subscribe({
      next: (resource) => {
        this.exportedJson.set(JSON.stringify(resource, null, 2));
        this.exportedTitle.set(`FHIR ${resourceType} — ${label}`);
        this.exportedFileName = `fhir-${resourceType.toLowerCase()}-${id}.json`;
      },
      error: () => this.toastService.error(`Failed to export the ${resourceType} resource.`),
    });
  }

  protected copyJson(): void {
    const json = this.exportedJson();

    if (!json) {
      return;
    }

    navigator.clipboard.writeText(json).then(
      () => this.toastService.success('Copied to clipboard.'),
      () => this.toastService.error('Failed to copy to clipboard.'),
    );
  }

  protected downloadJson(): void {
    const json = this.exportedJson();

    if (!json) {
      return;
    }

    const blob = new Blob([json], { type: 'application/fhir+json' });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = this.exportedFileName;
    anchor.click();
    URL.revokeObjectURL(url);
  }
}
