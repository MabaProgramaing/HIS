import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { CheckboxModule } from 'primeng/checkbox';
import {
  AppShellLayoutComponent,
  ButtonComponent,
  ConfirmDialogService,
  InputComponent,
  PermissionService,
  ToastService,
} from '@greenland/his-shared';
import { ORDER_PRIORITY_OPTIONS, ORDER_TYPE_OPTIONS, OrderPriority, OrderType } from '../clinical-orders/clinical-order.models';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { SectionCardComponent } from '../shared/section-card.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { EmptyStateComponent } from '../shared/empty-state.component';
import { OrderSetService } from './order-set.service';
import { OrderSet } from './order-set.models';

/**
 * Order-set administration (spec §23). A published set is immutable: clinicians have ordered from
 * it, and rewriting it would rewrite what those orders meant. Changing one therefore means revising
 * it into a new draft version, which supersedes the published one only when it is itself published.
 */
@Component({
  selector: 'his-emr-order-sets-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    SelectModule,
    TableModule,
    CheckboxModule,
    ClinicalLookupComponent,
    EmrNavComponent,
    SectionCardComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="order-sets">
        <header class="order-sets__header">
          <h1>Order Sets</h1>
        </header>
        <p class="order-sets__hint">
          A published set cannot be edited — revise it instead, which opens the next version as a draft and leaves the
          published one exactly as clinicians have been ordering from it.
        </p>

        <his-emr-section heading="Order sets" [count]="loading() ? null : sets().length">
          @if (canManage()) {
            <gl-button section-actions variant="secondary" (pressed)="createOpen.set(!createOpen())">
              {{ createOpen() ? 'Cancel' : 'New order set' }}
            </gl-button>
          }

          @if (createOpen()) {
            <form [formGroup]="createForm" (ngSubmit)="create()">
              <gl-input label="Name" formControlName="name" />
              <gl-input label="Name (Arabic)" formControlName="nameAr" />

              <his-emr-clinical-lookup
                [source]="specialtySource"
                label="Specialty"
                [item]="specialtyItem()"
                (itemChange)="specialtyItem.set($event)"
              />

              <his-emr-clinical-lookup
                [source]="diagnosisSource"
                label="Indication (diagnosis)"
                [item]="indicationItem()"
                (itemChange)="indicationItem.set($event)"
              />

              <gl-input label="Description" formControlName="description" />

              <div class="order-sets__form-actions">
                <gl-button [loading]="acting()" [disabled]="createForm.invalid" (pressed)="create()">Create draft</gl-button>
              </div>
            </form>
          }

          @if (loading()) {
            <p class="order-sets__meta">Loading order sets…</p>
          } @else if (sets().length === 0) {
            <his-emr-empty
              message="No order sets have been defined."
              hint="An order set turns a standing protocol into one click at the bedside."
              [actionLabel]="canManage() && !createOpen() ? 'New order set' : null"
              (action)="createOpen.set(true)"
            />
          } @else {
            <p-table [value]="sets()" styleClass="gl-dense">
              <ng-template #header>
                <tr>
                  <th>Name</th>
                  <th>Specialty</th>
                  <th>Indication</th>
                  <th>Items</th>
                  <th>Version</th>
                  <th>Status</th>
                  <th class="order-sets__actions-col">Actions</th>
                </tr>
              </ng-template>
              <ng-template #body let-set>
                <tr [class.gl-row--inactive]="set.status === 'Retired'">
                  <td class="order-sets__name">{{ set.name }}</td>
                  <td>{{ set.specialty ?? '—' }}</td>
                  <td>{{ set.indication ?? '—' }}</td>
                  <td>{{ set.items.length }}</td>
                  <td>v{{ set.version }}</td>
                  <td><his-emr-status-badge [value]="set.status" /></td>
                  <td class="order-sets__actions-col">
                    <gl-button variant="secondary" (pressed)="open(set)">Open</gl-button>
                    @if (canManage() && set.status === 'Published') {
                      <gl-button variant="secondary" (pressed)="revise(set)">Revise</gl-button>
                      <gl-button variant="danger" (pressed)="retire(set)">Retire</gl-button>
                    }
                  </td>
                </tr>
              </ng-template>
            </p-table>
          }
        </his-emr-section>

        @if (selected(); as set) {
          <his-emr-section [heading]="set.name + ' — v' + set.version" [count]="set.items.length">
            <div section-actions class="order-sets__set-actions">
              <his-emr-status-badge [value]="set.status" />
              @if (canManage() && set.status === 'Draft' && set.items.length > 0) {
                <gl-button [loading]="acting()" (pressed)="publish(set)">Publish</gl-button>
              }
              <gl-button variant="secondary" (pressed)="selected.set(null)">Close</gl-button>
            </div>

            @if (set.items.length === 0) {
              <his-emr-empty message="This set has no items yet." hint="A set cannot be published while it is empty." />
            } @else {
              <p-table [value]="set.items" styleClass="gl-dense">
                <ng-template #header>
                  <tr>
                    <th>Order</th>
                    <th>Category</th>
                    <th>Priority</th>
                    <th>Instructions</th>
                    <th>Pre-selected</th>
                    <th class="order-sets__actions-col"></th>
                  </tr>
                </ng-template>
                <ng-template #body let-item>
                  <tr>
                    <td class="order-sets__name">{{ item.orderableName }}</td>
                    <td>{{ item.orderType }}</td>
                    <td><his-emr-status-badge [value]="item.defaultPriority" kind="severity" /></td>
                    <td>{{ item.defaultInstructions ?? '—' }}</td>
                    <td>{{ item.selectedByDefault ? 'Yes' : 'No' }}</td>
                    <td class="order-sets__actions-col">
                      @if (canManage() && set.status === 'Draft') {
                        <gl-button variant="danger" (pressed)="removeItem(set, item.id)">Remove</gl-button>
                      }
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            }

            @if (canManage() && set.status === 'Draft') {
              <form [formGroup]="itemForm" (ngSubmit)="addItem(set)">
                <label class="order-sets__field" for="order-sets-type">
                  Order type
                  <p-select inputId="order-sets-type" formControlName="orderType" [options]="orderTypeOptions" />
                </label>

                @if (orderableSource(); as source) {
                  <his-emr-clinical-lookup
                    [source]="source"
                    label="Orderable item"
                    [required]="true"
                    [item]="orderableItem()"
                    (itemChange)="orderableItem.set($event)"
                  />
                } @else {
                  <gl-input label="Order name" formControlName="orderableName" />
                }

                <label class="order-sets__field" for="order-sets-priority">
                  Priority
                  <p-select inputId="order-sets-priority" formControlName="defaultPriority" [options]="priorityOptions" />
                </label>

                <gl-input label="Default instructions" formControlName="defaultInstructions" />

                <label class="order-sets__field order-sets__field--inline" for="order-sets-preselected">
                  <p-checkbox inputId="order-sets-preselected" formControlName="selectedByDefault" [binary]="true" />
                  Pre-selected when the set is used
                </label>

                <div class="order-sets__form-actions">
                  <gl-button [loading]="acting()" [disabled]="!canAddItem()" (pressed)="addItem(set)">Add item</gl-button>
                </div>
              </form>
            }
          </his-emr-section>
        }
      </div>
    </gl-app-shell-layout>
  `,
})
export class OrderSetsPage {
  private readonly orderSetService = inject(OrderSetService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly permissionService = inject(PermissionService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly sets = signal<OrderSet[]>([]);
  protected readonly selected = signal<OrderSet | null>(null);
  protected readonly loading = signal(true);
  protected readonly acting = signal(false);
  protected readonly createOpen = signal(false);

  protected readonly canManage = computed(() => this.permissionService.hasPermission('emr:order-sets:manage'));

  protected readonly orderTypeOptions = ORDER_TYPE_OPTIONS;
  protected readonly priorityOptions = ORDER_PRIORITY_OPTIONS;

  protected readonly specialtySource: ClinicalLookupSource = { kind: 'catalog', catalog: 'specialty' };
  protected readonly diagnosisSource: ClinicalLookupSource = { kind: 'diagnoses' };
  protected readonly specialtyItem = signal<ClinicalLookupItem | null>(null);
  protected readonly indicationItem = signal<ClinicalLookupItem | null>(null);
  protected readonly orderableItem = signal<ClinicalLookupItem | null>(null);
  protected readonly selectedOrderType = signal<OrderType>('Laboratory');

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

  protected readonly createForm = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    nameAr: [''],
    description: [''],
  });

  protected readonly itemForm = this.formBuilder.nonNullable.group({
    orderType: ['Laboratory' as OrderType, Validators.required],
    orderableName: [''],
    defaultPriority: ['Routine' as OrderPriority, Validators.required],
    defaultInstructions: [''],
    selectedByDefault: [true],
  });

  constructor() {
    this.load();

    this.itemForm.controls.orderType.valueChanges.subscribe((orderType) => {
      this.selectedOrderType.set(orderType);
      this.orderableItem.set(null);
    });
  }

  protected canAddItem(): boolean {
    if (this.orderableSource() !== null) {
      return this.orderableItem() !== null;
    }

    return this.itemForm.getRawValue().orderableName.trim().length > 0;
  }

  protected create(): void {
    if (this.createForm.invalid) {
      return;
    }

    const value = this.createForm.getRawValue();
    this.acting.set(true);

    this.orderSetService
      .createDraft({
        name: value.name,
        nameAr: value.nameAr || null,
        specialtyItemId: this.specialtyItem()?.id ?? null,
        specialty: this.specialtyItem()?.nameEn ?? null,
        indicationDiagnosisId: this.indicationItem()?.id ?? null,
        indication: this.indicationItem()?.nameEn ?? null,
        description: value.description || null,
      })
      .subscribe({
        next: () => {
          this.toastService.success('Order set drafted.');
          this.acting.set(false);
          this.createOpen.set(false);
          this.createForm.reset({ name: '', nameAr: '', description: '' });
          this.specialtyItem.set(null);
          this.indicationItem.set(null);
          this.load();
        },
        error: () => {
          this.toastService.error('Failed to create the order set. Nothing was saved.');
          this.acting.set(false);
        },
      });
  }

  protected open(set: OrderSet): void {
    this.selected.set(set);
  }

  protected addItem(set: OrderSet): void {
    if (!this.canAddItem()) {
      return;
    }

    const value = this.itemForm.getRawValue();
    const orderable = this.orderableItem();
    this.acting.set(true);

    this.orderSetService
      .addItem(set.id, {
        orderType: value.orderType,
        defaultPriority: value.defaultPriority,
        labTestDefinitionId: value.orderType === 'Laboratory' ? (orderable?.id ?? null) : null,
        radiologyStudyDefinitionId: value.orderType === 'Imaging' ? (orderable?.id ?? null) : null,
        procedureDefinitionId: value.orderType === 'Procedure' ? (orderable?.id ?? null) : null,
        orderableName: orderable ? null : value.orderableName,
        defaultInstructions: value.defaultInstructions || null,
        selectedByDefault: value.selectedByDefault,
      })
      .subscribe({
        next: () => {
          this.acting.set(false);
          this.orderableItem.set(null);
          this.itemForm.patchValue({ orderableName: '', defaultInstructions: '' });
          this.reload(set.id);
        },
        error: () => {
          this.toastService.error('Failed to add the item. Nothing was saved.');
          this.acting.set(false);
        },
      });
  }

  protected removeItem(set: OrderSet, itemId: string): void {
    this.orderSetService.removeItem(set.id, itemId).subscribe({
      next: () => this.reload(set.id),
      error: () => this.toastService.error('Failed to remove the item. No change was saved.'),
    });
  }

  protected publish(set: OrderSet): void {
    this.confirmDialogService
      .confirm({
        title: 'Publish this order set?',
        message: `${set.name} becomes available at the bedside and can no longer be edited. Changing it later means revising it into a new version.`,
        confirmLabel: 'Publish',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.acting.set(true);

        this.orderSetService.publish(set.id).subscribe({
          next: () => {
            this.toastService.success('Order set published.');
            this.acting.set(false);
            this.reload(set.id);
            this.load();
          },
          error: () => {
            this.toastService.error('Failed to publish the order set. No change was saved.');
            this.acting.set(false);
          },
        });
      });
  }

  protected revise(set: OrderSet): void {
    this.orderSetService.revise(set.id).subscribe({
      next: (created) => {
        this.toastService.success(`Version ${set.version + 1} opened as a draft.`);
        this.load();
        this.reload(created.id);
      },
      error: () => this.toastService.error('Failed to revise the order set. Nothing was saved.'),
    });
  }

  protected retire(set: OrderSet): void {
    this.confirmDialogService
      .confirm({
        title: 'Retire this order set?',
        message: `${set.name} disappears from the bedside. Orders already placed from it are unaffected.`,
        confirmLabel: 'Retire',
      })
      .then((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.orderSetService.retire(set.id).subscribe({
          next: () => {
            this.toastService.success('Order set retired.');
            this.load();
            this.selected.set(null);
          },
          error: () => this.toastService.error('Failed to retire the order set. No change was saved.'),
        });
      });
  }

  private reload(id: string): void {
    this.orderSetService.getById(id).subscribe((set) => {
      this.selected.set(set);
      this.sets.update((current) => current.map((existing) => (existing.id === id ? set : existing)));
    });
  }

  private load(): void {
    this.loading.set(true);

    this.orderSetService.list(true).subscribe({
      next: (sets) => {
        this.sets.set(sets);
        this.loading.set(false);
      },
      error: () => {
        this.toastService.error('Failed to load order sets.');
        this.loading.set(false);
      },
    });
  }
}
