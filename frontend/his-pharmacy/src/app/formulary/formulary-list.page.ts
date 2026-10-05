import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Subject, debounceTime } from 'rxjs';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { FormularyStatus, MedicationConceptLookup } from '../medications/medication.models';
import { MedicationPickerComponent } from '../shared/medication-picker.component';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { FormularyEntry, RecordFormularyDecisionRequest } from './formulary.models';
import { FormularyService } from './formulary.service';

const FORMULARY_STATUSES: FormularyStatus[] = [
  'Formulary',
  'Restricted',
  'NonFormulary',
  'TemporarilyUnavailable',
  'Retired',
];

/**
 * Formulary governance (spec §6). Recording a decision never edits the one in force -- it writes a
 * new version and closes the previous one -- so the history panel is the real record and the list
 * only ever shows what applies on the chosen date.
 */
@Component({
  selector: 'his-pharmacy-formulary-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    FormsModule,
    ReactiveFormsModule,
    MedicationPickerComponent,
    PharmacyNavComponent,
    ButtonModule,
    CheckboxModule,
    DatePickerModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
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

      <div class="formulary">
        <header class="formulary__header">
          <div>
            <h1>{{ 'formulary.title' | translate }}</h1>
            <p class="formulary__subtitle">{{ 'formulary.subtitle' | translate }}</p>
          </div>
          @if (canGovern()) {
            <p-button icon="pi pi-plus" [label]="'formulary.recordDecision' | translate" (onClick)="openDecision()" />
          }
        </header>

        <div class="formulary__filters">
          <p-iconfield class="formulary__search">
            <p-inputicon styleClass="pi pi-search" />
            <input
              pInputText
              [placeholder]="'formulary.searchPlaceholder' | translate"
              [ngModel]="search()"
              (ngModelChange)="onSearchChange($event)"
            />
          </p-iconfield>

          <label class="formulary__field" for="formulary-status-filter">
            {{ 'formulary.status' | translate }}
            <p-select
              inputId="formulary-status-filter"
              [ngModel]="statusFilter()"
              (ngModelChange)="onStatusFilterChange($event)"
              [options]="statusFilterOptions()"
              optionLabel="label"
              optionValue="value"
              appendTo="body"
            />
          </label>

          <label class="formulary__field" for="formulary-as-of">
            {{ 'formulary.asOf' | translate }}
            <p-datepicker inputId="formulary-as-of" [ngModel]="asOf()" (ngModelChange)="onAsOfChange($event)" dateFormat="yy-mm-dd" appendTo="body" />
          </label>
        </div>

        <p-dialog
          [(visible)]="decisionVisible"
          (onHide)="resetDecision()"
          [modal]="true"
          [style]="{ width: '40rem' }"
          [header]="'formulary.recordDecision' | translate"
        >
          <form [formGroup]="decisionForm" (ngSubmit)="saveDecision()" class="formulary__form">
            <p-message severity="info" [closable]="false">{{ 'formulary.versioningNotice' | translate }}</p-message>

            <his-pharmacy-medication-picker
              [label]="'products.medication' | translate"
              [required]="true"
              [ngModel]="selectedMedication()"
              [ngModelOptions]="{ standalone: true }"
              (ngModelChange)="selectedMedication.set($event)"
            />

            <div class="formulary__grid">
              <label class="formulary__field" for="formulary-status">
                {{ 'formulary.status' | translate }} <span aria-hidden="true">*</span>
                <p-select
                  inputId="formulary-status"
                  formControlName="status"
                  [options]="statusOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                />
              </label>
              <label class="formulary__field" for="formulary-effective-from">
                {{ 'formulary.effectiveFrom' | translate }} <span aria-hidden="true">*</span>
                <p-datepicker inputId="formulary-effective-from" formControlName="effectiveFrom" dateFormat="yy-mm-dd" appendTo="body" />
              </label>
              <label class="formulary__field" for="formulary-review-date">
                {{ 'formulary.reviewDate' | translate }}
                <p-datepicker inputId="formulary-review-date" formControlName="reviewDate" dateFormat="yy-mm-dd" appendTo="body" />
              </label>
              <label class="formulary__field" for="formulary-decision-reference">
                {{ 'formulary.decisionReference' | translate }}
                <input id="formulary-decision-reference" pInputText formControlName="decisionReference" />
              </label>
            </div>

            <label class="formulary__check" for="formulary-requires-approval">
              <p-checkbox inputId="formulary-requires-approval" formControlName="requiresApproval" [binary]="true" />
              {{ 'formulary.requiresApproval' | translate }}
            </label>
            <p class="formulary__hint">{{ 'formulary.requiresApprovalHint' | translate }}</p>

            <label class="formulary__field" for="formulary-rationale">
              {{ 'formulary.rationale' | translate }}
              <textarea id="formulary-rationale" pTextarea rows="3" formControlName="rationaleNotes"></textarea>
            </label>

            @if (errorMessage(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }

            <div class="formulary__form-actions">
              <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="decisionVisible.set(false)" />
              <p-button
                type="submit"
                [loading]="saving()"
                [disabled]="decisionForm.invalid || !selectedMedication()"
                [label]="'common.save' | translate"
              />
            </div>
          </form>
        </p-dialog>

        <p-dialog
          [(visible)]="historyVisible"
          [modal]="true"
          [style]="{ width: '46rem' }"
          [header]="'formulary.historyTitle' | translate"
        >
          <p-table [value]="history()" dataKey="id" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'formulary.version' | translate }}</th>
                <th>{{ 'formulary.status' | translate }}</th>
                <th>{{ 'formulary.effectiveFrom' | translate }}</th>
                <th>{{ 'formulary.effectiveTo' | translate }}</th>
                <th>{{ 'formulary.decisionReference' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-entry>
              <tr>
                <td>
                  v{{ entry.version }}
                  @if (entry.isInForce) {
                    <p-tag severity="success" [value]="'formulary.inForce' | translate" />
                  }
                </td>
                <td>{{ 'formulary.statuses.' + entry.status | translate }}</td>
                <td>{{ entry.effectiveFrom }}</td>
                <td>{{ entry.effectiveTo || '—' }}</td>
                <td>{{ entry.decisionReference || '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        </p-dialog>

        <p-dialog
          [visible]="amendTarget() !== null"
          (visibleChange)="$event || amendTarget.set(null)"
          [modal]="true"
          [style]="{ width: '34rem' }"
          [breakpoints]="{ '640px': '96vw' }"
          [header]="'formulary.amendTitle' | translate"
        >
          @if (amendTarget(); as target) {
            <div class="formulary__amend">
              <p class="formulary__meta">
                <strong>{{ target.medicationGenericName }} {{ target.medicationStrength }}</strong> ·
                v{{ target.version }} · {{ 'formulary.statuses.' + target.status | translate }}
              </p>
              <p-message severity="info" [closable]="false">{{ 'formulary.amendHint' | translate }}</p-message>

              <label class="formulary__amend-field" for="amend-review-date">
                {{ 'formulary.reviewDate' | translate }}
                <p-datepicker
                  inputId="amend-review-date"
                  dateFormat="yy-mm-dd"
                  appendTo="body"
                  [showClear]="true"
                  [ngModel]="amendReviewDate()"
                  (ngModelChange)="amendReviewDate.set($event)"
                />
              </label>
              <label class="formulary__amend-field" for="amend-reference">
                {{ 'formulary.decisionReference' | translate }}
                <input id="amend-reference" pInputText maxlength="200" [ngModel]="amendReference()" (ngModelChange)="amendReference.set($event)" />
              </label>
              <label class="formulary__amend-field" for="amend-rationale">
                {{ 'formulary.rationale' | translate }}
                <textarea
                  id="amend-rationale"
                  pTextarea
                  rows="4"
                  maxlength="4000"
                  [ngModel]="amendRationale()"
                  (ngModelChange)="amendRationale.set($event)"
                ></textarea>
              </label>

              @if (amendError(); as message) {
                <p-message severity="error" [closable]="false">{{ message }}</p-message>
              }

              <div class="formulary__amend-actions">
                <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="amendTarget.set(null)" />
                <p-button [label]="'common.save' | translate" [loading]="saving()" [disabled]="saving()" (onClick)="saveAmend()" />
              </div>
            </div>
          }
        </p-dialog>

        <p-table [value]="entries()" dataKey="id" [rowHover]="true" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'products.medication' | translate }}</th>
              <th>{{ 'formulary.status' | translate }}</th>
              <th>{{ 'formulary.approval' | translate }}</th>
              <th>{{ 'formulary.restrictions' | translate }}</th>
              <th>{{ 'formulary.effectiveFrom' | translate }}</th>
              <th>{{ 'formulary.reviewDate' | translate }}</th>
              <th>{{ 'common.actions' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-entry>
            <tr>
              <td>
                {{ entry.medicationGenericName }} {{ entry.medicationStrength }}
                <div class="formulary__meta">{{ entry.medicationCode }}</div>
              </td>
              <td>
                <p-tag [severity]="statusSeverity(entry.status)" [value]="'formulary.statuses.' + entry.status | translate" />
              </td>
              <td>
                @if (entry.requiresApproval) {
                  <p-tag severity="warn" [value]="'formulary.approvalRequiredShort' | translate" />
                } @else {
                  <span class="formulary__meta">—</span>
                }
              </td>
              <td>
                @if (entry.restrictions.length) {
                  <div class="formulary__restrictions">
                    @for (restriction of entry.restrictions; track restriction.id) {
                      <p-tag severity="secondary" [value]="'formulary.restrictionTypes.' + restriction.restrictionType | translate" />
                    }
                  </div>
                } @else {
                  <span class="formulary__meta">—</span>
                }
              </td>
              <td>{{ entry.effectiveFrom }}</td>
              <td>{{ entry.reviewDate || '—' }}</td>
              <td>
                <p-button icon="pi pi-history" [text]="true" [ariaLabel]="'formulary.historyTitle' | translate" (onClick)="showHistory(entry)" />
                @if (canGovern()) {
                  <p-button icon="pi pi-pencil" [text]="true" [ariaLabel]="'formulary.amendTitle' | translate" (onClick)="openAmend(entry)" />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="7" class="formulary__empty">{{ 'formulary.empty' | translate }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './formulary-list.page.scss',
})
export class FormularyListPage {
  private readonly formularyService = inject(FormularyService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly permissionService = inject(PermissionService);

  protected readonly entries = signal<FormularyEntry[]>([]);
  protected readonly history = signal<FormularyEntry[]>([]);
  protected readonly search = signal('');
  protected readonly statusFilter = signal<FormularyStatus | null>(null);
  protected readonly asOf = signal<Date | null>(null);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly decisionVisible = signal(false);
  protected readonly historyVisible = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly selectedMedication = signal<MedicationConceptLookup | null>(null);

  /** The decision whose descriptive fields are being corrected; status and dates are a new decision. */
  protected readonly amendTarget = signal<FormularyEntry | null>(null);
  protected readonly amendReviewDate = signal<Date | null>(null);
  protected readonly amendReference = signal('');
  protected readonly amendRationale = signal('');
  protected readonly amendError = signal<string | null>(null);

  protected readonly canGovern = computed(() => this.permissionService.hasPermission('pharmacy:formulary:govern'));

  private readonly searchChanged = new Subject<string>();

  protected readonly decisionForm = this.formBuilder.nonNullable.group({
    status: ['Formulary' as FormularyStatus, Validators.required],
    effectiveFrom: [new Date() as Date | null, Validators.required],
    reviewDate: [null as Date | null],
    decisionReference: [''],
    rationaleNotes: [''],
    requiresApproval: [false],
  });

  protected readonly statusOptions = computed(() => {
    this.translate.currentLang();
    return FORMULARY_STATUSES.map((value) => ({
      value,
      label: this.translate.instant(`formulary.statuses.${value}`),
    }));
  });

  protected readonly statusFilterOptions = computed(() => [
    { value: null, label: this.translate.instant('common.all') },
    ...this.statusOptions(),
  ]);

  constructor() {
    this.load();
    this.searchChanged.pipe(debounceTime(300)).subscribe((term) => {
      this.search.set(term);
      this.load();
    });
  }

  protected onSearchChange(value: string): void {
    this.searchChanged.next(value);
  }

  protected onStatusFilterChange(value: FormularyStatus | null): void {
    this.statusFilter.set(value);
    this.load();
  }

  protected onAsOfChange(value: Date | null): void {
    this.asOf.set(value);
    this.load();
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

  protected openDecision(): void {
    this.resetDecision();
    this.decisionVisible.set(true);
  }

  protected resetDecision(): void {
    this.errorMessage.set(null);
    this.decisionForm.reset({ status: 'Formulary', effectiveFrom: new Date(), requiresApproval: false });
    this.selectedMedication.set(null);
  }

  protected showHistory(entry: FormularyEntry): void {
    this.formularyService.history(entry.medicationConceptId).subscribe({
      next: (rows) => {
        this.history.set(rows);
        this.historyVisible.set(true);
      },
      error: () => this.toastService.error(this.translate.instant('formulary.historyError')),
    });
  }

  protected openAmend(entry: FormularyEntry): void {
    this.amendReviewDate.set(entry.reviewDate ? fromIsoDate(entry.reviewDate) : null);
    this.amendReference.set(entry.decisionReference ?? '');
    this.amendRationale.set(entry.rationaleNotes ?? '');
    this.amendError.set(null);
    this.amendTarget.set(entry);
  }

  protected saveAmend(): void {
    const target = this.amendTarget();

    if (!target) {
      return;
    }

    this.saving.set(true);
    this.amendError.set(null);

    this.formularyService
      .amend(target.id, {
        reviewDate: toIsoDate(this.amendReviewDate()),
        decisionReference: this.amendReference().trim() || null,
        rationaleNotes: this.amendRationale().trim() || null,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.amendTarget.set(null);
          this.toastService.success(this.translate.instant('formulary.amendedToast'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.saving.set(false);
          this.amendError.set(error?.message || this.translate.instant('formulary.saveError'));
        },
      });
  }

  protected saveDecision(): void {
    const medication = this.selectedMedication();
    const value = this.decisionForm.getRawValue();

    const effectiveFrom = toIsoDate(value.effectiveFrom);

    if (this.decisionForm.invalid || !medication || !effectiveFrom) {
      return;
    }

    const request: RecordFormularyDecisionRequest = {
      medicationConceptId: medication.id,
      status: value.status,
      effectiveFrom,
      requiresApproval: value.requiresApproval,
      reviewDate: toIsoDate(value.reviewDate),
      decisionReference: value.decisionReference || null,
      rationaleNotes: value.rationaleNotes || null,
      restrictions: [],
    };

    this.errorMessage.set(null);
    this.saving.set(true);

    this.formularyService.recordDecision(request, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('formulary.decisionRecordedToast'));
        this.saving.set(false);
        this.decisionVisible.set(false);
        this.resetDecision();
        this.load();
      },
      error: (error: { message?: string }) => {
        // The most common rejection is a supersession dated on or before the current decision, and
        // the server phrases that better than a generic message would.
        this.errorMessage.set(error?.message || this.translate.instant('formulary.saveError'));
        this.saving.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);
    this.formularyService
      .list({
        search: this.search() || null,
        status: this.statusFilter() ?? undefined,
        asOf: toIsoDate(this.asOf()) ?? undefined,
      })
      .subscribe({
        next: (rows) => {
          this.entries.set(rows);
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('formulary.loadError'));
          this.loading.set(false);
        },
      });
  }
}

function toIsoDate(value: Date | null): string | null {
  if (!value) {
    return null;
  }

  const month = `${value.getMonth() + 1}`.padStart(2, '0');
  const day = `${value.getDate()}`.padStart(2, '0');

  return `${value.getFullYear()}-${month}-${day}`;
}

/** A plain calendar date from the API as a local Date for the picker -- never through UTC. */
function fromIsoDate(value: string): Date {
  const [year, month, day] = value.split('-').map(Number);
  return new Date(year, month - 1, day);
}
