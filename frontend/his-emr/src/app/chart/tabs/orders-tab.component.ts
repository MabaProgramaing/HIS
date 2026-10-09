import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ChangeDetectionStrategy, Component, Input, OnInit, computed, inject, signal } from '@angular/core';
import { SlicePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import { catchError, forkJoin, map, of } from 'rxjs';
import { ButtonComponent, InputComponent, PermissionService, ToastService } from '@greenland/his-shared';
import {
  ClinicalOrder,
  ORDER_FORWARD_STATUS_OPTIONS,
  ORDER_PRIORITY_OPTIONS,
  ORDER_TYPE_OPTIONS,
  OrderPriority,
  OrderStatus,
  OrderType,
  PlaceClinicalOrderRequest,
} from '../../clinical-orders/clinical-order.models';
import { ClinicalOrderService } from '../../clinical-orders/clinical-order.service';
import { ClinicalLookupComponent } from '../../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../../clinical-reference/clinical-reference.service';
import { Encounter } from '../../encounters/encounter.models';
import { EncounterService } from '../../encounters/encounter.service';
import { SectionCardComponent } from '../../shared/section-card.component';
import { StatusBadgeComponent } from '../../shared/status-badge.component';
import { EmptyStateComponent } from '../../shared/empty-state.component';
import { ClinicianOrderFavourite, OrderSet, OrderSetItem } from '../../order-sets/order-set.models';
import { OrderSetService } from '../../order-sets/order-set.service';
import { EmrEnumPipe } from '../../shared/enum-label';
import { EmrWhenPipe } from '../../shared/local-time';

interface BasketEntry {
  key: string;
  orderType: OrderType;
  priority: OrderPriority;
  orderableName: string;
  clinicalIndication: string;
  instructions: string | null;
  request: PlaceClinicalOrderRequest;
}

/**
 * Screens 15 and 16 -- order entry and the active order list. Orders are composed into a basket
 * and reviewed together before anything is placed, which is how a clinician actually orders (a
 * panel of bloods, not one form submission per tube) and gives a last look at priority and
 * indication before the orders leave the chart (spec §21).
 *
 * What is in flight leads; finished and cancelled orders are history. Any past order can be
 * repeated into the basket, which covers "recent orders" from real data.
 *
 * Published order sets and this clinician's own favourites load into the same basket (spec §23), so
 * a protocol is reviewed and adjusted before it is placed rather than firing off as a batch.
 */
@Component({
  selector: 'his-emr-orders-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EmrWhenPipe, EmrEnumPipe, TranslatePipe, 
    ReactiveFormsModule,
    FormsModule,
    ButtonComponent,
    InputComponent,
    SlicePipe,
    SelectModule,
    TableModule,
    CheckboxModule,
    ClinicalLookupComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <div class="orders-tab">
      <his-emr-section [heading]="'emr.s.activeOrders' | translate" [count]="loading() ? null : activeOrders().length">
        @if (canWrite()) {
          <gl-button section-actions variant="secondary" (pressed)="formOpen.set(!formOpen())">
            {{ formOpen() ? ('emr.s.closeOrderEntry' | translate) : ('emr.s.newOrder' | translate) }}
          </gl-button>
        }

        @if (loading() && orders().length === 0) {
          <p class="orders-tab__meta">{{ 'emr.s.loadingOrders' | translate }}</p>
        } @else if (activeOrders().length === 0) {
          <his-emr-empty
            [message]="'emr.s.noOrdersAreCurrentlyInFlight' | translate"
            [hint]="'emr.s.activeOrdersHint' | translate"
            [actionLabel]="canWrite() && !formOpen() ? ('emr.s.newOrder' | translate) : null"
            (action)="formOpen.set(true)"
          />
        } @else {
          <p-table [value]="activeOrders()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.order' | translate }}</th>
                <th>{{ 'emr.s.category' | translate }}</th>
                <th>{{ 'emr.s.priority' | translate }}</th>
                <th>{{ 'emr.s.indication' | translate }}</th>
                <th>{{ 'emr.s.ordered' | translate }}</th>
                <th>{{ 'emr.s.status' | translate }}</th>
                <th class="orders-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-order>
              <tr [class.gl-row--critical]="order.priority === 'Stat'" [class.gl-row--warning]="order.priority === 'Urgent'">
                <td class="orders-tab__name">{{ order.orderableName || order.clinicalIndication }}</td>
                <td>{{ order.orderType | emrEnum }}</td>
                <td><his-emr-status-badge [value]="order.priority" kind="severity" /></td>
                <td>{{ order.clinicalIndication }}</td>
                <td>{{ order.orderedAt | emrWhen }}</td>
                <td><his-emr-status-badge [value]="order.status" /></td>
                <td class="orders-tab__actions-col">
                  @if (canWrite()) {
                    <gl-button variant="secondary" (pressed)="openAdvanceForm(order)">{{ 'emr.s.advance' | translate }}</gl-button>
                    @if (order.status === 'InProgress') {
                      <gl-button variant="danger" (pressed)="openCancelForm(order, 'discontinue')">{{ 'emr.s.discontinue' | translate }}</gl-button>
                    } @else {
                      <gl-button variant="danger" (pressed)="openCancelForm(order)">{{ 'emr.s.cancel' | translate }}</gl-button>
                    }
                  }
                </td>
              </tr>
            </ng-template>
          </p-table>
        }
      </his-emr-section>

      @if (formOpen()) {
        <his-emr-section [heading]="'emr.s.orderEntry' | translate">
          @if (encounters().length === 0) {
            <p class="orders-tab__gap-notice">
              {{ 'emr.s.anOrderBelongsToAnEncounterOpenAnEncounterFo' | translate }}
            </p>
          } @else {
            <form class="orders-tab__inline-form" [formGroup]="form" (ngSubmit)="addToBasket()">
              <label class="orders-tab__field" for="orders-tab-encounter">
                {{ 'emr.s.encounter' | translate }}
                <p-select
                  inputId="orders-tab-encounter"
                  formControlName="encounterId"
                  [options]="encounterOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [placeholder]="'emr.s.selectEncounter' | translate"
                />
              </label>

              <label class="orders-tab__field" for="orders-tab-type">
                {{ 'emr.s.orderType' | translate }}
                <p-select inputId="orders-tab-type" formControlName="orderType" [options]="orderTypeOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              @if (orderableSource(); as source) {
                <his-emr-clinical-lookup
                  [source]="source"
                  [label]="'emr.s.orderableItem' | translate"
                  [required]="true"
                  [item]="orderableItem()"
                  (itemChange)="orderableItem.set($event)"
                />
              }

              <label class="orders-tab__field" for="orders-tab-priority">
                {{ 'emr.s.priority' | translate }}
                <p-select inputId="orders-tab-priority" formControlName="priority" [options]="priorityOptions">
                  <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                  <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
                </p-select>
              </label>

              <gl-input [label]="'emr.s.clinicalIndication' | translate" formControlName="clinicalIndication" />
              <gl-input [label]="'emr.s.instructions' | translate" formControlName="instructions" />

              <div class="orders-tab__form-actions">
                <gl-button [disabled]="!canAddToBasket()" (pressed)="addToBasket()">{{ 'emr.s.addToBasket' | translate }}</gl-button>
                @if (orderableItem()) {
                  <gl-button variant="secondary" (pressed)="saveAsFavourite()">{{ 'emr.s.saveAsFavourite' | translate }}</gl-button>
                }
              </div>
            </form>
          }
        </his-emr-section>

        <his-emr-section [heading]="'emr.s.orderSetsAndFavourites' | translate" [subtitle]="protocolSubtitle()">
          @if (orderSets().length === 0 && favourites().length === 0) {
            <his-emr-empty
              [message]="'emr.s.noPublishedOrderSetsAndNothingSavedAsAFavour' | translate"
              [hint]="'emr.s.orderSetsEmptyHint' | translate"
            />
          }

          @if (orderSets().length > 0) {
            <label class="orders-tab__field" for="orders-tab-set">
              {{ 'emr.s.orderSet' | translate }}
              <p-select
                inputId="orders-tab-set"
                [options]="orderSetOptions()"
                optionLabel="label"
                optionValue="value"
                [placeholder]="'emr.s.selectAnOrderSet' | translate"
                [showClear]="true"
                [ngModel]="selectedSetId()"
                [ngModelOptions]="{ standalone: true }"
                (ngModelChange)="selectSet($event)"
              />
            </label>
          }

          @if (selectedSet(); as set) {
            @if (set.description) {
              <p class="orders-tab__meta">{{ set.description }}</p>
            }
            <p-table [value]="set.items" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th class="orders-tab__pick-col">{{ 'emr.s.use' | translate }}</th>
                  <th>{{ 'emr.s.order' | translate }}</th>
                  <th>{{ 'emr.s.category' | translate }}</th>
                  <th>{{ 'emr.s.priority' | translate }}</th>
                  <th>{{ 'emr.s.instructions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-item>
                <tr>
                  <td class="orders-tab__pick-col">
                    <p-checkbox
                      [binary]="true"
                      [ngModel]="isItemSelected(item.id)"
                      [ngModelOptions]="{ standalone: true }"
                      (ngModelChange)="toggleItem(item.id)"
                    />
                  </td>
                  <td class="orders-tab__name">{{ item.orderableName }}</td>
                  <td>{{ item.orderType | emrEnum }}</td>
                  <td><his-emr-status-badge [value]="item.defaultPriority" kind="severity" /></td>
                  <td>{{ item.defaultInstructions ?? '—' }}</td>
                </tr>
              </ng-template>
            </p-table>
            <div class="orders-tab__actions">
              <gl-button [disabled]="selectedItemCount() === 0" (pressed)="addSetToBasket(set)">
                {{ 'emr.s.addSelectedToBasket' | translate: { selected: selectedItemCount(), total: set.items.length } }}
              </gl-button>
            </div>
          }

          @if (favourites().length > 0) {
            <h4 class="orders-tab__heading">{{ 'emr.s.myFavourites' | translate }}</h4>
            <p-table [value]="favourites()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.order' | translate }}</th>
                  <th>{{ 'emr.s.category' | translate }}</th>
                  <th>{{ 'emr.s.priority' | translate }}</th>
                  <th class="orders-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-favourite>
                <tr>
                  <td class="orders-tab__name">{{ favourite.orderableName }}</td>
                  <td>{{ favourite.orderType | emrEnum }}</td>
                  <td><his-emr-status-badge [value]="favourite.defaultPriority" kind="severity" /></td>
                  <td class="orders-tab__actions-col">
                    <gl-button variant="secondary" (pressed)="addFavouriteToBasket(favourite)">{{ 'emr.s.addToBasket' | translate }}</gl-button>
                    <gl-button variant="danger" (pressed)="removeFavourite(favourite)">{{ 'emr.s.remove' | translate }}</gl-button>
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>
      }

      @if (basket().length > 0) {
        <his-emr-section [heading]="'emr.s.orderBasket' | translate" [count]="basket().length" [subtitle]="'emr.s.nothingIsPlacedUntilYouSubmit' | translate">
          <gl-button section-actions variant="secondary" (pressed)="basket.set([])">{{ 'emr.s.clear' | translate }}</gl-button>
          <p-table [value]="basket()" styleClass="gl-dense">
            <ng-template #header>
              <tr>
                <th>{{ 'emr.s.order' | translate }}</th>
                <th>{{ 'emr.s.category' | translate }}</th>
                <th>{{ 'emr.s.priority' | translate }}</th>
                <th>{{ 'emr.s.indication' | translate }}</th>
                <th class="orders-tab__actions-col"></th>
              </tr>
            </ng-template>
            <ng-template #body let-entry>
              <tr>
                <td class="orders-tab__name">{{ entry.orderableName }}</td>
                <td>{{ entry.orderType | emrEnum }}</td>
                <td><his-emr-status-badge [value]="entry.priority" kind="severity" /></td>
                <td>{{ entry.clinicalIndication }}</td>
                <td class="orders-tab__actions-col">
                  <gl-button variant="secondary" (pressed)="removeFromBasket(entry.key)">{{ 'emr.s.remove' | translate }}</gl-button>
                </td>
              </tr>
            </ng-template>
          </p-table>
          <div class="orders-tab__actions">
            <gl-button [loading]="placing()" (pressed)="submitBasket()">
              {{ (basket().length === 1 ? 'emr.s.submitOrderSingular' : 'emr.s.submitOrdersPlural') | translate: { count: basket().length } }}
            </gl-button>
          </div>
        </his-emr-section>
      }

      <his-emr-section [heading]="'emr.s.orderHistory' | translate" [count]="historicalOrders().length">
        <gl-button section-actions variant="secondary" (pressed)="showHistory.set(!showHistory())">
          {{ showHistory() ? ('emr.s.hide' | translate) : ('emr.s.show' | translate) }}
        </gl-button>
        @if (showHistory()) {
          @if (historicalOrders().length === 0) {
            <his-emr-empty [message]="'emr.s.noCompletedOrCancelledOrders' | translate" />
          } @else {
            <p-table [value]="historicalOrders()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>{{ 'emr.s.order' | translate }}</th>
                  <th>{{ 'emr.s.category' | translate }}</th>
                  <th>{{ 'emr.s.ordered' | translate }}</th>
                  <th>{{ 'emr.s.status' | translate }}</th>
                  <th>{{ 'emr.s.reason' | translate }}</th>
                  <th class="orders-tab__actions-col">{{ 'emr.s.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-order>
                <tr class="gl-row--inactive">
                  <td>{{ order.orderableName || order.clinicalIndication }}</td>
                  <td>{{ order.orderType | emrEnum }}</td>
                  <td>{{ order.orderedAt | slice: 0 : 10 }}</td>
                  <td><his-emr-status-badge [value]="order.status" /></td>
                  <td>{{ order.cancellationReason || '—' }}</td>
                  <td class="orders-tab__actions-col">
                    @if (canWrite()) {
                      <gl-button variant="secondary" (pressed)="repeat(order)">{{ 'emr.s.repeat' | translate }}</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
            @if (hasMore()) {
              <gl-button variant="secondary" [loading]="loading()" (pressed)="loadMore()">{{ 'emr.s.loadOlderOrders' | translate }}</gl-button>
            }
          }
        }
      </his-emr-section>

      @if (advancingOrder(); as order) {
        <his-emr-section [heading]="'emr.s.advanceOrderHeading' | translate: { order: order.orderableName || order.clinicalIndication }">
          <form class="orders-tab__inline-form" [formGroup]="advanceForm" (ngSubmit)="submitAdvance(order.id)">
            <label class="orders-tab__field" for="orders-tab-target-status">
              {{ 'emr.s.targetStatus' | translate }}
              <p-select inputId="orders-tab-target-status" formControlName="targetStatus" [options]="forwardStatusOptions">
                <ng-template #item let-option>{{ option | emrEnum }}</ng-template>
                <ng-template #selectedItem let-option>{{ option | emrEnum }}</ng-template>
              </p-select>
            </label>
            <gl-button [loading]="transitioning()" (pressed)="submitAdvance(order.id)">{{ 'emr.s.submit' | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="advancingOrder.set(null)">{{ 'emr.s.cancel' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }

      @if (cancellingOrder(); as order) {
        <his-emr-section [heading]="(stopMode() === 'discontinue' ? 'emr.s.discontinueOrderHeading' : 'emr.s.cancelOrderHeading') | translate: { order: order.orderableName || order.clinicalIndication }">
          <form class="orders-tab__inline-form" [formGroup]="cancelForm" (ngSubmit)="submitCancel(order.id)">
            <his-emr-clinical-lookup
              [source]="cancelReasonSource"
              [label]="'emr.s.reason' | translate"
              [required]="true"
              [item]="cancelReasonItem()"
              (itemChange)="cancelReasonItem.set($event)"
            />
            @if (!cancelReasonItem()) {
              <gl-input [label]="'emr.s.reasonOtherFreeText' | translate" formControlName="reason" />
            }
            <gl-button variant="danger" [loading]="transitioning()" [disabled]="!canCancel()" (pressed)="submitCancel(order.id)">{{ (stopMode() === 'discontinue' ? 'emr.s.discontinueOrder' : 'emr.s.cancelOrder') | translate }}</gl-button>
            <gl-button variant="secondary" (pressed)="cancellingOrder.set(null)">{{ 'emr.s.keepOrder' | translate }}</gl-button>
          </form>
        </his-emr-section>
      }
    </div>
  `,
})
export class OrdersTabComponent implements OnInit {
  @Input({ required: true }) patientId!: string;

  private readonly orderService = inject(ClinicalOrderService);
  private readonly orderSetService = inject(OrderSetService);
  private readonly encounterService = inject(EncounterService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly orders = signal<ClinicalOrder[]>([]);
  protected readonly encounters = signal<Encounter[]>([]);
  protected readonly basket = signal<BasketEntry[]>([]);
  protected readonly orderSets = signal<OrderSet[]>([]);
  protected readonly favourites = signal<ClinicianOrderFavourite[]>([]);
  protected readonly selectedSetId = signal<string | null>(null);
  protected readonly selectedItemIds = signal<ReadonlySet<string>>(new Set());
  protected readonly loading = signal(false);
  protected readonly placing = signal(false);
  protected readonly transitioning = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly showHistory = signal(false);

  protected readonly advancingOrder = signal<ClinicalOrder | null>(null);
  protected readonly cancellingOrder = signal<ClinicalOrder | null>(null);
  /** An order not yet started is cancelled; one already under way is discontinued, so the record shows it ran. */
  protected readonly stopMode = signal<'cancel' | 'discontinue'>('cancel');

  protected readonly canWrite = computed(() => this.permissionService.hasPermission('emr:orders:write'));

  protected readonly activeOrders = computed(() => this.orders().filter((order) => OPEN_STATUSES.has(order.status)));
  protected readonly historicalOrders = computed(() => this.orders().filter((order) => !OPEN_STATUSES.has(order.status)));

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

  protected readonly encounterOptions = computed(() => {
    this.translate.currentLang();
    return this.encounters().map((encounter) => ({
      label:
        encounter.status === 'InProgress'
          ? this.translate.instant('emr.s.encounterOptionOpen', { date: encounter.startedAt.slice(0, 10), reason: encounter.reason })
          : `${encounter.startedAt.slice(0, 10)} — ${encounter.reason}`,
      value: encounter.id,
    }));
  });

  protected readonly orderSetOptions = computed(() =>
    this.orderSets().map((set) => ({
      label: `${set.name} (v${set.version})${set.specialty ? ' — ' + set.specialty : ''}`,
      value: set.id,
    })),
  );

  protected readonly selectedSet = computed(() => this.orderSets().find((set) => set.id === this.selectedSetId()) ?? null);
  protected readonly selectedItemCount = computed(() => this.selectedItemIds().size);
  protected readonly protocolSubtitle = computed(() => {
    this.translate.currentLang();
    return this.translate.instant('emr.s.orderSetsFavouritesCount', { sets: this.orderSets().length, favourites: this.favourites().length });
  });

  private nextCursor: string | null = null;
  private basketSequence = 0;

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
      const encounters = [...page.items];
      this.encounters.set(encounters);

      const openEncounter = encounters.find((encounter) => encounter.status === 'InProgress');

      if (openEncounter && !this.form.getRawValue().encounterId) {
        this.form.patchValue({ encounterId: openEncounter.id });
      }
    });

    this.form.controls.orderType.valueChanges.subscribe((orderType) => {
      this.selectedOrderType.set(orderType);
      this.orderableItem.set(null);
    });

    this.loadProtocols();
  }

  protected selectSet(id: string | null): void {
    this.selectedSetId.set(id);

    const set = this.orderSets().find((candidate) => candidate.id === id);
    this.selectedItemIds.set(new Set(set?.items.filter((item) => item.selectedByDefault).map((item) => item.id) ?? []));
  }

  protected isItemSelected(itemId: string): boolean {
    return this.selectedItemIds().has(itemId);
  }

  protected toggleItem(itemId: string): void {
    this.selectedItemIds.update((current) => {
      const next = new Set(current);

      if (next.has(itemId)) {
        next.delete(itemId);
      } else {
        next.add(itemId);
      }

      return next;
    });
  }

  /** Pulls the ticked members of a set into the basket, where they are reviewed like any other order. */
  protected addSetToBasket(set: OrderSet): void {
    const encounterId = this.requireEncounter();

    if (!encounterId) {
      return;
    }

    const chosen = set.items.filter((item) => this.selectedItemIds().has(item.id));
    const indication = this.form.getRawValue().clinicalIndication.trim() || set.indication || set.name;

    this.basket.update((current) => [
      ...current,
      ...chosen.map((item) => this.entryFromItem(item, set, encounterId, indication)),
    ]);

    this.toastService.success(
      this.translate.instant(chosen.length === 1 ? 'emr.s.orderAddedFromSet' : 'emr.s.ordersAddedFromSet', { count: chosen.length, set: set.name }),
    );
  }

  protected addFavouriteToBasket(favourite: ClinicianOrderFavourite): void {
    const encounterId = this.requireEncounter();

    if (!encounterId) {
      return;
    }

    const indication = this.form.getRawValue().clinicalIndication.trim() || favourite.orderableName;

    this.basket.update((current) => [
      ...current,
      {
        key: `basket-${this.basketSequence++}`,
        orderType: favourite.orderType,
        priority: favourite.defaultPriority,
        orderableName: favourite.orderableName,
        clinicalIndication: indication,
        instructions: favourite.defaultInstructions,
        request: {
          patientId: this.patientId,
          encounterId,
          orderType: favourite.orderType,
          priority: favourite.defaultPriority,
          clinicalIndication: indication,
          requestedAt: null,
          instructions: favourite.defaultInstructions,
          relatedDiagnosisId: null,
          labTestDefinitionId: favourite.labTestDefinitionId,
          radiologyStudyDefinitionId: favourite.radiologyStudyDefinitionId,
          procedureDefinitionId: favourite.procedureDefinitionId,
        },
      },
    ]);
  }

  protected saveAsFavourite(): void {
    const orderable = this.orderableItem();

    if (!orderable) {
      return;
    }

    const value = this.form.getRawValue();

    this.orderSetService
      .addFavourite({
        orderType: value.orderType,
        defaultPriority: value.priority,
        labTestDefinitionId: value.orderType === 'Laboratory' ? orderable.id : null,
        radiologyStudyDefinitionId: value.orderType === 'Imaging' ? orderable.id : null,
        procedureDefinitionId: value.orderType === 'Procedure' ? orderable.id : null,
        orderableName: null,
        defaultInstructions: value.instructions || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('emr.s.savedToYourFavourites', { name: orderable.nameEn }));
          this.loadProtocols();
        },
        error: () => this.toastService.error(this.translate.instant('emr.s.failedToSaveFavourite')),
      });
  }

  protected removeFavourite(favourite: ClinicianOrderFavourite): void {
    this.orderSetService.removeFavourite(favourite.id).subscribe({
      next: () => this.favourites.update((current) => current.filter((entry) => entry.id !== favourite.id)),
      error: () => this.toastService.error(this.translate.instant('emr.s.failedToRemoveFavourite')),
    });
  }

  private entryFromItem(item: OrderSetItem, set: OrderSet, encounterId: string, indication: string): BasketEntry {
    return {
      key: `basket-${this.basketSequence++}`,
      orderType: item.orderType,
      priority: item.defaultPriority,
      orderableName: item.orderableName,
      clinicalIndication: indication,
      instructions: item.defaultInstructions,
      request: {
        patientId: this.patientId,
        encounterId,
        orderType: item.orderType,
        priority: item.defaultPriority,
        clinicalIndication: indication,
        requestedAt: null,
        instructions: item.defaultInstructions,
        relatedDiagnosisId: null,
        labTestDefinitionId: item.labTestDefinitionId,
        radiologyStudyDefinitionId: item.radiologyStudyDefinitionId,
        procedureDefinitionId: item.procedureDefinitionId,
      },
    };
  }

  private requireEncounter(): string | null {
    const encounterId = this.form.getRawValue().encounterId;

    if (!encounterId) {
      this.toastService.error(this.translate.instant('emr.s.selectEncounterInOrderEntryFirst'));
      this.formOpen.set(true);
      return null;
    }

    return encounterId;
  }

  private loadProtocols(): void {
    this.orderSetService.list().subscribe({
      next: (sets) => this.orderSets.set(sets),
      error: () => this.orderSets.set([]),
    });

    this.orderSetService.listFavourites().subscribe({
      next: (favourites) => this.favourites.set(favourites),
      error: () => this.favourites.set([]),
    });
  }

  protected loadMore(): void {
    this.load(false);
  }

  protected canAddToBasket(): boolean {
    // An orderable catalog pick is required whenever the order type has a catalog (policy §12).
    const orderableOk = this.orderableSource() === null || this.orderableItem() !== null;
    return this.form.valid && orderableOk;
  }

  protected canCancel(): boolean {
    return this.cancelReasonItem() !== null || this.cancelForm.getRawValue().reason.trim().length > 0;
  }

  protected addToBasket(): void {
    if (!this.canAddToBasket()) {
      return;
    }

    const value = this.form.getRawValue();
    const encounterId = value.encounterId;

    if (!encounterId) {
      return;
    }

    const orderable = this.orderableItem();

    this.basket.update((current) => [
      ...current,
      {
        key: `basket-${this.basketSequence++}`,
        orderType: value.orderType,
        priority: value.priority,
        orderableName: orderable?.nameEn ?? value.clinicalIndication,
        clinicalIndication: value.clinicalIndication,
        instructions: value.instructions || null,
        request: {
          patientId: this.patientId,
          encounterId,
          orderType: value.orderType,
          priority: value.priority,
          clinicalIndication: value.clinicalIndication,
          requestedAt: null,
          instructions: value.instructions || null,
          relatedDiagnosisId: null,
          labTestDefinitionId: value.orderType === 'Laboratory' ? (orderable?.id ?? null) : null,
          radiologyStudyDefinitionId: value.orderType === 'Imaging' ? (orderable?.id ?? null) : null,
          procedureDefinitionId: value.orderType === 'Procedure' ? (orderable?.id ?? null) : null,
        },
      },
    ]);

    this.orderableItem.set(null);
    this.form.patchValue({ clinicalIndication: '', instructions: '' });
  }

  protected removeFromBasket(key: string): void {
    this.basket.update((current) => current.filter((entry) => entry.key !== key));
  }

  protected submitBasket(): void {
    const entries = this.basket();

    if (entries.length === 0) {
      return;
    }

    this.placing.set(true);

    // Each order is placed on its own: when some fail, only those stay in the basket, so retrying never
    // places the ones that already went through a second time.
    forkJoin(
      entries.map((entry) =>
        this.orderService.place(entry.request).pipe(
          map(() => true),
          catchError(() => of(false)),
        ),
      ),
    ).subscribe((outcomes) => {
      const failed = entries.filter((_entry, index) => !outcomes[index]);
      const placed = entries.length - failed.length;

      this.basket.set(failed);
      this.placing.set(false);

      if (failed.length === 0) {
        this.toastService.success(
          this.translate.instant(entries.length === 1 ? 'emr.s.orderPlaced' : 'emr.s.ordersPlaced', { count: entries.length }),
        );
        this.formOpen.set(false);
      } else if (placed === 0) {
        this.toastService.error(this.translate.instant('emr.s.failedToPlaceOrdersCheckList'));
      } else {
        this.toastService.error(this.translate.instant('emr.s.ordersPartlyPlaced', { placed, failed: failed.length }));
      }

      this.load(true);
    });
  }

  /** Puts a previous order back in the basket so repeat ordering does not mean retyping it. */
  protected repeat(order: ClinicalOrder): void {
    const encounterId = this.form.getRawValue().encounterId;

    if (!encounterId) {
      this.toastService.error(this.translate.instant('emr.s.selectEncounterBeforeRepeatingOrder'));
      this.formOpen.set(true);
      return;
    }

    this.basket.update((current) => [
      ...current,
      {
        key: `basket-${this.basketSequence++}`,
        orderType: order.orderType,
        priority: order.priority,
        orderableName: order.orderableName ?? order.clinicalIndication,
        clinicalIndication: order.clinicalIndication,
        instructions: order.instructions,
        request: {
          patientId: this.patientId,
          encounterId,
          orderType: order.orderType,
          priority: order.priority,
          clinicalIndication: order.clinicalIndication,
          requestedAt: null,
          instructions: order.instructions,
          relatedDiagnosisId: null,
          labTestDefinitionId: order.labTestDefinitionId,
          radiologyStudyDefinitionId: order.radiologyStudyDefinitionId,
          procedureDefinitionId: order.procedureDefinitionId,
        },
      },
    ]);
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
        this.toastService.success(this.translate.instant('emr.s.orderStatusUpdated'));
        this.transitioning.set(false);
        this.advancingOrder.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant('emr.s.failedToUpdateOrderStatusNoChange'));
        this.transitioning.set(false);
      },
    });
  }

  protected openCancelForm(order: ClinicalOrder, mode: 'cancel' | 'discontinue' = 'cancel'): void {
    this.stopMode.set(mode);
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

    const discontinuing = this.stopMode() === 'discontinue';
    const request = discontinuing
      ? this.orderService.discontinue(id, reason, reasonItem?.id ?? null)
      : this.orderService.cancel(id, reason, reasonItem?.id ?? null);

    request.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(discontinuing ? 'emr.s.orderDiscontinued' : 'emr.s.orderCancelled'));
        this.transitioning.set(false);
        this.cancellingOrder.set(null);
        this.load(true);
      },
      error: () => {
        this.toastService.error(this.translate.instant(discontinuing ? 'emr.s.orderDiscontinueFailed' : 'emr.s.orderCancelFailed'));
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
        this.toastService.error(this.translate.instant('emr.s.failedToLoadOrders'));
        this.loading.set(false);
      },
    });
  }
}

const OPEN_STATUSES = new Set<OrderStatus>(['Draft', 'Placed', 'Accepted', 'Scheduled', 'InProgress']);
