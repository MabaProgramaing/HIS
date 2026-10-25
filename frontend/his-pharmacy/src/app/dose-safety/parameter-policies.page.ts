import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { InputNumberModule } from 'primeng/inputnumber';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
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
    DataTableCellDirective,
    DataTableComponent,
    FormsModule,
    InputNumberModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="parameter-policies">
        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-message severity="info" [closable]="false">{{ 'doseSafety.policyNotice' | translate }}</p-message>

        <gl-data-table
          [items]="policies()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'riskClass'"
          [title]="'doseSafety.policyTitle' | translate"
          [description]="'doseSafety.policySubtitle' | translate"
        >
          <p-button toolbar-actions icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          <ng-template glCell="weightDays" let-row>
            <p-inputnumber
              [ngModel]="weightDaysOf(row)"
              (ngModelChange)="save(row, { weight: $event })"
              [min]="1"
              [max]="365"
              [disabled]="!canGovern()"
              [inputId]="'weight-' + row.riskClass"
            />
          </ng-template>
          <ng-template glCell="creatinineDays" let-row>
            <p-inputnumber
              [ngModel]="row.maxAge.creatinineDays"
              (ngModelChange)="save(row, { creatinine: $event })"
              [min]="1"
              [max]="365"
              [disabled]="!canGovern()"
              [inputId]="'creatinine-' + row.riskClass"
            />
          </ng-template>
          <ng-template glCell="hepaticDays" let-row>
            <p-inputnumber
              [ngModel]="row.maxAge.hepaticDays"
              (ngModelChange)="save(row, { hepatic: $event })"
              [min]="1"
              [max]="365"
              [disabled]="!canGovern()"
              [inputId]="'hepatic-' + row.riskClass"
            />
          </ng-template>
          <ng-template glCell="renalMethod" let-row>
            <p-select
              [options]="methods"
              [ngModel]="row.renalMethod"
              (ngModelChange)="save(row, { method: $event })"
              [disabled]="!canGovern()"
              optionLabel="label"
              optionValue="value"
            />
          </ng-template>
          <ng-template glCell="allowStaleOverride" let-row>
            <p-checkbox
              [binary]="true"
              [ngModel]="row.allowStaleOverride"
              (ngModelChange)="save(row, { allowOverride: $event })"
              [disabled]="!canGovern()"
              [inputId]="'override-' + row.riskClass"
              [ariaLabel]="'doseSafety.allowStaleOverride' | translate"
            />
          </ng-template>
          <ng-template glCell="source" let-row>
            <p-tag severity="secondary" [value]="row.scopeSource" />
          </ng-template>
        </gl-data-table>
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

  protected readonly columns = computed<DataTableColumn<ParameterPolicy>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'riskClass', header: this.translate.instant('doseSafety.riskClass'), alwaysVisible: true, cell: (row) => this.translate.instant('doseSafety.riskClasses.' + row.riskClass) },
      { key: 'weightDays', header: this.translate.instant('doseSafety.weightDays'), exportable: false },
      { key: 'creatinineDays', header: this.translate.instant('doseSafety.creatinineDays'), exportable: false },
      { key: 'hepaticDays', header: this.translate.instant('doseSafety.hepaticDays'), exportable: false },
      { key: 'renalMethod', header: this.translate.instant('doseSafety.renalMethod'), exportable: false },
      { key: 'allowStaleOverride', header: this.translate.instant('doseSafety.allowStaleOverride'), exportable: false },
      { key: 'source', header: this.translate.instant('highAlert.source'), exportable: false },
    ];
  });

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
