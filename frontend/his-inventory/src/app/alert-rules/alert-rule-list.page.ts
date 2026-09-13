import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryListPageComponent } from '../shared/inventory-list-page.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { AlertRuleCatalog, InventoryAlertRule, AlertModule, groupEventTypes } from './alert-rule.models';
import { AlertRuleService } from './alert-rule.service';

/**
 * Who is told when an inventory event happens. Seven events were detected and delivered to whoever
 * a rule named, and nothing could create a rule -- so every alert was silent. This is the page that
 * ends that: one row per (event, facility, role), switched on or off, group-wide unless narrowed.
 */
@Component({
  selector: 'his-inventory-alert-rule-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryListPageComponent,
    InventoryFormDialogComponent,
    ButtonModule,
    SelectModule,
    TableModule,
    TagModule,
    ToggleSwitchModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'alertRules.title' | translate" [subtitle]="'alertRules.subtitle' | translate">
      @if (canManage) {
        <p-button actions icon="pi pi-plus" [label]="'alertRules.newButton' | translate" (onClick)="openNew()" />
      }

      <his-inventory-form-dialog
        [(visible)]="dialogVisible"
        [header]="'alertRules.newButton' | translate"
        [saving]="saving()"
        [submitDisabled]="form.invalid"
        [error]="saveError()"
        [submitLabel]="'alertRules.create' | translate"
        (submitted)="save()"
        (cancelled)="cancelNew()"
      >
        <div [formGroup]="form" class="inventory-control-grid">
          <label class="inventory-field" for="ar-event">
            {{ 'alertRules.event' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="ar-event"
              formControlName="eventType"
              [options]="eventGroups()"
              [group]="true"
              optionGroupLabel="label"
              optionGroupChildren="items"
              optionLabel="title"
              optionValue="eventType"
              [placeholder]="'alertRules.event' | translate"
              appendTo="body"
            />
          </label>
          <label class="inventory-field" for="ar-role">
            {{ 'alertRules.role' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="ar-role"
              formControlName="recipientRoleId"
              [options]="catalog()?.roles ?? []"
              optionLabel="name"
              optionValue="id"
              [filter]="true"
              [placeholder]="'alertRules.role' | translate"
              appendTo="body"
            />
          </label>
          <label class="inventory-field" for="ar-facility">
            {{ 'alertRules.facility' | translate }}
            <p-select
              inputId="ar-facility"
              formControlName="facilityId"
              [options]="facilityOptions()"
              optionLabel="label"
              optionValue="value"
              [showClear]="true"
              [placeholder]="'alertRules.groupWide' | translate"
              appendTo="body"
            />
          </label>
          <p class="alert-rules__hint">{{ 'alertRules.facilityHint' | translate }}</p>
        </div>
      </his-inventory-form-dialog>

      <his-inventory-list-page
        [loading]="loading()"
        [resultCount]="rules().length"
        [error]="loadError()"
        [filterSummary]="filterSummary()"
        (retry)="reload()"
        (clearFilters)="clearFilters()"
      >
        <ng-container filters>
          <p-select
            [options]="eventGroups()"
            [group]="true"
            optionGroupLabel="label"
            optionGroupChildren="items"
            optionLabel="title"
            optionValue="eventType"
            [ngModel]="eventFilter()"
            (ngModelChange)="onEventFilterChange($event)"
            [showClear]="true"
            [placeholder]="'alertRules.allEvents' | translate"
            [attr.aria-label]="'alertRules.event' | translate"
            class="alert-rules__filter"
          />
        </ng-container>

        <p-table [value]="rules()" [loading]="loading()" dataKey="id" [rowHover]="true" styleClass="inventory-table">
          <ng-template #header>
            <tr>
              <th>{{ 'alertRules.event' | translate }}</th>
              <th>{{ 'alertRules.module' | translate }}</th>
              <th>{{ 'alertRules.facility' | translate }}</th>
              <th>{{ 'alertRules.role' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
              <th></th>
            </tr>
          </ng-template>
          <ng-template #body let-rule>
            <tr>
              <td>
                <div class="inventory-identity">
                  <span class="inventory-identity__primary">{{ rule.eventTitle }}</span>
                  <span class="inventory-identity__secondary inventory-identifier">{{ rule.eventType }}</span>
                </div>
              </td>
              <td>
                <p-tag [severity]="rule.module === 'Pharmacy' ? 'warn' : 'info'" [value]="moduleLabel(rule.module)" />
              </td>
              <td>
                @if (rule.facilityId) {
                  {{ rule.facilityName | localizedName: rule.facilityArabicName }}
                } @else {
                  <p-tag severity="info" [value]="'alertRules.groupWide' | translate" />
                }
              </td>
              <td>{{ rule.recipientRoleName }}</td>
              <td>
                @if (canManage) {
                  <p-toggleswitch
                    [ngModel]="rule.isActive"
                    (ngModelChange)="setActive(rule, $event)"
                    [disabled]="busyId() === rule.id"
                    [attr.aria-label]="'alertRules.activeToggle' | translate"
                  />
                } @else {
                  <p-tag
                    [severity]="rule.isActive ? 'success' : 'secondary'"
                    [value]="(rule.isActive ? 'common.active' : 'common.inactive') | translate"
                  />
                }
              </td>
              <td>
                @if (canManage) {
                  <p-button
                    icon="pi pi-trash"
                    severity="danger"
                    [text]="true"
                    [disabled]="busyId() === rule.id"
                    [ariaLabel]="'common.delete' | translate"
                    (onClick)="remove(rule)"
                  />
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="5">
                <div class="inventory-empty">
                  <span class="inventory-empty__icon"><i class="pi pi-bell-slash" aria-hidden="true"></i></span>
                  <p class="inventory-empty__title">{{ 'alertRules.emptyTitle' | translate }}</p>
                  <p class="inventory-empty__subtitle">{{ 'alertRules.emptySubtitle' | translate }}</p>
                </div>
              </td>
            </tr>
          </ng-template>
        </p-table>
      </his-inventory-list-page>
    </his-inventory-page>
  `,
  styleUrl: './alert-rule-list.page.scss',
})
export class AlertRuleListPage {
  private readonly alertRuleService = inject(AlertRuleService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);

  protected readonly canManage = this.permissionService.hasPermission('inventory:alert-rules:manage');

  protected readonly rules = signal<InventoryAlertRule[]>([]);
  protected readonly catalog = signal<AlertRuleCatalog | null>(null);
  protected readonly eventFilter = signal<string | null>(null);
  protected readonly dialogVisible = signal(false);
  protected readonly saving = signal(false);
  protected readonly loading = signal(false);
  protected readonly busyId = signal<string | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    eventType: ['', Validators.required],
    recipientRoleId: ['', Validators.required],
    facilityId: [null as string | null],
  });

  // One picker for both modules, grouped, so a pharmacy manager and a storekeeper read the same
  // list and neither has to know the event-type string (HIS-057).
  protected readonly eventGroups = computed(() => {
    this.translate.currentLang();
    return groupEventTypes(this.catalog()?.eventTypes ?? [], (module) => this.moduleLabel(module));
  });

  protected moduleLabel(module: AlertModule): string {
    return this.translate.instant(module === 'Pharmacy' ? 'alertRules.modulePharmacy' : 'alertRules.moduleInventory');
  }

  protected readonly facilityOptions = computed(() =>
    (this.catalog()?.facilities ?? []).map((f) => ({ value: f.id, label: `${f.code} — ${f.name}` })),
  );

  protected readonly filterSummary = computed(() => {
    const eventType = this.eventFilter();
    const title = this.catalog()?.eventTypes.find((e) => e.eventType === eventType)?.title;
    return eventType ? [`${this.translate.instant('alertRules.event')}: ${title ?? eventType}`] : [];
  });

  constructor() {
    this.load();
    this.alertRuleService.catalog().subscribe({
      next: (catalog) => this.catalog.set(catalog),
      // The list still reads without it; only the pickers go without options.
      error: () => undefined,
    });
  }

  protected onEventFilterChange(eventType: string | null): void {
    this.eventFilter.set(eventType);
    this.load();
  }

  protected clearFilters(): void {
    this.eventFilter.set(null);
    this.load();
  }

  protected reload(): void {
    this.load();
  }

  protected openNew(): void {
    this.cancelNew();
    this.dialogVisible.set(true);
  }

  protected cancelNew(): void {
    this.form.reset({ eventType: '', recipientRoleId: '', facilityId: null });
    this.saveError.set(null);
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);
    this.saveError.set(null);

    this.alertRuleService
      .create({ eventType: value.eventType, recipientRoleId: value.recipientRoleId, facilityId: value.facilityId }, crypto.randomUUID())
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('alertRules.createdToast'));
          this.saving.set(false);
          this.dialogVisible.set(false);
          this.cancelNew();
          this.load();
        },
        error: (error: { status?: number; error?: { detail?: string } }) => {
          // 409 is the one failure a person can act on: that role already hears about this.
          this.saveError.set(
            error.status === 409
              ? this.translate.instant('alertRules.duplicate')
              : (error.error?.detail ?? this.translate.instant('alertRules.createError')),
          );
          this.saving.set(false);
        },
      });
  }

  protected setActive(rule: InventoryAlertRule, isActive: boolean): void {
    this.busyId.set(rule.id);
    this.alertRuleService.setActive(rule.id, isActive).subscribe({
      next: () => {
        this.rules.update((rules) => rules.map((r) => (r.id === rule.id ? { ...r, isActive } : r)));
        this.busyId.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('alertRules.updateError'));
        this.busyId.set(null);
        this.load();
      },
    });
  }

  protected async remove(rule: InventoryAlertRule): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('alertRules.deleteTitle'),
      message: this.translate.instant('alertRules.deleteMessage', { event: rule.eventTitle, role: rule.recipientRoleName }),
      confirmLabel: this.translate.instant('common.delete'),
      cancelLabel: this.translate.instant('common.cancel'),
      variant: 'danger',
    });

    if (!confirmed) {
      return;
    }

    this.busyId.set(rule.id);
    this.alertRuleService.delete(rule.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('alertRules.deletedToast'));
        this.busyId.set(null);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('alertRules.deleteError'));
        this.busyId.set(null);
      },
    });
  }

  private load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.alertRuleService.list(this.eventFilter()).subscribe({
      next: (rules) => {
        this.rules.set(rules);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(this.translate.instant('alertRules.loadError'));
        this.loading.set(false);
      },
    });
  }
}
