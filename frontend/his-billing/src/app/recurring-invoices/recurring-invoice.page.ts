import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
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

const FREQUENCIES: { value: RecurrenceFrequency; label: string }[] = [
  { value: 'Weekly', label: 'Weekly' },
  { value: 'Monthly', label: 'Monthly' },
  { value: 'Quarterly', label: 'Quarterly' },
  { value: 'Yearly', label: 'Yearly' },
  { value: 'Daily', label: 'Daily' },
  { value: 'Custom', label: 'Every N days' },
];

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
            <h1>Recurring Invoices</h1>
            <p class="inv-page__subtitle">
              Invoices raised on a schedule. The nightly job drafts each occurrence that falls due -- or posts it, when Auto-post is set --
              once per occurrence, priced by the same rules as an invoice keyed by hand.
            </p>
          </div>
          @if (canWrite()) {
            <p-button label="New Recurring Invoice" icon="pi pi-plus" (onClick)="templateDialogOpen.set(true)" />
          }
          @if (canRun()) {
            <p-button label="Raise Due Now" icon="pi pi-play" severity="secondary" [loading]="running()" (onClick)="generateDue()" />
          }
        </header>

        @if (canWrite()) {
          <p-dialog [header]="editing() ? 'Edit -- ' + editing()!.code : 'New Recurring Invoice'" [modal]="true" [(visible)]="templateDialogOpen" (onHide)="resetForm()" [style]="{ width: 'min(64rem, 95vw)' }">
            <form [formGroup]="form" (ngSubmit)="save()" class="inv-page__form">
              <div class="inv-page__row">
                <gl-input label="Code" [required]="true" formControlName="code" />
                <gl-input label="Name" [required]="true" formControlName="name" />
                <gl-select label="Customer" [required]="true" formControlName="customerId" [options]="lookups.customerOptions()" optionLabel="label" optionValue="id" [filter]="true" filterBy="label" placeholder="Select customer..." />
              </div>
              <div class="inv-page__row">
                <gl-select label="Repeats" [required]="true" formControlName="frequency" [options]="frequencies" optionLabel="label" optionValue="value" />
                <gl-input label="Every" type="number" formControlName="intervalCount" />
                <gl-input label="Start Date" type="date" [required]="true" formControlName="startDate" />
                <gl-input label="End Date" type="date" formControlName="endDate" />
                <gl-input label="Max Occurrences" type="number" formControlName="maxOccurrences" />
              </div>
              <div class="inv-page__row">
                <gl-input label="Invoice Description" formControlName="description" />
                <label class="inv-page__field">
                  <span><p-checkbox formControlName="autoPost" [binary]="true" inputId="ri-autopost" /> Auto-post</span>
                </label>
              </div>

              <his-billing-invoice-lines-editor
                [lines]="form.controls.lines"
                [items]="lookups.itemOptions()"
                [accounts]="lookups.accountOptions()"
                [taxCodes]="lookups.taxCodes()"
                [taxGroups]="lookups.taxGroups()"
                accountLabel="Revenue Account"
              />

              <div class="inv-page__form-actions">
                @if (editing()) {
                  <p-button type="button" severity="secondary" [text]="true" label="Cancel" (onClick)="resetForm()" />
                }
                <p-button type="submit" [label]="editing() ? 'Save Changes' : 'Create'" [loading]="saving()" [disabled]="form.invalid" />
              </div>
            </form>
          </p-dialog>
        }

        <p-card header="Schedules">
          @if (recurring().length === 0) {
            <div class="billing-empty">
              <span class="billing-empty__icon"><i class="pi pi-replay" aria-hidden="true"></i></span>
              <p class="billing-empty__title">No recurring invoices yet</p>
            </div>
          } @else {
            <p-table [value]="recurring()" dataKey="id" styleClass="billing-table">
              <ng-template #header>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Customer</th>
                  <th>Schedule</th>
                  <th>Next</th>
                  <th>Raised</th>
                  <th>Status</th>
                  <th>Actions</th>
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
                      <span class="inv-page__subtitle">(last {{ r.recentRuns[0].salesInvoiceNumber }}, {{ r.recentRuns[0].amount | number: '1.2-2' }})</span>
                    }
                  </td>
                  <td><p-tag [severity]="r.status === 'Active' ? 'success' : 'secondary'" [value]="r.status" /></td>
                  <td class="inv-page__actions-col">
                    @if (canWrite() && r.status !== 'Completed') {
                      <p-button [text]="true" severity="secondary" label="Edit" (onClick)="edit(r)" />
                    }
                    @if (canWrite() && r.status === 'Active') {
                      <p-button [text]="true" severity="secondary" label="Pause" (onClick)="setActive(r, false)" />
                    }
                    @if (canWrite() && r.status === 'Paused') {
                      <p-button [text]="true" severity="secondary" label="Resume" (onClick)="setActive(r, true)" />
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
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly templateDialogOpen = signal(false);
  protected readonly lookups = inject(SalesDocumentLookups);

  protected readonly frequencies = FREQUENCIES;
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
    const every = r.frequency === 'Custom' ? `Every ${r.intervalCount} days` : r.intervalCount > 1 ? `Every ${r.intervalCount} ${r.frequency.toLowerCase()}` : r.frequency;
    return `${every} from ${r.startDate}${r.autoPost ? ', auto-post' : ''}`;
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
      this.toast.error('Recurring invoice lines take a manual discount, not a discount rule.');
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
        this.toast.success(editing ? `${editing.code} saved.` : 'Recurring invoice created.');
        this.resetForm();
        this.saving.set(false);
        this.load();
      },
      error: (err: { error?: { detail?: string } }) => {
        this.toast.error(err?.error?.detail ?? 'Failed to save the recurring invoice.');
        this.saving.set(false);
      },
    });
  }

  protected setActive(r: RecurringInvoice, active: boolean): void {
    this.api.put<void>(`/billing/recurring-invoices/${r.id}/active`, { active }).subscribe({
      next: () => {
        this.toast.success(active ? 'Schedule resumed.' : 'Schedule paused.');
        this.load();
      },
      error: (err) => this.toast.error(err?.error?.detail ?? 'Failed to update the schedule.'),
    });
  }

  protected generateDue(): void {
    this.running.set(true);

    this.api.post<{ generated: number; skipped: string[] }>('/billing/recurring-invoices/generate-due', {}, crypto.randomUUID()).subscribe({
      next: (result) => {
        this.running.set(false);
        this.toast.success(`${result.generated} invoice${result.generated === 1 ? '' : 's'} raised.`);
        result.skipped.forEach((reason) => this.toast.error(reason));
        this.load();
      },
      error: (err) => {
        this.running.set(false);
        this.toast.error(err?.error?.detail ?? 'Generation failed.');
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
