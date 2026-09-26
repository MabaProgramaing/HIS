import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLookupItem } from '../shared/pharmacy-reference.service';
import { AntimicrobialRestrictionLevel, MedicationConcept, MedicationLotSelectionRule, SaveMedicationConceptRequest } from './medication.models';
import { MedicationService } from './medication.service';

interface IngredientRow {
  item: PharmacyLookupItem | null;
  strengthValue: number | null;
  unit: PharmacyLookupItem | null;
  isActiveIngredient: boolean;
}

interface SynonymRow {
  term: string;
  languageCode: string | null;
  isPreferred: boolean;
}

/**
 * Create/edit a medication concept (spec §5.1). Every classification on this form is a controlled
 * selection, a boolean or a number -- there is no free-text field for anything a rule can key on;
 * the one prose field is the dosing note, which is genuine guidance for a pharmacist to read
 * (structured-data policy, spec §7).
 */
@Component({
  selector: 'his-pharmacy-medication-form-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    RouterLink,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    ButtonModule,
    CheckboxModule,
    DatePickerModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="medication-form">
        <header class="medication-form__header">
          <div>
            <h1>{{ (editingId() ? 'medications.editTitle' : 'medications.newTitle') | translate }}</h1>
            <p class="medication-form__subtitle">{{ 'medications.formSubtitle' | translate }}</p>
          </div>
          <p-button severity="secondary" [text]="true" [label]="'common.back' | translate" routerLink="/medications" />
        </header>

        @if (!canWrite()) {
          <p-message severity="warn" [closable]="false">{{ 'common.readOnlyNotice' | translate }}</p-message>
        }

        <form [formGroup]="form" (ngSubmit)="save()" class="medication-form__body">
          <section class="medication-form__section">
            <h2>{{ 'medications.sections.identity' | translate }}</h2>
            <div class="medication-form__grid">
              <label class="medication-form__field">
                {{ 'common.code' | translate }} <span aria-hidden="true">*</span>
                <input pInputText formControlName="code" />
              </label>
              <label class="medication-form__field">
                {{ 'medications.genericNameEn' | translate }} <span aria-hidden="true">*</span>
                <input pInputText formControlName="genericNameEn" />
              </label>
              <label class="medication-form__field">
                {{ 'medications.genericNameAr' | translate }}
                <input pInputText formControlName="genericNameAr" class="gl-rtl-field" />
              </label>
              <label class="medication-form__field">
                {{ 'medications.strength' | translate }}
                <input pInputText formControlName="strengthDisplay" [placeholder]="'medications.strengthPlaceholder' | translate" />
              </label>
              <his-pharmacy-lookup
                catalog="dose-form"
                [label]="'medications.doseForm' | translate"
                [required]="true"
                [disabled]="!canWrite()"
                [(selected)]="doseForm"
              />
              <his-pharmacy-lookup
                catalog="route"
                [label]="'medications.defaultRoute' | translate"
                [required]="true"
                [disabled]="!canWrite()"
                [(selected)]="defaultRoute"
              />
              <his-pharmacy-lookup
                catalog="therapeutic-class"
                [label]="'medications.therapeuticClass' | translate"
                [disabled]="!canWrite()"
                [(selected)]="therapeuticClass"
              />
              <his-pharmacy-lookup
                catalog="dose-unit"
                [label]="'medications.defaultDoseUnit' | translate"
                [disabled]="!canWrite()"
                [(selected)]="defaultDoseUnit"
              />
            </div>
          </section>

          <section class="medication-form__section">
            <h2>{{ 'medications.sections.ingredients' | translate }}</h2>
            <p class="medication-form__hint">{{ 'medications.ingredientsHint' | translate }}</p>

            @for (row of ingredients(); track $index) {
              <div class="medication-form__row">
                <his-pharmacy-lookup
                  catalog="medication-ingredient"
                  [label]="'medications.ingredient' | translate"
                  [disabled]="!canWrite()"
                  [selected]="row.item"
                  (selectedChange)="updateIngredient($index, { item: $event })"
                />
                <label class="medication-form__field" [for]="'med-ingredient-strength-' + $index">
                  {{ 'medications.strengthValue' | translate }}
                  <p-inputnumber
                    [inputId]="'med-ingredient-strength-' + $index"
                    [ngModel]="row.strengthValue"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="updateIngredient($index, { strengthValue: $event })"
                    [disabled]="!canWrite()"
                    [minFractionDigits]="0"
                    [maxFractionDigits]="4"
                  />
                </label>
                <his-pharmacy-lookup
                  catalog="dose-unit"
                  [label]="'medications.strengthUnit' | translate"
                  [disabled]="!canWrite()"
                  [selected]="row.unit"
                  (selectedChange)="updateIngredient($index, { unit: $event })"
                />
                <p-button
                  icon="pi pi-trash"
                  severity="danger"
                  [text]="true"
                  [disabled]="!canWrite()"
                  (onClick)="removeIngredient($index)"
                />
              </div>
            }
            <p-button
              icon="pi pi-plus"
              [text]="true"
              [disabled]="!canWrite()"
              [label]="'medications.addIngredient' | translate"
              (onClick)="addIngredient()"
            />
          </section>

          <section class="medication-form__section">
            <h2>{{ 'medications.sections.safety' | translate }}</h2>
            <div class="medication-form__grid">
              <label class="medication-form__check" for="med-controlled">
                <p-checkbox inputId="med-controlled" formControlName="isControlled" [binary]="true" />
                {{ 'medications.flags.controlled' | translate }}
              </label>
              @if (form.controls.isControlled.value) {
                <his-pharmacy-lookup
                  catalog="controlled-category"
                  [label]="'medications.controlledCategory' | translate"
                  [required]="true"
                  [disabled]="!canWrite()"
                  [(selected)]="controlledCategory"
                />
              }
              <label class="medication-form__check" for="med-high-alert">
                <p-checkbox inputId="med-high-alert" formControlName="isHighAlert" [binary]="true" />
                {{ 'medications.flags.highAlert' | translate }}
              </label>
              <label class="medication-form__check" for="med-hazardous">
                <p-checkbox inputId="med-hazardous" formControlName="isHazardous" [binary]="true" />
                {{ 'medications.flags.hazardous' | translate }}
              </label>
              <his-pharmacy-lookup
                catalog="lasa-group"
                [label]="'medications.lasaGroup' | translate"
                [disabled]="!canWrite()"
                [(selected)]="lasaGroup"
              />
              <label class="medication-form__field" for="med-antimicrobial-level">
                {{ 'medications.antimicrobialLevel' | translate }}
                <p-select
                  inputId="med-antimicrobial-level"
                  formControlName="antimicrobialLevel"
                  [options]="antimicrobialOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
              </label>
            </div>
          </section>

          <section class="medication-form__section">
            <h2>{{ 'medications.sections.handling' | translate }}</h2>
            <div class="medication-form__grid">
              <label class="medication-form__check" for="med-refrigerated">
                <p-checkbox inputId="med-refrigerated" formControlName="requiresRefrigeration" [binary]="true" />
                {{ 'medications.requiresRefrigeration' | translate }}
              </label>
              <label class="medication-form__field" for="med-lot-rule">
                {{ 'medications.lotSelectionRule' | translate }}
                <p-select
                  inputId="med-lot-rule"
                  formControlName="lotSelectionRule"
                  [options]="lotSelectionRuleOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
                <span class="medication-form__hint">{{ 'medications.lotSelectionRuleHint' | translate }}</span>
              </label>
              <his-pharmacy-lookup
                catalog="storage-condition"
                [label]="'medications.storageCondition' | translate"
                [disabled]="!canWrite()"
                [(selected)]="storageCondition"
              />
              <label class="medication-form__check" for="med-pediatric">
                <p-checkbox inputId="med-pediatric" formControlName="isPediatricApplicable" [binary]="true" />
                {{ 'medications.pediatricApplicable' | translate }}
              </label>
              <label class="medication-form__check" for="med-neonatal">
                <p-checkbox inputId="med-neonatal" formControlName="isNeonatalApplicable" [binary]="true" />
                {{ 'medications.neonatalApplicable' | translate }}
              </label>
              <his-pharmacy-lookup
                catalog="pregnancy-category"
                [label]="'medications.pregnancyCategory' | translate"
                [disabled]="!canWrite()"
                [(selected)]="pregnancyCategory"
              />
              <label class="medication-form__check" for="med-renal">
                <p-checkbox inputId="med-renal" formControlName="requiresRenalAdjustment" [binary]="true" />
                {{ 'medications.requiresRenalAdjustment' | translate }}
              </label>
              <label class="medication-form__check" for="med-hepatic">
                <p-checkbox inputId="med-hepatic" formControlName="requiresHepaticAdjustment" [binary]="true" />
                {{ 'medications.requiresHepaticAdjustment' | translate }}
              </label>
            </div>
            <label class="medication-form__field">
              {{ 'medications.dosingNotes' | translate }}
              <textarea pTextarea rows="3" formControlName="dosingNotes"></textarea>
            </label>
          </section>

          <section class="medication-form__section">
            <h2>{{ 'medications.sections.search' | translate }}</h2>
            <p class="medication-form__hint">{{ 'medications.synonymsHint' | translate }}</p>
            @for (row of synonyms(); track $index) {
              <div class="medication-form__row">
                <label class="medication-form__field" [for]="'med-synonym-term-' + $index">
                  {{ 'medications.synonymTerm' | translate }}
                  <input
                    [id]="'med-synonym-term-' + $index"
                    pInputText
                    [ngModel]="row.term"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="updateSynonym($index, { term: $event })"
                  />
                </label>
                <label class="medication-form__field" [for]="'med-synonym-language-' + $index">
                  {{ 'medications.synonymLanguage' | translate }}
                  <p-select
                    [inputId]="'med-synonym-language-' + $index"
                    [ngModel]="row.languageCode"
                    [ngModelOptions]="{ standalone: true }"
                    (ngModelChange)="updateSynonym($index, { languageCode: $event })"
                    [options]="languageOptions()"
                    optionLabel="label"
                    optionValue="value"
                    appendTo="body"
                  />
                </label>
                <p-button icon="pi pi-trash" severity="danger" [text]="true" [disabled]="!canWrite()" [ariaLabel]="'common.remove' | translate" (onClick)="removeSynonym($index)" />
              </div>
            }
            <p-button
              icon="pi pi-plus"
              [text]="true"
              [disabled]="!canWrite()"
              [label]="'medications.addSynonym' | translate"
              (onClick)="addSynonym()"
            />
          </section>

          <section class="medication-form__section">
            <h2>{{ 'medications.sections.governance' | translate }}</h2>
            <div class="medication-form__grid">
              <label class="medication-form__field" for="med-effective-from">
                {{ 'medications.effectiveFrom' | translate }}
                <p-datepicker inputId="med-effective-from" formControlName="effectiveFrom" dateFormat="yy-mm-dd" appendTo="body" />
              </label>
              <label class="medication-form__field" for="med-effective-to">
                {{ 'medications.effectiveTo' | translate }}
                <p-datepicker inputId="med-effective-to" formControlName="effectiveTo" dateFormat="yy-mm-dd" appendTo="body" />
              </label>
              <label class="medication-form__field">
                {{ 'medications.standardCode' | translate }}
                <input pInputText formControlName="standardCode" />
              </label>
              <label class="medication-form__field">
                {{ 'medications.codingSystem' | translate }}
                <input pInputText formControlName="codingSystem" />
              </label>
            </div>
          </section>

          @if (errorMessage(); as message) {
            <p-message severity="error" [closable]="false">{{ message }}</p-message>
          }

          <div class="medication-form__actions">
            <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" routerLink="/medications" />
            <p-button
              type="submit"
              [loading]="saving()"
              [disabled]="!canWrite() || form.invalid || !doseForm() || !defaultRoute()"
              [label]="'common.save' | translate"
            />
          </div>
        </form>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './medication-form.page.scss',
})
export class MedicationFormPage {
  private readonly medicationService = inject(MedicationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly permissionService = inject(PermissionService);

  protected readonly editingId = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly doseForm = signal<PharmacyLookupItem | null>(null);
  protected readonly defaultRoute = signal<PharmacyLookupItem | null>(null);
  protected readonly therapeuticClass = signal<PharmacyLookupItem | null>(null);
  protected readonly defaultDoseUnit = signal<PharmacyLookupItem | null>(null);
  protected readonly controlledCategory = signal<PharmacyLookupItem | null>(null);
  protected readonly lasaGroup = signal<PharmacyLookupItem | null>(null);
  protected readonly storageCondition = signal<PharmacyLookupItem | null>(null);
  protected readonly pregnancyCategory = signal<PharmacyLookupItem | null>(null);

  protected readonly ingredients = signal<IngredientRow[]>([]);
  protected readonly synonyms = signal<SynonymRow[]>([]);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:medications:write'));

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    genericNameEn: ['', Validators.required],
    genericNameAr: [''],
    strengthDisplay: [''],
    isControlled: [false],
    isHighAlert: [false],
    isHazardous: [false],
    antimicrobialLevel: ['NotAntimicrobial' as AntimicrobialRestrictionLevel],
    requiresRefrigeration: [false],
    lotSelectionRule: ['Fefo' as MedicationLotSelectionRule],
    isPediatricApplicable: [true],
    isNeonatalApplicable: [false],
    requiresRenalAdjustment: [false],
    requiresHepaticAdjustment: [false],
    dosingNotes: [''],
    standardCode: [''],
    codingSystem: [''],
    effectiveFrom: [null as Date | null],
    effectiveTo: [null as Date | null],
  });

  protected readonly lotSelectionRuleOptions = computed(() => {
    this.translate.currentLang();
    const rules: MedicationLotSelectionRule[] = ['Fefo', 'Fifo', 'SpecificLotRequired'];
    return rules.map((value) => ({ value, label: this.translate.instant(`medications.lotSelectionRules.${value}`) }));
  });

  protected readonly antimicrobialOptions = computed(() => {
    this.translate.currentLang();

    const levels: AntimicrobialRestrictionLevel[] = [
      'NotAntimicrobial',
      'Unrestricted',
      'Monitored',
      'Restricted',
      'ApprovalRequired',
    ];

    return levels.map((value) => ({ value, label: this.translate.instant(`medications.antimicrobialLevels.${value}`) }));
  });

  protected readonly languageOptions = computed(() => {
    this.translate.currentLang();

    return [
      { value: null, label: this.translate.instant('medications.languageAny') },
      { value: 'en', label: this.translate.instant('common.english') },
      { value: 'ar', label: this.translate.instant('common.arabic') },
    ];
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id');
    if (id && id !== 'new') {
      this.editingId.set(id);
      this.loadExisting(id);
    }

    if (!this.canWrite()) {
      this.form.disable();
    }
  }

  protected addIngredient(): void {
    this.ingredients.update((rows) => [...rows, { item: null, strengthValue: null, unit: null, isActiveIngredient: true }]);
  }

  protected updateIngredient(index: number, patch: Partial<IngredientRow>): void {
    this.ingredients.update((rows) => rows.map((row, i) => (i === index ? { ...row, ...patch } : row)));
  }

  protected removeIngredient(index: number): void {
    this.ingredients.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected addSynonym(): void {
    this.synonyms.update((rows) => [...rows, { term: '', languageCode: null, isPreferred: false }]);
  }

  protected updateSynonym(index: number, patch: Partial<SynonymRow>): void {
    this.synonyms.update((rows) => rows.map((row, i) => (i === index ? { ...row, ...patch } : row)));
  }

  protected removeSynonym(index: number): void {
    this.synonyms.update((rows) => rows.filter((_, i) => i !== index));
  }

  protected save(): void {
    const doseFormId = this.doseForm()?.id;
    const routeId = this.defaultRoute()?.id;

    if (this.form.invalid || !doseFormId || !routeId) {
      return;
    }

    if (this.form.controls.isControlled.value && !this.controlledCategory()) {
      this.errorMessage.set(this.translate.instant('medications.controlledCategoryRequired'));
      return;
    }

    const value = this.form.getRawValue();
    const request: SaveMedicationConceptRequest = {
      code: value.code,
      genericNameEn: value.genericNameEn,
      genericNameAr: value.genericNameAr || null,
      strengthDisplay: value.strengthDisplay || null,
      doseFormItemId: doseFormId,
      defaultRouteItemId: routeId,
      therapeuticClassItemId: this.therapeuticClass()?.id ?? null,
      therapeuticSubclassItemId: null,
      defaultDoseUnitItemId: this.defaultDoseUnit()?.id ?? null,
      dispensingUnitOfMeasureId: null,
      isControlled: value.isControlled,
      controlledCategoryItemId: value.isControlled ? (this.controlledCategory()?.id ?? null) : null,
      isHighAlert: value.isHighAlert,
      lasaGroupItemId: this.lasaGroup()?.id ?? null,
      antimicrobialLevel: value.antimicrobialLevel,
      isHazardous: value.isHazardous,
      requiresRefrigeration: value.requiresRefrigeration,
      lotSelectionRule: value.lotSelectionRule,
      storageConditionItemId: this.storageCondition()?.id ?? null,
      isPediatricApplicable: value.isPediatricApplicable,
      isNeonatalApplicable: value.isNeonatalApplicable,
      pregnancyCategoryItemId: this.pregnancyCategory()?.id ?? null,
      requiresRenalAdjustment: value.requiresRenalAdjustment,
      requiresHepaticAdjustment: value.requiresHepaticAdjustment,
      dosingNotes: value.dosingNotes || null,
      medicationDefinitionId: null,
      standardCode: value.standardCode || null,
      codingSystem: value.codingSystem || null,
      effectiveFrom: toIsoDate(value.effectiveFrom),
      effectiveTo: toIsoDate(value.effectiveTo),
      // Rows the user added but never filled in are dropped rather than sent as empty references.
      ingredients: this.ingredients().flatMap((row) =>
        row.item
          ? [
              {
                ingredientItemId: row.item.id,
                strengthValue: row.strengthValue,
                strengthUnitItemId: row.strengthValue === null ? null : (row.unit?.id ?? null),
                isActiveIngredient: row.isActiveIngredient,
              },
            ]
          : [],
      ),
      routeItemIds: [routeId],
      synonyms: this.synonyms()
        .filter((row) => row.term.trim().length > 0)
        .map((row) => ({ term: row.term.trim(), languageCode: row.languageCode, isPreferred: row.isPreferred })),
    };

    this.errorMessage.set(null);
    this.saving.set(true);

    const editingId = this.editingId();
    const request$: Observable<{ id: string }> = editingId
      ? this.medicationService.update(editingId, request)
      : this.medicationService.create(request, crypto.randomUUID());

    request$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(editingId ? 'medications.updatedToast' : 'medications.createdToast'));
        this.saving.set(false);
        void this.router.navigate(['/medications']);
      },
      error: (error: { message?: string }) => {
        this.errorMessage.set(error?.message || this.translate.instant('medications.saveError'));
        this.saving.set(false);
      },
    });
  }

  private loadExisting(id: string): void {
    this.medicationService.get(id).subscribe({
      next: (medication) => this.patchFrom(medication),
      error: () => this.toastService.error(this.translate.instant('medications.loadError')),
    });
  }

  private patchFrom(medication: MedicationConcept): void {
    this.form.patchValue({
      code: medication.code,
      genericNameEn: medication.genericNameEn,
      genericNameAr: medication.genericNameAr ?? '',
      strengthDisplay: medication.strengthDisplay ?? '',
      isControlled: medication.isControlled,
      isHighAlert: medication.isHighAlert,
      isHazardous: medication.isHazardous,
      lotSelectionRule: medication.lotSelectionRule ?? 'Fefo',
      antimicrobialLevel: medication.antimicrobialLevel,
      requiresRefrigeration: medication.requiresRefrigeration,
      isPediatricApplicable: medication.isPediatricApplicable,
      isNeonatalApplicable: medication.isNeonatalApplicable,
      requiresRenalAdjustment: medication.requiresRenalAdjustment,
      requiresHepaticAdjustment: medication.requiresHepaticAdjustment,
      dosingNotes: medication.dosingNotes ?? '',
      standardCode: medication.standardCode ?? '',
      codingSystem: medication.codingSystem ?? '',
      effectiveFrom: medication.effectiveFrom ? new Date(medication.effectiveFrom) : null,
      effectiveTo: medication.effectiveTo ? new Date(medication.effectiveTo) : null,
    });

    // The code identifies the concept across every dispense that references it, so it is fixed
    // once created -- renaming is what the display names are for.
    this.form.controls.code.disable();

    this.doseForm.set(asLookup(medication.doseFormItemId, medication.doseFormName));
    this.defaultRoute.set(asLookup(medication.defaultRouteItemId, medication.defaultRouteName));
    this.therapeuticClass.set(asLookup(medication.therapeuticClassItemId, medication.therapeuticClassName));
    this.defaultDoseUnit.set(asLookup(medication.defaultDoseUnitItemId, medication.defaultDoseUnitName));
    this.controlledCategory.set(asLookup(medication.controlledCategoryItemId, medication.controlledCategoryName));
    this.lasaGroup.set(asLookup(medication.lasaGroupItemId, medication.lasaGroupName));
    this.storageCondition.set(asLookup(medication.storageConditionItemId, medication.storageConditionName));
    this.pregnancyCategory.set(asLookup(medication.pregnancyCategoryItemId, medication.pregnancyCategoryName));

    this.ingredients.set(
      medication.ingredients.map((ingredient) => ({
        item: asLookup(ingredient.ingredientItemId, ingredient.ingredientName),
        strengthValue: ingredient.strengthValue,
        unit: asLookup(ingredient.strengthUnitItemId, ingredient.strengthUnitName),
        isActiveIngredient: ingredient.isActiveIngredient,
      })),
    );

    this.synonyms.set(
      medication.synonyms.map((synonym) => ({
        term: synonym.term,
        languageCode: synonym.languageCode,
        isPreferred: synonym.isPreferred,
      })),
    );
  }
}

/** Rebuilds the autocomplete's selected item from the id + resolved name a detail response carries. */
function asLookup(id: string | null, name: string | null): PharmacyLookupItem | null {
  return id ? { id, code: '', nameEn: name ?? '', nameAr: null } : null;
}

/** PrimeNG's date picker yields a local Date; the API takes a plain calendar date. */
function toIsoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }

  const month = `${value.getMonth() + 1}`.padStart(2, '0');
  const day = `${value.getDate()}`.padStart(2, '0');

  return `${value.getFullYear()}-${month}-${day}`;
}
