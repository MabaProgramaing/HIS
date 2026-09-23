import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { ParameterPolicy, RenalFunctionMethod } from './dose-safety.models';
import { DoseSafetyService } from './dose-safety.service';

/**
 * How old a weight or a laboratory result may be here, per risk class (spec §20, §35; HIS-088).
 *
 * The column worth explaining is "stale may be overridden". Until this page existed, a missing or
 * stale parameter was a block with a documented override behind it, for every order alike. That is
 * the right answer for an ordinary adult order -- the alternative is a pharmacist who works around
 * the system and records nothing -- and the wrong one for chemotherapy dosed by body surface area,
 * where a weight from last month is not a warning to accept but a number that must be obtained.
 */
@Component({
  selector: 'his-pharmacy-parameter-policies-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="parameter-policies">
        <header class="parameter-policies__header">
          <div>
            <h1>{{ 'doseSafety.policyTitle' | translate }}</h1>
            <p class="parameter-policies__subtitle">{{ 'doseSafety.policySubtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-message severity="info" [closable]="false">{{ 'doseSafety.policyNotice' | translate }}</p-message>

        <p-table [value]="policies()" dataKey="riskClass" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'doseSafety.riskClass' | translate }}</th>
              <th>{{ 'doseSafety.weightDays' | translate }}</th>
              <th>{{ 'doseSafety.creatinineDays' | translate }}</th>
              <th>{{ 'doseSafety.hepaticDays' | translate }}</th>
              <th>{{ 'doseSafety.renalMethod' | translate }}</th>
              <th>{{ 'doseSafety.allowStaleOverride' | translate }}</th>
              <th>{{ 'highAlert.source' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr>
              <td>{{ 'doseSafety.riskClasses.' + row.riskClass | translate }}</td>
              <td>
                <p-inputnumber
                  [ngModel]="weightDaysOf(row)"
                  (ngModelChange)="save(row, { weight: $event })"
                  [min]="1"
                  [max]="365"
                  [disabled]="!canGovern()"
                  [inputId]="'weight-' + row.riskClass"
                />
              </td>
              <td>
                <p-inputnumber
                  [ngModel]="row.maxAge.creatinineDays"
                  (ngModelChange)="save(row, { creatinine: $event })"
                  [min]="1"
                  [max]="365"
                  [disabled]="!canGovern()"
                  [inputId]="'creatinine-' + row.riskClass"
                />
              </td>
              <td>
                <p-inputnumber
                  [ngModel]="row.maxAge.hepaticDays"
                  (ngModelChange)="save(row, { hepatic: $event })"
                  [min]="1"
                  [max]="365"
                  [disabled]="!canGovern()"
                  [inputId]="'hepatic-' + row.riskClass"
                />
              </td>
              <td>
                <p-select
                  [options]="methods"
                  [ngModel]="row.renalMethod"
                  (ngModelChange)="save(row, { method: $event })"
                  [disabled]="!canGovern()"
                  optionLabel="label"
                  optionValue="value"
                />
              </td>
              <td>
                <p-checkbox
                  [binary]="true"
                  [ngModel]="row.allowStaleOverride"
                  (ngModelChange)="save(row, { allowOverride: $event })"
                  [disabled]="!canGovern()"
                  [inputId]="'override-' + row.riskClass"
                  [ariaLabel]="'doseSafety.allowStaleOverride' | translate"
                />
              </td>
              <td><p-tag severity="secondary" [value]="row.scopeSource" /></td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './parameter-policies.page.scss',
})
export class ParameterPoliciesPage {
  private readonly doseSafety = inject(DoseSafetyService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly policies = signal<ParameterPolicy[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:parameter-policy:govern'));

  protected readonly methods: { label: string; value: RenalFunctionMethod }[] = [
    { label: 'Cockcroft-Gault', value: 'CockcroftGault' },
    { label: 'CKD-EPI 2021', value: 'CkdEpi2021' },
    { label: 'Reported by laboratory', value: 'ReportedByLaboratory' },
  ];

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.doseSafety.parameterPolicies().subscribe({
      next: (rows) => {
        this.policies.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('doseSafety.loadError'));
        this.loading.set(false);
      },
    });
  }

  /**
   * A paediatric row states the child's figure and every other row the adult one. The resolver
   * writes both from a single stored number, so the screen shows the one the class actually uses
   * rather than a pair a reader would have to choose between.
   */
  protected weightDaysOf(row: ParameterPolicy): number {
    return row.riskClass === 'Paediatric' ? row.maxAge.weightPaediatricDays : row.maxAge.weightAdultDays;
  }

  protected save(
    row: ParameterPolicy,
    change: { weight?: number; creatinine?: number; hepatic?: number; method?: RenalFunctionMethod; allowOverride?: boolean },
  ): void {
    this.doseSafety
      .saveParameterPolicy({
        riskClass: row.riskClass,
        weightMaxAgeDays: change.weight ?? this.weightDaysOf(row),
        creatinineMaxAgeDays: change.creatinine ?? row.maxAge.creatinineDays,
        hepaticMaxAgeDays: change.hepatic ?? row.maxAge.hepaticDays,
        allowStaleOverride: change.allowOverride ?? row.allowStaleOverride,
        renalMethod: change.method ?? row.renalMethod,
        facilityId: row.facilityId,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('doseSafety.saved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('doseSafety.saveError'));
          this.load();
        },
      });
  }
}
