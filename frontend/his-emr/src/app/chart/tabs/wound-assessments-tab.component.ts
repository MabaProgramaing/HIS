import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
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
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe } from '../../shared/local-time';

@Component({
  selector: 'his-emr-wound-assessments-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, InputNumberModule, ClinicalLookupComponent, SectionCardComponent, EmptyStateComponent],
  template: `
    <div class="wound-assessments-tab">
      <his-emr-section [heading]="'emr.s.woundAssessments' | translate" [count]="loading() ? null : assessments().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordAssessment2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <div class="wound-assessments-tab__form-wrapper">
        <h2>{{ 'emr.s.recordWoundAssessment' | translate }}</h2>
        <form [formGroup]="form" (ngSubmit)="record()">
          <gl-input [label]="'emr.s.location' | translate" formControlName="location" />

          <label class="wound-assessments-tab__field" for="wound-tab-laterality">
            {{ 'emr.s.laterality' | translate }}
            <p-select inputId="wound-tab-laterality" formControlName="laterality" [options]="lateralityOptions">
              <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
              <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
            </p-select>
          </label>

          <his-emr-clinical-lookup [source]="woundTypeSource" [label]="'emr.s.woundType' | translate" [required]="true"
            [item]="woundTypeItem()" (itemChange)="woundTypeItem.set($event)" />
          @if (!woundTypeItem()) {
            <gl-input [label]="'emr.s.woundTypeOtherFreeText' | translate" formControlName="woundType" />
          }
          <his-emr-clinical-lookup [source]="stageSource" [label]="'emr.s.stage' | translate"
            [item]="stageItem()" (itemChange)="stageItem.set($event)" />
          @if (!stageItem()) {
            <gl-input [label]="'emr.s.stageOtherFreeText' | translate" formControlName="stage" />
          }

          <label class="wound-assessments-tab__field" for="wound-tab-length">
            {{ 'emr.s.lengthCm' | translate }}
            <p-inputnumber inputId="wound-tab-length" formControlName="lengthCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
          </label>

          <label class="wound-assessments-tab__field" for="wound-tab-width">
            {{ 'emr.s.widthCm' | translate }}
            <p-inputnumber inputId="wound-tab-width" formControlName="widthCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
          </label>

          <label class="wound-assessments-tab__field" for="wound-tab-depth">
            {{ 'emr.s.depthCm' | translate }}
            <p-inputnumber inputId="wound-tab-depth" formControlName="depthCm" [minFractionDigits]="1" [maxFractionDigits]="1" />
          </label>

          <gl-input [label]="'emr.s.appearance' | translate" formControlName="appearance" />
          <gl-input [label]="'emr.s.exudate' | translate" formControlName="exudate" />
          <gl-input [label]="'emr.s.odor' | translate" formControlName="odor" />
          <gl-input [label]="'emr.s.surroundingSkin' | translate" formControlName="surroundingSkin" />

          <label class="wound-assessments-tab__field" for="wound-tab-pain">
            {{ 'emr.s.pain010' | translate }}
            <p-inputnumber inputId="wound-tab-pain" formControlName="pain" [min]="0" [max]="10" />
          </label>

          <gl-input [label]="'emr.s.treatment' | translate" formControlName="treatment" />
          <gl-input [label]="'emr.s.dressing' | translate" formControlName="dressing" />

          <label class="wound-assessments-tab__field">
            {{ 'emr.s.followUpDate' | translate }}
            <input pInputText type="date" formControlName="followUpDate" />
          </label>

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordAssessment' | translate }}</gl-button>
        </form>
        </div>
        }

        @if (loading() && assessments().length === 0) {
          <p class="wound-assessments-tab__meta">{{ 'emr.s.loadingWoundAssessments' | translate }}</p>
        } @else if (assessments().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noWoundAssessmentsRecorded' | translate"
            [hint]="'emr.s.woundHealingHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordAssessment2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="assessments()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.site' | translate }}</th>
                <th>{{ 'emr.s.type' | translate }}</th>
                <th>{{ 'emr.s.stage' | translate }}</th>
                <th>{{ 'emr.s.sizeLwdCm' | translate }}</th>
                <th>{{ 'emr.s.appearance' | translate }}</th>
                <th>{{ 'emr.s.exudate' | translate }}</th>
                <th>{{ 'emr.s.surroundingSkin2' | translate }}</th>
                <th>{{ 'emr.s.treatment' | translate }}</th>
                <th>{{ 'emr.s.dressing' | translate }}</th>
                <th>{{ 'emr.s.pain' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-assessment>
              <tr>
                <td>{{ assessment.assessedAt | emrWhen: 'date' }}</td>
                <td class="wound-assessments-tab__name">{{ assessment.location }} ({{ assessment.laterality | emrEnum }})</td>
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
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderAssessments' | translate }}</gl-button>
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
  private readonly translate = inject(TranslateService);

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
          this.toastService.success(this.translate.instant('emr.s.woundAssessmentRecorded'));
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
          this.toastService.error(this.translate.instant('emr.s.failedToRecordWoundAssessment'));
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadWoundAssessments'));
        this.loading.set(false);
      },
    });
  }
}
