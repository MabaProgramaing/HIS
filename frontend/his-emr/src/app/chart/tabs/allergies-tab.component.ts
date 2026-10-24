import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, ConfirmDialogService, InputComponent, ToastService } from '@greenland/his-shared';
import {
  ALLERGY_CATEGORY_OPTIONS,
  ALLERGY_CRITICALITY_OPTIONS,
  ALLERGY_SEVERITY_OPTIONS,
  ALLERGY_VERIFICATION_STATUS_OPTIONS,
  Allergy,
  AllergyCategory,
  AllergyCriticality,
  AllergySeverity,
  AllergyStatus,
  AllergyVerificationStatus,
} from '../../allergies/allergy.models';
import { AllergyService } from '../../allergies/allergy.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { severityTone } from '../../shared/clinical-status';
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe } from '../../shared/local-time';

/**
 * Screen 09 -- allergies. Active reactions are the safety-critical half of this screen, so they
 * lead and carry severity emphasis; inactive and resolved entries stay available but visually
 * demoted (spec §20, §79). Recording is a deliberate action rather than a permanently open form,
 * and nothing here deletes: an allergy is resolved, inactivated or marked entered-in-error so the
 * clinical record keeps its history (spec §78).
 */
@Component({
  selector: 'his-emr-allergies-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, 
    InputTextModule,
    ReactiveFormsModule,
    ButtonComponent,
    InputComponent,
    SelectModule,
    TableModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="allergies-tab">
      <his-emr-section [heading]="'emr.s.activeAllergies' | translate" [count]="loading() ? null : activeAllergies().length">
        <gl-button section-actions variant="secondary" (pressed)="toggleForm()">
          {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordAllergy2' | translate) }}
        </gl-button>

        @if (formOpen()) {
          <form class="allergies-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
            <label class="allergies-tab__field" for="allergies-tab-category">
              {{ 'emr.s.category' | translate }}
              <p-select inputId="allergies-tab-category" formControlName="category" [options]="categoryOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <his-emr-clinical-lookup
              [source]="allergenSource"
              [label]="'emr.s.allergen' | translate"
              [required]="true"
              [item]="allergenItem()"
              (itemChange)="allergenItem.set($event)"
            />
            @if (!allergenItem()) {
              <gl-input [label]="'emr.s.allergenOtherNotInCatalog' | translate" formControlName="allergen" />
            }

            <his-emr-clinical-lookup
              [source]="reactionSource"
              [label]="'emr.s.reaction' | translate"
              [item]="reactionItem()"
              (itemChange)="reactionItem.set($event)"
            />
            @if (!reactionItem()) {
              <gl-input [label]="'emr.s.reactionOtherNotInCatalog' | translate" formControlName="reactionDescription" />
            }

            <label class="allergies-tab__field" for="allergies-tab-severity">
              {{ 'emr.s.severity' | translate }}
              <p-select inputId="allergies-tab-severity" formControlName="severity" [options]="severityOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="allergies-tab__field" for="allergies-tab-criticality">
              {{ 'emr.s.criticality' | translate }}
              <p-select inputId="allergies-tab-criticality" formControlName="criticality" [options]="criticalityOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="allergies-tab__field" for="allergies-tab-verification">
              {{ 'emr.s.verification' | translate }}
              <p-select inputId="allergies-tab-verification" formControlName="verificationStatus" [options]="verificationOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>

            <label class="allergies-tab__field">
              {{ 'emr.s.onsetDate' | translate }}
              <input pInputText type="date" formControlName="onsetDate" />
            </label>

            <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />
            <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordAllergy' | translate }}</gl-button>
          </form>
        }

        @if (loading()) {
          <p class="allergies-tab__meta">{{ 'emr.s.loadingAllergies' | translate }}</p>
        } @else if (activeAllergies().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noActiveAllergiesRecordedForThisPatient' | translate"
            [hint]="'emr.s.allergiesEmptyHint' | translate"
            [actionLabel]="formOpen() ? null : ('emr.s.recordAllergy2' | translate)"
            (action)="toggleForm()"
          />
        } @else {
          <p-table [value]="activeAllergies()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.allergen' | translate }}</th>
                <th>{{ 'emr.s.category' | translate }}</th>
                <th>{{ 'emr.s.reaction' | translate }}</th>
                <th>{{ 'emr.s.severity' | translate }}</th>
                <th>{{ 'emr.s.criticality' | translate }}</th>
                <th>{{ 'emr.s.verification' | translate }}</th>
                <th>{{ 'emr.s.recorded' | translate }}</th>
                <th class="allergies-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-allergy>
              <tr [class.gl-row--critical]="isSevere(allergy)">
                <td class="allergies-tab__allergen">{{ allergy.allergen }}</td>
                <td>{{ allergy.category | emrEnum }}</td>
                <td>{{ allergy.reactionDescription }}</td>
                <td><his-emr-status-badge [value]="allergy.severity" kind="severity" /></td>
                <td><his-emr-status-badge [value]="allergy.criticality" kind="severity" /></td>
                <td><his-emr-status-badge [value]="allergy.verificationStatus" /></td>
                <td>{{ allergy.recordedAt | emrWhen: 'date' }}</td>
                <td class="allergies-tab__actions-col">
                  @if (allergy.verificationStatus === 'Unconfirmed') {
                    <gl-button variant="secondary" (pressed)="verify(allergy)">{{ 'emr.s.verify' | translate }}</gl-button>
                  }
                  <gl-button variant="secondary" (pressed)="resolve(allergy)">{{ 'emr.s.resolve' | translate }}</gl-button>
                  <gl-button variant="secondary" (pressed)="markEnteredInError(allergy)">{{ 'emr.s.enteredInError' | translate }}</gl-button>
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (pastAllergies().length > 0) {
        <his-emr-section [heading]="'emr.s.resolvedInactive' | translate" [count]="pastAllergies().length">
          <gl-button section-actions variant="secondary" (pressed)="showPast.set(!showPast())">
            {{ showPast() ? ('emr.s.hide' | translate) : ('emr.s.show' | translate) }}
          </gl-button>
          @if (showPast()) {
            <p-table [value]="pastAllergies()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.allergen' | translate }}</th>
                  <th>{{ 'emr.s.reaction' | translate }}</th>
                  <th>{{ 'emr.s.severity' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th>{{ 'emr.s.verification' | translate }}</th>
                  <th>{{ 'emr.s.recorded' | translate }}</th>
                  <th class="allergies-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-allergy>
                <tr class="gl-row--inactive">
                  <td>{{ allergy.allergen }}</td>
                  <td>{{ allergy.reactionDescription }}</td>
                  <td><his-emr-status-badge [value]="allergy.severity" kind="severity" /></td>
                  <td><his-emr-status-badge [value]="allergy.status" /></td>
                  <td><his-emr-status-badge [value]="allergy.verificationStatus" /></td>
                  <td>{{ allergy.recordedAt | emrWhen: 'date' }}</td>
                  <td class="allergies-tab__actions-col">
                    <gl-button variant="secondary" (pressed)="reactivate(allergy)">{{ 'emr.s.reactivate' | translate }}</gl-button>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>
      }
    </div>
  `,
})
export class AllergiesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  /** Lets the chart refresh the banner when the allergy list changes (spec §7). */
  readonly allergiesChanged = output<void>();

  private readonly allergyService = inject(AllergyService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly allergies = signal<Allergy[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly showPast = signal(false);

  protected readonly activeAllergies = computed(() => this.allergies().filter((allergy) => allergy.status === 'Active'));
  protected readonly pastAllergies = computed(() => this.allergies().filter((allergy) => allergy.status !== 'Active'));

  protected readonly categoryOptions = ALLERGY_CATEGORY_OPTIONS;
  protected readonly severityOptions = ALLERGY_SEVERITY_OPTIONS;
  protected readonly criticalityOptions = ALLERGY_CRITICALITY_OPTIONS;
  protected readonly verificationOptions = ALLERGY_VERIFICATION_STATUS_OPTIONS;

  protected readonly allergenSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'allergen' };
  protected readonly reactionSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'allergy-reaction' };
  protected readonly allergenItem = signal<ClinicalLookupItem | null>(null);
  protected readonly reactionItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    category: ['Medication' as AllergyCategory, Validators.required],
    allergen: [''],
    reactionDescription: [''],
    severity: ['Mild' as AllergySeverity, Validators.required],
    criticality: ['Low' as AllergyCriticality, Validators.required],
    verificationStatus: ['Unconfirmed' as AllergyVerificationStatus, Validators.required],
    onsetDate: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected isSevere(allergy: Allergy): boolean {
    return severityTone(allergy.severity) === 'danger' || allergy.criticality === 'High';
  }

  protected toggleForm(): void {
    this.formOpen.set(!this.formOpen());
  }

  protected canRecord(): boolean {
    const value = this.form.getRawValue();
    const hasAllergen = this.allergenItem() !== null || value.allergen.trim().length > 0;
    const hasReaction = this.reactionItem() !== null || value.reactionDescription.trim().length > 0;
    return this.form.valid && hasAllergen && hasReaction;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.allergyService
      .record({
        patientId: this.patientId,
        category: value.category,
        allergen: this.allergenItem() ? null : value.allergen,
        reactionDescription: this.reactionItem() ? null : value.reactionDescription,
        allergenItemId: this.allergenItem()?.id ?? null,
        reactionItemId: this.reactionItem()?.id ?? null,
        severity: value.severity,
        criticality: value.criticality,
        verificationStatus: value.verificationStatus,
        onsetDate: value.onsetDate || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Allergy recorded.');
          this.allergenItem.set(null);
          this.reactionItem.set(null);
          this.form.reset({
            category: 'Medication',
            allergen: '',
            reactionDescription: '',
            severity: 'Mild',
            criticality: 'Low',
            verificationStatus: 'Unconfirmed',
            onsetDate: '',
            notes: '',
          });
          this.recording.set(false);
          this.formOpen.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record allergy. The allergy was not saved — check the details and try again.');
          this.recording.set(false);
        },
      });
  }

  protected verify(allergy: Allergy): void {
    this.allergyService
      .updateClinicalDetails(allergy.id, {
        reactionDescription: allergy.reactionDescription,
        severity: allergy.severity,
        criticality: allergy.criticality,
        verificationStatus: 'Confirmed',
        notes: allergy.notes,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Allergy verified.');
          this.load();
        },
        error: () => this.toastService.error('Failed to verify the allergy. No change was saved.'),
      });
  }

  protected markEnteredInError(allergy: Allergy): void {
    this.confirmDialogService
      .confirm({
        title: 'Mark allergy as entered in error',
        message: `“${allergy.allergen}” will be inactivated and flagged as entered in error. The record stays on the chart history.`,
        confirmLabel: 'Mark entered in error',
        variant: 'danger',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.allergyService
          .updateClinicalDetails(allergy.id, {
            reactionDescription: allergy.reactionDescription,
            severity: allergy.severity,
            criticality: allergy.criticality,
            verificationStatus: 'EnteredInError',
            notes: allergy.notes,
          })
          .subscribe({
            next: () => this.changeStatus(allergy, 'Inactive', 'Allergy marked as entered in error.'),
            error: () => this.toastService.error('Failed to update the allergy. No change was saved.'),
          });
      });
  }

  protected resolve(allergy: Allergy): void {
    this.changeStatus(allergy, 'Resolved', 'Allergy marked resolved.');
  }

  protected reactivate(allergy: Allergy): void {
    this.changeStatus(allergy, 'Active', 'Allergy reactivated.');
  }

  private changeStatus(allergy: Allergy, status: AllergyStatus, successMessage: string): void {
    this.allergyService.changeStatus(allergy.id, status).subscribe({
      next: () => {
        this.toastService.success(successMessage);
        this.load();
      },
      error: () => this.toastService.error('Failed to update the allergy status. No change was saved.'),
    });
  }

  private load(): void {
    this.loading.set(true);

    this.allergyService.listForPatient(this.patientId).subscribe({
      next: (allergies) => {
        this.allergies.set(allergies);
        this.loading.set(false);
        this.allergiesChanged.emit();
      },
      error: () => {
        this.toastService.error('Failed to load allergies.');
        this.loading.set(false);
      },
    });
  }
}
