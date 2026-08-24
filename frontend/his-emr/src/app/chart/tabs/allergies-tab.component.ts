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

@Component({
  selector: 'his-emr-allergies-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule],
  template: `
    <div class="allergies-tab">
      <section class="allergies-tab__form">
        <h2>Record Allergy</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
          <label class="allergies-tab__field" for="allergies-tab-category">
            Category
            <p-select inputId="allergies-tab-category" formControlName="category" [options]="categoryOptions" />
          </label>

          <gl-input label="Allergen" formControlName="allergen" />
          <gl-input label="Reaction" formControlName="reactionDescription" />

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
          <gl-button [loading]="recording()" [disabled]="form.invalid" (pressed)="record()">Record Allergy</gl-button>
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

  protected readonly form = this.formBuilder.nonNullable.group({
    category: ['Medication' as AllergyCategory, Validators.required],
    allergen: ['', Validators.required],
    reactionDescription: ['', Validators.required],
    severity: ['Mild' as AllergySeverity, Validators.required],
    criticality: ['Low' as AllergyCriticality, Validators.required],
    verificationStatus: ['Unconfirmed' as AllergyVerificationStatus, Validators.required],
    onsetDate: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected record(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.allergyService
      .record({
        patientId: this.patientId,
        category: value.category,
        allergen: value.allergen,
        reactionDescription: value.reactionDescription,
        severity: value.severity,
        criticality: value.criticality,
        verificationStatus: value.verificationStatus,
        onsetDate: value.onsetDate || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Allergy recorded.');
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
