import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { Validators } from '@angular/forms';
import { TableModule } from 'primeng/table';
import { ButtonComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { PREGNANCY_CONCLUDE_STATUS_OPTIONS, PregnancyRecord, PregnancyStatus } from '../../pregnancy-records/pregnancy-record.models';
import { PregnancyRecordService } from '../../pregnancy-records/pregnancy-record.service';
import { LaborDeliveryComponent } from '../../pregnancy-records/labor-delivery.component';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { enumLabel } from '../../shared/enum-label';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';

@Component({
  selector: 'his-emr-pregnancy-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe, DynamicFormComponent, ButtonComponent, TableModule, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent, LaborDeliveryComponent],
  template: `
    <div class="pregnancy-tab">
      <his-emr-section [heading]="'emr.s.currentPregnancy' | translate" [count]="loading() ? null : activeRecords().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordPregnancy2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <div class="pregnancy-tab__form-wrapper">
        <h2>{{ 'emr.s.recordPregnancy' | translate }}</h2>
        <form (ngSubmit)="create()">
          <pf-dynamic-form [definition]="formDefinition()" [form]="form" />

          <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'emr.s.recordPregnancy' | translate }}</gl-button>
        </form>
        </div>
        }

        @if (loading()) {
          <p class="pregnancy-tab__meta">{{ 'emr.s.loadingPregnancyRecords' | translate }}</p>
        } @else if (activeRecords().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noCurrentPregnancyRecorded' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordPregnancy2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeRecords()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.estimatedDueDate' | translate }}</th>
                <th>{{ 'emr.s.gravidityParity' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="pregnancy-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-record>
              <tr>
                <td class="pregnancy-tab__name">{{ record.estimatedDueDate }}</td>
                <td>G{{ record.gravidity }} P{{ record.parity }}</td>
                <td><his-emr-status-badge [value]="record.status" /></td>
                <td class="pregnancy-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="openConcludeForm(record)">{{ 'emr.s.conclude' | translate }}</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      <his-emr-labor-delivery
        [patientId]="patientId"
        [activePregnancyId]="activeRecords().at(0)?.id ?? null"
        (changed)="reload()"
      />

      @if (pastRecords().length > 0) {
        <his-emr-section [heading]="'emr.s.obstetricHistory' | translate" [count]="pastRecords().length">
          <p-table [value]="pastRecords()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.estimatedDueDate' | translate }}</th>
                <th>{{ 'emr.s.gravidityParity' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th>{{ 'emr.s.outcome' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-record>
              <tr class="gl-row--inactive">
                <td>{{ record.estimatedDueDate }}</td>
                <td>G{{ record.gravidity }} P{{ record.parity }}</td>
                <td><his-emr-status-badge [value]="record.status" /></td>
                <td>{{ record.outcome ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        </his-emr-section>
      }

      @if (concludingRecord(); as record) {
        <his-emr-section [heading]="'emr.s.concludePregnancyHeading' | translate: { edd: record.estimatedDueDate }">
          <form class="pregnancy-tab__inline-form" (ngSubmit)="submitConclude(record.id)">
            <pf-dynamic-form [definition]="concludeFormDefinition()" [form]="concludeForm" />

            <gl-button [loading]="concluding()" [disabled]="!concludeFormState.valid()" (pressed)="submitConclude(record.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="concludingRecord.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class PregnancyTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly pregnancyService = inject(PregnancyRecordService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly translate = inject(TranslateService);

  protected readonly records = signal<PregnancyRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:pregnancy:write'));

  protected readonly activeRecords = computed(() => this.records().filter((record) => record.status === 'Active'));
  protected readonly pastRecords = computed(() => this.records().filter((record) => record.status !== 'Active'));
  protected readonly creating = signal(false);
  protected readonly concludingRecord = signal<PregnancyRecord | null>(null);
  protected readonly concluding = signal(false);

  protected readonly concludeStatusOptions = PREGNANCY_CONCLUDE_STATUS_OPTIONS;
  protected readonly concludeStatusFieldOptions = computed<readonly FieldOption[]>(() => {
    this.translate.currentLang();
    return this.concludeStatusOptions.map((value) => ({ id: value, label: enumLabel(this.translate, value) }));
  });

  private static readonly FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'estimatedDueDate', fieldType: 'date', required: true },
    { key: 'lastMenstrualPeriodDate', fieldType: 'date' },
    { key: 'gravidity', fieldType: 'number', required: true, validators: [Validators.min(1)] },
    { key: 'parity', fieldType: 'number', required: true, validators: [Validators.min(0)] },
    { key: 'notes', fieldType: 'text' },
  ];

  protected readonly form = buildFormGroup({ id: 'pregnancy-create', fields: PregnancyTabComponent.FORM_FIELDS }, { gravidity: 1, parity: 0 });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => ({
    id: 'pregnancy-create',
    fields: [
      { ...PregnancyTabComponent.FORM_FIELDS[0], label: this.translate.instant('emr.s.estimatedDueDate2') },
      { ...PregnancyTabComponent.FORM_FIELDS[1], label: this.translate.instant('emr.s.lastMenstrualPeriod') },
      { ...PregnancyTabComponent.FORM_FIELDS[2], label: this.translate.instant('emr.s.gravidity') },
      { ...PregnancyTabComponent.FORM_FIELDS[3], label: this.translate.instant('emr.s.parity') },
      { ...PregnancyTabComponent.FORM_FIELDS[4], label: this.translate.instant('emr.s.notes') },
    ],
  }));

  private static readonly CONCLUDE_FORM_FIELDS: readonly FieldDefinition[] = [
    { key: 'status', fieldType: 'select', required: true },
    { key: 'concludedDate', fieldType: 'date', required: true },
    { key: 'outcome', fieldType: 'text' },
  ];

  protected readonly concludeForm = buildFormGroup(
    { id: 'pregnancy-conclude', fields: PregnancyTabComponent.CONCLUDE_FORM_FIELDS },
    { status: 'Delivered' as PregnancyStatus },
  );
  protected readonly concludeFormState = trackFormInstanceState(this.concludeForm);

  protected readonly concludeFormDefinition = computed<FormDefinition>(() => ({
    id: 'pregnancy-conclude',
    fields: [
      { ...PregnancyTabComponent.CONCLUDE_FORM_FIELDS[0], label: this.translate.instant('emr.s.status'), props: { options: this.concludeStatusFieldOptions() } },
      { ...PregnancyTabComponent.CONCLUDE_FORM_FIELDS[1], label: this.translate.instant('emr.s.concludedDate') },
      { ...PregnancyTabComponent.CONCLUDE_FORM_FIELDS[2], label: this.translate.instant('emr.s.outcome') },
    ],
  }));

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
  }

  ngOnInit(): void {
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  protected create(): void {
    if (!this.formState.valid()) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.pregnancyService
      .create({
        patientId: this.patientId,
        estimatedDueDate: value.estimatedDueDate,
        gravidity: value.gravidity,
        parity: value.parity,
        lastMenstrualPeriodDate: value.lastMenstrualPeriodDate || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Pregnancy record created.');
          this.form.reset({ estimatedDueDate: '', lastMenstrualPeriodDate: '', gravidity: 1, parity: 0, notes: '' });
          this.creating.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to create pregnancy record.');
          this.creating.set(false);
        },
      });
  }

  protected openConcludeForm(record: PregnancyRecord): void {
    this.concludeForm.reset({ status: 'Delivered', concludedDate: '', outcome: '' });
    this.concludingRecord.set(record);
  }

  protected submitConclude(id: string): void {
    if (!this.concludeFormState.valid()) {
      return;
    }

    const value = this.concludeForm.getRawValue();
    this.concluding.set(true);

    this.pregnancyService.conclude(id, value.status, value.concludedDate, value.outcome || null).subscribe({
      next: () => {
        this.toastService.success('Pregnancy record concluded.');
        this.concluding.set(false);
        this.concludingRecord.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error('Failed to conclude pregnancy record.');
        this.concluding.set(false);
      },
    });
  }

  private load(): void {
    this.loading.set(true);

    this.pregnancyService.listForPatient(this.patientId).subscribe({
      next: (records) => {
        this.records.set(records);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load pregnancy records.');
        this.loading.set(false);
      },
    });
  }
}
