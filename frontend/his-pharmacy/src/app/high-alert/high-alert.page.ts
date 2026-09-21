import { DatePipe } from '@angular/common';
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
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { HighAlertControl, HighAlertOverride, HighAlertPolicy, LasaGroup } from './high-alert.models';
import { HighAlertService } from './high-alert.service';

/**
 * High-alert and look-alike governance (spec §21; HIS-086).
 *
 * Three things on one screen because they are one decision: which medicines are confusable, how
 * they are written, and what has to happen before a risky one leaves the counter. Splitting them
 * would let a pharmacy approve a tall-man spelling and forget to ask for the confirmation that makes
 * it useful.
 */
@Component({
  selector: 'his-pharmacy-high-alert-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DatePipe,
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

      <div class="high-alert">
        <header class="high-alert__header">
          <div>
            <h1>{{ 'highAlert.title' | translate }}</h1>
            <p class="high-alert__subtitle">{{ 'highAlert.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <section class="high-alert__section">
          <h2>{{ 'highAlert.controls' | translate }}</h2>
          <p class="high-alert__meta">{{ 'highAlert.controlsHint' | translate }}</p>

          <p-table [value]="policies()" dataKey="medicationClass" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'highAlert.class' | translate }}</th>
                <th>{{ 'highAlert.control' | translate }}</th>
                <th>{{ 'highAlert.allowOverride' | translate }}</th>
                <th>{{ 'highAlert.source' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ 'highAlert.classes.' + row.medicationClass | translate }}</td>
                <td>
                  <p-select
                    [options]="controlsFor(row.medicationClass)"
                    [ngModel]="row.control"
                    (ngModelChange)="onControlChange(row, $event)"
                    [disabled]="!canGovern()"
                    optionLabel="label"
                    optionValue="value"
                  />
                </td>
                <td>
                  <p-checkbox
                    [binary]="true"
                    [ngModel]="row.allowOverride"
                    (ngModelChange)="onAllowOverrideChange(row, $event)"
                    [disabled]="!canGovern()"
                    [inputId]="'override-' + row.medicationClass"
                    [ariaLabel]="'highAlert.allowOverride' | translate"
                  />
                </td>
                <td><p-tag severity="secondary" [value]="row.source" /></td>
              </tr>
            </ng-template>
          </p-table>
        </section>

        <section class="high-alert__section">
          <h2>{{ 'highAlert.lasaGroups' | translate }}</h2>
          <p class="high-alert__meta">{{ 'highAlert.lasaHint' | translate }}</p>

          @if (groups().length === 0) {
            <p-message severity="info" [closable]="false">{{ 'highAlert.noGroups' | translate }}</p-message>
          }

          @for (group of groups(); track group.id) {
            <article class="high-alert__group">
              <div class="high-alert__group-top">
                <div>
                  <h3>{{ group.nameEn }} <span class="high-alert__meta">{{ group.code }}</span></h3>
                  <p class="high-alert__meta">
                    {{ 'outpatient.validity' | translate }}: {{ group.effectiveFrom }}
                    @if (group.effectiveTo) {
                      → {{ group.effectiveTo }}
                    }
                  </p>
                </div>
                <div class="high-alert__tags">
                  @if (group.isApproved) {
                    <p-tag severity="success" [value]="'highAlert.approved' | translate" />
                    <span class="high-alert__meta">
                      {{ group.approvedByName }} · {{ group.approvedOn }}
                    </span>
                  } @else {
                    <p-tag severity="warn" [value]="'highAlert.draft' | translate" />
                    @if (canGovern()) {
                      <p-button
                        icon="pi pi-check"
                        [text]="true"
                        size="small"
                        [label]="'highAlert.approve' | translate"
                        (onClick)="approve(group)"
                      />
                    }
                  }
                </div>
              </div>

              <ul class="high-alert__members">
                @for (member of group.members; track member.medicationConceptId) {
                  <li>
                    <strong>{{ member.displayName }}</strong>
                    @if (member.tallManName && !group.isApproved) {
                      <span class="high-alert__meta">{{ 'highAlert.pendingTallMan' | translate }}: {{ member.tallManName }}</span>
                    }
                    <span class="high-alert__meta">{{ member.medicationCode }}</span>
                  </li>
                }
              </ul>
            </article>
          }
        </section>

        <section class="high-alert__section">
          <h2>{{ 'highAlert.overrides' | translate }}</h2>
          <p class="high-alert__meta">{{ 'highAlert.overridesHint' | translate }}</p>

          <p-table [value]="overrides()" dataKey="id" styleClass="pharmacy-table">
            <ng-template #header>
              <tr>
                <th>{{ 'highAlert.when' | translate }}</th>
                <th>{{ 'queue.medication' | translate }}</th>
                <th>{{ 'highAlert.class' | translate }}</th>
                <th>{{ 'highAlert.control' | translate }}</th>
                <th>{{ 'pickup.reason' | translate }}</th>
                <th>{{ 'highAlert.by' | translate }}</th>
                <th>{{ 'locations.title' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-row>
              <tr>
                <td>{{ row.overriddenAt | date: 'short' }}</td>
                <td>{{ row.medicationGenericName }}</td>
                <td>{{ 'highAlert.classes.' + row.medicationClass | translate }}</td>
                <td>{{ 'highAlert.controls_.' + row.control | translate }}</td>
                <td>
                  {{ row.reasonName || '—' }}
                  @if (row.comment) {
                    <span class="high-alert__meta">{{ row.comment }}</span>
                  }
                </td>
                <td>{{ row.overriddenByName }}</td>
                <td>{{ row.pharmacyLocationName }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage>
              <tr>
                <td colspan="7">{{ 'highAlert.noOverrides' | translate }}</td>
              </tr>
            </ng-template>
          </p-table>
        </section>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './high-alert.page.scss',
})
export class HighAlertPage {
  private readonly highAlertService = inject(HighAlertService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly policies = signal<HighAlertPolicy[]>([]);
  protected readonly groups = signal<LasaGroup[]>([]);
  protected readonly overrides = signal<HighAlertOverride[]>([]);
  protected readonly error = signal<string | null>(null);

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:high-alert:govern'));

  private readonly allControls: { label: string; value: HighAlertControl }[] = [
    { label: 'None', value: 'None' },
    { label: 'Independent double check', value: 'IndependentDoubleCheck' },
    { label: 'Barcode confirmation', value: 'BarcodeConfirmation' },
    { label: 'Workflow approval', value: 'WorkflowApproval' },
    { label: 'Explicit confirmation', value: 'ExplicitConfirmation' },
  ];

  constructor() {
    this.load();
  }

  /**
   * An explicit confirmation is the look-alike control and nothing else's, so the other classes are
   * never offered it — the server refuses it, and a dropdown that offers a refused option is a trap.
   */
  protected controlsFor(medicationClass: HighAlertPolicy['medicationClass']): { label: string; value: HighAlertControl }[] {
    return medicationClass === 'LookAlikeSoundAlike'
      ? this.allControls
      : this.allControls.filter((option) => option.value !== 'ExplicitConfirmation');
  }

  protected load(): void {
    this.error.set(null);

    this.highAlertService.policies().subscribe({
      next: (rows) => this.policies.set(rows),
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('highAlert.loadError')),
    });

    this.highAlertService.lasaGroups().subscribe({
      next: (rows) => this.groups.set(rows),
      error: () => this.groups.set([]),
    });

    this.highAlertService.overrides().subscribe({
      next: (rows) => this.overrides.set(rows),
      error: () => this.overrides.set([]),
    });
  }

  protected onControlChange(row: HighAlertPolicy, control: HighAlertControl): void {
    this.save({ ...row, control });
  }

  protected onAllowOverrideChange(row: HighAlertPolicy, allowOverride: boolean): void {
    this.save({ ...row, allowOverride });
  }

  private save(policy: HighAlertPolicy): void {
    this.highAlertService
      .savePolicy({
        facilityId: policy.facilityId,
        medicationClass: policy.medicationClass,
        control: policy.control,
        allowOverride: policy.allowOverride,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('highAlert.policySaved'));
          this.load();
        },
        error: (error: { message?: string }) => {
          this.error.set(error?.message || this.translate.instant('highAlert.policyError'));
          this.load();
        },
      });
  }

  protected approve(group: LasaGroup): void {
    this.highAlertService.approveLasaGroup(group.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('highAlert.groupApproved'));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('highAlert.approveError')),
    });
  }
}
