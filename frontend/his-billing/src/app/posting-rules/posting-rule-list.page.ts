import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DialogModule } from 'primeng/dialog';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Account } from '../accounts/account.models';
import { AccountService } from '../accounts/account.service';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { PostingRule, PostingRuleEventType } from './posting-rule.models';
import { InventoryPostingAccountsComponent } from './inventory-posting-accounts.component';
import { PostingRuleService } from './posting-rule.service';

@Component({
  selector: 'his-billing-posting-rule-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, FormsModule, ReactiveFormsModule, BillingNavComponent, InventoryPostingAccountsComponent, ButtonModule, CardModule, DialogModule, SelectModule, TableModule, TagModule],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="pr-page">
        <header class="pr-page__header">
          <div>
            <h1>Posting Rules</h1>
            <p class="pr-page__subtitle">
              Configures which GL accounts a business event posts to (spec §83), so creating a sales or purchase invoice does not
              require picking the accounts every time. Leaving an account blank when creating that document falls back to what is
              configured here; an account chosen on the document itself always wins.
            </p>
          </div>
          <p-button label="New Posting Rule" icon="pi pi-plus" (onClick)="ruleDialogOpen.set(true)" />
        </header>

        <p-dialog [header]="editingId() === null ? 'New Posting Rule' : 'Edit Posting Rule -- ' + editingEvent()" [modal]="true" [(visible)]="ruleDialogOpen" (onHide)="cancelEdit()" [style]="{ width: 'min(48rem, 95vw)' }">
          <form [formGroup]="form" (ngSubmit)="save()" class="pr-page__form">
            <div class="pr-page__row">
              <label class="pr-page__field">
                Event <span class="pr-page__required" aria-hidden="true">*</span>
                <p-select formControlName="event" [options]="availableEventTypes()" optionLabel="event" optionValue="event" [disabled]="editingId() !== null" placeholder="Select event..." />
              </label>
              <label class="pr-page__field">
                Debit Account
                <p-select formControlName="debitAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" placeholder="(none)" [showClear]="true">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="pr-page__field">
                Credit Account
                <p-select formControlName="creditAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" placeholder="(none)" [showClear]="true">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
              <label class="pr-page__field">
                Tax Account
                <p-select formControlName="taxAccountId" [options]="postingAccounts()" optionLabel="code" optionValue="id" filter="true" filterBy="code,name" placeholder="(none)" [showClear]="true">
                  <ng-template #selectedItem let-selected>{{ accountLabel(selected) }}</ng-template>
                  <ng-template #item let-option>{{ accountLabel(option) }}</ng-template>
                </p-select>
              </label>
            </div>
            <div class="pr-page__form-actions">
              @if (editingId() !== null) {
                <p-button type="button" severity="secondary" [text]="true" label="Cancel" (onClick)="cancelEdit()" />
              } @else {
                <span></span>
              }
              <p-button type="submit" [loading]="saving()" [disabled]="form.invalid" [label]="editingId() === null ? 'Add Posting Rule' : 'Save Changes'" />
            </div>
          </form>
        </p-dialog>

        <p-card header="Posting Rules">
          @if (rules().length === 0) {
            <div class="pr-page__empty">
              <p class="billing-empty__subtitle">No posting rules configured yet -- every document must specify its own accounts until one is added.</p>
            </div>
          } @else {
            <p-table [value]="rules()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Event</th>
                  <th>Debit</th>
                  <th>Credit</th>
                  <th>Tax</th>
                  <th>Status</th>
                  <th class="pr-page__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-rule>
                <tr>
                  <td class="pr-page__code">{{ rule.event }}</td>
                  <td>{{ rule.debitAccountCode || '—' }}</td>
                  <td>{{ rule.creditAccountCode || '—' }}</td>
                  <td>{{ rule.taxAccountCode || '—' }}</td>
                  <td><p-tag [severity]="rule.isActive ? 'success' : 'secondary'" [value]="rule.isActive ? 'Active' : 'Inactive'" /></td>
                  <td class="pr-page__actions-col">
                    <p-button severity="secondary" [text]="true" label="Edit" (onClick)="startEdit(rule)" />
                    <p-button severity="secondary" [text]="true" [label]="rule.isActive ? 'Deactivate' : 'Activate'" (onClick)="toggleActive(rule)" />
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>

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
      this.toastService.error(detail ?? 'Failed to save posting rule.');
      this.saving.set(false);
    };

    if (editingId === null) {
      this.postingRuleService
        .create({ event: value.event!, debitAccountId: value.debitAccountId, creditAccountId: value.creditAccountId, taxAccountId: value.taxAccountId }, crypto.randomUUID())
        .subscribe({ next: () => onSuccess('Posting rule added.'), error: onError });
    } else {
      this.postingRuleService
        .update(editingId, { debitAccountId: value.debitAccountId, creditAccountId: value.creditAccountId, taxAccountId: value.taxAccountId })
        .subscribe({ next: () => onSuccess('Posting rule updated.'), error: onError });
    }
  }

  protected toggleActive(rule: PostingRule): void {
    const nextActive = !rule.isActive;

    this.postingRuleService.setActive(rule.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(nextActive ? 'Posting rule activated.' : 'Posting rule deactivated.');
        this.loadRules();
      },
      error: () => this.toastService.error('Failed to update posting rule status.'),
    });
  }

  private loadRules(): void {
    this.postingRuleService.list().subscribe((rules) => this.rules.set(rules));
  }
}
