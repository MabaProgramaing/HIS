import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import {
  ClinicalOrder,
  ORDER_FORWARD_STATUS_OPTIONS,
  ORDER_PRIORITY_OPTIONS,
  ORDER_TYPE_OPTIONS,
  OrderPriority,
  OrderStatus,
  OrderType,
} from '../../clinical-orders/clinical-order.models';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';

@Component({
  selector: 'his-emr-orders-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ButtonComponent, InputComponent, SlicePipe, SelectModule, TableModule, ClinicalLookupComponent],
  template: `
    <div class="orders-tab">
      <section class="orders-tab__form">
        <h2>Place Order</h2>
        @if (encounters().length === 0) {
          <p class="orders-tab__empty">Open an encounter first before placing an order.</p>
        } @else {
          <form [formGroup]="form" (ngSubmit)="place()">
            <label class="orders-tab__field" for="orders-tab-encounter">
              Encounter
              <p-select
                inputId="orders-tab-encounter"
                formControlName="encounterId"
                [options]="encounterOptions()"
                optionLabel="label"
                optionValue="value"
                placeholder="Select encounter..."
              />
            </label>

            <label class="orders-tab__field" for="orders-tab-type">
              Order Type
              <p-select inputId="orders-tab-type" formControlName="orderType" [options]="orderTypeOptions" />
            </label>

            @if (orderableSource(); as source) {
              <his-emr-clinical-lookup [source]="source" label="Orderable Item" [required]="true"
                [item]="orderableItem()" (itemChange)="orderableItem.set($event)" />
            }

            <label class="orders-tab__field" for="orders-tab-priority">
              Priority
              <p-select inputId="orders-tab-priority" formControlName="priority" [options]="priorityOptions" />
            </label>

            <gl-input label="Clinical Indication" formControlName="clinicalIndication" />
            <gl-input label="Instructions" formControlName="instructions" />

            <gl-button [loading]="placing()" [disabled]="!canPlace()" (pressed)="place()">Place Order</gl-button>
          </form>
        }
      </section>

      <section>
        <h2>Orders</h2>
        @if (loading()) {
          <p>Loading...</p>
        } @else if (orders().length === 0) {
          <p class="orders-tab__empty">No orders placed.</p>
        } @else {
          <p-table [value]="orders()">
            <ng-template #header>
              <tr><th>Date</th><th>Type</th><th>Item</th><th>Priority</th><th>Indication</th><th>Status</th><th>Actions</th></tr>
            </ng-template>
            <ng-template #body let-order>
              <tr>
                <td>{{ order.orderedAt | slice: 0 : 10 }}</td>
                <td>{{ order.orderType }}</td>
                <td>{{ order.orderableName ?? '—' }}</td>
                <td>{{ order.priority }}</td>
                <td>{{ order.clinicalIndication }}</td>
                <td>{{ order.status }}</td>
                <td>
                  @if (isActionable(order.status)) {
                    <gl-button variant="secondary" (pressed)="openAdvanceForm(order)">Advance</gl-button>
                    <gl-button variant="danger" (pressed)="openCancelForm(order)">Cancel</gl-button>
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
          @if (hasMore()) {
            <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">Load more</gl-button>
          }
        }
      </section>

      @if (advancingOrder(); as order) {
        <section class="orders-tab__inline-form">
          <h3>Advance Order Status</h3>
          <form [formGroup]="advanceForm" (ngSubmit)="submitAdvance(order.id)">
            <label class="orders-tab__field" for="orders-tab-target-status">
              Target Status
              <p-select inputId="orders-tab-target-status" formControlName="targetStatus" [options]="forwardStatusOptions" />
            </label>
            <gl-button [loading]="transitioning()" (pressed)="submitAdvance(order.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="advancingOrder.set(null)">Cancel</gl-button>
          </form>
        </section>
      }

      @if (cancellingOrder(); as order) {
        <section class="orders-tab__inline-form">
          <h3>Cancel Order</h3>
          <form [formGroup]="cancelForm" (ngSubmit)="submitCancel(order.id)">
            <his-emr-clinical-lookup [source]="cancelReasonSource" label="Reason" [required]="true"
              [item]="cancelReasonItem()" (itemChange)="cancelReasonItem.set($event)" />
            @if (!cancelReasonItem()) {
              <gl-input label="Reason (other — free text)" formControlName="reason" />
            }
            <gl-button [loading]="transitioning()" [disabled]="!canCancel()" (pressed)="submitCancel(order.id)">Submit</gl-button>
            <gl-button variant="secondary" (pressed)="cancellingOrder.set(null)">Cancel</gl-button>
          </form>
        </section>
      }
    </div>
  `,
})
export class OrdersTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly orderService = inject(ClinicalOrderService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly orders = signal<ClinicalOrder[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly loading = signal(false);
  protected readonly placing = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly hasMore = signal(false);

  protected readonly advancingOrder = signal<ClinicalOrder | null>(null);
  protected readonly cancellingOrder = signal<ClinicalOrder | null>(null);

  protected readonly orderTypeOptions = ORDER_TYPE_OPTIONS;

  protected readonly cancelReasonSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'reason-cancellation' };
  protected readonly orderableItem = signal<ClinicalLookupItem | null>(null);
  protected readonly cancelReasonItem = signal<ClinicalLookupItem | null>(null);
  protected readonly selectedOrderType = signal<OrderType>('Laboratory');

  /** The orderable master matching the selected order type (policy §12); null when the type has no catalog. */
  protected readonly orderableSource = computed<ClinicalLookupSource | null>(() => {
    switch (this.selectedOrderType()) {
      case 'Laboratory':
        return { kind: 'lab-tests' };
      case 'Imaging':
        return { kind: 'radiology-studies' };
      case 'Procedure':
        return { kind: 'procedures' };
      default:
        return null;
    }
  });
  protected readonly priorityOptions = ORDER_PRIORITY_OPTIONS;
  protected readonly forwardStatusOptions = ORDER_FORWARD_STATUS_OPTIONS;

  protected readonly encounterOptions = computed(() =>
    this.encounters().map((encounter) => ({ label: `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`, value: encounter.id })),
  );

  private nextCursor: string | null = null;

  protected readonly form = this.formBuilder.nonNullable.group({
    encounterId: [null as string | null, Validators.required],
    orderType: ['Laboratory' as OrderType, Validators.required],
    priority: ['Routine' as OrderPriority, Validators.required],
    clinicalIndication: ['', Validators.required],
    instructions: [''],
  });

  protected readonly advanceForm = this.formBuilder.nonNullable.group({
    targetStatus: ['Accepted' as OrderStatus, Validators.required],
  });

  protected readonly cancelForm = this.formBuilder.nonNullable.group({
    reason: [''],
  });

  ngOnInit(): void {
    this.load(true);

    this.encounterService.listForPatient(this.patientId, null, 50).subscribe((page) => {
      this.encounters.set([...page.items]);
    });

    this.form.controls.orderType.valueChanges.subscribe((orderType) => {
      this.selectedOrderType.set(orderType);
      this.orderableItem.set(null);
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected isActionable(status: OrderStatus): boolean {
    return status !== 'Completed' && status !== 'Resulted' && status !== 'Cancelled' && status !== 'Discontinued';
  }

  protected canPlace(): boolean {
    // An orderable catalog pick is required whenever the order type has a catalog (policy §12).
    const orderableOk = this.orderableSource() === null || this.orderableItem() !== null;
    return this.form.valid && orderableOk;
  }

  protected canCancel(): boolean {
    return this.cancelReasonItem() !== null || this.cancelForm.getRawValue().reason.trim().length > 0;
  }

  protected place(): void {
    if (!this.canPlace()) {
      return;
    }

    const value = this.form.getRawValue();

    if (!value.encounterId) {
      return;
    }

    this.placing.set(true);

    this.orderService
      .place({
        patientId: this.patientId,
        encounterId: value.encounterId,
        orderType: value.orderType,
        priority: value.priority,
        clinicalIndication: value.clinicalIndication,
        requestedAt: null,
        instructions: value.instructions || null,
        relatedDiagnosisId: null,
        labTestDefinitionId: value.orderType === 'Laboratory' ? (this.orderableItem()?.id ?? null) : null,
        radiologyStudyDefinitionId: value.orderType === 'Imaging' ? (this.orderableItem()?.id ?? null) : null,
        procedureDefinitionId: value.orderType === 'Procedure' ? (this.orderableItem()?.id ?? null) : null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Order placed.');
          this.orderableItem.set(null);
          this.form.reset({ encounterId: null, orderType: 'Laboratory', priority: 'Routine', clinicalIndication: '', instructions: '' });
          this.placing.set(false);
          this.load(true);
        },
        error: () => {
          this.toastService.error('Failed to place order.');
          this.placing.set(false);
        },
      });
  }

  protected openAdvanceForm(order: ClinicalOrder): void {
    this.advanceForm.reset({ targetStatus: 'Accepted' });
    this.advancingOrder.set(order);
    this.cancellingOrder.set(null);
  }

  protected submitAdvance(id: string): void {
    if (this.advanceForm.invalid) {
      return;
    }

    this.transitioning.set(true);

    this.orderService.advanceStatus(id, this.advanceForm.getRawValue().targetStatus).subscribe({
      next: () => {
        this.toastService.success('Order status updated.');
        this.transitioning.set(false);
        this.advancingOrder.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to update order status.');
        this.transitioning.set(false);
      },
    });
  }

  protected openCancelForm(order: ClinicalOrder): void {
    this.cancelForm.reset({ reason: '' });
    this.cancelReasonItem.set(null);
    this.cancellingOrder.set(order);
    this.advancingOrder.set(null);
  }

  protected submitCancel(id: string): void {
    if (!this.canCancel()) {
      return;
    }

    this.transitioning.set(true);

    const reasonItem = this.cancelReasonItem();
    const reason = reasonItem?.nameEn ?? this.cancelForm.getRawValue().reason;

    this.orderService.cancel(id, reason, reasonItem?.id ?? null).subscribe({
      next: () => {
        this.toastService.success('Order cancelled.');
        this.transitioning.set(false);
        this.cancellingOrder.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error('Failed to cancel order.');
        this.transitioning.set(false);
      },
    });
  }

  private load(reset: boolean): void {
    if (reset) {
      this.nextCursor = null;
      this.orders.set([]);
    }

    this.loading.set(true);

    this.orderService.listForPatient(this.patientId, this.nextCursor).subscribe({
      next: (page) => {
        this.orders.update((current) => [...current, ...page.items]);
        this.nextCursor = page.nextCursor;
        this.hasMore.set(page.hasMore);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load orders.');
        this.loading.set(false);
      },
    });
  }
}
