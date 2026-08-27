import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { DiagnosisStatus, DIAGNOSIS_TYPE_OPTIONS, Diagnosis, DiagnosisType } from '../../diagnoses/diagnosis.models';
import { DiagnosisService } from '../../diagnoses/diagnosis.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-diagnoses-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="diagnoses-tab">
      <section class="diagnoses-tab__form">
        <h2>Add Diagnosis</h2>
        @if (encounters().length === 0) {
          <p class="diagnoses-tab__empty">Open an encounter first before recording a diagnosis.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="addDiagnosis()">
            <label class="diagnoses-tab__field" for="diagnoses-tab-encounter">
              Encounter
              <p-select
                inputId="diagnoses-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <label class="diagnoses-tab__field" for="diagnoses-tab-type">
              Diagnosis Type
              <p-select inputId="diagnoses-tab-type" formControlName="diagnosisType" [options]="diagnosisTypeOptions" />
            </label>

            <his-emr-clinical-lookup [source]="diagnosisSource" label="Diagnosis (ICD)" [required]="true"
              [item]="diagnosisItem()" (itemChange)="diagnosisItem.set($event)" />
            @if (!diagnosisItem()) {
              <gl-input label="Code System (other — e.g. ICD-11)" formControlName="codeSystem" />
              <gl-input label="Code (other)" formControlName="code" />
              <gl-input label="Code Display (other)" formControlName="codeDisplay" />
            }
            <gl-input label="Clinical Text" formControlName="clinicalText" />

            <gl-button [loading]="adding()" [disabled]="!canAdd()" (pressed)="addDiagnosis()">
              Add Diagnosis
            </gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Diagnoses</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (diagnoses().length === 0) {
          <p class="diagnoses-tab__empty">No diagnoses recorded.</p>
        } @else {
          <p-table [value]="diagnoses()">
            <ng-template #header>
              <tr><th>Date</th><th>Type</th><th>Code</th><th>Clinical Text</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-diagnosis>
              <tr>
                <td>{{ diagnosis.diagnosedAt | slice: 0 : 10 }}</td>
                <td>{{ diagnosis.diagnosisType }}</td>
                <td>{{ diagnosis.codeSystem }}:{{ diagnosis.code }}</td>
                <td>{{ diagnosis.clinicalText }}</td>
                <td>{{ diagnosis.status }}</td>
                <td>
                  @if (diagnosis.status === 'Active') {
                    <gl-button variant="secondary" (pressed)="updateStatus(diagnosis, 'Resolved')">Resolve</gl-button>
                    <gl-button variant="ghost" (pressed)="updateStatus(diagnosis, 'RuledOut')">Rule Out</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>
    </div>
  `,
})
export class DiagnosesTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly diagnosisService = inject(DiagnosisService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly diagnoses = signal<Diagnosis[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly adding = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly diagnosisTypeOptions = DIAGNOSIS_TYPE_OPTIONS;

  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly diagnosisItem = signal<ClinicalLookupItem | null>(null);
  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    diagnosisType: ['Working' as DiagnosisType, Validators.required],
    codeSystem: [''],
    code: [''],
    codeDisplay: [''],
    clinicalText: ['', Validators.required],
  });

  ngOnInit(): void {
    this.load(true);

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });
  }

  protected updateStatus(diagnosis: Diagnosis, status: DiagnosisStatus): void {
    this.diagnosisService.updateStatus(diagnosis.id, status).subscribe({
      next: () => {
        this.toastService.success(status === 'Resolved' ? 'Diagnosis resolved.' : 'Diagnosis ruled out.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to update the diagnosis status.'),
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canAdd(): boolean {
    const value = this.form.getRawValue();
    const hasCode = this.diagnosisItem() !== null
      || (value.codeSystem.trim().length > 0 && value.code.trim().length > 0 && value.codeDisplay.trim().length > 0);
    return this.form.valid && hasCode;
  }

  protected addDiagnosis(): void {
    if (!this.canAdd()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.adding.set(true);

    this.diagnosisService
      .add({
        patientId: this.patientId,
        encounterId: value.encounterId,
        codeSystem: this.diagnosisItem() ? null : value.codeSystem,
        code: this.diagnosisItem() ? null : value.code,
        codeDisplay: this.diagnosisItem() ? null : value.codeDisplay,
        clinicalText: value.clinicalText,
        diagnosisType: value.diagnosisType,
        problemId: null,
        providerId: null,
        diagnosisDefinitionId: this.diagnosisItem()?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Diagnosis added.');
          this.diagnosisItem.set(null);
          this.form.reset({
            encounterId: null,
            diagnosisType: 'Working',
            codeSystem: '',
            code: '',
            codeDisplay: '',
            clinicalText: '',
          });
          this.adding.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to add diagnosis.');
          this.adding.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.diagnoses.set([]);
    }

    this.loading.set(true);

    this.diagnosisService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.diagnoses.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load diagnoses.');
        this.loading.set(false);
      },
    });
  }
}
