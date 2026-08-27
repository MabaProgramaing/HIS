import { ChangeDetectionStrategy, Component, Input, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  ALLERGY_CATEGORY_OPTIONS,
  ALLERGY_CRITICALITY_OPTIONS,
  ALLERGY_SEVERITY_OPTIONS,
  ALLERGY_VERIFICATION_STATUS_OPTIONS,
  Allergy,
  AllergyCategory,
  AllergyCriticality,
  AllergySeverity,
  AllergyVerificationStatus,
} from '../../allergies/allergy.models';
import { AllergyService } from '../../allergies/allergy.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-allergies-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="allergies-tab">
      <section class="allergies-tab__form">
        <h2>Record Allergy</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
          <label class="allergies-tab__field" for="allergies-tab-category">
            Category
            <p-select inputId="allergies-tab-category" formControlName="category" [options]="categoryOptions" />
          </label>

          <his-emr-clinical-lookup [source]="allergenSource" label="Allergen" [required]="true"
            [item]="allergenItem()" (itemChange)="allergenItem.set($event)" />
          @if (!allergenItem()) {
            <gl-input label="Allergen (other — not in catalog)" formControlName="allergen" />
          }
          <his-emr-clinical-lookup [source]="reactionSource" label="Reaction"
            [item]="reactionItem()" (itemChange)="reactionItem.set($event)" />
          @if (!reactionItem()) {
            <gl-input label="Reaction (other — not in catalog)" formControlName="reactionDescription" />
          }

          <label class="allergies-tab__field" for="allergies-tab-severity">
            Severity
            <p-select inputId="allergies-tab-severity" formControlName="severity" [options]="severityOptions" />
          </label>

          <label class="allergies-tab__field" for="allergies-tab-criticality">
            Criticality
            <p-select inputId="allergies-tab-criticality" formControlName="criticality" [options]="criticalityOptions" />
          </label>

          <label class="allergies-tab__field" for="allergies-tab-verification">
            Verification
            <p-select inputId="allergies-tab-verification" formControlName="verificationStatus" [options]="verificationOptions" />
          </label>

          <label class="allergies-tab__field">
            Onset Date
            <input pInputText type="date" formControlName="onsetDate" />
          </label>

          <gl-input label="Notes" formControlName="notes" />
          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Allergy</gl-button>
        </form>
      </section>

      <section>
        <h2>Allergies</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (allergies().length === 0) {
          <p class="allergies-tab__empty">No allergies recorded.</p>
        } @else {
          <p-table [value]="allergies()">
            <ng-template #header>
              <tr><th>Allergen</th><th>Category</th><th>Reaction</th><th>Severity</th><th>Criticality</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-allergy>
              <tr [class.allergies-tab__row--critical]="allergy.criticality === 'High'">
                <td>{{ allergy.allergen }}</td>
                <td>{{ allergy.category }}</td>
                <td>{{ allergy.reactionDescription }}</td>
                <td>{{ allergy.severity }}</td>
                <td>{{ allergy.criticality }}</td>
                <td>{{ allergy.status }}</td>
                <td>
                  @if (allergy.status === 'Active') {
                    <gl-button variant="secondary" (pressed)="resolve(allergy)">Resolve</gl-button>
                  } @else if (allergy.status === 'Resolved') {
                    <gl-button variant="secondary" (pressed)="reactivate(allergy)">Reactivate</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </section>
    </div>
  `,
})
export class AllergiesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly allergyService = inject(AllergyService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly allergies = signal<Allergy[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);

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
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record allergy.');
          this.recording.set(false);
        },
      });
  }

  protected resolve(allergy: Allergy): void {
    this.allergyService.changeStatus(allergy.id, 'Resolved').subscribe({
      next: () => {
        this.toastService.success('Allergy marked resolved.');
        this.load();
      },
      error: () => this.toastService.error('Failed to update allergy status.'),
    });
  }

  protected reactivate(allergy: Allergy): void {
    this.allergyService.changeStatus(allergy.id, 'Active').subscribe({
      next: () => {
        this.toastService.success('Allergy reactivated.');
        this.load();
      },
      error: () => this.toastService.error('Failed to update allergy status.'),
    });
  }

  private load(): void {
    this.loading.set(true);

    this.allergyService.listForPatient(this.patientId).subscribe({
      next: (allergies) => {
        this.allergies.set(allergies);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load allergies.');
        this.loading.set(false);
      },
    });
  }
}
