import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AppShellLayoutComponent, DataTableCellDirective, DataTableComponent, ToastService,
  type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { PostingRule, PostingRuleEventType } from './posting-rule.models';
import { InventoryPostingAccountsComponent } from './inventory-posting-accounts.component';
import { PostingRuleService } from './posting-rule.service';

@Component({
  selector: 'his-billing-posting-rule-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, FormsModule, ReactiveFormsModule, BillingNavComponent, InventoryPostingAccountsComponent,
    ButtonModule, DataTableCellDirective, DataTableComponent, DialogModule, SelectModule, TagModule, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pr-page">
        <p-dialog [header]="editingId() === null ? ('postingRules.newRule' | translate) : ('postingRules.editRule' | translate: { event: editingEvent() })" [modal]="true" [(visible)]="ruleDialogOpen" (onHide)="cancelEdit()" [style]="{ width: 'min(48rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="pr-page__form">
            <div class="pr-page__row">
              <label class="pr-page__field">
                {{ 'postingRules.event' | translate }} <span class="pr-page__required" aria-hidden="true">*</span>
                <p-select formControlName="event" [options]="availableEventTypes()" optionLabel="event" optionValue="event" [disabled]="editingId() !== null" [placeholder]="'postingRules.selectEvent' | translate" />
              </label>
              <label class="pr-page__field">
                {{ 'postingRules.debitAccount' | translate }}
                <p-select formControlName="debitAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" [placeholder]="'postingRules.none' | translate" [showClear]="true">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="pr-page__field">
                {{ 'postingRules.creditAccount' | translate }}
                <p-select formControlName="creditAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" [placeholder]="'postingRules.none' | translate" [showClear]="true">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="pr-page__field">
                {{ 'postingRules.taxAccount' | translate }}
                <p-select formControlName="taxAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" [placeholder]="'postingRules.none' | translate" [showClear]="true">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="pr-page__form-actions">
              @if (editingId() !== null) {
                <p-button type="button" severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="cancelEdit()" />
              } @else {
                <span></span>
              }
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" [label]="(editingId() === null ? 'postingRules.addRule' : 'postingRules.saveChanges') | translate" />
            </div>
          </form>
        </p-dialog>

        <gl-data-table
          [items]="rules()"
          [columns]="columns()"
          [lazy]="false"
          [rowKey]="'id'"
          [title]="'postingRules.title' | translate"
          [description]="'postingRules.subtitle' | translate"
          [rowActions]="rowActions()"
        >
          <p-button toolbar-actions [label]="'postingRules.newRule' | translate" icon="pi pi-plus" (onClick)="ruleDialogOpen.set(true)" />
          <ng-template glCell="status" let-rule>
            <p-tag [severity]="rule.isActive ? 'success' : 'secondary'" [value]="(rule.isActive ? 'common.active' : 'common.inactive') | translate" />
          </ng-template>
        </gl-data-table>

        <his-billing-inventory-posting-accounts [accounts]="accounts()" />
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: './posting-rule-list.page.scss',
})
export class PostingRuleListPage {
  private readonly postingRuleService = inject(PostingRuleService);
  private readonly accountService = inject(AccountService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly ruleDialogOpen = signal(false);
  protected readonly rules = signal<PostingRule[]>([]);
  protected readonly eventTypes = signal<PostingRuleEventType[]>([]);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly saving = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editingEvent = signal('');

  protected readonly postingAccounts = () => this.accounts().filter((a) => a.isPostingAccount);

  /** An event that already has a rule is not offered again -- Edit changes the existing one instead. */
  protected readonly availableEventTypes = () => {
    const configured = new Set(this.rules().map((r) => r.event));
    return this.editingId() === null ? this.eventTypes().filter((e) => !configured.has(e.event)) : this.eventTypes();
  };

  protected readonly form = this.formBuilder.nonNullable.group({
    event: [null as string | null, Validators.required],
    debitAccountId: [null as string | null],
    creditAccountId: [null as string | null],
    taxAccountId: [null as string | null],
  });

  constructor() {
    this.loadRules();
    this.postingRuleService.eventTypes().subscribe((eventTypes) => this.eventTypes.set(eventTypes));
    this.accountService.list(false).subscribe((accounts) => this.accounts.set(accounts));
  }

  protected accountLabel(account: Account | undefined): string {
    return account ? `${account.code} -- ${account.name}` : '';
  }

  protected readonly columns = computed<DataTableColumn<PostingRule>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'event', header: this.translate.instant('postingRules.event'), alwaysVisible: true, cell: (row) => row.event },
      { key: 'debit', header: this.translate.instant('common.debit'), cell: (row) => row.debitAccountCode || '—' },
      { key: 'credit', header: this.translate.instant('common.credit'), cell: (row) => row.creditAccountCode || '—' },
      { key: 'tax', header: this.translate.instant('postingRules.tax'), cell: (row) => row.taxAccountCode || '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<PostingRule>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-pencil', label: this.translate.instant('common.edit'), onClick: (row) => this.startEdit(row) },
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.deactivate'),
        severity: 'danger',
        visible: (row) => row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
      {
        icon: 'pi pi-sync',
        label: this.translate.instant('common.activate'),
        visible: (row) => !row.isActive,
        onClick: (row) => this.toggleActive(row),
      },
    ];
  });

  protected startEdit(rule: PostingRule): void {
    this.ruleDialogOpen.set(true);
    this.editingId.set(rule.id);
    this.editingEvent.set(rule.event);
    this.form.setValue({
      event: rule.event,
      debitAccountId: rule.debitAccountId,
      creditAccountId: rule.creditAccountId,
      taxAccountId: rule.taxAccountId,
    });
  }

  protected cancelEdit(): void {
    this.ruleDialogOpen.set(false);
    this.editingId.set(null);
    this.form.reset({ event: null, debitAccountId: null, creditAccountId: null, taxAccountId: null });
  }

  protected save(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);
    const editingId = this.editingId();

    const onSuccess = (message: string) => {
      this.toastService.success(message);
      this.cancelEdit();
      this.saving.set(false);
      this.loadRules();
    };

    const onError = (err: unknown) => {
      const detail = (err as { error?: { detail?: string } })?.error?.detail;
      this.toastService.error(detail ?? this.translate.instant('postingRules.toast.saveFailed'));
      this.saving.set(false);
    };

    if (editingId === null) {
      this.postingRuleService
        .create({ event: value.event!, debitAccountId: value.debitAccountId, creditAccountId: value.creditAccountId, taxAccountId: value.taxAccountId }, crypto.randomUUID())
        .subscribe({ next: () => onSuccess(this.translate.instant('postingRules.toast.added')), error: onError });
    } else {
      this.postingRuleService
        .update(editingId, { debitAccountId: value.debitAccountId, creditAccountId: value.creditAccountId, taxAccountId: value.taxAccountId })
        .subscribe({ next: () => onSuccess(this.translate.instant('postingRules.toast.updated')), error: onError });
    }
  }

  protected toggleActive(rule: PostingRule): void {
    const nextActive = !rule.isActive;

    this.postingRuleService.setActive(rule.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'postingRules.toast.activated' : 'postingRules.toast.deactivated'));
        this.loadRules();
      },
      error: () => this.toastService.error(this.translate.instant('postingRules.toast.statusFailed')),
    });
  }

  private loadRules(): void {
    this.postingRuleService.list().subscribe((rules) => this.rules.set(rules));
  }
}
