import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  AuthService,
  DataTableCellDirective,
  DataTableComponent,
  DataTableFiltersDirective,
  PermissionService,
  ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { TextareaModule } from 'primeng/textarea';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { PharmacyAuthorizationRequest, PharmacyAuthorizationStatus } from './authorization.models';
import { PharmacyAuthorizationService } from './authorization.service';

/**
 * The requests this pharmacist has outstanding with somebody else (spec §3.2; HIS-085): what was
 * asked, where it is, and the link across to the task that will decide it.
 *
 * The deep link is the point of the screen. A request that has gone to a committee is not pharmacy's
 * to chase in pharmacy's own system; what a pharmacist needs is to get to the task and see who is
 * sitting on it.
 */
@Component({
  selector: 'his-pharmacy-authorizations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    DialogModule,
    TextareaModule,
    DatePipe,
    FormsModule,
    MessageModule,
    PharmacyNavComponent,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="authorizations">
        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <gl-data-table
          [items]="rows()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'authorizations.title' | translate"
          [description]="'authorizations.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="onMineOnlyChange(false); onOpenOnlyChange(false)"
        >
          <p-button toolbar-actions icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          <ng-template glFilters>
            <label class="authorizations__check" for="authorizations-mine">
              <p-checkbox inputId="authorizations-mine" [binary]="true" [ngModel]="mineOnly()" (ngModelChange)="onMineOnlyChange($event)" />
              {{ 'authorizations.mineOnly' | translate }}
            </label>
            <label class="authorizations__check" for="authorizations-open">
              <p-checkbox inputId="authorizations-open" [binary]="true" [ngModel]="openOnly()" (ngModelChange)="onOpenOnlyChange($event)" />
              {{ 'authorizations.openOnly' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="kind" let-row>
            {{ 'authorizations.kinds.' + row.kind | translate }}
            @if (row.requestVersion > 1) {
              <span class="authorizations__meta">v{{ row.requestVersion }}</span>
            }
          </ng-template>
          <ng-template glCell="rationale" let-row>
            {{ row.clinicalRationaleName || '—' }}
            @if (row.rationaleNote) {
              <span class="authorizations__meta">{{ row.rationaleNote }}</span>
            }
          </ng-template>
          <ng-template glCell="status" let-row>
            <p-tag [severity]="statusTone(row.status)" [value]="'authorizations.statuses.' + row.status | translate" />
            @if (row.wasEmergencyOverride) {
              <p-tag severity="danger" [value]="'authorizations.overrideTaken' | translate" />
            }
            @if (row.authorizes) {
              <p-tag severity="success" [value]="'authorizations.authorizes' | translate" />
            }
          </ng-template>
          <ng-template glCell="requested" let-row>
            {{ row.requestedAt | date: 'short' }}
            <span class="authorizations__meta">{{ row.requestedByName }}</span>
          </ng-template>
          <ng-template glCell="actions" let-row>
            <div class="authorizations__row-actions">
              @if (row.taskDeepLink) {
                <a class="authorizations__link" [href]="row.taskDeepLink" target="_blank" rel="noopener">
                  {{ 'authorizations.openTask' | translate }}
                </a>
              }
              @if (row.pharmacyOrderId) {
                <p-button
                  icon="pi pi-search"
                  [text]="true"
                  size="small"
                  [label]="'queue.review' | translate"
                  (onClick)="openOrder(row)"
                />
              }
              @if (canReturn(row)) {
                <p-button
                  icon="pi pi-replay"
                  [text]="true"
                  size="small"
                  [label]="'authorizations.returnForInformation' | translate"
                  (onClick)="openReason('return', row)"
                />
              }
              @if (canWithdraw(row)) {
                <p-button
                  icon="pi pi-times"
                  [text]="true"
                  size="small"
                  severity="danger"
                  [label]="'authorizations.withdraw' | translate"
                  (onClick)="openReason('cancel', row)"
                />
              }
              @if (row.status === 'Returned' && canRequest()) {
                <p-button
                  icon="pi pi-send"
                  [text]="true"
                  size="small"
                  [label]="'authorizations.resubmit' | translate"
                  (onClick)="resubmit(row)"
                />
              }
            </div>
          </ng-template>
        </gl-data-table>
      </div>

      <p-dialog
        [visible]="reasonFor() !== null"
        (visibleChange)="$event ? null : reasonFor.set(null)"
        [modal]="true"
        [header]="(reasonAction() === 'return' ? 'authorizations.returnForInformation' : 'authorizations.withdraw') | translate"
        [style]="{ width: 'min(32rem, 95vw)' }"
      >
        <label class="authorizations__reason" for="authorization-reason">
          <span>{{ (reasonAction() === 'return' ? 'authorizations.returnReason' : 'authorizations.withdrawReason') | translate }} <span aria-hidden="true">*</span></span>
          <textarea pTextarea id="authorization-reason" rows="3" [ngModel]="reason()" (ngModelChange)="reason.set($event)"></textarea>
        </label>
        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="reasonFor.set(null)" />
          <p-button
            [severity]="reasonAction() === 'cancel' ? 'danger' : 'primary'"
            [label]="(reasonAction() === 'return' ? 'authorizations.returnForInformation' : 'authorizations.withdraw') | translate"
            [loading]="acting()"
            [disabled]="!reason().trim() || acting()"
            (onClick)="confirmReason()"
          />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './authorizations.page.scss',
})
export class AuthorizationsPage {
  private readonly authorizationService = inject(PharmacyAuthorizationService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<PharmacyAuthorizationRequest[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly mineOnly = signal(true);
  protected readonly openOnly = signal(false);

  protected readonly canRequest = computed(() => this.permissions.hasPermission('pharmacy:authorizations:request'));

  private readonly authService = inject(AuthService);
  private readonly hasReturnPermission = computed(() => this.permissions.hasPermission('pharmacy:authorizations:return'));
  private readonly currentUserId = computed(() => this.authService.currentUser()?.userId ?? null);

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    if (this.mineOnly()) summary.push(this.translate.instant('authorizations.mineOnly'));
    if (this.openOnly()) summary.push(this.translate.instant('authorizations.openOnly'));
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<PharmacyAuthorizationRequest>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'kind', header: this.translate.instant('authorizations.kind'), alwaysVisible: true, exportable: false },
      { key: 'medication', header: this.translate.instant('queue.medication'), cell: (row) => row.medicationDisplay || row.medicationGenericName || '—' },
      { key: 'patient', header: this.translate.instant('queue.patient'), cell: (row) => row.patientName || '—' },
      { key: 'rationale', header: this.translate.instant('authorizations.rationale'), exportable: false },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'requested', header: this.translate.instant('authorizations.requested'), exportable: false },
      { key: 'actions', header: this.translate.instant('common.actions'), exportable: false },
    ];
  });

  protected readonly reasonFor = signal<PharmacyAuthorizationRequest | null>(null);
  protected readonly reasonAction = signal<'return' | 'cancel'>('cancel');
  protected readonly reason = signal('');
  protected readonly acting = signal(false);

  /** Only the requester withdraws, and only while undecided (Approved, Rejected and Cancelled are final). */
  protected canWithdraw(row: PharmacyAuthorizationRequest): boolean {
    return this.canRequest()
      && row.requestedByUserId === this.currentUserId()
      && !(['Approved', 'Rejected', 'Cancelled'] as PharmacyAuthorizationStatus[]).includes(row.status);
  }

  /** A reviewer -- never the requester (spec §47) -- returns a request that is out for a decision. */
  protected canReturn(row: PharmacyAuthorizationRequest): boolean {
    return this.hasReturnPermission()
      && row.requestedByUserId !== this.currentUserId()
      && (row.status === 'Submitted' || row.status === 'PendingExternalApproval');
  }

  protected openReason(action: 'return' | 'cancel', row: PharmacyAuthorizationRequest): void {
    this.reasonAction.set(action);
    this.reason.set('');
    this.reasonFor.set(row);
  }

  protected confirmReason(): void {
    const row = this.reasonFor();
    const reason = this.reason().trim();
    if (!row || !reason || this.acting()) {
      return;
    }
    const action = this.reasonAction();
    this.acting.set(true);
    const request = action === 'return'
      ? this.authorizationService.returnForInformation(row.id, reason)
      : this.authorizationService.cancel(row.id, reason);
    request.subscribe({
      next: () => {
        this.acting.set(false);
        this.reasonFor.set(null);
        this.toastService.success(this.translate.instant(action === 'return' ? 'authorizations.returnedToast' : 'authorizations.withdrawnToast'));
        this.load();
      },
      error: (error: { message?: string }) => {
        this.acting.set(false);
        this.reasonFor.set(null);
        this.error.set(error?.message || this.translate.instant('authorizations.actionError'));
      },
    });
  }

  constructor() {
    this.load();
  }

  protected statusTone(status: PharmacyAuthorizationStatus): 'success' | 'danger' | 'warn' | 'info' | 'secondary' {
    switch (status) {
      case 'Approved':
        return 'success';
      case 'Rejected':
      case 'Cancelled':
        return 'danger';
      case 'Returned':
        return 'warn';
      case 'PendingExternalApproval':
      case 'Submitted':
        return 'info';
      default:
        return 'secondary';
    }
  }

  protected onMineOnlyChange(value: boolean): void {
    this.mineOnly.set(value);
    this.load();
  }

  protected onOpenOnlyChange(value: boolean): void {
    this.openOnly.set(value);
    this.load();
  }

  protected openOrder(row: PharmacyAuthorizationRequest): void {
    window.location.assign(`/pharmacy/queue/${row.pharmacyOrderId}`);
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.authorizationService.list({ mineOnly: this.mineOnly(), openOnly: this.openOnly() }).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('authorizations.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected resubmit(row: PharmacyAuthorizationRequest): void {
    this.authorizationService.submit(row.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('authorizations.resubmitted'));
        this.load();
      },
      error: (error: { message?: string }) => this.error.set(error?.message || this.translate.instant('authorizations.submitError')),
    });
  }
}
