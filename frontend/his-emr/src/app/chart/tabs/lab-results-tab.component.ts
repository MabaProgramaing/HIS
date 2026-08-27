import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import { CheckboxModule } from 'primeng/checkbox';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { LABORATORY_DOMAIN_OPTIONS, LaboratoryDomain, LaboratoryResult } from '../../laboratory-results/laboratory-result.models';
import { LaboratoryResultService } from '../../laboratory-results/laboratory-result.service';
import { ClinicalOrder } from '../../clinical-orders/clinical-order.models';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

@Component({
  selector: 'his-emr-lab-results-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, InputNumberModule, CheckboxModule, ClinicalLookupComponent],
  template: `
    <div class="lab-results-tab">
      <section class="lab-results-tab__form">
        <h2>Record Laboratory Result</h2>
        @if (laboratoryOrders().length === 0) {
          <p class="lab-results-tab__empty">Place a Laboratory order first (see the Orders tab).</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="record()">
            <label class="lab-results-tab__field" for="lab-results-tab-order">
              Order
              <p-select
                inputId="lab-results-tab-order"
                formControlName="clinicalOrderId"
                [options]="orderOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select order..."
              />
            </label>

            <label class="lab-results-tab__field" for="lab-results-tab-domain">
              Domain
              <p-select inputId="lab-results-tab-domain" formControlName="domain" [options]="domainOptions" />
            </label>

            <his-emr-clinical-lookup [source]="labTestSource" label="Test" [required]="true"
              [item]="labTestItem()" (itemChange)="onLabTestChange($event)" />
            @if (!labTestItem()) {
              <gl-input label="Test Name (other — not in catalog)" formControlName="testName" />
            }
            <gl-input label="Panel" formControlName="panel" />

            <label class="lab-results-tab__field" for="lab-results-tab-numeric">
              Numeric Result
              <p-inputnumber inputId="lab-results-tab-numeric" formControlName="numericResult" [minFractionDigits]="0" [maxFractionDigits]="4" />
            </label>

            <gl-input label="Text Result (if not numeric)" formControlName="textResult" />
            <gl-input label="Unit" formControlName="unit" />
            <gl-input label="Reference Range" formControlName="referenceRange" />

            <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-abnormal">
              <p-checkbox inputId="lab-results-tab-abnormal" formControlName="abnormalFlag" [binary]="true" />
              Abnormal
            </label>

            <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-critical">
              <p-checkbox inputId="lab-results-tab-critical" formControlName="criticalFlag" [binary]="true" />
              Critical
            </label>

            <gl-input label="Interpretation" formControlName="interpretation" />
            <gl-input label="Performing Laboratory" formControlName="performingLaboratory" />

            <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Result</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Laboratory Results</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (results().length === 0) {
          <p class="lab-results-tab__empty">No laboratory results recorded.</p>
        } @else {
          <p-table [value]="results()">
            <ng-template #header>
              <tr><th>Date</th><th>Test</th><th>Result</th><th>Flags</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-result>
              <tr [class.lab-results-tab__row--critical]="result.criticalFlag" [class.lab-results-tab__row--abnormal]="result.abnormalFlag">
                <td>{{ result.resultedAt ? (result.resultedAt | slice: 0 : 10) : '—' }}</td>
                <td>{{ result.testName }}</td>
                <td>{{ result.numericResult ?? result.textResult ?? '—' }} {{ result.unit }}</td>
                <td>
                  @if (result.criticalFlag) {
                    <span>CRITICAL</span>
                  }
                  @if (result.abnormalFlag) {
                    <span>Abnormal</span>
                  }
                </td>
                <td>{{ result.status }}</td>
                <td>
                  @if (result.status === 'Preliminary') {
                    <gl-button variant="secondary" (pressed)="verify(result)">Verify</gl-button>
                  }
                  @if (result.status === 'Final') {
                    <gl-button variant="secondary" (pressed)="openCorrectForm(result)">Correct</gl-button>
                  }
                  @if (result.criticalFlag && !result.criticalAcknowledgedAt) {
                    <gl-button variant="danger" (pressed)="acknowledgeCritical(result)">Acknowledge Critical</gl-button>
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

      @if (correctingResult(); as result) {
        <section class="lab-results-tab__inline-form">
          <h3>Correct Result — {{ result.testName }}</h3>
          <form [formGroup]="correctForm" (ngSubmit)="submitCorrect(result.id)">
            <label class="lab-results-tab__field" for="lab-results-tab-correct-numeric">
              Numeric Result
              <p-inputnumber inputId="lab-results-tab-correct-numeric" formControlName="numericResult" [minFractionDigits]="0" [maxFractionDigits]="4" />
            </label>

            <gl-input label="Text Result (if not numeric)" formControlName="textResult" />

            <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-correct-abnormal">
              <p-checkbox inputId="lab-results-tab-correct-abnormal" formControlName="abnormalFlag" [binary]="true" />
              Abnormal
            </label>

            <label class="lab-results-tab__field lab-results-tab__field--inline" for="lab-results-tab-correct-critical">
              <p-checkbox inputId="lab-results-tab-correct-critical" formControlName="criticalFlag" [binary]="true" />
              Critical
            </label>

            <gl-input label="Interpretation" formControlName="interpretation" />
            <gl-input label="Comments" formControlName="comments" />

            <gl-button [loading]="correcting()" [disabled]="correctForm.invalid" (pressed)="submitCorrect(result.id)">Submit Correction</gl-button>
            <gl-button variant="secondary" (pressed)="correctingResult.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class LabResultsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly resultService = inject(LaboratoryResultService);
  private readonly orderService = inject(ClinicalOrderService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly results = signal<LaboratoryResult[]>([]);
  protected readonly laboratoryOrders = signal<ClinicalOrder[]>([]);
  protected readonly loading = signal(false);
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly correctingResult = signal<LaboratoryResult | null>(null);
  protected readonly correcting = signal(false);

  protected readonly domainOptions = LABORATORY_DOMAIN_OPTIONS;

  protected readonly labTestSource: ClinicalLookupSource = { kind: 'lab-tests' };
  protected readonly labTestItem = signal<ClinicalLookupItem | null>(null);

  protected readonly orderOptions = computed(() =>
    this.laboratoryOrders().map((order) => ({ label: `${order.orderedAt.slice(0, 10)} — ${order.clinicalIndication}`, value: order.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    clinicalOrderId: [null as string | null, Validators.required],
    domain: ['Chemistry' as LaboratoryDomain, Validators.required],
    testName: [''],
    panel: [''],
    numericResult: [null as number | null],
    textResult: [''],
    unit: [''],
    referenceRange: [''],
    abnormalFlag: [false],
    criticalFlag: [false],
    interpretation: [''],
    performingLaboratory: [''],
  });

  protected readonly correctForm = this.formBuilder.nonNullable.group({
    numericResult: [null as number | null],
    textResult: [''],
    abnormalFlag: [false],
    criticalFlag: [false],
    interpretation: [''],
    comments: [''],
  });

  ngOnInit(): void {
    this.load(true);

    this.orderService.listForPatient(this.patientId, null, 50, 'Laboratory').subscribe((page) => {
      this.laboratoryOrders.set([...page.items]);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected onLabTestChange(item: ClinicalLookupItem | null): void {
    this.labTestItem.set(item);
  }

  protected canRecord(): boolean {
    const hasTest = this.labTestItem() !== null || this.form.getRawValue().testName.trim().length > 0;
    return this.form.valid && hasTest;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.clinicalOrderId) {
      return;
    }

    this.recording.set(true);

    this.resultService
      .record({
        patientId: this.patientId,
        clinicalOrderId: value.clinicalOrderId,
        domain: value.domain,
        testName: this.labTestItem() ? null : value.testName,
        labTestDefinitionId: this.labTestItem()?.id ?? null,
        panel: value.panel || null,
        specimenInfo: null,
        collectedAt: null,
        resultedAt: new Date().toISOString(),
        numericResult: value.numericResult,
        textResult: value.textResult || null,
        unit: value.unit || null,
        referenceRange: value.referenceRange || null,
        abnormalFlag: value.abnormalFlag,
        criticalFlag: value.criticalFlag,
        interpretation: value.interpretation || null,
        performingLaboratory: value.performingLaboratory || null,
        comments: null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Laboratory result recorded.');
          this.labTestItem.set(null);
          this.form.reset({
            clinicalOrderId: null,
            domain: 'Chemistry',
            testName: '',
            panel: '',
            numericResult: null,
            textResult: '',
            unit: '',
            referenceRange: '',
            abnormalFlag: false,
            criticalFlag: false,
            interpretation: '',
            performingLaboratory: '',
          });
          this.recording.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to record laboratory result.');
          this.recording.set(false);
        },
      });
  }

  protected verify(result: LaboratoryResult): void {
    this.resultService.verify(result.id).subscribe({
      next: () => {
        this.toastService.success('Result verified.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to verify result.'),
    });
  }

  protected openCorrectForm(result: LaboratoryResult): void {
    this.correctForm.reset({
      numericResult: result.numericResult,
      textResult: result.textResult ?? '',
      abnormalFlag: result.abnormalFlag,
      criticalFlag: result.criticalFlag,
      interpretation: result.interpretation ?? '',
      comments: '',
    });
    this.correctingResult.set(result);
  }

  protected submitCorrect(id: string): void {
    if (this.correctForm.invalid) {
      return;
    }

    const value = this.correctForm.getRawValue();
    this.correcting.set(true);

    this.resultService
      .correct(id, {
        numericResult: value.numericResult,
        textResult: value.textResult || null,
        abnormalFlag: value.abnormalFlag,
        criticalFlag: value.criticalFlag,
        interpretation: value.interpretation || null,
        comments: value.comments || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Result corrected.');
          this.correcting.set(false);
          this.correctingResult.set(null);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to correct result.');
          this.correcting.set(false);
        },
      });
  }

  protected acknowledgeCritical(result: LaboratoryResult): void {
    this.resultService.acknowledgeCritical(result.id).subscribe({
      next: () => {
        this.toastService.success('Critical result acknowledged.');
        this.load(true);
      },
      error: () => this.toastService.error('Failed to acknowledge critical result.'),
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.results.set([]);
    }

    this.loading.set(true);

    this.resultService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.results.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load laboratory results.');
        this.loading.set(false);
      },
    });
  }
}
