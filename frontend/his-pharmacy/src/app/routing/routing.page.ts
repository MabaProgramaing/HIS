import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { PharmacyLocation } from '../locations/location.models';
import { LocationService } from '../locations/location.service';
import { OrderPriority } from '../queue/queue.models';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  AfterHoursEvent,
  EncounterTypeCode,
  RoutingOutcome,
  RoutingRule,
  describeRule,
  outcomeTone,
} from './routing.models';
import { PharmacyRoutingService } from './routing.service';

/**
 * Service routing and the after-hours report (spec §4, §14; HIS-091).
 *
 * The "test an order" panel is the part that makes the rules editable in practice. A person who can
 * see that rule 20 would have sent this to the theatre satellite will write rule 20; one who has to
 * find out by dispensing will leave the rules alone and keep assigning orders by hand.
 */
@Component({
  selector: 'his-pharmacy-routing-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DatePipe,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="routing">
        <header class="routing__header">
          <div>
            <h1>{{ 'routing.title' | translate }}</h1>
            <p class="routing__subtitle">{{ 'routing.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-tabs value="rules">
          <p-tablist>
            <p-tab value="rules">{{ 'routing.rulesTab' | translate }}</p-tab>
            <p-tab value="afterHours">{{ 'routing.afterHoursTab' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="rules">
              <p-message severity="info" [closable]="false">{{ 'routing.firstMatchWins' | translate }}</p-message>

              <p-table [value]="rules()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'routing.sequence' | translate }}</th>
                    <th>{{ 'routing.rule' | translate }}</th>
                    <th>{{ 'routing.condition' | translate }}</th>
                    <th>{{ 'routing.requiresOpen' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.sequence }}</td>
                    <td>{{ row.name }}</td>
                    <td>{{ describe(row) }}</td>
                    <td>
                      @if (row.requiresTargetOpen) {
                        <p-tag severity="secondary" [value]="'routing.onlyWhenOpen' | translate" />
                      } @else {
                        —
                      }
                    </td>
                    <td>
                      <p-button
                        icon="pi pi-ban"
                        [text]="true"
                        severity="danger"
                        [label]="'routing.deactivate' | translate"
                        [disabled]="!canGovern()"
                        (onClick)="deactivate(row)"
                      />
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="5">{{ 'routing.noRules' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>

              <!-- Test an order: the difference between a rules editor somebody trusts and one they
                   are afraid of. -->
              <section class="routing__test">
                <h2>{{ 'routing.testTitle' | translate }}</h2>

                <div class="routing__test-inputs">
                  <label for="test-encounter">{{ 'routing.encounterType' | translate }}</label>
                  <p-select
                    inputId="test-encounter"
                    [options]="encounterTypes"
                    [(ngModel)]="testEncounterType"
                    optionLabel="label"
                    optionValue="value"
                    [showClear]="true"
                  />

                  <label for="test-priority">{{ 'routing.priority' | translate }}</label>
                  <p-select
                    inputId="test-priority"
                    [options]="priorities"
                    [(ngModel)]="testPriority"
                    optionLabel="label"
                    optionValue="value"
                  />

                  <p-button
                    [label]="'routing.test' | translate"
                    icon="pi pi-play"
                    [loading]="testing()"
                    (onClick)="test()"
                  />
                </div>

                @if (outcome(); as result) {
                  <p-message [severity]="result.pharmacyLocationId ? 'success' : 'warn'" [closable]="false">
                    {{ result.reason }}
                  </p-message>

                  @if (result.pharmacyLocationName) {
                    <p class="routing__meta">
                      <p-tag [severity]="toneOf(result)" [value]="result.pharmacyLocationName" />
                      @if (result.wasAfterHoursFallback) {
                        {{ 'routing.viaFallback' | translate }}
                      }
                    </p>
                  }
                }
              </section>
            </p-tabpanel>

            <p-tabpanel value="afterHours">
              <p-message severity="info" [closable]="false">{{ 'routing.afterHoursNotice' | translate }}</p-message>

              <p-table [value]="afterHours()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'routing.when' | translate }}</th>
                    <th>{{ 'routing.who' | translate }}</th>
                    <th>{{ 'routing.action' | translate }}</th>
                    <th>{{ 'routing.location' | translate }}</th>
                    <th>{{ 'routing.reason' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.occurredAt | date: 'yyyy-MM-dd HH:mm' }}</td>
                    <td>{{ row.userName }}</td>
                    <td>
                      {{ 'routing.actions.' + row.action | translate }}
                      @if (row.medicationDisplay) {
                        <span class="routing__meta">{{ row.medicationDisplay }}</span>
                      }
                    </td>
                    <td>
                      {{ row.pharmacyLocationName }}
                      @if (row.hoursSummary) {
                        <span class="routing__meta">{{ row.hoursSummary }}</span>
                      }
                    </td>
                    <td>{{ row.overrideReasonName || '—' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="5">{{ 'routing.noAfterHours' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './routing.page.scss',
})
export class RoutingPage {
  private readonly routing = inject(PharmacyRoutingService);
  private readonly locationService = inject(LocationService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rules = signal<RoutingRule[]>([]);
  protected readonly afterHours = signal<AfterHoursEvent[]>([]);
  protected readonly locations = signal<PharmacyLocation[]>([]);
  protected readonly outcome = signal<RoutingOutcome | null>(null);
  protected readonly loading = signal(false);
  protected readonly testing = signal(false);
  protected readonly error = signal<string | null>(null);

  protected testEncounterType: EncounterTypeCode | null = null;
  protected testPriority: OrderPriority = 'Routine';

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:routing:govern'));

  protected readonly describe = describeRule;
  protected readonly toneOf = outcomeTone;

  protected readonly encounterTypes: { label: string; value: EncounterTypeCode }[] = [
    { label: 'Inpatient', value: 'Inpatient' },
    { label: 'Outpatient', value: 'Outpatient' },
    { label: 'Emergency', value: 'Emergency' },
    { label: 'Day case', value: 'DayCase' },
  ];

  protected readonly priorities: { label: string; value: OrderPriority }[] = [
    { label: 'Routine', value: 'Routine' },
    { label: 'Urgent', value: 'Urgent' },
    { label: 'STAT', value: 'Stat' },
  ];

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.routing.rules().subscribe({
      next: (rows) => {
        this.rules.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('routing.loadError'));
        this.loading.set(false);
      },
    });

    this.routing.afterHours().subscribe({
      next: (rows) => this.afterHours.set(rows),
      error: () => this.afterHours.set([]),
    });

    this.locationService.list({ isActive: true }).subscribe({
      next: (rows) => this.locations.set(rows),
      error: () => this.locations.set([]),
    });
  }

  protected test(): void {
    this.testing.set(true);

    this.routing
      .test({ encounterType: this.testEncounterType, priority: this.testPriority })
      .subscribe({
        next: (outcome) => {
          this.outcome.set(outcome);
          this.testing.set(false);
        },
        error: (error: { message?: string }) => {
          this.testing.set(false);
          this.error.set(error?.message || this.translate.instant('routing.testError'));
        },
      });
  }

  protected deactivate(rule: RoutingRule): void {
    this.routing.deactivateRule(rule.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('routing.deactivated'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('routing.deactivateError')),
    });
  }
}
