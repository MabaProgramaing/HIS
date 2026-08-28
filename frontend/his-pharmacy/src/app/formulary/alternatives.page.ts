import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AutoCompleteCompleteEvent, AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { FormularyStatus, MedicationConceptLookup } from '../medications/medication.models';
import { MedicationService } from '../medications/medication.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { MedicationAlternative, MedicationAlternativeType } from './formulary.models';
import { FormularyService } from './formulary.service';

const ALTERNATIVE_TYPES: MedicationAlternativeType[] = ['Generic', 'Brand', 'TherapeuticInterchange', 'ShortageSubstitute'];

/**
 * Substitution relationships (spec §40). Each alternative shows its own formulary status, so a
 * shortage substitution is never offered from a medication the hospital has itself withdrawn, and
 * the prescriber-approval flag is visible before the swap is ever proposed at the counter.
 */
@Component({
  selector: 'his-pharmacy-alternatives-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    PharmacyNavComponent,
    AutoCompleteModule,
    ButtonModule,
    CheckboxModule,
    DialogModule,
    InputNumberModule,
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

      <div class="alternatives">
        <header class="alternatives__header">
          <div>
            <h1>{{ 'alternatives.title' | translate }}</h1>
            <p class="alternatives__subtitle">{{ 'alternatives.subtitle' | translate }}</p>
          </div>
          @if (canWrite() && subject()) {
            <p-button icon="pi pi-plus" [label]="'alternatives.addButton' | translate" (onClick)="openAdd()" />
          }
        </header>

        <div class="alternatives__filters">
          <label class="alternatives__field" for="alt-subject">
            {{ 'alternatives.subjectMedication' | translate }}
            <p-autocomplete
              inputId="alt-subject"
              [ngModel]="subject()"
              (ngModelChange)="onSubjectChange($event)"
              [suggestions]="subjectSuggestions()"
              (completeMethod)="searchSubjects($event)"
              [forceSelection]="true"
              [delay]="250"
              [showClear]="true"
              fluid
              optionLabel="genericNameEn"
            >
              <ng-template let-option #item>
                <div class="alternatives__option">
                  <span>{{ option.genericNameEn }} {{ option.strengthDisplay }}</span>
                  <span class="alternatives__meta">{{ option.code }}</span>
                </div>
              </ng-template>
            </p-autocomplete>
          </label>
        </div>

        @if (!subject()) {
          <p-message severity="info" [closable]="false">{{ 'alternatives.selectPrompt' | translate }}</p-message>
        } @else {
          <p-table [value]="alternatives()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'alternatives.rank' | translate }}</th>
                <th>{{ 'alternatives.alternative' | translate }}</th>
                <th>{{ 'alternatives.type' | translate }}</th>
                <th>{{ 'formulary.status' | translate }}</th>
                <th>{{ 'alternatives.prescriberApproval' | translate }}</th>
                <th>{{ 'common.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-alternative>
              <tr>
                <td>{{ alternative.rank }}</td>
                <td>
                  {{ alternative.alternativeGenericName }} {{ alternative.alternativeStrength }}
                  <div class="alternatives__meta">{{ alternative.alternativeCode }}</div>
                </td>
                <td>{{ 'alternatives.types.' + alternative.alternativeType | translate }}</td>
                <td>
                  @if (alternative.alternativeFormularyStatus; as status) {
                    <p-tag [severity]="statusSeverity(status)" [value]="'formulary.statuses.' + status | translate" />
                  } @else {
                    <span class="alternatives__meta">{{ 'formulary.noDecision' | translate }}</span>
                  }
                </td>
                <td>
                  @if (alternative.requiresPrescriberApproval) {
                    <p-tag severity="warn" [value]="'common.yes' | translate" />
                  } @else {
                    <span class="alternatives__meta">{{ 'common.no' | translate }}</span>
                  }
                </td>
                <td>
                  @if (canWrite()) {
                    <p-button
                      [text]="true"
                      [label]="(alternative.isActive ? 'common.deactivate' : 'common.activate') | translate"
                      (onClick)="toggleActive(alternative)"
                    />
                  }
                </td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="6" class="alternatives__empty">{{ 'alternatives.empty' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        }

        <p-dialog
          [(visible)]="dialogVisible"
          (onHide)="resetForm()"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'alternatives.addButton' | translate"
        >
          <form [formGroup]="form" (ngSubmit)="save()" class="alternatives__form">
            <label class="alternatives__field" for="alt-alternative">
              {{ 'alternatives.alternative' | translate }} <span aria-hidden="true">*</span>
              <p-autocomplete
                inputId="alt-alternative"
                [ngModel]="alternativeMedication()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="onAlternativeChange($event)"
                [suggestions]="alternativeSuggestions()"
                (completeMethod)="searchAlternatives($event)"
                [forceSelection]="true"
                [delay]="250"
                [showClear]="true"
                fluid
                optionLabel="genericNameEn"
              >
                <ng-template let-option #item>
                  <div class="alternatives__option">
                    <span>{{ option.genericNameEn }} {{ option.strengthDisplay }}</span>
                    <span class="alternatives__meta">{{ option.code }}</span>
                  </div>
                </ng-template>
              </p-autocomplete>
            </label>

            <div class="alternatives__grid">
              <label class="alternatives__field" for="alt-type">
                {{ 'alternatives.type' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="alt-type"
                  formControlName="alternativeType"
                  [options]="typeOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
              </label>
              <label class="alternatives__field" for="alt-rank">
                {{ 'alternatives.rank' | translate }}
                <p-inputnumber inputId="alt-rank" formControlName="rank" [min]="1" [max]="100" />
              </label>
            </div>

            <label class="alternatives__check" for="alt-requires-approval">
              <p-checkbox inputId="alt-requires-approval" formControlName="requiresPrescriberApproval" [binary]="true" />
              {{ 'alternatives.prescriberApproval' | translate }}
            </label>

            <label class="alternatives__field" for="alt-notes">
              {{ 'common.notes' | translate }}
              <textarea id="alt-notes" pTextarea rows="2" formControlName="notes"></textarea>
            </label>

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="alternatives__form-actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="dialogVisible.set(false)" />
              <p-button
                type="submit"
                [loading]="saving()"
                [disabled]="form.invalid || !alternativeMedication()"
                [label]="'common.save' | translate"
              />
            </div>
          </form>
        </p-dialog>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './alternatives.page.scss',
})
export class AlternativesPage {
  private readonly formularyService = inject(FormularyService);
  private readonly medicationService = inject(MedicationService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly subject = signal<MedicationConceptLookup | null>(null);
  protected readonly subjectSuggestions = signal<MedicationConceptLookup[]>([]);
  protected readonly alternativeMedication = signal<MedicationConceptLookup | null>(null);
  protected readonly alternativeSuggestions = signal<MedicationConceptLookup[]>([]);
  protected readonly alternatives = signal<MedicationAlternative[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly dialogVisible = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:alternatives:write'));

  protected readonly form = this.formBuilder.nonNullable.group({
    alternativeType: ['Generic' as MedicationAlternativeType, Validators.required],
    rank: [1, [Validators.required, Validators.min(1)]],
    requiresPrescriberApproval: [false],
    notes: [''],
  });

  protected readonly typeOptions = computed(() => {
    this.translate.currentLang();
    return ALTERNATIVE_TYPES.map((value) => ({ value, label: this.translate.instant(`alternatives.types.${value}`) }));
  });

  protected searchSubjects(event: AutoCompleteCompleteEvent): void {
    this.medicationService.search(event.query, { limit: 20 }).subscribe({
      next: (rows) => this.subjectSuggestions.set(rows),
      error: () => this.subjectSuggestions.set([]),
    });
  }

  protected searchAlternatives(event: AutoCompleteCompleteEvent): void {
    this.medicationService.search(event.query, { limit: 20 }).subscribe({
      next: (rows) => this.alternativeSuggestions.set(rows.filter((row) => row.id !== this.subject()?.id)),
      error: () => this.alternativeSuggestions.set([]),
    });
  }

  protected onSubjectChange(value: MedicationConceptLookup | string | null): void {
    const medication = typeof value === 'string' ? null : value;
    this.subject.set(medication);
    this.alternatives.set([]);

    if (medication) {
      this.load(medication.id);
    }
  }

  protected onAlternativeChange(value: MedicationConceptLookup | string | null): void {
    this.alternativeMedication.set(typeof value === 'string' ? null : value);
  }

  protected statusSeverity(status: FormularyStatus): 'success' | 'warn' | 'danger' | 'secondary' {
    switch (status) {
      case 'Formulary':
        return 'success';
      case 'Restricted':
      case 'TemporarilyUnavailable':
        return 'warn';
      case 'NonFormulary':
        return 'danger';
      default:
        return 'secondary';
    }
  }

  protected openAdd(): void {
    this.resetForm();
    this.dialogVisible.set(true);
  }

  protected resetForm(): void {
    this.errorMessage.set(null);
    this.form.reset({ alternativeType: 'Generic', rank: 1, requiresPrescriberApproval: false, notes: '' });
    this.alternativeMedication.set(null);
  }

  protected save(): void {
    const subject = this.subject();
    const alternative = this.alternativeMedication();

    if (this.form.invalid || !subject || !alternative) {
      return;
    }

    const value = this.form.getRawValue();
    this.errorMessage.set(null);
    this.saving.set(true);

    this.formularyService
      .createAlternative(
        {
          medicationConceptId: subject.id,
          alternativeConceptId: alternative.id,
          alternativeType: value.alternativeType,
          rank: value.rank,
          requiresPrescriberApproval: value.requiresPrescriberApproval,
          notes: value.notes || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('alternatives.savedToast'));
          this.saving.set(false);
          this.dialogVisible.set(false);
          this.resetForm();
          this.load(subject.id);
        },
        error: (error: { message?: string }) => {
          this.errorMessage.set(error?.message || this.translate.instant('alternatives.saveError'));
          this.saving.set(false);
        },
      });
  }

  protected toggleActive(alternative: MedicationAlternative): void {
    this.formularyService.setAlternativeActive(alternative.id, !alternative.isActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('alternatives.statusUpdatedToast'));
        const subject = this.subject();
        if (subject) {
          this.load(subject.id);
        }
      },
      error: () => this.toastService.error(this.translate.instant('alternatives.statusUpdateError')),
    });
  }

  private load(medicationConceptId: string): void {
    this.loading.set(true);
    this.formularyService.listAlternatives(medicationConceptId, true).subscribe({
      next: (rows) => {
        this.alternatives.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('alternatives.loadError'));
        this.loading.set(false);
      },
    });
  }
}
