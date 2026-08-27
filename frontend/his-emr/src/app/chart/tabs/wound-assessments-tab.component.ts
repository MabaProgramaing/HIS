import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { InputNumberModule } from 'primeng/inputnumber';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { WoundAssessment } from '../../wound-assessments/wound-assessment.models';
import { WoundAssessmentService } from '../../wound-assessments/wound-assessment.service';
import { LATERALITY_OPTIONS, Laterality } from '../../imaging-studies/imaging-study.models';

import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';

@Component({
  selector: 'his-emr-wound-assessments-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, InputNumberModule, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="wound-assessments-tab">
      <his-emr-section heading="Wound assessments" [count]="loading() ? null : assessments().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? 'Cancel' : 'Record assessment' }}
          </gl-button>
        }

        @if (formOpen()) {
        <div class="wound-assessments-tab__form-wrapper">
        <h2>Record Wound Assessment</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
          <gl-input label="Location" formControlName="location" />

          <label class="wound-assessments-tab__field" for="wound-tab-laterality">
            Laterality
            <p-select inputId="wound-tab-laterality" formControlName="laterality" [options]="lateralityOptions" />
          </label>

          <his-emr-clinical-lookup [source]="woundTypeSource" label="Wound Type" [required]="true"
            [item]="woundTypeItem()" (itemChange)="woundTypeItem.set($event)" />
          @if (!woundTypeItem()) {
            <gl-input label="Wound Type (other — free text)" formControlName="woundType" />
          }
          <his-emr-clinical-lookup [source]="stageSource" label="Stage"
            [item]="stageItem()" (itemChange)="stageItem.set($event)" />
          @if (!stageItem()) {
            <gl-input label="Stage (other — free text)" formControlName="stage" />
          }

          <label class="wound-assessments-tab__field" for="wound-tab-length">
            Length (cm)
            <p-inputnumber inputId="wound-tab-length" formControlName="lengthCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
          </label>

          <label class="wound-assessments-tab__field" for="wound-tab-width">
            Width (cm)
            <p-inputnumber inputId="wound-tab-width" formControlName="widthCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
          </label>

          <label class="wound-assessments-tab__field" for="wound-tab-depth">
            Depth (cm)
            <p-inputnumber inputId="wound-tab-depth" formControlName="depthCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
          </label>

          <gl-input label="Appearance" formControlName="appearance" />
          <gl-input label="Exudate" formControlName="exudate" />
          <gl-input label="Odor" formControlName="odor" />
          <gl-input label="Surrounding Skin" formControlName="surroundingSkin" />

          <label class="wound-assessments-tab__field" for="wound-tab-pain">
            Pain (0-10)
            <p-inputnumber inputId="wound-tab-pain" formControlName="pain" [min]="0" [max]="10" />
          </label>

          <gl-input label="Treatment" formControlName="treatment" />
          <gl-input label="Dressing" formControlName="dressing" />

          <label class="wound-assessments-tab__field">
            Follow-Up Date
            <input pInputText type="date" formControlName="followUpDate" />
          </label>

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">Record Assessment</gl-button>
        </form>
        </div>
        }

        @if (loading() && assessments().length === 0) {
          <p class="wound-assessments-tab__meta">Loading wound assessments…</p>
        } @else if (assessments().length === 0) {
          <his-emr-empty
            message="No wound assessments recorded."
            hint="Serial measurements are what show whether a wound is healing — record site, type, stage and size each time."
            [actionLabel]="canWrite() && !formOpen() ? 'Record assessment' : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="assessments()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>Date</th>
                <th>Site</th>
                <th>Type</th>
                <th>Stage</th>
                <th>Size L×W×D (cm)</th>
                <th>Appearance</th>
                <th>Exudate</th>
                <th>Surrounding skin</th>
                <th>Treatment</th>
                <th>Dressing</th>
                <th>Pain</th>
              </tr>
            </ng-template>
            <ng-template #body let-assessment>
              <tr>
                <td>{{ assessment.assessedAt | slice: 0 : 10 }}</td>
                <td class="wound-assessments-tab__name">{{ assessment.location }} ({{ assessment.laterality }})</td>
                <td>{{ assessment.woundType }}</td>
                <td>{{ assessment.stage ?? '—' }}</td>
                <td class="gl-numeric">
                  {{ assessment.lengthCm ?? '—' }}×{{ assessment.widthCm ?? '—' }}×{{ assessment.depthCm ?? '—' }}
                </td>
                <td>{{ assessment.appearance ?? '—' }}</td>
                <td>{{ assessment.exudate ?? '—' }}</td>
                <td>{{ assessment.surroundingSkin ?? '—' }}</td>
                <td>{{ assessment.treatment ?? '—' }}</td>
                <td>{{ assessment.dressing ?? '—' }}</td>
                <td class="gl-numeric">{{ assessment.pain ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load older assessments</gl-button>
          }
        }
      </his-emr-section>
    </div>
  `,
})
export class WoundAssessmentsTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly assessmentService = inject(WoundAssessmentService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly assessments = signal<WoundAssessment[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:wound-assessments:write'));
  protected readonly recording = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly lateralityOptions = LATERALITY_OPTIONS;

  private nextCursor: string | null = null;

  protected readonly woundTypeSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'wound-type' };
  protected readonly stageSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'wound-stage' };
  protected readonly woundTypeItem = signal<ClinicalLookupItem | null>(null);
  protected readonly stageItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    location: ['', Validators.required],
    laterality: ['NotApplicable' as Laterality, Validators.required],
    woundType: [''],
    stage: [''],
    lengthCm: [null as number | null],
    widthCm: [null as number | null],
    depthCm: [null as number | null],
    appearance: [''],
    exudate: [''],
    odor: [''],
    surroundingSkin: [''],
    pain: [null as number | null],
    treatment: [''],
    dressing: [''],
    followUpDate: [''],
  });

  ngOnInit(): void {
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canRecord(): boolean {
    const hasType = this.woundTypeItem() !== null || this.form.getRawValue().woundType.trim().length > 0;
    return this.form.valid && hasType;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.assessmentService
      .record({
        patientId: this.patientId,
        location: value.location,
        woundType: this.woundTypeItem() ? null : value.woundType,
        woundTypeItemId: this.woundTypeItem()?.id ?? null,
        stageItemId: this.stageItem()?.id ?? null,
        encounterId: null,
        anatomicalStructureId: null,
        laterality: value.laterality,
        lengthCm: value.lengthCm,
        widthCm: value.widthCm,
        depthCm: value.depthCm,
        stage: this.stageItem() ? null : (value.stage || null),
        appearance: value.appearance || null,
        exudate: value.exudate || null,
        odor: value.odor || null,
        surroundingSkin: value.surroundingSkin || null,
        pain: value.pain,
        treatment: value.treatment || null,
        dressing: value.dressing || null,
        followUpDate: value.followUpDate || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Wound assessment recorded.');
          this.woundTypeItem.set(null);
          this.stageItem.set(null);
          this.form.reset({
            location: '',
            laterality: 'NotApplicable',
            woundType: '',
            stage: '',
            lengthCm: null,
            widthCm: null,
            depthCm: null,
            appearance: '',
            exudate: '',
            odor: '',
            surroundingSkin: '',
            pain: null,
            treatment: '',
            dressing: '',
            followUpDate: '',
          });
          this.recording.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to record wound assessment.');
          this.recording.set(false);
        },
      });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.assessments.set([]);
    }

    this.loading.set(true);

    this.assessmentService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.assessments.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load wound assessments.');
        this.loading.set(false);
      },
    });
  }
}
