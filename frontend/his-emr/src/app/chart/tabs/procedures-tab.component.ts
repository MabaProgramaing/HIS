import { TranslatePipe } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { PROCEDURE_OUTCOME_OPTIONS, ProcedureOutcome, ProcedureRecord, ProcedureService } from '../../procedures/procedure.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';
import { toLocalInput } from '../../shared/local-time';

@Component({
  selector: 'his-emr-procedures-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, TranslatePipe, InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="procedures-tab">
      <his-emr-section [heading]="'emr.s.procedures' | translate" [count]="loading() ? null : procedures().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.recordProcedure2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="procedures-tab__inline-form" [formGroup]="form" (ngSubmit)="record()">
          <his-emr-clinical-lookup [source]="procedureSource" [label]="'emr.s.procedure' | translate" [required]="true"
            [item]="procedureItem()" (itemChange)="procedureItem.set($event)" />
          @if (!procedureItem()) {
            <gl-input [label]="'emr.s.procedureNameOtherNotInCatalog' | translate" formControlName="procedureName" />
          }

          <label class="procedures-tab__field">
            {{ 'emr.s.performedAt' | translate }}
            <input pInputText type="datetime-local" formControlName="performedAt" />
          </label>

          <his-emr-clinical-lookup [source]="diagnosisSource" [label]="'emr.s.indicationDiagnosis' | translate"
            [item]="indicationItem()" (itemChange)="indicationItem.set($event)" />
          @if (!indicationItem()) {
            <gl-input [label]="'emr.s.indicationOtherFreeText' | translate" formControlName="indication" />
          }

          <gl-input [label]="'emr.s.location' | translate" formControlName="location" />
          <gl-input [label]="'emr.s.assistants' | translate" formControlName="assistants" />
          <gl-input [label]="'emr.s.findings' | translate" formControlName="findings" />
          <gl-input [label]="'emr.s.complications' | translate" formControlName="complications" />

          <label class="procedures-tab__field" for="procedures-tab-outcome">
            {{ 'emr.s.outcome' | translate }}
            <p-select inputId="procedures-tab-outcome" formControlName="outcome" [options]="outcomeOptions" [showClear]="true" [placeholder]="'emr.s.select' | translate">
              <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
              <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
            </p-select>
          </label>

          <gl-input [label]="'emr.s.materialsUsed' | translate" formControlName="materialsUsed" />
          <gl-input [label]="'emr.s.notes' | translate" formControlName="notes" />

          <gl-button [loading]="recording()" [disabled]="!canRecord()" (pressed)="record()">{{ 'emr.s.recordProcedure' | translate }}</gl-button>
        </form>
        }

        @if (loading()) {
          <p class="procedures-tab__meta">{{ 'emr.s.loadingProcedures' | translate }}</p>
        } @else if (procedures().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noProceduresRecorded' | translate"
            [hint]="'emr.s.proceduresHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.recordProcedure2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="procedures()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.date' | translate }}</th>
                <th>{{ 'emr.s.procedure' | translate }}</th>
                <th>{{ 'emr.s.location' | translate }}</th>
                <th>{{ 'emr.s.indication' | translate }}</th>
                <th>{{ 'emr.s.outcome' | translate }}</th>
                <th>{{ 'emr.s.complications' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-procedure>
              <tr [class.gl-row--warning]="procedure.complications">
                <td>{{ procedure.performedAt | slice: 0 : 10 }}</td>
                <td class="procedures-tab__name">{{ procedure.procedureName }}</td>
                <td>{{ procedure.location ?? '—' }}</td>
                <td>{{ procedure.indication ?? '—' }}</td>
                <td>
                  @if (procedure.outcome) {
                    <his-emr-status-badge [value]="procedure.outcome" />
                  } @else {
                    —
                  }
                </td>
                <td>{{ procedure.complications ?? '—' }}</td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>
    </div>
  `,
})
export class ProceduresTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly procedureService = inject(ProcedureService);
  private readonly toastService = inject(ToastService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly procedures = signal<ProcedureRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:procedures:write'));
  protected readonly recording = signal(false);

  protected readonly outcomeOptions = PROCEDURE_OUTCOME_OPTIONS;
  protected readonly procedureSource: ClinicalLookupSource = { kind: 'procedures' };
  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly procedureItem = signal<ClinicalLookupItem | null>(null);
  protected readonly indicationItem = signal<ClinicalLookupItem | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    procedureName: [''],
    performedAt: [toLocalInput(new Date())],
    indication: [''],
    location: [''],
    assistants: [''],
    findings: [''],
    complications: [''],
    outcome: [null as ProcedureOutcome | null],
    materialsUsed: [''],
    notes: [''],
  });

  ngOnInit(): void {
    this.load();
  }

  protected canRecord(): boolean {
    return this.procedureItem() !== null || this.form.getRawValue().procedureName.trim().length > 0;
  }

  protected record(): void {
    if (!this.canRecord()) {
      return;
    }

    const value = this.form.getRawValue();
    this.recording.set(true);

    this.procedureService
      .record({
        patientId: this.patientId,
        procedureName: this.procedureItem() ? null : value.procedureName,
        performedAt: new Date(value.performedAt).toISOString(),
        procedureDefinitionId: this.procedureItem()?.id ?? null,
        indicationDiagnosisId: this.indicationItem()?.id ?? null,
        indication: this.indicationItem() ? null : (value.indication || null),
        location: value.location || null,
        assistants: value.assistants || null,
        findings: value.findings || null,
        complications: value.complications || null,
        outcome: value.outcome,
        materialsUsed: value.materialsUsed || null,
        notes: value.notes || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Procedure recorded.');
          this.procedureItem.set(null);
          this.indicationItem.set(null);
          this.form.reset({
            procedureName: '', performedAt: toLocalInput(new Date()), indication: '', location: '',
            assistants: '', findings: '', complications: '', outcome: null, materialsUsed: '', notes: '',
          });
          this.recording.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to record procedure.');
          this.recording.set(false);
        },
      });
  }

  private load(): void {
    this.loading.set(true);

    this.procedureService.listForPatient(this.patientId).subscribe({
      next: (procedures) => {
        this.procedures.set(procedures);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load procedures.');
        this.loading.set(false);
      },
    });
  }
}
