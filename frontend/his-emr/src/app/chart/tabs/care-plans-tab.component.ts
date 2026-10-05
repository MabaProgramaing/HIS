import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { CARE_PLAN_CLOSE_STATUS_OPTIONS, CarePlan, CarePlanStatus } from '../../care-plans/care-plan.models';
import { CarePlanService } from '../../care-plans/care-plan.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';

import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { EmrEnumPipe } from '../../shared/enum-label';

@Component({
  selector: 'his-emr-care-plans-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrEnumPipe, ClinicalLookupComponent, TranslatePipe, InputTextModule, ReactiveFormsModule, ButtonComponent, InputComponent, SelectModule, TableModule, SectionCardComponent, StatusBadgeComponent, EmptyStateComponent],
  template: `
    <div class="care-plans-tab">
      <his-emr-section [heading]="'emr.s.activeCarePlans' | translate" [count]="loading() ? null : activePlans().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.cancel' | translate) : ('emr.s.createCarePlan2' | translate) }}
          </gl-button>
        }

        @if (formOpen()) {
        <form class="care-plans-tab__inline-form" [formGroup]="form" (ngSubmit)="create()">
          <gl-input [label]="'emr.s.problem' | translate" formControlName="problemDescription" />
          <gl-input [label]="'emr.s.goal' | translate" formControlName="goal" />
          <gl-input [label]="'emr.s.target' | translate" formControlName="target" />
          <gl-input [label]="'emr.s.intervention' | translate" formControlName="intervention" />
          <his-emr-clinical-lookup
            [source]="teamSource"
            [label]="'emr.s.responsibleTeam' | translate"
            [item]="responsibleTeam()"
            (itemChange)="responsibleTeam.set($event)"
          />
          @if (!responsibleTeam()) {
            <gl-input [label]="'emr.s.responsibleTeamOtherNotInCatalog' | translate" formControlName="responsibleTeam" />
          }

          <label class="care-plans-tab__field">
            {{ 'emr.s.plannedDate' | translate }}
            <input pInputText type="date" formControlName="plannedDate" />
          </label>

          <label class="care-plans-tab__field">
            {{ 'emr.s.reviewDate' | translate }}
            <input pInputText type="date" formControlName="reviewDate" />
          </label>

          <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'emr.s.createCarePlan' | translate }}</gl-button>
        </form>
        }

        @if (loading() && carePlans().length === 0) {
          <p class="care-plans-tab__meta">{{ 'emr.s.loadingCarePlans' | translate }}</p>
        } @else if (activePlans().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noActiveCarePlan' | translate"
            [hint]="'emr.s.carePlanEmptyHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.createCarePlan2' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          @for (carePlan of activePlans(); track carePlan.id) {
            <article class="care-plans-tab__plan">
              <header class="care-plans-tab__plan-head">
                <span class="care-plans-tab__name">{{ carePlan.problemDescription }}</span>
                <his-emr-status-badge [value]="carePlan.status" />
              </header>
              <dl class="care-plans-tab__plan-detail">
                <div><dt>{{ 'emr.s.goal' | translate }}</dt><dd>{{ carePlan.goal }}</dd></div>
                <div><dt>{{ 'emr.s.target' | translate }}</dt><dd>{{ carePlan.target ?? '—' }}</dd></div>
                <div><dt>{{ 'emr.s.intervention' | translate }}</dt><dd>{{ carePlan.intervention }}</dd></div>
                <div><dt>{{ 'emr.s.responsibleTeam' | translate }}</dt><dd>{{ carePlan.responsibleTeam ?? '—' }}</dd></div>
                <div><dt>{{ 'emr.s.followUpStatusPlanned' | translate }}</dt><dd>{{ carePlan.plannedDate ?? '—' }}</dd></div>
                <div><dt>{{ 'emr.s.review' | translate }}</dt><dd>{{ carePlan.reviewDate ?? '—' }}</dd></div>
                <div><dt>{{ 'emr.s.progress' | translate }}</dt><dd>{{ carePlan.progress ?? ('emr.s.notYetEvaluated' | translate) }}</dd></div>
              </dl>
              @if (canWrite()) {
                <div class="care-plans-tab__actions">
                  <gl-button variant="secondary" (pressed)="openProgressForm(carePlan)">{{ 'emr.s.recordProgress' | translate }}</gl-button>
                  <gl-button variant="danger" (pressed)="openCloseForm(carePlan)">{{ 'emr.s.closePlan' | translate }}</gl-button>
                </div>
              }
            </article>
          }
        }
      </his-emr-section>

      @if (closedPlans().length > 0) {
        <his-emr-section [heading]="'emr.s.closedCarePlans' | translate" [count]="closedPlans().length">
          <p-table [value]="closedPlans()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.problem' | translate }}</th>
                <th>{{ 'emr.s.goal' | translate }}</th>
                <th>{{ 'emr.s.outcome' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-carePlan>
              <tr class="gl-row--inactive">
                <td>{{ carePlan.problemDescription }}</td>
                <td>{{ carePlan.goal }}</td>
                <td>{{ carePlan.outcome ?? '—' }}</td>
                <td><his-emr-status-badge [value]="carePlan.status" /></td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderPlans' | translate }}</gl-button>
          }
        </his-emr-section>
      }

      @if (recordingProgressFor(); as carePlan) {
        <his-emr-section [heading]="'emr.s.recordProgressHeading' | translate: { problem: carePlan.problemDescription }">
          <form class="care-plans-tab__inline-form" [formGroup]="progressForm" (ngSubmit)="submitProgress(carePlan.id)">
            <gl-input [label]="'emr.s.progress' | translate" formControlName="progress" />
            <gl-button [loading]="transitioning()" [disabled]="progressForm.invalid" (pressed)="submitProgress(carePlan.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="recordingProgressFor.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (closingPlan(); as carePlan) {
        <his-emr-section [heading]="'emr.s.closeCarePlanHeading' | translate: { problem: carePlan.problemDescription }">
          <form class="care-plans-tab__inline-form" [formGroup]="closeForm" (ngSubmit)="submitClose(carePlan.id)">
            <label class="care-plans-tab__field" for="care-plans-tab-close-status">
              {{ 'emr.s.status' | translate }}
              <p-select inputId="care-plans-tab-close-status" formControlName="status" [options]="closeStatusOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>
            <gl-input [label]="'emr.s.outcome' | translate" formControlName="outcome" />
            <gl-button [loading]="transitioning()" (pressed)="submitClose(carePlan.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="closingPlan.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class CarePlansTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly carePlanService = inject(CarePlanService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly responsibleTeam = signal<ClinicalLookupItem | null>(null);
  protected readonly teamSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };

  protected readonly carePlans = signal<CarePlan[]>([]);
  protected readonly loading = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:care-plans:write'));

  protected readonly activePlans = computed(() => this.carePlans().filter((plan) => plan.status === 'Active'));
  protected readonly closedPlans = computed(() => this.carePlans().filter((plan) => plan.status !== 'Active'));
  protected readonly creating = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly recordingProgressFor = signal<CarePlan | null>(null);
  protected readonly closingPlan = signal<CarePlan | null>(null);

  protected readonly closeStatusOptions = CARE_PLAN_CLOSE_STATUS_OPTIONS;

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    problemDescription: ['', Validators.required],
    goal: ['', Validators.required],
    target: [''],
    intervention: ['', Validators.required],
    responsibleTeam: [''],
    plannedDate: [''],
    reviewDate: [''],
  });

  protected readonly progressForm = this.formBuilder.nonNullable.group({
    progress: ['', Validators.required],
  });

  protected readonly closeForm = this.formBuilder.nonNullable.group({
    status: ['Achieved' as CarePlanStatus, Validators.required],
    outcome: [''],
  });

  ngOnInit(): void {
    this.load(true);
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.carePlanService
      .create({
        patientId: this.patientId,
        problemDescription: value.problemDescription,
        goal: value.goal,
        intervention: value.intervention,
        encounterId: null,
        target: value.target || null,
        responsiblePersonId: null,
        responsibleTeam: this.responsibleTeam()?.nameEn ?? (value.responsibleTeam || null),
        responsibleTeamItemId: this.responsibleTeam()?.id ?? null,
        plannedDate: value.plannedDate || null,
        reviewDate: value.reviewDate || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.carePlanCreated'));
          this.form.reset({ problemDescription: '', goal: '', target: '', intervention: '', responsibleTeam: '', plannedDate: '', reviewDate: '' });
          this.creating.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error(this.translate.instant('emr.s.failedToCreateCarePlan'));
          this.creating.set(false);
        },
      });
  }

  protected openProgressForm(carePlan: CarePlan): void {
    this.progressForm.reset({ progress: '' });
    this.recordingProgressFor.set(carePlan);
    this.closingPlan.set(null);
  }

  protected submitProgress(id: string): void {
    if (this.progressForm.invalid) {
      return;
    }

    this.transitioning.set(true);

    this.carePlanService.recordProgress(id, this.progressForm.getRawValue().progress).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.progressRecorded'));
        this.transitioning.set(false);
        this.recordingProgressFor.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToRecordProgress'));
        this.transitioning.set(false);
      },
    });
  }

  protected openCloseForm(carePlan: CarePlan): void {
    this.closeForm.reset({ status: 'Achieved', outcome: '' });
    this.closingPlan.set(carePlan);
    this.recordingProgressFor.set(null);
  }

  protected submitClose(id: string): void {
    const value = this.closeForm.getRawValue();
    this.transitioning.set(true);

    this.carePlanService.close(id, value.status, value.outcome || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('emr.s.carePlanClosed'));
        this.transitioning.set(false);
        this.closingPlan.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToCloseCarePlan'));
        this.transitioning.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.carePlans.set([]);
    }

    this.loading.set(true);

    this.carePlanService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.carePlans.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToLoadCarePlans'));
        this.loading.set(false);
      },
    });
  }
}
