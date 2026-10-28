import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { ButtonComponent, ToastService } from '@greenland/his-shared';
import { MedicalHistory, SOCIAL_HISTORY_CATEGORY_OPTIONS, SocialHistoryCategory } from '../../medical-history/medical-history.models';
import { MedicalHistoryService } from '../../medical-history/medical-history.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe, enumLabel } from '../../shared/enum-label';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

@Component({
  selector: 'his-emr-medical-history-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, DynamicFormComponent, ButtonComponent, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="medical-history-tab">
      <his-emr-section [heading]="'emr.s.pastMedicalHistory' | translate" [count]="history()?.pastMedicalHistory?.length ?? null">
        @if (history(); as h) {
          @if (h.pastMedicalHistory.length === 0) {
            <his-emr-empty [message]="'emr.s.noPastMedicalHistoryRecorded' | translate" />
          } @else {
            <ul class="medical-history-tab__list">
              @for (entry of h.pastMedicalHistory; track entry.id) {
                <li>{{ entry.condition }} <span class="medical-history-tab__meta">({{ entry.status | emrEnum }})</span></li>
              }
            </ul>
          }
        }
        <form (ngSubmit)="addPastMedical()" class="medical-history-tab__form">
          <his-emr-clinical-lookup [source]="diagnosisSource" [label]="'emr.s.conditionIcdDiagnosis' | translate" [required]="true"
            [item]="pastConditionItem()" (itemChange)="pastConditionItem.set($event)" />

          <pf-dynamic-form [definition]="pastMedicalFormDefinition()" [form]="pastMedicalForm" />

          <gl-button [loading]="addingPastMedical()" [disabled]="!canAddPastMedical()" (pressed)="addPastMedical()">{{ 'emr.s.add' | translate }}</gl-button>
        </form>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.familyHistory' | translate" [count]="history()?.familyHistory?.length ?? null">
        @if (history(); as h) {
          @if (h.familyHistory.length === 0) {
            <his-emr-empty [message]="'emr.s.noFamilyHistoryRecorded' | translate" />
          } @else {
            <ul class="medical-history-tab__list">
              @for (entry of h.familyHistory; track entry.id) {
                <li>{{ entry.relationship }}: {{ entry.condition }}</li>
              }
            </ul>
          }
        }
        <form (ngSubmit)="addFamily()" class="medical-history-tab__form">
          <his-emr-clinical-lookup [source]="relationshipSource" [label]="'emr.s.relationship' | translate" [required]="true"
            [item]="relationshipItem()" (itemChange)="relationshipItem.set($event)" />
          <his-emr-clinical-lookup [source]="diagnosisSource" [label]="'emr.s.conditionIcdDiagnosis' | translate" [required]="true"
            [item]="familyConditionItem()" (itemChange)="familyConditionItem.set($event)" />

          <pf-dynamic-form [definition]="familyFormDefinition()" [form]="familyForm" />

          <gl-button [loading]="addingFamily()" [disabled]="!canAddFamily()" (pressed)="addFamily()">{{ 'emr.s.add' | translate }}</gl-button>
        </form>
      </his-emr-section>

      <his-emr-section [heading]="'emr.s.socialHistory' | translate" [count]="history()?.socialHistory?.length ?? null">
        @if (history(); as h) {
          @if (h.socialHistory.length === 0) {
            <his-emr-empty [message]="'emr.s.noSocialHistoryRecorded' | translate" />
          } @else {
            <ul class="medical-history-tab__list">
              @for (entry of h.socialHistory; track entry.id) {
                <li>{{ entry.category | emrEnum }}: {{ entry.detail }}</li>
              }
            </ul>
          }
        }
        <form (ngSubmit)="addSocial()" class="medical-history-tab__form">
          <pf-dynamic-form [definition]="socialFormDefinition()" [form]="socialForm" />
          <gl-button [loading]="addingSocial()" [disabled]="!socialFormState.valid()" (pressed)="addSocial()">{{ 'emr.s.add' | translate }}</gl-button>
        </form>
      </his-emr-section>
    </div>
  `,
})
export class MedicalHistoryTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly historyService = inject(MedicalHistoryService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly history = signal<MedicalHistory | null>(null);
  protected readonly addingPastMedical = signal(false);
  protected readonly addingFamily = signal(false);
  protected readonly addingSocial = signal(false);

  protected readonly socialCategoryOptions = SOCIAL_HISTORY_CATEGORY_OPTIONS;

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly relationshipSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'relationship' };
  protected readonly pastConditionItem = signal<ClinicalLookupItem | null>(null);
  protected readonly relationshipItem = signal<ClinicalLookupItem | null>(null);
  protected readonly familyConditionItem = signal<ClinicalLookupItem | null>(null);

  private static readonly PAST_MEDICAL_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'condition', fieldType: 'text' },
    { key: 'onsetDate', fieldType: 'date' },
  ];

  protected readonly pastMedicalForm = buildFormGroup({ id: 'past-medical-history', fields: MedicalHistoryTabComponent.PAST_MEDICAL_FORM_FIELDS }, {});
  protected readonly pastMedicalFormState = trackFormInstanceState(this.pastMedicalForm);

  protected readonly pastMedicalFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const keys = this.pastConditionItem() ? ['onsetDate'] : ['condition', 'onsetDate'];
    const fieldsByKey: Record<string, FieldDefinition> = {
      condition: { ...MedicalHistoryTabComponent.PAST_MEDICAL_FORM_FIELDS[0], label: this.translate.instant('emr.s.conditionOtherNotInCatalog') },
      onsetDate: { ...MedicalHistoryTabComponent.PAST_MEDICAL_FORM_FIELDS[1], label: this.translate.instant('emr.s.onsetDate') },
    };
    return { id: 'past-medical-history', fields: keys.map((key) => fieldsByKey[key]) };
  });

  private static readonly FAMILY_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'relationship', fieldType: 'text' },
    { key: 'condition', fieldType: 'text' },
  ];

  protected readonly familyForm = buildFormGroup({ id: 'family-history', fields: MedicalHistoryTabComponent.FAMILY_FORM_FIELDS }, {});
  protected readonly familyFormState = trackFormInstanceState(this.familyForm);

  protected readonly familyFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    const keys = [
      ...(this.relationshipItem() ? [] : ['relationship']),
      ...(this.familyConditionItem() ? [] : ['condition']),
    ];
    const fieldsByKey: Record<string, FieldDefinition> = {
      relationship: { ...MedicalHistoryTabComponent.FAMILY_FORM_FIELDS[0], label: this.translate.instant('emr.s.relationshipOtherFreeText') },
      condition: { ...MedicalHistoryTabComponent.FAMILY_FORM_FIELDS[1], label: this.translate.instant('emr.s.conditionOtherNotInCatalog') },
    };
    return { id: 'family-history', fields: keys.map((key) => fieldsByKey[key]) };
  });

  protected canAddPastMedical(): boolean {
    return this.pastConditionItem() !== null || this.pastMedicalForm.getRawValue().condition.trim().length > 0;
  }

  protected canAddFamily(): boolean {
    const value = this.familyForm.getRawValue();
    const hasRelationship = this.relationshipItem() !== null || value.relationship.trim().length > 0;
    const hasCondition = this.familyConditionItem() !== null || value.condition.trim().length > 0;
    return hasRelationship && hasCondition;
  }

  protected readonly socialCategoryFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.socialCategoryOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });

  private static readonly SOCIAL_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'category', fieldType: 'select', required: true },
    { key: 'detail', fieldType: 'text', required: true },
  ];

  protected readonly socialForm = buildFormGroup({ id: 'social-history', fields: MedicalHistoryTabComponent.SOCIAL_FORM_FIELDS }, { category: 'Smoking' as SocialHistoryCategory });
  protected readonly socialFormState = trackFormInstanceState(this.socialForm);

  protected readonly socialFormDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'social-history',
      fields: [
        { ...MedicalHistoryTabComponent.SOCIAL_FORM_FIELDS[0], label: this.translate.instant('emr.s.category'), props: { options: this.socialCategoryFieldOptions() } },
        { ...MedicalHistoryTabComponent.SOCIAL_FORM_FIELDS[1], label: this.translate.instant('emr.s.detail') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load();
  }

  protected addPastMedical(): void {
    if (!this.canAddPastMedical()) {
      return;
    }

    const value = this.pastMedicalForm.getRawValue();
    this.addingPastMedical.set(true);

    this.historyService
      .addPastMedical({
        patientId: this.patientId,
        condition: this.pastConditionItem() ? null : value.condition,
        diagnosisDefinitionId: this.pastConditionItem()?.id ?? null,
        codeSystem: null,
        code: null,
        codeDisplay: null,
        onsetDate: value.onsetDate || null,
        notes: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Past medical history entry added.');
          this.pastConditionItem.set(null);
          this.pastMedicalForm.reset({ condition: '', onsetDate: '' });
          this.addingPastMedical.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add past medical history entry.');
          this.addingPastMedical.set(false);
        },
      });
  }

  protected addFamily(): void {
    if (!this.canAddFamily()) {
      return;
    }

    const value = this.familyForm.getRawValue();
    this.addingFamily.set(true);

    this.historyService
      .addFamily({
        patientId: this.patientId,
        relationship: this.relationshipItem() ? null : value.relationship,
        condition: this.familyConditionItem() ? null : value.condition,
        relationshipItemId: this.relationshipItem()?.id ?? null,
        diagnosisDefinitionId: this.familyConditionItem()?.id ?? null,
        codeSystem: null,
        code: null,
        codeDisplay: null,
        ageOfOnset: null,
        notes: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Family history entry added.');
          this.relationshipItem.set(null);
          this.familyConditionItem.set(null);
          this.familyForm.reset({ relationship: '', condition: '' });
          this.addingFamily.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add family history entry.');
          this.addingFamily.set(false);
        },
      });
  }

  protected addSocial(): void {
    if (this.socialForm.invalid) {
      return;
    }

    const value = this.socialForm.getRawValue();
    this.addingSocial.set(true);

    this.historyService
      .addSocial({
        patientId: this.patientId,
        category: value.category,
        detail: value.detail,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Social history entry added.');
          this.socialForm.reset({ category: 'Smoking', detail: '' });
          this.addingSocial.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to add social history entry.');
          this.addingSocial.set(false);
        },
      });
  }

  private load(): void {
    this.historyService.getForPatient(this.patientId).subscribe({
      next: (history) => this.history.set(history),
      error: () => this.toastService.error('Failed to load medical history.'),
    });
  }
}
