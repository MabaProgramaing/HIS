import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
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
            <p-tab value="catalogs">{{ 'emr.s.catalogs' | translate }}</p-tab>
            <p-tab value="diagnoses">{{ 'emr.s.diagnoses' | translate }}</p-tab>
            <p-tab value="medications">{{ 'emr.s.medications' | translate }}</p-tab>
            <p-tab value="procedures">{{ 'emr.s.procedures' | translate }}</p-tab>
            <p-tab value="lab-tests">{{ 'emr.s.labTests' | translate }}</p-tab>
            <p-tab value="radiology">{{ 'emr.s.radiologyStudies' | translate }}</p-tab>
          </p-tablist>
          <p-tabpanels>
            <p-tabpanel value="catalogs">
              <his-emr-catalog-admin />
            </p-tabpanel>
            <p-tabpanel value="diagnoses">
              <his-emr-definition-admin
                kindPath="diagnoses" kind="Diagnosis" [title]="'emr.s.diagnoses' | translate" [singular]="'emr.s.diagnosisSingular' | translate"
                [extraFields]="diagnosisFields"
              />
            </p-tabpanel>
            <p-tabpanel value="medications">
              <his-emr-definition-admin
                kindPath="medications" kind="Medication" [title]="'emr.s.medications' | translate" [singular]="'emr.s.medicationSingular' | translate"
                [extraFields]="medicationFields"
              />
            </p-tabpanel>
            <p-tabpanel value="procedures">
              <his-emr-definition-admin
                kindPath="procedures" kind="Procedure" [title]="'emr.s.procedures' | translate" [singular]="'emr.s.procedureSingular' | translate"
                [extraFields]="procedureFields"
              />
            </p-tabpanel>
            <p-tabpanel value="lab-tests">
              <his-emr-definition-admin
                kindPath="lab-tests" kind="LabTest" [title]="'emr.s.labTests' | translate" [singular]="'emr.s.labTestSingular' | translate"
                [extraFields]="labTestFields"
              />
            </p-tabpanel>
            <p-tabpanel value="radiology">
              <his-emr-definition-admin
                kindPath="radiology-studies" kind="RadiologyStudy" [title]="'emr.s.radiologyStudies' | translate" [singular]="'emr.s.studySingular' | translate"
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
  private readonly translate = inject(TranslateService);

  protected readonly diagnosisFields: DefinitionFieldConfig[] = [
    { key: 'chapter', label: this.translate.instant('emr.s.chapter'), type: 'text' },
    { key: 'standardCode', label: this.translate.instant('emr.s.icdCode'), type: 'text', showInTable: true },
    { key: 'codingSystem', label: this.translate.instant('emr.s.codingSystem'), type: 'text' },
    { key: 'codingSystemVersion', label: this.translate.instant('emr.s.codingVersion'), type: 'text' },
  ];

  protected readonly medicationFields: DefinitionFieldConfig[] = [
    { key: 'genericName', label: this.translate.instant('emr.s.genericName'), type: 'text' },
    { key: 'brandName', label: this.translate.instant('emr.s.brandName'), type: 'text' },
    { key: 'form', label: this.translate.instant('emr.s.dosageForm'), type: 'text', showInTable: true },
    { key: 'strength', label: this.translate.instant('emr.s.strength'), type: 'text', showInTable: true },
    { key: 'defaultRouteCode', label: this.translate.instant('emr.s.defaultRouteCode'), type: 'text' },
    { key: 'defaultDoseUnitCode', label: this.translate.instant('emr.s.defaultDoseUnitCode'), type: 'text' },
    { key: 'isHighAlert', label: this.translate.instant('emr.s.highAlertMedication'), type: 'checkbox', showInTable: true },
    { key: 'isControlled', label: this.translate.instant('emr.s.controlledSubstance'), type: 'checkbox' },
  ];

  protected readonly procedureFields: DefinitionFieldConfig[] = [
    { key: 'category', label: this.translate.instant('emr.s.category'), type: 'text', showInTable: true },
    { key: 'specialty', label: this.translate.instant('emr.s.specialty'), type: 'text' },
    { key: 'defaultDurationMinutes', label: this.translate.instant('emr.s.defaultDurationMin'), type: 'number' },
    { key: 'isSurgical', label: this.translate.instant('emr.s.surgical'), type: 'checkbox', showInTable: true },
    { key: 'requiresAnesthesia', label: this.translate.instant('emr.s.requiresAnesthesia'), type: 'checkbox' },
    { key: 'requiresOperatingRoom', label: this.translate.instant('emr.s.requiresOperatingRoom'), type: 'checkbox' },
    { key: 'requiresConsent', label: this.translate.instant('emr.s.requiresConsent'), type: 'checkbox', showInTable: true },
    { key: 'standardCode', label: this.translate.instant('emr.s.standardCode'), type: 'text' },
    { key: 'codingSystem', label: this.translate.instant('emr.s.codingSystem'), type: 'text' },
  ];

  protected readonly labTestFields: DefinitionFieldConfig[] = [
    { key: 'category', label: this.translate.instant('emr.s.category'), type: 'text', showInTable: true },
    { key: 'specimenType', label: this.translate.instant('emr.s.specimen'), type: 'text', showInTable: true },
    { key: 'defaultUnitCode', label: this.translate.instant('emr.s.defaultUnit'), type: 'text' },
    { key: 'referenceRangeLow', label: this.translate.instant('emr.s.referenceLow'), type: 'text' },
    { key: 'referenceRangeHigh', label: this.translate.instant('emr.s.referenceHigh'), type: 'text' },
    { key: 'standardCode', label: this.translate.instant('emr.s.loincCode'), type: 'text' },
    { key: 'codingSystem', label: this.translate.instant('emr.s.codingSystem'), type: 'text' },
  ];

  protected readonly radiologyFields: DefinitionFieldConfig[] = [
    { key: 'modality', label: this.translate.instant('emr.s.modality'), type: 'text', required: true, showInTable: true },
    { key: 'bodyRegion', label: this.translate.instant('emr.s.bodyRegion'), type: 'text', showInTable: true },
    { key: 'requiresContrast', label: this.translate.instant('emr.s.requiresContrast'), type: 'checkbox', showInTable: true },
    { key: 'standardCode', label: this.translate.instant('emr.s.standardCode'), type: 'text' },
    { key: 'codingSystem', label: this.translate.instant('emr.s.codingSystem'), type: 'text' },
  ];
}
