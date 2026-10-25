import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent, ButtonComponent, ConfirmDialogService, DataTableCellDirective, DataTableComponent,
  InputComponent, ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { SelectModule } from 'primeng/select';
import { DatePickerModule } from 'primeng/datepicker';
import { WorkflowNavComponent } from '../shared/workflow-nav.component';
import { WorkflowApiService } from '../shared/workflow-api.service';
import { WorkflowDelegation } from '../shared/workflow.models';

/**
 * My delegation windows (given and received, spec §20/§28): create a time-boxed hand-over of new
 * tasks to a colleague, see who covers whom, and revoke early.
 */
@Component({
  selector: 'his-workflow-delegations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule,
    DataTableCellDirective, DataTableComponent, TagModule, SelectModule, DatePickerModule, TranslatePipe, WorkflowNavComponent,
  ],
  // DatePipe is used from a `columns()` cell callback now (not the template).
  providers: [DatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-workflow-nav />
      </div>

      <div class="delegations">
        @if (creating()) {
          <section class="delegations__create">
            <div class="delegations__create-grid">
              <label class="delegations__field" for="delegateSelect">
                <span class="delegations__field-label">{{ 'delegations.form.delegate' | translate }}</span>
                <p-select
                  inputId="delegateSelect"
                  [options]="userOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [filter]="true"
                  [ngModel]="delegateId()"
                  (ngModelChange)="delegateId.set($event)"
                  [placeholder]="'delegations.form.delegatePlaceholder' | translate"
                />
              </label>
              <label class="delegations__field" for="startsAt">
                <span class="delegations__field-label">{{ 'delegations.form.startsAt' | translate }}</span>
                <p-datepicker inputId="startsAt" [ngModel]="startsAt()" (ngModelChange)="startsAt.set($event)"
                  [showTime]="true" hourFormat="24" dateFormat="yy-mm-dd" [showIcon]="true" appendTo="body" />
              </label>
              <label class="delegations__field" for="endsAt">
                <span class="delegations__field-label">{{ 'delegations.form.endsAt' | translate }}</span>
                <p-datepicker inputId="endsAt" [ngModel]="endsAt()" (ngModelChange)="endsAt.set($event)"
                  [showTime]="true" hourFormat="24" dateFormat="yy-mm-dd" [showIcon]="true" appendTo="body"
                  [minDate]="startsAt() ?? undefined" />
              </label>
              <label class="delegations__field" for="moduleScope">
                <span class="delegations__field-label">{{ 'delegations.form.moduleScope' | translate }}</span>
                <p-select inputId="moduleScope" [options]="moduleOptions()" optionLabel="label" optionValue="value"
                  [showClear]="true" [ngModel]="sourceModule()" (ngModelChange)="sourceModule.set($event)"
                  [placeholder]="'delegations.allModules' | translate" appendTo="body" />
              </label>
              <gl-input [label]="'delegations.form.reason' | translate" [(ngModel)]="reason" />
            </div>
            <div class="delegations__create-actions">
              <gl-button [loading]="saving()" [disabled]="!delegateId() || !startsAt() || !endsAt()" (click)="create()">
                {{ 'delegations.form.submit' | translate }}
              </gl-button>
            </div>
          </section>
        }

        <gl-data-table
          [items]="delegations()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'delegations.title' | translate"
          [rowActions]="rowActions()"
        >
          <gl-button toolbar-actions variant="secondary" (click)="creating.set(!creating())">
            {{ (creating() ? 'delegations.close' : 'delegations.new') | translate }}
          </gl-button>
          <ng-template glCell="status" let-delegation>
            <p-tag
              [severity]="delegation.status === 'Active' ? 'success'
                : delegation.status === 'Scheduled' ? 'info' : 'secondary'"
              [value]="'delegations.status.' + delegation.status | translate"
            />
          </ng-template>
        </gl-data-table>
      </div>
    </gl-app-shell-layout>
  `,
})
export class DelegationsPage {
  private readonly workflowApi = inject(WorkflowApiService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly datePipe = inject(DatePipe);

  protected readonly delegations = signal<WorkflowDelegation[]>([]);
  protected readonly loading = signal(true);
  protected readonly creating = signal(false);
  protected readonly saving = signal(false);
  protected readonly userOptions = signal<{ label: string; value: string }[]>([]);

  protected readonly delegateId = signal<string | null>(null);
  protected readonly startsAt = signal<Date | null>(null);
  protected readonly endsAt = signal<Date | null>(null);
  /** Null = every module; otherwise one of the workflow source-module codes. */
  protected readonly sourceModule = signal<string | null>(null);

  // The modules that originate workflow instances; a delegation scoped to one only hands over that module's tasks.
  private readonly modules = ['hr', 'inventory', 'pharmacy', 'billing', 'emr', 'lab'];
  protected readonly moduleOptions = computed(() => {
    // Reading currentLang() makes the labels re-render on a language switch.
    this.translate.currentLang();
    return this.modules.map((module) => ({ label: this.translate.instant('enums.module.' + module), value: module }));
  });
  protected reason = '';

  protected readonly columns = computed<DataTableColumn<WorkflowDelegation>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'from', header: this.translate.instant('delegations.columns.from'), alwaysVisible: true, cell: (row) => row.delegatorUsername },
      { key: 'to', header: this.translate.instant('delegations.columns.to'), cell: (row) => row.delegateUsername },
      {
        key: 'window',
        header: this.translate.instant('delegations.columns.window'),
        cell: (row) =>
          `${this.datePipe.transform(row.startsAt, 'MMM d, y HH:mm')} → ${this.datePipe.transform(row.endsAt, 'MMM d, y HH:mm')}`,
      },
      {
        key: 'scope',
        header: this.translate.instant('delegations.columns.scope'),
        cell: (row) => this.translate.instant(row.sourceModule ? 'enums.module.' + row.sourceModule : 'delegations.allModules'),
      },
      { key: 'reason', header: this.translate.instant('common.reason'), cell: (row) => row.reason ?? this.translate.instant('common.none') },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<WorkflowDelegation>[]>(() => {
    this.translate.currentLang();
    return [
      {
        icon: 'pi pi-ban',
        label: this.translate.instant('delegations.revoke'),
        severity: 'danger',
        visible: (row) => row.status === 'Active' || row.status === 'Scheduled',
        onClick: (row) => this.revoke(row),
      },
    ];
  });

  constructor() {
    this.reload();
    this.loadUsers();
  }

  private reload(): void {
    this.workflowApi.listMyDelegations().subscribe({
      next: (delegations) => {
        this.delegations.set(delegations);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error(this.translate.instant('delegations.loadFailed'));
        this.loading.set(false);
      },
    });
  }

  private loadUsers(): void {
    this.workflowApi.listAssignableUsers().subscribe({
      next: (users) => this.userOptions.set(users.map((u) => ({ label: u.username, value: u.id }))),
      error: () => undefined,
    });
  }

  protected create(): void {
    const startsAt = this.startsAt();
    const endsAt = this.endsAt();
    if (!startsAt || !endsAt || endsAt <= startsAt) {
      this.toastService.warning(this.translate.instant('delegations.invalidWindow'));
      return;
    }

    this.saving.set(true);
    this.workflowApi
      .createDelegation({
        delegateId: this.delegateId()!,
        startsAt: startsAt.toISOString(),
        endsAt: endsAt.toISOString(),
        sourceModule: this.sourceModule(),
        reason: this.reason.trim() || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('delegations.created'));
          this.creating.set(false);
          this.saving.set(false);
          this.reload();
        },
        error: () => {
          this.toastService.error(this.translate.instant('delegations.createFailed'));
          this.saving.set(false);
        },
      });
  }

  protected async revoke(delegation: WorkflowDelegation): Promise<void> {
    const confirmed = await this.confirmDialog.confirm({
      title: this.translate.instant('delegations.revokeConfirm.title'),
      message: this.translate.instant('delegations.revokeConfirm.message', { delegate: delegation.delegateUsername }),
      confirmLabel: this.translate.instant('delegations.revokeConfirm.confirm'),
      cancelLabel: this.translate.instant('common.cancel'),
      variant: 'danger',
    });
    if (!confirmed) return;

    this.workflowApi.revokeDelegation(delegation.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('delegations.revoked'));
        this.reload();
      },
      error: () => this.toastService.error(this.translate.instant('delegations.revokeFailed')),
    });
  }
}
