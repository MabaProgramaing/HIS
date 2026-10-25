import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, PermissionService, ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { VerificationIssueSeverity } from '../queue/queue.models';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { CdsRule } from './cds.models';
import { CdsService } from './cds.service';

/**
 * How loudly each kind of decision-support finding is shown here (spec §17; HIS-087).
 *
 * Interruptiveness is the setting that matters and the one worth rationing: a screen that
 * interrupts for everything is a screen nobody reads, and then the interruption that mattered is
 * clicked through with the rest. The version column is there so a reader can see that changing a
 * rule does not rewrite the past — a verification signed last month is still explicable against the
 * rule as it stood then.
 */
@Component({
  selector: 'his-pharmacy-cds-rules-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    FormsModule,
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

      <div class="cds-rules">
        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-message severity="info" [closable]="false">{{ 'cds.contentNotice' | translate }}</p-message>

        <gl-data-table
          [items]="rules()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'kind'"
          [title]="'cds.title' | translate"
          [description]="'cds.subtitle' | translate"
        >
          <p-button toolbar-actions icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          <ng-template glCell="severity" let-row>
            <p-select
              [options]="severities"
              [ngModel]="row.severity"
              (ngModelChange)="onSeverityChange(row, $event)"
              [disabled]="!canGovern()"
              optionLabel="label"
              optionValue="value"
            />
          </ng-template>
          <ng-template glCell="interruptive" let-row>
            <p-checkbox
              [binary]="true"
              [ngModel]="row.isInterruptive"
              (ngModelChange)="onInterruptiveChange(row, $event)"
              [disabled]="!canGovern()"
              [inputId]="'interruptive-' + row.kind"
              [ariaLabel]="'cds.interruptive' | translate"
            />
          </ng-template>
          <ng-template glCell="scope" let-row>
            <p-tag severity="secondary" [value]="row.scopeSource" />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './cds-rules.page.scss',
})
export class CdsRulesPage {
  private readonly cdsService = inject(CdsService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rules = signal<CdsRule[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:cds:govern'));

  protected readonly severities: { label: string; value: VerificationIssueSeverity }[] = [
    { label: 'Informational', value: 'Informational' },
    { label: 'Monitor', value: 'Monitor' },
    { label: 'Significant', value: 'Significant' },
    { label: 'Contraindicated', value: 'Contraindicated' },
  ];

  protected readonly columns = computed<DataTableColumn<CdsRule>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'kind', header: this.translate.instant('cds.kind'), alwaysVisible: true, cell: (row) => this.translate.instant('cds.kinds.' + row.kind) },
      { key: 'severity', header: this.translate.instant('cds.severity'), exportable: false },
      { key: 'interruptive', header: this.translate.instant('cds.interruptive'), exportable: false },
      { key: 'source', header: this.translate.instant('cds.source'), cell: (row) => row.source },
      { key: 'version', header: this.translate.instant('cds.version'), cell: (row) => (row.version === 0 ? '—' : 'v' + row.version) },
      { key: 'scope', header: this.translate.instant('highAlert.source'), exportable: false },
    ];
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.cdsService.rules().subscribe({
      next: (rows) => {
        this.rules.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('cds.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected onSeverityChange(row: CdsRule, severity: VerificationIssueSeverity): void {
    this.save({ ...row, severity });
  }

  protected onInterruptiveChange(row: CdsRule, isInterruptive: boolean): void {
    this.save({ ...row, isInterruptive });
  }

  private save(rule: CdsRule): void {
    this.cdsService
      .saveRule({
        kind: rule.kind,
        severity: rule.severity,
        isInterruptive: rule.isInterruptive,
        facilityId: rule.facilityId,
        source: rule.source,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('cds.saved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('cds.saveError'));
          this.load();
        },
      });
  }
}
