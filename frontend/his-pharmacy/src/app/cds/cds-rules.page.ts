import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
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
    FormsModule,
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

      <div class="cds-rules">
        <header class="cds-rules__header">
          <div>
            <h1>{{ 'cds.title' | translate }}</h1>
            <p class="cds-rules__subtitle">{{ 'cds.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-message severity="info" [closable]="false">{{ 'cds.contentNotice' | translate }}</p-message>

        <p-table [value]="rules()" dataKey="kind" [loading]="loading()" styleClass="pharmacy-table">
          <ng-template #header>
            <tr>
              <th>{{ 'cds.kind' | translate }}</th>
              <th>{{ 'cds.severity' | translate }}</th>
              <th>{{ 'cds.interruptive' | translate }}</th>
              <th>{{ 'cds.source' | translate }}</th>
              <th>{{ 'cds.version' | translate }}</th>
              <th>{{ 'highAlert.source' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-row>
            <tr>
              <td>{{ 'cds.kinds.' + row.kind | translate }}</td>
              <td>
                <p-select
                  [options]="severities"
                  [ngModel]="row.severity"
                  (ngModelChange)="onSeverityChange(row, $event)"
                  [disabled]="!canGovern()"
                  optionLabel="label"
                  optionValue="value"
                />
              </td>
              <td>
                <p-checkbox
                  [binary]="true"
                  [ngModel]="row.isInterruptive"
                  (ngModelChange)="onInterruptiveChange(row, $event)"
                  [disabled]="!canGovern()"
                  [inputId]="'interruptive-' + row.kind"
                  [ariaLabel]="'cds.interruptive' | translate"
                />
              </td>
              <td>{{ row.source }}</td>
              <td>{{ row.version === 0 ? '—' : 'v' + row.version }}</td>
              <td><p-tag severity="secondary" [value]="row.scopeSource" /></td>
            </tr>
          </ng-template>
        </p-table>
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
