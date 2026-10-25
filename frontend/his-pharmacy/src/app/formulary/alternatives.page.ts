import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { FormularyStatus, MedicationConceptLookup } from '../medications/medication.models';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { MedicationAlternative, MedicationAlternativeType } from './formulary.models';
import { FormularyService } from './formulary.service';
import { InterchangeProtocolDialogComponent } from './interchange-protocol-dialog.component';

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
    InterchangeProtocolDialogComponent,
    ReactiveFormsModule,
    MedicationPickerComponent,
    PharmacyNavComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    InputNumberModule,
    MessageModule,
    SelectModule,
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
        <his-pharmacy-medication-picker
          class="alternatives__field"
          [label]="'alternatives.subjectMedication' | translate"
          [ngModel]="subject()"
          (ngModelChange)="onSubjectChange($event)"
        />

        @if (!subject()) {
          <p-message severity="info" [closable]="false">{{ 'alternatives.selectPrompt' | translate }}</p-message>
        } @else {
          <gl-data-table
            [items]="alternatives()"
            [columns]="columns()"
            [loading]="loading()"
            [lazy]="false"
            [rowKey]="'id'"
            [title]="'alternatives.title' | translate"
            [description]="'alternatives.subtitle' | translate"
            [rowActions]="rowActions()"
          >
            @if (canWrite()) {
              <p-button toolbar-actions icon="pi pi-plus" [label]="'alternatives.addButton' | translate" (onClick)="openAdd()" />
            }
            <ng-template glCell="alternative" let-alternative>
              {{ alternative.alternativeGenericName }} {{ alternative.alternativeStrength }}
              <div class="alternatives__meta">{{ alternative.alternativeCode }}</div>
            </ng-template>
            <ng-template glCell="status" let-alternative>
              @if (alternative.alternativeFormularyStatus; as status) {
                <p-tag [severity]="statusSeverity(status)" [value]="'formulary.statuses.' + status | translate" />
              } @else {
                <span class="alternatives__meta">{{ 'formulary.noDecision' | translate }}</span>
              }
            </ng-template>
            <ng-template glCell="prescriberApproval" let-alternative>
              @if (alternative.requiresPrescriberApproval) {
                <p-tag severity="warn" [value]="'common.yes' | translate" />
              } @else {
                <span class="alternatives__meta">{{ 'common.no' | translate }}</span>
              }
            </ng-template>
          </gl-data-table>
        }

        <his-pharmacy-interchange-protocol-dialog
          [(visible)]="protocolVisible"
          [alternative]="protocolAlternative()"
          (saved)="onProtocolSaved()"
        />

        <p-dialog
          [(visible)]="dialogVisible"
          (onHide)="resetForm()"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [header]="'alternatives.addButton' | translate"
        >
          <form [formGroup]="form" (ngSubmit)="save()" class="alternatives__form">
            <his-pharmacy-medication-picker
              [label]="'alternatives.alternative' | translate"
              [required]="true"
              [ngModel]="alternativeMedication()"
              [ngModelOptions]="{ standalone: true }"
              (ngModelChange)="onAlternativeChange($event)"
            />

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
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly subject = signal<MedicationConceptLookup | null>(null);
  protected readonly alternativeMedication = signal<MedicationConceptLookup | null>(null);
  protected readonly alternatives = signal<MedicationAlternative[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly dialogVisible = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('pharmacy:alternatives:write'));
  /** The interchange protocol is a therapeutics-committee decision, behind the substitution governance grant. */
  protected readonly canGovernInterchange = computed(() => this.permissionService.hasPermission('pharmacy:substitution:govern'));
  protected readonly protocolVisible = signal(false);
  protected readonly protocolAlternative = signal<MedicationAlternative | null>(null);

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

  protected readonly columns = computed<DataTableColumn<MedicationAlternative>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'rank', header: this.translate.instant('alternatives.rank'), alwaysVisible: true, cell: (row) => String(row.rank) },
      { key: 'alternative', header: this.translate.instant('alternatives.alternative'), exportable: false },
      { key: 'type', header: this.translate.instant('alternatives.type'), cell: (row) => this.translate.instant('alternatives.types.' + row.alternativeType) },
      { key: 'status', header: this.translate.instant('formulary.status'), exportable: false },
      { key: 'prescriberApproval', header: this.translate.instant('alternatives.prescriberApproval'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<MedicationAlternative>[]>(() => {
    this.translate.currentLang();
    const actions: DataTableRowAction<MedicationAlternative>[] = [];
    if (this.canGovernInterchange()) {
      actions.push({
        icon: 'pi pi-sliders-h',
        label: this.translate.instant('interchange.protocol'),
        visible: (row) => row.alternativeType === 'TherapeuticInterchange' && row.isActive,
        onClick: (row) => this.openProtocol(row),
      });
    }
    if (this.canWrite()) {
      actions.push(
        {
          icon: 'pi pi-check-circle',
          label: this.translate.instant('common.activate'),
          visible: (row) => !row.isActive,
          onClick: (row) => this.toggleActive(row),
        },
        {
          icon: 'pi pi-ban',
          label: this.translate.instant('common.deactivate'),
          visible: (row) => row.isActive,
          onClick: (row) => this.toggleActive(row),
        },
      );
    }
    return actions;
  });

  protected onSubjectChange(medication: MedicationConceptLookup | null): void {
    this.subject.set(medication);
    this.alternatives.set([]);

    if (medication) {
      this.load(medication.id);
    }
  }

  /** The subject cannot be its own alternative; picking it again is treated as no pick. */
  protected onAlternativeChange(medication: MedicationConceptLookup | null): void {
    this.alternativeMedication.set(medication && medication.id !== this.subject()?.id ? medication : null);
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

  protected openProtocol(alternative: MedicationAlternative): void {
    this.protocolAlternative.set(alternative);
    this.protocolVisible.set(true);
  }

  protected onProtocolSaved(): void {
    this.toastService.success(this.translate.instant('interchange.saved'));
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
