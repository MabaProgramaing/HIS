import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  ControlledAccessRecord,
  ControlledAuthorization,
  ControlledDestruction,
  destructionNextStep,
  destructionTone,
} from './controlled.models';
import { ControlledDrugService } from './controlled.service';

/**
 * Controlled-drug custody (spec §22, §47; HIS-090).
 *
 * Three things a regulator asks for and one a diversion investigation starts from: who is authorized
 * where, where every quantity destined for destruction currently is, and who has been reading or
 * exporting the register. The access log is the unusual one — it records reads, which the ordinary
 * action audit never sees, and which is exactly what somebody taking the whole register home looks
 * like.
 */
@Component({
  selector: 'his-pharmacy-controlled-custody-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DatePipe,
    FormsModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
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

      <div class="custody">
        <header class="custody__header">
          <div>
            <h1>{{ 'custody.title' | translate }}</h1>
            <p class="custody__subtitle">{{ 'custody.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-tabs value="matrix">
          <p-tablist>
            <p-tab value="matrix">{{ 'custody.matrixTab' | translate }}</p-tab>
            <p-tab value="destructions">{{ 'custody.destructionsTab' | translate }}</p-tab>
            <p-tab value="access">{{ 'custody.accessTab' | translate }}</p-tab>
          </p-tablist>

          <p-tabpanels>
            <p-tabpanel value="matrix">
              <p-message severity="info" [closable]="false">
                {{ (authorizations().length ? 'custody.matrixInForce' : 'custody.matrixEmpty') | translate }}
              </p-message>

              <p-table [value]="authorizations()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'custody.role' | translate }}</th>
                    <th>{{ 'custody.location' | translate }}</th>
                    <th>{{ 'custody.schedule' | translate }}</th>
                    <th>{{ 'custody.effectiveFrom' | translate }}</th>
                    <th>{{ 'custody.effectiveTo' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.roleName }}</td>
                    <td>{{ row.pharmacyLocationName || ('custody.everyLocation' | translate) }}</td>
                    <td>{{ row.controlledCategoryName || ('custody.everySchedule' | translate) }}</td>
                    <td>{{ row.effectiveFrom | date: 'yyyy-MM-dd' }}</td>
                    <td>{{ row.effectiveTo ? (row.effectiveTo | date: 'yyyy-MM-dd') : ('custody.openEnded' | translate) }}</td>
                    <td>
                      <p-button
                        icon="pi pi-ban"
                        [text]="true"
                        severity="danger"
                        [label]="'custody.withdraw' | translate"
                        [disabled]="!canAuthorize()"
                        (onClick)="withdraw(row)"
                      />
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="6">{{ 'custody.noAuthorizations' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-tabpanel>

            <p-tabpanel value="destructions">
              <p-table [value]="destructions()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'custody.medication' | translate }}</th>
                    <th>{{ 'custody.quantity' | translate }}</th>
                    <th>{{ 'custody.status' | translate }}</th>
                    <th>{{ 'custody.collected' | translate }}</th>
                    <th>{{ 'custody.destroyed' | translate }}</th>
                    <th>{{ 'custody.certificate' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>
                      {{ row.medicationName }}
                      <span class="custody__meta">{{ row.pharmacyLocationName }}</span>
                    </td>
                    <td>{{ row.quantity }}</td>
                    <td>
                      <p-tag [severity]="toneOf(row.status)" [value]="'custody.statuses.' + row.status | translate" />
                    </td>
                    <td>
                      {{ row.collectedAt | date: 'yyyy-MM-dd HH:mm' }}
                      <span class="custody__meta">
                        {{ row.collectedByName }} · {{ 'custody.witnessed' | translate }} {{ row.collectionWitnessName }}
                      </span>
                    </td>
                    <td>
                      @if (row.destroyedAt) {
                        {{ row.destroyedAt | date: 'yyyy-MM-dd HH:mm' }}
                        <span class="custody__meta">
                          {{ row.destroyedByName }} · {{ 'custody.witnessed' | translate }} {{ row.destructionWitnessName }}
                        </span>
                      } @else {
                        —
                      }
                    </td>
                    <td>{{ row.certificateReference || '—' }}</td>
                    <td>
                      @if (nextStepOf(row); as step) {
                        <p-tag severity="warn" [value]="'custody.nextSteps.' + step | translate" />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="7">{{ 'custody.noDestructions' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-tabpanel>

            <p-tabpanel value="access">
              <p-message severity="info" [closable]="false">{{ 'custody.accessNotice' | translate }}</p-message>

              <p-table [value]="accessLog()" dataKey="id" [loading]="loading()" styleClass="pharmacy-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'custody.when' | translate }}</th>
                    <th>{{ 'custody.who' | translate }}</th>
                    <th>{{ 'custody.what' | translate }}</th>
                    <th>{{ 'custody.range' | translate }}</th>
                    <th>{{ 'custody.rows' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.accessedAt | date: 'yyyy-MM-dd HH:mm' }}</td>
                    <td>{{ row.userName }}</td>
                    <td>
                      {{ 'custody.kinds.' + row.kind | translate }}
                      @if (row.patientName) {
                        <span class="custody__meta">{{ row.patientName }}</span>
                      } @else if (row.pharmacyLocationName) {
                        <span class="custody__meta">{{ row.pharmacyLocationName }}</span>
                      }
                    </td>
                    <td>
                      @if (row.fromDate && row.toDate) {
                        {{ row.fromDate | date: 'yyyy-MM-dd' }} – {{ row.toDate | date: 'yyyy-MM-dd' }}
                      } @else {
                        —
                      }
                    </td>
                    <td>{{ row.rowCount }}{{ row.format ? ' · ' + row.format : '' }}</td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="5">{{ 'custody.noAccess' | translate }}</td>
                  </tr>
                </ng-template>
              </p-table>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './controlled-custody.page.scss',
})
export class ControlledCustodyPage {
  private readonly controlled = inject(ControlledDrugService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly authorizations = signal<ControlledAuthorization[]>([]);
  protected readonly destructions = signal<ControlledDestruction[]>([]);
  protected readonly accessLog = signal<ControlledAccessRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly canAuthorize = computed(() => this.permissions.hasPermission('pharmacy:controlled:authorize'));

  protected readonly toneOf = destructionTone;
  protected readonly nextStepOf = destructionNextStep;

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.controlled.authorizations().subscribe({
      next: (rows) => {
        this.authorizations.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('custody.loadError'));
        this.loading.set(false);
      },
    });

    this.controlled.destructions().subscribe({
      next: (rows) => this.destructions.set(rows),
      error: () => this.destructions.set([]),
    });

    this.controlled.accessLog().subscribe({
      next: (rows) => this.accessLog.set(rows),
      error: () => this.accessLog.set([]),
    });
  }

  protected withdraw(row: ControlledAuthorization): void {
    this.controlled.withdrawAuthorization(row.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('custody.withdrawn'));
        this.load();
      },
      error: (error: { message?: string }) =>
        this.error.set(error?.message || this.translate.instant('custody.withdrawError')),
    });
  }
}
