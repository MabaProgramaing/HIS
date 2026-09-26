import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellLayoutComponent } from '@greenland/his-shared';
import { TabsModule } from 'primeng/tabs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { CatalogAdminComponent } from './catalog-admin.component';
import { DefinitionAdminComponent, DefinitionFieldConfig } from './definition-admin.component';

/**
 * The Reference Data administration area (structured-data policy §5): every configurable clinical
 * dataset — generic catalogs plus the five definition masters — managed in one authorized screen.
 */
@Component({
  selector: 'his-emr-reference-data-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, 
    AppShellLayoutComponent, TabsModule, EmrNavComponent,
    CatalogAdminComponent, DefinitionAdminComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="reference-data">
        <header class="reference-data__header">
          <h1>{{ 'emr.s.clinicalReferenceData' | translate }}</h1>
        </header>
        <p class="reference-data__hint">
          {{ 'emr.s.theControlledVocabulariesEveryEmrFormSelects' | translate }}
        </p>

        <p-tabs value="catalogs">
          <p-tablist>
            <p-tab value="catalogs">Catalogs</p-tab>
            <p-tab value="diagnoses">Diagnoses</p-tab>
            <p-tab value="medications">Medications</p-tab>
            <p-tab value="procedures">Procedures</p-tab>
            <p-tab value="lab-tests">Lab Tests</p-tab>
            <p-tab value="radiology">Radiology Studies</p-tab>
          </p-tablist>
          <p-tabpanels>
            <p-tabpanel value="catalogs">
              <his-emr-catalog-admin />
            </p-tabpanel>
            <p-tabpanel value="diagnoses">
              <his-emr-definition-admin
                kindPath="diagnoses" kind="Diagnosis" title="Diagnoses" singular="diagnosis"
                [extraFields]="diagnosisFields"
              />
            </p-tabpanel>
            <p-tabpanel value="medications">
              <his-emr-definition-admin
                kindPath="medications" kind="Medication" title="Medications" singular="medication"
                [extraFields]="medicationFields"
              />
            </p-tabpanel>
            <p-tabpanel value="procedures">
              <his-emr-definition-admin
                kindPath="procedures" kind="Procedure" title="Procedures" singular="procedure"
                [extraFields]="procedureFields"
              />
            </p-tabpanel>
            <p-tabpanel value="lab-tests">
              <his-emr-definition-admin
                kindPath="lab-tests" kind="LabTest" title="Lab Tests" singular="lab test"
                [extraFields]="labTestFields"
              />
            </p-tabpanel>
            <p-tabpanel value="radiology">
              <his-emr-definition-admin
                kindPath="radiology-studies" kind="RadiologyStudy" title="Radiology Studies" singular="study"
                [extraFields]="radiologyFields"
              />
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>
    </gl-app-shell-layout>
  `,
})
export class ReferenceDataPage {
  protected readonly diagnosisFields: DefinitionFieldConfig[] = [
    { key: 'chapter', label: 'Chapter', type: 'text' },
    { key: 'standardCode', label: 'ICD code', type: 'text', showInTable: true },
    { key: 'codingSystem', label: 'Coding system', type: 'text' },
    { key: 'codingSystemVersion', label: 'Coding version', type: 'text' },
  ];

  protected readonly medicationFields: DefinitionFieldConfig[] = [
    { key: 'genericName', label: 'Generic name', type: 'text' },
    { key: 'brandName', label: 'Brand name', type: 'text' },
    { key: 'form', label: 'Form', type: 'text', showInTable: true },
    { key: 'strength', label: 'Strength', type: 'text', showInTable: true },
    { key: 'defaultRouteCode', label: 'Default route code', type: 'text' },
    { key: 'defaultDoseUnitCode', label: 'Default dose unit code', type: 'text' },
    { key: 'isHighAlert', label: 'High-alert medication', type: 'checkbox', showInTable: true },
    { key: 'isControlled', label: 'Controlled substance', type: 'checkbox' },
  ];

  protected readonly procedureFields: DefinitionFieldConfig[] = [
    { key: 'category', label: 'Category', type: 'text', showInTable: true },
    { key: 'specialty', label: 'Specialty', type: 'text' },
    { key: 'defaultDurationMinutes', label: 'Default duration (min)', type: 'number' },
    { key: 'isSurgical', label: 'Surgical', type: 'checkbox', showInTable: true },
    { key: 'requiresAnesthesia', label: 'Requires anesthesia', type: 'checkbox' },
    { key: 'requiresOperatingRoom', label: 'Requires operating room', type: 'checkbox' },
    { key: 'requiresConsent', label: 'Requires consent', type: 'checkbox', showInTable: true },
    { key: 'standardCode', label: 'Standard code', type: 'text' },
    { key: 'codingSystem', label: 'Coding system', type: 'text' },
  ];

  protected readonly labTestFields: DefinitionFieldConfig[] = [
    { key: 'category', label: 'Category', type: 'text', showInTable: true },
    { key: 'specimenType', label: 'Specimen', type: 'text', showInTable: true },
    { key: 'defaultUnitCode', label: 'Default unit', type: 'text' },
    { key: 'referenceRangeLow', label: 'Reference low', type: 'text' },
    { key: 'referenceRangeHigh', label: 'Reference high', type: 'text' },
    { key: 'standardCode', label: 'LOINC code', type: 'text' },
    { key: 'codingSystem', label: 'Coding system', type: 'text' },
  ];

  protected readonly radiologyFields: DefinitionFieldConfig[] = [
    { key: 'modality', label: 'Modality', type: 'text', required: true, showInTable: true },
    { key: 'bodyRegion', label: 'Body region', type: 'text', showInTable: true },
    { key: 'requiresContrast', label: 'Requires contrast', type: 'checkbox', showInTable: true },
    { key: 'standardCode', label: 'Standard code', type: 'text' },
    { key: 'codingSystem', label: 'Coding system', type: 'text' },
  ];
}
