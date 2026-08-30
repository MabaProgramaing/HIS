import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { MedicationConceptLookup } from '../medications/medication.models';
import { MedicationService } from '../medications/medication.service';
import { PharmacyLookupComponent } from '../shared/pharmacy-lookup.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyLookupItem, PharmacyReferenceService, PharmacyUnitOfMeasure } from '../shared/pharmacy-reference.service';
import {
  CompoundingFormula,
  CompoundingType,
  FormulaIngredientInput,
  FormulaVersion,
  FormulaVersionStatus,
} from './compounding.models';
import { CompoundingService } from './compounding.service';

const COMPOUNDING_TYPES: CompoundingType[] = [
  'NonSterile',
  'Sterile',
  'IvAdmixture',
  'Hazardous',
  'ParenteralNutrition',
  'Repackaging',
];

interface IngredientRow extends FormulaIngredientInput {
  medicationName: string;
  unitName: string | null;
}

/**
 * Master formulas and their versions (spec §33).
 *
 * A published version is read-only here because it is read-only on the server: the way to change a
 * recipe is to draft a new version and publish it, which retires the old one. That is what lets a
 * batch made months ago still say exactly what it was made from.
 */
@Component({
  selector: 'his-pharmacy-formulas-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    PharmacyNavComponent,
    PharmacyLookupComponent,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TagModule,
    TextareaModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="formulas">
        <header class="formulas__header">
          <div>
            <h1>{{ 'compounding.formulas.title' | translate }}</h1>
            <p class="formulas__subtitle">{{ 'compounding.formulas.subtitle' | translate }}</p>
          </div>
          @if (canAuthor()) {
            <p-button icon="pi pi-plus" [label]="'compounding.formulas.new' | translate" (onClick)="openFormula(null)" />
          }
        </header>

        <div class="formulas__filters">
          <input
            pInputText
            class="formulas__search"
            type="search"
            [ngModel]="search()"
            (ngModelChange)="onSearch($event)"
            [placeholder]="'compounding.searchPlaceholder' | translate"
          />
        </div>

        <p-table
          [value]="formulas()"
          dataKey="id"
          [loading]="loading()"
          [rowHover]="true"
          styleClass="pharmacy-table"
          [expandedRowKeys]="expanded()"
        >
          <ng-template #header>
            <tr>
              <th style="width: 3rem"></th>
              <th>{{ 'compounding.formulas.code' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'compounding.formulas.type' | translate }}</th>
              <th>{{ 'compounding.formulas.publishedVersion' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-formula let-expandedRow="expanded">
            <tr>
              <td>
                <p-button
                  [text]="true"
                  [icon]="expandedRow ? 'pi pi-chevron-down' : 'pi pi-chevron-right'"
                  [ariaLabel]="'compounding.formulas.versions' | translate"
                  (onClick)="toggle(formula)"
                />
              </td>
              <td>{{ formula.code }}</td>
              <td>
                {{ formula.nameEn }}
                @if (formula.nameAr) {
                  <div class="formulas__meta">{{ formula.nameAr }}</div>
                }
              </td>
              <td>
                <p-tag
                  [severity]="formula.isHazardous ? 'danger' : formula.requiresSterileFacility ? 'warn' : 'secondary'"
                  [value]="'compounding.types.' + formula.compoundingType | translate"
                />
              </td>
              <td>
                @if (formula.publishedVersion !== null) {
                  v{{ formula.publishedVersion }}
                } @else {
                  <span class="formulas__meta">{{ 'compounding.formulas.noPublishedVersion' | translate }}</span>
                }
              </td>
              <td>
                @if (canAuthor()) {
                  <p-button [text]="true" [label]="'compounding.edit' | translate" (onClick)="openFormula(formula)" />
                  <p-button
                    [text]="true"
                    [label]="'compounding.formulas.newVersion' | translate"
                    (onClick)="openVersion(formula, null)"
                  />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #expandedrow let-formula>
            <tr>
              <td colspan="6">
                <p-table [value]="formula.versions" styleClass="pharmacy-table pharmacy-table--nested">
                  <ng-template #header>
                    <tr>
                      <th>{{ 'compounding.formulas.version' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th>{{ 'compounding.formulas.expectedYield' | translate }}</th>
                      <th>{{ 'compounding.formulas.beyondUse' | translate }}</th>
                      <th>{{ 'compounding.formulas.ingredients' | translate }}</th>
                      <th>{{ 'common.actions' | translate }}</th>
                    </tr>
                  </ng-template>
                  <ng-template #body let-version>
                    <tr>
                      <td>v{{ version.version }}</td>
                      <td>
                        <p-tag
                          [severity]="statusTone(version.status)"
                          [value]="'compounding.versionStatuses.' + version.status | translate"
                        />
                      </td>
                      <td>{{ version.expectedYield }}{{ version.yieldTolerancePercent !== null ? ' ± ' + version.yieldTolerancePercent + '%' : '' }}</td>
                      <td>
                        @if (version.beyondUseHours !== null) {
                          {{ version.beyondUseHours }} {{ 'compounding.formulas.hours' | translate }}
                        } @else {
                          —
                        }
                      </td>
                      <td>
                        @for (ingredient of version.ingredients; track ingredient.id) {
                          <div class="formulas__meta">
                            {{ ingredient.medicationName }} · {{ ingredient.quantity }}{{ ingredient.unitName ? ' ' + ingredient.unitName : '' }}
                            @if (ingredient.isBaseSolution) {
                              <span> · {{ 'compounding.formulas.base' | translate }}</span>
                            }
                          </div>
                        }
                      </td>
                      <td>
                        @if (version.status === 'Draft' && canAuthor()) {
                          <p-button [text]="true" [label]="'compounding.edit' | translate" (onClick)="openVersion(formula, version)" />
                        }
                        @if (version.status === 'Draft' && canPublish()) {
                          <p-button [text]="true" [label]="'compounding.formulas.publish' | translate" (onClick)="publish(version)" />
                        }
                        @if (version.status === 'Published' && canPublish()) {
                          <p-button
                            [text]="true"
                            severity="danger"
                            [label]="'compounding.formulas.retire' | translate"
                            (onClick)="retire(version)"
                          />
                        }
                      </td>
                    </tr>
                  </ng-template>
                  <ng-template #emptymessage>
                    <tr>
                      <td colspan="6" class="formulas__empty">{{ 'compounding.formulas.noVersions' | translate }}</td>
                    </tr>
                  </ng-template>
                </p-table>
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="6" class="formulas__empty">{{ 'compounding.formulas.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>

        <p-dialog
          [(visible)]="formulaVisible"
          [modal]="true"
          [style]="{ width: '38rem' }"
          [header]="'compounding.formulas.formTitle' | translate"
        >
          <div class="formulas__form">
            <div class="formulas__grid">
              <label class="formulas__field" for="formula-code">
                {{ 'compounding.formulas.code' | translate }} <span aria-hidden="true">*</span>
                <input id="formula-code" pInputText [(ngModel)]="formulaCode" [disabled]="editingFormulaId() !== null" />
              </label>
              <label class="formulas__field" for="formula-type">
                {{ 'compounding.formulas.type' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="formula-type"
                  [(ngModel)]="formulaType"
                  [options]="typeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
              </label>
            </div>
            <div class="formulas__grid">
              <label class="formulas__field" for="formula-name-en">
                {{ 'compounding.nameEn' | translate }} <span aria-hidden="true">*</span>
                <input id="formula-name-en" pInputText [(ngModel)]="formulaNameEn" />
              </label>
              <label class="formulas__field" for="formula-name-ar">
                {{ 'compounding.nameAr' | translate }}
                <input id="formula-name-ar" pInputText dir="rtl" [(ngModel)]="formulaNameAr" />
              </label>
            </div>
            <label class="formulas__field" for="formula-unit">
              {{ 'compounding.formulas.yieldUnit' | translate }}
              <p-select
                inputId="formula-unit"
                [(ngModel)]="formulaYieldUnitId"
                [options]="units()"
                optionLabel="name"
                optionValue="id"
                [showClear]="true"
                appendTo="body"
              />
            </label>

            @if (formulaError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="formulas__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="formulaVisible.set(false)" />
              <p-button [disabled]="!canSaveFormula()" [label]="'common.save' | translate" (onClick)="saveFormula()" />
            </div>
          </div>
        </p-dialog>

        <p-dialog
          [(visible)]="versionVisible"
          [modal]="true"
          [style]="{ width: '52rem' }"
          [header]="'compounding.formulas.versionFormTitle' | translate"
        >
          <div class="formulas__form">
            <label class="formulas__field" for="version-procedure">
              {{ 'compounding.formulas.procedure' | translate }} <span aria-hidden="true">*</span>
              <textarea id="version-procedure" pTextarea rows="4" [(ngModel)]="versionProcedure"></textarea>
            </label>

            <div class="formulas__grid">
              <label class="formulas__field" for="version-yield">
                {{ 'compounding.formulas.expectedYield' | translate }} <span aria-hidden="true">*</span>
                <p-inputnumber inputId="version-yield" [(ngModel)]="versionYield" [min]="0" [maxFractionDigits]="4" />
              </label>
              <label class="formulas__field" for="version-tolerance">
                {{ 'compounding.formulas.tolerance' | translate }}
                <p-inputnumber inputId="version-tolerance" [(ngModel)]="versionTolerance" [min]="0" [max]="100" suffix="%" />
              </label>
              <label class="formulas__field" for="version-bud">
                {{ 'compounding.formulas.beyondUse' | translate }}
                <p-inputnumber inputId="version-bud" [(ngModel)]="versionBeyondUseHours" [min]="1" />
              </label>
            </div>

            <div class="formulas__grid">
              <label class="formulas__field" for="version-packaging">
                {{ 'compounding.formulas.packaging' | translate }}
                <input id="version-packaging" pInputText [(ngModel)]="versionPackaging" />
              </label>
              <his-pharmacy-lookup
                catalog="storage-condition"
                [label]="'compounding.formulas.storage' | translate"
                [(selected)]="versionStorageCondition"
              />
            </div>

            <div class="formulas__grid">
              <label class="formulas__field" for="version-stability">
                {{ 'compounding.formulas.stabilityReference' | translate }}
                <input id="version-stability" pInputText [(ngModel)]="versionStabilityReference" />
              </label>
              <label class="formulas__field" for="version-equipment">
                {{ 'compounding.formulas.equipment' | translate }}
                <input id="version-equipment" pInputText [(ngModel)]="versionEquipmentNotes" />
              </label>
            </div>

            <h2 class="formulas__section">{{ 'compounding.formulas.ingredients' | translate }}</h2>

            <div class="formulas__ingredient-add">
              <p-select
                [ngModel]="ingredientConceptId()"
                (ngModelChange)="ingredientConceptId.set($event)"
                [options]="concepts()"
                optionLabel="displayName"
                optionValue="id"
                [filter]="true"
                filterBy="displayName"
                [showClear]="true"
                appendTo="body"
                [placeholder]="'compounding.formulas.selectIngredient' | translate"
                (onFilter)="searchConcepts($event.filter)"
              />
              <p-inputnumber
                [(ngModel)]="ingredientQuantity"
                [min]="0"
                [maxFractionDigits]="6"
                [placeholder]="'compounding.formulas.quantity' | translate"
              />
              <p-select
                [(ngModel)]="ingredientUnitId"
                [options]="units()"
                optionLabel="name"
                optionValue="id"
                [showClear]="true"
                appendTo="body"
                [placeholder]="'compounding.formulas.unit' | translate"
              />
              <label class="formulas__check" for="ingredient-base">
                <p-checkbox inputId="ingredient-base" [(ngModel)]="ingredientIsBase" [binary]="true" />
                {{ 'compounding.formulas.base' | translate }}
              </label>
              <p-button
                icon="pi pi-plus"
                [label]="'compounding.formulas.addIngredient' | translate"
                [disabled]="!canAddIngredient()"
                (onClick)="addIngredient()"
              />
            </div>

            <p-table [value]="ingredients()" styleClass="pharmacy-table pharmacy-table--nested">
              <ng-template #header>
                <tr>
                  <th>{{ 'products.medication' | translate }}</th>
                  <th>{{ 'compounding.formulas.quantity' | translate }}</th>
                  <th>{{ 'compounding.formulas.base' | translate }}</th>
                  <th>{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-ingredient let-index="rowIndex">
                <tr>
                  <td>{{ ingredient.medicationName }}</td>
                  <td>{{ ingredient.quantity }}{{ ingredient.unitName ? ' ' + ingredient.unitName : '' }}</td>
                  <td>{{ ingredient.isBaseSolution ? ('common.yes' | translate) : '—' }}</td>
                  <td>
                    <p-button
                      [text]="true"
                      severity="danger"
                      icon="pi pi-trash"
                      [ariaLabel]="'compounding.remove' | translate"
                      (onClick)="removeIngredient(index)"
                    />
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr>
                  <td colspan="4" class="formulas__empty">{{ 'compounding.formulas.noIngredients' | translate }}</td>
                </tr>
              </ng-template>
            </p-table>

            <p class="formulas__hint">{{ 'compounding.formulas.baseHint' | translate }}</p>

            @if (versionError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="formulas__actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="versionVisible.set(false)" />
              <p-button [disabled]="!canSaveVersion()" [label]="'common.save' | translate" (onClick)="saveVersion()" />
            </div>
          </div>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './formulas.page.scss',
})
export class FormulasPage {
  private readonly compoundingService = inject(CompoundingService);
  private readonly medicationService = inject(MedicationService);
  private readonly referenceService = inject(PharmacyReferenceService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly formulas = signal<CompoundingFormula[]>([]);
  protected readonly concepts = signal<(MedicationConceptLookup & { displayName: string })[]>([]);
  protected readonly units = signal<PharmacyUnitOfMeasure[]>([]);
  protected readonly loading = signal(false);
  protected readonly search = signal('');
  protected readonly expanded = signal<Record<string, boolean>>({});

  protected readonly formulaVisible = signal(false);
  protected readonly formulaError = signal<string | null>(null);
  protected readonly editingFormulaId = signal<string | null>(null);
  protected readonly formulaCode = signal('');
  protected readonly formulaNameEn = signal('');
  protected readonly formulaNameAr = signal('');
  protected readonly formulaType = signal<CompoundingType>('NonSterile');
  protected readonly formulaYieldUnitId = signal<string | null>(null);

  protected readonly versionVisible = signal(false);
  protected readonly versionError = signal<string | null>(null);
  protected readonly versionFormulaId = signal<string | null>(null);
  protected readonly versionId = signal<string | null>(null);
  protected readonly versionProcedure = signal('');
  protected readonly versionYield = signal<number | null>(null);
  protected readonly versionTolerance = signal<number | null>(null);
  protected readonly versionBeyondUseHours = signal<number | null>(null);
  protected readonly versionPackaging = signal('');
  protected readonly versionStorageCondition = signal<PharmacyLookupItem | null>(null);
  protected readonly versionStabilityReference = signal('');
  protected readonly versionEquipmentNotes = signal('');
  protected readonly ingredients = signal<IngredientRow[]>([]);

  protected readonly ingredientConceptId = signal<string | null>(null);
  protected readonly ingredientQuantity = signal<number | null>(null);
  protected readonly ingredientUnitId = signal<string | null>(null);
  protected readonly ingredientIsBase = signal(false);

  protected readonly canAuthor = computed(() => this.permissionService.hasPermission('pharmacy:compounding:author'));
  protected readonly canPublish = computed(() => this.permissionService.hasPermission('pharmacy:compounding:publish'));

  protected readonly typeOptions = computed(() => {
    this.translate.currentLang();
    return COMPOUNDING_TYPES.map((value) => ({ value, label: this.translate.instant(`compounding.types.${value}`) }));
  });

  constructor() {
    this.load();
    this.loadUnits();
    this.searchConcepts(null);
  }

  protected statusTone(status: FormulaVersionStatus): 'success' | 'warn' | 'secondary' {
    switch (status) {
      case 'Published':
        return 'success';
      case 'Draft':
        return 'warn';
      default:
        return 'secondary';
    }
  }

  protected onSearch(value: string): void {
    this.search.set(value);
    this.load();
  }

  protected toggle(formula: CompoundingFormula): void {
    const current = this.expanded();
    const next = { ...current };

    if (next[formula.id]) {
      delete next[formula.id];
    } else {
      next[formula.id] = true;
    }

    this.expanded.set(next);
  }

  protected openFormula(formula: CompoundingFormula | null): void {
    this.formulaError.set(null);
    this.editingFormulaId.set(formula?.id ?? null);
    this.formulaCode.set(formula?.code ?? '');
    this.formulaNameEn.set(formula?.nameEn ?? '');
    this.formulaNameAr.set(formula?.nameAr ?? '');
    this.formulaType.set(formula?.compoundingType ?? 'NonSterile');
    this.formulaYieldUnitId.set(formula?.yieldUnitOfMeasureId ?? null);
    this.formulaVisible.set(true);
  }

  protected canSaveFormula(): boolean {
    return this.formulaCode().trim().length > 0 && this.formulaNameEn().trim().length > 0;
  }

  protected saveFormula(): void {
    if (!this.canSaveFormula()) {
      return;
    }

    this.compoundingService
      .saveFormula(
        {
          id: this.editingFormulaId(),
          code: this.formulaCode().trim(),
          nameEn: this.formulaNameEn().trim(),
          nameAr: this.formulaNameAr().trim() || null,
          compoundingType: this.formulaType(),
          producedMedicationConceptId: null,
          yieldUnitOfMeasureId: this.formulaYieldUnitId(),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.formulas.savedToast'));
          this.formulaVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.formulaError.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected openVersion(formula: CompoundingFormula, version: FormulaVersion | null): void {
    this.versionError.set(null);
    this.versionFormulaId.set(formula.id);
    this.versionId.set(version?.id ?? null);
    this.versionProcedure.set(version?.procedure ?? '');
    this.versionYield.set(version?.expectedYield ?? null);
    this.versionTolerance.set(version?.yieldTolerancePercent ?? null);
    this.versionBeyondUseHours.set(version?.beyondUseHours ?? null);
    this.versionPackaging.set(version?.packaging ?? '');
    this.versionStorageCondition.set(asLookup(version?.storageConditionItemId ?? null, version?.storageConditionName ?? null));
    this.versionStabilityReference.set(version?.stabilityReference ?? '');
    this.versionEquipmentNotes.set(version?.equipmentNotes ?? '');
    this.ingredients.set(
      (version?.ingredients ?? []).map((ingredient) => ({
        medicationConceptId: ingredient.medicationConceptId,
        medicationName: ingredient.medicationName,
        quantity: ingredient.quantity,
        unitOfMeasureId: ingredient.unitOfMeasureId,
        unitName: ingredient.unitName,
        isBaseSolution: ingredient.isBaseSolution,
        displayOrder: ingredient.displayOrder,
        notes: ingredient.notes,
      })),
    );
    this.versionVisible.set(true);
  }

  protected canAddIngredient(): boolean {
    return this.ingredientConceptId() !== null && (this.ingredientQuantity() ?? 0) > 0;
  }

  protected addIngredient(): void {
    const conceptId = this.ingredientConceptId();
    const quantity = this.ingredientQuantity();

    if (!conceptId || !quantity) {
      return;
    }

    const concept = this.concepts().find((c) => c.id === conceptId);
    const unitId = this.ingredientUnitId();
    const unit = this.units().find((u) => u.id === unitId);

    this.ingredients.set([
      ...this.ingredients(),
      {
        medicationConceptId: conceptId,
        medicationName: concept?.displayName ?? '',
        quantity,
        unitOfMeasureId: unitId,
        unitName: unit?.name ?? null,
        isBaseSolution: this.ingredientIsBase(),
        displayOrder: this.ingredients().length,
        notes: null,
      },
    ]);

    this.ingredientConceptId.set(null);
    this.ingredientQuantity.set(null);
    this.ingredientUnitId.set(null);
    this.ingredientIsBase.set(false);
  }

  protected removeIngredient(index: number): void {
    this.ingredients.set(this.ingredients().filter((_, position) => position !== index));
  }

  protected canSaveVersion(): boolean {
    // Mirrors the server rules so the dialog does not post something it already knows is refused:
    // a recipe needs a procedure, a yield, at least one ingredient, and at most one base solution.
    return (
      this.versionProcedure().trim().length > 0 &&
      (this.versionYield() ?? 0) > 0 &&
      this.ingredients().length > 0 &&
      this.ingredients().filter((ingredient) => ingredient.isBaseSolution).length <= 1
    );
  }

  protected saveVersion(): void {
    const formulaId = this.versionFormulaId();

    if (!formulaId || !this.canSaveVersion()) {
      return;
    }

    this.compoundingService
      .saveVersion(
        {
          compoundingFormulaId: formulaId,
          versionId: this.versionId(),
          procedure: this.versionProcedure().trim(),
          expectedYield: this.versionYield() ?? 0,
          yieldTolerancePercent: this.versionTolerance(),
          packaging: this.versionPackaging().trim() || null,
          storageConditionItemId: this.versionStorageCondition()?.id ?? null,
          beyondUseHours: this.versionBeyondUseHours(),
          stabilityReference: this.versionStabilityReference().trim() || null,
          equipmentNotes: this.versionEquipmentNotes().trim() || null,
          ingredients: this.ingredients().map((ingredient, index) => ({
            medicationConceptId: ingredient.medicationConceptId,
            quantity: ingredient.quantity,
            unitOfMeasureId: ingredient.unitOfMeasureId,
            isBaseSolution: ingredient.isBaseSolution,
            displayOrder: index,
            notes: ingredient.notes,
          })),
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('compounding.formulas.versionSavedToast'));
          this.versionVisible.set(false);
          this.load();
        },
        error: (error: { message?: string }) =>
          this.versionError.set(error?.message || this.translate.instant('compounding.saveError')),
      });
  }

  protected publish(version: FormulaVersion): void {
    this.compoundingService.publishVersion(version.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('compounding.formulas.publishedToast'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  protected retire(version: FormulaVersion): void {
    this.compoundingService.retireVersion(version.id, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('compounding.formulas.retiredToast'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.toastService.error(error?.message || this.translate.instant('compounding.saveError')),
    });
  }

  protected searchConcepts(term: string | null): void {
    this.medicationService.search(term, { limit: 50 }).subscribe({
      next: (rows) =>
        this.concepts.set(
          rows.map((row) => ({
            ...row,
            displayName: row.strengthDisplay ? `${row.genericNameEn} ${row.strengthDisplay}` : row.genericNameEn,
          })),
        ),
      error: () => this.concepts.set([]),
    });
  }

  private loadUnits(): void {
    this.referenceService.unitsOfMeasure(null, 50).subscribe({
      next: (rows) => this.units.set(rows),
      error: () => this.units.set([]),
    });
  }

  protected load(): void {
    this.loading.set(true);

    this.compoundingService.formulas({ search: this.search() || null }).subscribe({
      next: (rows) => {
        this.formulas.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('compounding.formulas.loadError'));
        this.loading.set(false);
      },
    });
  }
}

function asLookup(id: string | null, name: string | null): PharmacyLookupItem | null {
  return id ? { id, code: '', nameEn: name ?? '', nameAr: null } : null;
}
