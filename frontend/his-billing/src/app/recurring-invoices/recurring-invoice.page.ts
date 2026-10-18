import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiClient, AppShellLayoutComponent, AuthService, InputComponent, SelectComponent, ToastService } from '@greenland/his-shared';
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { CheckboxModule } from 'primeng/checkbox';
import { DialogModule } from 'primeng/dialog';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Observable } from 'rxjs';
import { BillingNavComponent } from '../shared/billing-nav.component';
import { InvoiceDiscountType, InvoiceLinesEditorComponent, createInvoiceLineForm, toInvoiceLineRequest } from '../shared/invoice-lines-editor.component';
import { ISO_DATE_PATTERN, SalesDocumentLookups, today } from '../sales-orders/sales-document-lookups';

type RecurrenceFrequency = 'Daily' | 'Weekly' | 'Monthly' | 'Quarterly' | 'Yearly' | 'Custom';
type RecurringStatus = 'Active' | 'Paused' | 'Completed';

interface RecurringInvoiceLine {
  lineNumber: number;
  itemId: string | null;
  description: string | null;
  quantity: number;
  unitPrice: number;
  discountType: InvoiceDiscountType | null;
  discountValue: number;
  revenueAccountId: string | null;
  taxCodeId: string | null;
  taxGroupId: string | null;
}

interface RecurringInvoice {
  id: string;
  code: string;
  name: string;
  customerId: string;
  customerName: string;
  description: string | null;
  frequency: RecurrenceFrequency;
  intervalCount: number;
  startDate: string;
  endDate: string | null;
  maxOccurrences: number | null;
  occurrencesGenerated: number;
  nextRunDate: string | null;
  autoPost: boolean;
  status: RecurringStatus;
  lines: RecurringInvoiceLine[];
  recentRuns: { occurrenceDate: string; salesInvoiceId: string; salesInvoiceNumber: string; status: string; amount: number }[];
}

const FREQUENCIES: RecurrenceFrequency[] = ['Weekly', 'Monthly', 'Quarterly', 'Yearly', 'Daily', 'Custom'];

/**
 * Sales invoices raised on a schedule (spec §82): maintenance contracts, rentals, subscriptions. Each due occurrence is
 * drafted -- or posted, when set -- by the nightly job, priced like any invoice keyed by hand, exactly once.
 */
@Component({
  selector: 'his-billing-recurring-invoice-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    BillingNavComponent,
    ButtonModule,
    CardModule,
    CheckboxModule,
    DecimalPipe,
    DialogModule,
    FormsModule,
    InputComponent,
    InvoiceLinesEditorComponent,
    ReactiveFormsModule,
    SelectComponent,
    TableModule,
    TagModule,
    TranslatePipe,
  ],
  providers: [SalesDocumentLookups],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-billing-nav />
      </div>

      <div class="inv-page">
        <header class="inv-page__header">
          <div>
            <h1>{{ 'recurringInvoices.title' | translate }}</h1>
            <p class="inv-page__subtitle">{{ 'recurringInvoices.subtitle' | translate }}</p>
          </div>
          @if (canWrite()) {
            <p-button [label]="'recurringInvoices.newTitle' | translate" icon="pi pi-plus" (onClick)="templateDialogOpen.set(true)" />
          }
          @if (canRun()) {
            <p-button [label]="'recurringInvoices.raiseDueNow' | translate" icon="pi pi-play" severity="secondary" [loading]="running()" (onClick)="generateDue()" />
          }
        </header>

        @if (canWrite()) {
          <p-dialog [header]="editing() ? ('recurringInvoices.editTitle' | translate: { code: editing()!.code }) : ('recurringInvoices.newTitle' | translate)" [modal]="true" [(visible)]="templateDialogOpen" (onHide)="resetForm()" [style]="{ width: 'min(64rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
              <div class="inv-page__row">
                <gl-input [label]="'common.code' | translate" [required]="true" formControlName="code" />
                <gl-input [label]="'common.name' | translate" [required]="true" formControlName="name" />
                <gl-select [label]="'common.customer' | translate" [required]="true" formControlName="customerId" [options]="lookups.customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" [placeholder]="'recurringInvoices.selectCustomer' | translate" />
              </div>
              <div class="inv-page__row">
                <gl-select [label]="'recurringInvoices.repeats' | translate" [required]="true" formControlName="frequency" [options]="frequencies()" optionLabel="label" optionValue="value" />
                <gl-input [label]="'recurringInvoices.every' | translate" type="number" formControlName="intervalCount" />
                <gl-input [label]="'recurringInvoices.startDate' | translate" type="date" [required]="true" formControlName="startDate" />
                <gl-input [label]="'recurringInvoices.endDate' | translate" type="date" formControlName="endDate" />
                <gl-input [label]="'recurringInvoices.maxOccurrences' | translate" type="number" formControlName="maxOccurrences" />
              </div>
              <div class="inv-page__row">
                <gl-input [label]="'recurringInvoices.invoiceDescription' | translate" formControlName="description" />
                <label class="inv-page__field">
                  <span><p-checkbox formControlName="autoPost" [binary]="true" inputId="ri-autopost" /> {{ 'recurringInvoices.autoPost' | translate }}</span>
                </label>
              </div>

              <his-billing-invoice-lines-editor
                [lines]="form.controls.lines"
                [items]="lookups.itemOptions()"
                [accounts]="lookups.accountOptions()"
                [taxCodes]="lookups.taxCodes()"
                [taxGroups]="lookups.taxGroups()"
                [accountLabel]="'recurringInvoices.revenueAccount' | translate"
              />

              <div class="inv-page__form-actions">
                @if (editing()) {
                  <p-button type="button" severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="resetForm()" />
                }
                <p-button type="submit" [label]="(editing() ? 'recurringInvoices.saveChanges' : 'recurringInvoices.create') | translate" [loading]="saving()" [disabled]="form.invalid" />
              </div>
            </form>
          </p-dialog>
        }

        <p-card [header]="'recurringInvoices.schedules' | translate">
          @if (recurring().length === 0) {
            <div class="billing-empty">
              <span class="billing-empty__icon"><i class="pi pi-replay" aria-hidden="true"></i></span>
              <p class="billing-empty__title">{{ 'recurringInvoices.emptyTitle' | translate }}</p>
            </div>
          } @else {
            <p-table [value]="recurring()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'common.customer' | translate }}</th>
                  <th>{{ 'recurringInvoices.schedule.title' | translate }}</th>
                  <th>{{ 'recurringInvoices.next' | translate }}</th>
                  <th>{{ 'recurringInvoices.raised' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th>{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-r>
                <tr>
                  <td class="inv-page__number">{{ r.code }}</td>
                  <td>{{ r.name }}</td>
                  <td>{{ r.customerName }}</td>
                  <td>{{ scheduleLabel(r) }}</td>
                  <td>{{ r.nextRunDate ?? '—' }}</td>
                  <td>
                    {{ r.occurrencesGenerated }}
                    @if (r.recentRuns.length > 0) {
                      <span class="inv-page__subtitle">{{ 'recurringInvoices.lastRun' | translate: { number: r.recentRuns[0].salesInvoiceNumber, amount: (r.recentRuns[0].amount | number: '1.2-2') } }}</span>
                    }
                  </td>
                  <td><p-tag [severity]="r.status === 'Active' ? 'success' : 'secondary'" [value]="('recurringInvoices.status.' + r.status) | translate" /></td>
                  <td class="inv-page__actions-col">
                    @if (canWrite() && r.status !== 'Completed') {
                      <p-button [text]="true" severity="secondary" [label]="'common.edit' | translate" (onClick)="edit(r)" />
                    }
                    @if (canWrite() && r.status === 'Active') {
                      <p-button [text]="true" severity="secondary" [label]="'recurringInvoices.pause' | translate" (onClick)="setActive(r, false)" />
                    }
                    @if (canWrite() && r.status === 'Paused') {
                      <p-button [text]="true" severity="secondary" [label]="'recurringInvoices.resume' | translate" (onClick)="setActive(r, true)" />
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </p-card>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../sales-invoices/sales-invoice-list.page.scss',
})
export class RecurringInvoicePage {
  private readonly api = inject(ApiClient);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly templateDialogOpen = signal(false);
  protected readonly lookups = inject(SalesDocumentLookups);

  protected readonly frequencies = computed(() => {
    this.translate.currentLang();
    return FREQUENCIES.map((value) => ({ value, label: this.translate.instant(`recurringInvoices.frequency.${value}`) }));
  });
  protected readonly recurring = signal<RecurringInvoice[]>([]);
  protected readonly editing = signal<RecurringInvoice | null>(null);
  protected readonly saving = signal(false);
  protected readonly running = signal(false);
  protected readonly canWrite = computed(() => this.has('billing:recurring-invoices:write'));
  protected readonly canRun = computed(() => this.has('billing:recurring-invoices:run'));

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    customerId: [null as string | null, Validators.required],
    frequency: ['Monthly' as RecurrenceFrequency, Validators.required],
    intervalCount: [1, [Validators.required, Validators.min(1)]],
    startDate: [today(), [Validators.required, Validators.pattern(ISO_DATE_PATTERN)]],
    endDate: [''],
    maxOccurrences: [null as number | null],
    description: [''],
    autoPost: [false],
    lines: new FormArray([createInvoiceLineForm()], Validators.minLength(1)),
  });

  constructor() {
    this.load();
  }

  protected scheduleLabel(r: RecurringInvoice): string {
    const every =
      r.frequency === 'Custom' || r.intervalCount > 1
        ? this.translate.instant(`recurringInvoices.schedule.everyN.${r.frequency}`, { count: r.intervalCount })
        : this.translate.instant(`recurringInvoices.frequency.${r.frequency}`);
    return this.translate.instant(r.autoPost ? 'recurringInvoices.schedule.fromAutoPost' : 'recurringInvoices.schedule.from', { every, date: r.startDate });
  }

  protected edit(r: RecurringInvoice): void {
    this.templateDialogOpen.set(true);
    this.editing.set(r);
    // The code is how people refer to the schedule; it stays.
    this.form.controls.code.disable();
    this.form.controls.lines.clear();

    for (const line of r.lines) {
      const group = createInvoiceLineForm();
      group.patchValue({
        itemId: line.itemId,
        description: line.description ?? '',
        quantity: String(line.quantity),
        unitPrice: String(line.unitPrice),
        accountId: line.revenueAccountId,
        tax: line.taxCodeId ? `code:${line.taxCodeId}` : line.taxGroupId ? `group:${line.taxGroupId}` : null,
        discountType: line.discountType,
        discountValue: String(line.discountValue),
      });
      this.form.controls.lines.push(group);
    }

    this.form.patchValue({
      code: r.code,
      name: r.name,
      customerId: r.customerId,
      frequency: r.frequency,
      intervalCount: r.intervalCount,
      startDate: r.startDate,
      endDate: r.endDate ?? '',
      maxOccurrences: r.maxOccurrences,
      description: r.description ?? '',
      autoPost: r.autoPost,
    });
  }

  protected resetForm(): void {
    this.templateDialogOpen.set(false);
    this.editing.set(null);
    this.form.controls.code.enable();
    this.form.controls.lines.clear();
    this.form.controls.lines.push(createInvoiceLineForm());
    this.form.reset({ code: '', name: '', customerId: null, frequency: 'Monthly', intervalCount: 1, startDate: today(), endDate: '', maxOccurrences: null, description: '', autoPost: false });
  }

  protected save(): void {
    const value = this.form.getRawValue();

    if (this.form.invalid || value.customerId === null) {
      return;
    }

    if (value.lines.some((l) => l.discountType === 'Rule')) {
      // A schedule keeps a line's own discount; a rule set is judged afresh on each invoice date, so it is not stored.
      this.toast.error(this.translate.instant('recurringInvoices.noRuleDiscount'));
      return;
    }

    this.saving.set(true);
    const editing = this.editing();
    const body = {
      name: value.name,
      description: value.description || null,
      frequency: value.frequency,
      intervalCount: Number(value.intervalCount),
      startDate: value.startDate,
      endDate: value.endDate || null,
      maxOccurrences: value.maxOccurrences ? Number(value.maxOccurrences) : null,
      autoPost: value.autoPost,
      lines: value.lines.map((line) => {
        const request = toInvoiceLineRequest(line);
        return {
          itemId: request.itemId,
          description: request.description,
          quantity: request.quantity,
          unitPrice: request.unitPrice,
          discountType: request.discountType,
          discountValue: request.discountValue,
          revenueAccountId: request.accountId,
          taxCodeId: request.taxCodeId,
          taxGroupId: request.taxGroupId,
        };
      }),
    };

    const request: Observable<unknown> = editing
      ? this.api.put<void>(`/billing/recurring-invoices/${editing.id}`, { id: editing.id, ...body })
      : this.api.post<{ id: string }>('/billing/recurring-invoices', { code: value.code, customerId: value.customerId, ...body }, crypto.randomUUID());

    request.subscribe({
      next: () => {
        this.toast.success(editing ? this.translate.instant('recurringInvoices.saved', { code: editing.code }) : this.translate.instant('recurringInvoices.created'));
        this.resetForm();
        this.saving.set(false);
        this.load();
      },
      error: (err: { error?: { detail?: string } }) => {
        this.toast.error(err?.error?.detail ?? this.translate.instant('recurringInvoices.saveFailed'));
        this.saving.set(false);
      },
    });
  }

  protected setActive(r: RecurringInvoice, active: boolean): void {
    this.api.put<void>(`/billing/recurring-invoices/${r.id}/active`, { active }).subscribe({
      next: () => {
        this.toast.success(this.translate.instant(active ? 'recurringInvoices.resumed' : 'recurringInvoices.paused'));
        this.load();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? this.translate.instant('recurringInvoices.updateFailed')),
    });
  }

  protected generateDue(): void {
    this.running.set(true);

    this.api.post<{ generated: number; skipped: string[] }>('/billing/recurring-invoices/generate-due', {}, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.running.set(false);
        this.toast.success(result.generated === 1 ? this.translate.instant('recurringInvoices.raisedOne') : this.translate.instant('recurringInvoices.raisedMany', { count: result.generated }));
        result.skipped.forEach((reason) => this.toast.error(reason));
        this.load();
      },
      error: (err) => {
        this.running.set(false);
        this.toast.error(err?.error?.detail ?? this.translate.instant('recurringInvoices.generationFailed'));
      },
    });
  }

  private has(code: string): boolean {
    return this.auth.currentUser()?.permissions.includes(code) ?? false;
  }

  private load(): void {
    this.api.get<RecurringInvoice[]>('/billing/recurring-invoices').subscribe((r) => this.recurring.set(r));
  }
}
