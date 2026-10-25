import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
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
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { TagModule } from 'primeng/tag';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import {
  PharmacyCredentialStatus,
  canLift,
  credentialState,
  credentialTone,
} from './credentials.models';
import { PharmacyCredentialsService } from './credentials.service';

/**
 * Who may verify and dispense today (spec §42; HIS-098).
 *
 * A permission says what a job title may do; it has never said whether the person still holds a
 * licence. HR has known all along. This is the board where a pharmacy manager sees who is blocked,
 * who has a month left, and who HR has not recorded a licence for at all — the last being a gap
 * nobody would otherwise notice until an inspection.
 */
@Component({
  selector: 'his-pharmacy-credentials-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    CheckboxModule,
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    FormsModule,
    InputTextModule,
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

      <div class="credentials">
        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <p-message severity="info" [closable]="false">{{ 'credentials.notice' | translate }}</p-message>

        <gl-data-table
          [items]="rows()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'appUserId'"
          [title]="'credentials.title' | translate"
          [description]="'credentials.subtitle' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="setBlockedOnly(false)"
        >
          <p-button toolbar-actions icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
          <ng-template glFilters>
            <p-checkbox
              inputId="blocked-only"
              [binary]="true"
              [ngModel]="blockedOnly()"
              (ngModelChange)="setBlockedOnly($event)"
            />
            <label for="blocked-only">{{ 'credentials.blockedOnly' | translate }}</label>
          </ng-template>
          <ng-template glCell="licence" let-row>
            {{ row.credentialNumber ?? ('credentials.noLicence' | translate) }}
            @if (row.issuingAuthority) {
              <div class="credentials__meta">{{ row.issuingAuthority }}</div>
            }
          </ng-template>
          <ng-template glCell="status" let-row>
            <p-tag [severity]="toneOf(row)" [value]="'credentials.states.' + stateOf(row) | translate" />
            @if (row.blockingReason) {
              <div class="credentials__meta">
                {{ 'credentials.reasons.' + row.blockingReason | translate }}
                @if (row.suspendedFrom) {
                  · {{ row.suspendedFrom }}
                }
              </div>
            }
            @if (row.suspensionNote) {
              <div class="credentials__meta">{{ row.suspensionNote }}</div>
            }
          </ng-template>
          <ng-template glCell="actions" let-row>
            @if (canGovern()) {
              @if (liftableOf(row)) {
                <input
                  pInputText
                  [id]="'reason-' + row.appUserId"
                  [ngModel]="reasons[row.appUserId] ?? ''"
                  (ngModelChange)="reasons[row.appUserId] = $event"
                  [placeholder]="'credentials.liftReason' | translate"
                />
                <p-button
                  size="small"
                  [label]="'credentials.lift' | translate"
                  [disabled]="!reasons[row.appUserId]?.trim()"
                  (onClick)="lift(row)"
                />
              } @else if (!row.isBlocked) {
                <input
                  pInputText
                  [id]="'suspend-' + row.appUserId"
                  [ngModel]="reasons[row.appUserId] ?? ''"
                  (ngModelChange)="reasons[row.appUserId] = $event"
                  [placeholder]="'credentials.suspendReason' | translate"
                />
                <p-button
                  size="small"
                  severity="danger"
                  [text]="true"
                  [label]="'credentials.suspend' | translate"
                  [disabled]="!reasons[row.appUserId]?.trim()"
                  (onClick)="suspend(row)"
                />
              } @else {
                <span class="credentials__meta">{{ 'credentials.fixInHr' | translate }}</span>
              }
            }
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './credentials.page.scss',
})
export class PharmacyCredentialsPage {
  private readonly credentials = inject(PharmacyCredentialsService);
  private readonly permissions = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly rows = signal<PharmacyCredentialStatus[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly blockedOnly = signal(false);

  protected reasons: Partial<Record<string, string>> = {};

  protected readonly canGovern = computed(() => this.permissions.hasPermission('pharmacy:credentials:govern'));

  protected readonly toneOf = credentialTone;
  protected readonly stateOf = credentialState;
  protected readonly liftableOf = canLift;

  protected readonly activeFilterSummary = computed(() => (this.blockedOnly() ? [this.translate.instant('credentials.blockedOnly')] : []));

  protected readonly columns = computed<DataTableColumn<PharmacyCredentialStatus>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'person', header: this.translate.instant('credentials.person'), alwaysVisible: true, cell: (row) => row.userName },
      { key: 'licence', header: this.translate.instant('credentials.licence'), exportable: false },
      { key: 'expiry', header: this.translate.instant('credentials.expiry'), cell: (row) => row.expiryDate ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
      { key: 'actions', header: this.translate.instant('common.actions'), exportable: false },
    ];
  });

  constructor() {
    this.load();
  }

  protected setBlockedOnly(value: boolean): void {
    this.blockedOnly.set(value);
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.credentials.board(this.blockedOnly()).subscribe({
      next: (rows) => {
        this.rows.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.translate.instant('credentials.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  protected suspend(row: PharmacyCredentialStatus): void {
    const reason = this.reasons[row.appUserId]?.trim();

    if (!reason) {
      return;
    }

    this.credentials.suspend(row.appUserId, reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('credentials.suspended'));
        delete this.reasons[row.appUserId];
        this.load();
      },
      error: (err: { message?: string }) =>
        this.toastService.error(err?.message || this.translate.instant('credentials.saveFailed')),
    });
  }

  protected lift(row: PharmacyCredentialStatus): void {
    const reason = this.reasons[row.appUserId]?.trim();

    // A block removed with no explanation is the audit question nobody can answer a year later.
    if (!reason || !row.suspensionId) {
      return;
    }

    this.credentials.lift(row.suspensionId, reason).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('credentials.lifted'));
        delete this.reasons[row.appUserId];
        this.load();
      },
      error: (err: { message?: string }) =>
        this.toastService.error(err?.message || this.translate.instant('credentials.saveFailed')),
    });
  }
}
