import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import {
  ConfirmDialogService, DataTableCellDirective, DataTableComponent, PermissionService, ToastService,
  type DataTableColumn,
} from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { MenuItem } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { MessageModule } from 'primeng/message';
import { SkeletonModule } from 'primeng/skeleton';
import { TagModule } from 'primeng/tag';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { InventoryDetailPageComponent } from '../shared/inventory-detail-page.component';
import { RecordActionsComponent } from '../shared/record-actions.component';
import { RecordActions } from '../shared/record-actions';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryRowActionsComponent } from '../shared/inventory-row-actions.component';
import { Warehouse } from '../warehouses/warehouse.models';
import { WarehouseService } from '../warehouses/warehouse.service';
import {
  PurchaseRequisition,
  PurchaseRequisitionLine,
  REQUISITION_PRIORITIES,
  RequisitionDecision,
} from './requisition.models';
import { RequisitionService } from './requisition.service';

/** P51: purchase requisition detail + lifecycle actions (submit / approval decision / cancel). */
@Component({
  selector: 'his-inventory-requisition-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    InventoryPageComponent,
    InventoryDetailPageComponent,
    RecordActionsComponent,
    InventoryFormDialogComponent,
    InventoryRowActionsComponent,
    ReactiveFormsModule,
    InputTextModule,
    SelectModule,
    MessageModule,
    SkeletonModule,
    DatePipe,
    DecimalPipe,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    TagModule,
    TranslatePipe,
  ],
  // DatePipe is also injected directly for the lines table's `lineColumns()` cell callback.
  providers: [DatePipe],
  template: `
    <his-inventory-page bare>
      @if (requisition(); as r) {
        <his-inventory-detail-page
          [title]="r.number"
          backLink="/requisitions"
          [backLabel]="'requisitions.backToList' | translate"
        >
          <ng-container detail-status>
            <p-tag severity="secondary" [value]="'requisitionStatus.' + r.status | translate" />
            @if (r.hasControlledItem) {
              <p-tag severity="warn" [value]="'requisitions.controlled' | translate" />
            }
          </ng-container>

          <his-inventory-record-actions detail-actions [actions]="actions()" />

          <ng-container detail-facts>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions.priority' | translate }}</span>
              <span class="inventory-facts__value">{{ 'requisitionPriority.' + r.priority | translate }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'requisitions.estimatedTotal' | translate }}</span>
              <span class="inventory-facts__value">{{ r.estimatedTotal | number: '1.2-2' }}</span>
            </div>
            <div class="inventory-facts__item">
              <span class="inventory-facts__label">{{ 'common.createdAt' | translate }}</span>
              <span class="inventory-facts__value">{{ r.createdAt | date: 'medium' }}</span>
            </div>
            @if (r.submittedAt) {
              <div class="inventory-facts__item">
                <span class="inventory-facts__label">{{ 'requisitions.submittedAt' | translate }}</span>
                <span class="inventory-facts__value">{{ r.submittedAt | date: 'medium' }}</span>
              </div>
            }
          </ng-container>

          <!-- The business purpose is the case being made, and an approver reads it before anything
               else; it was a muted line under the title. The approval note is the answer that came
               back, which matters most on a returned or rejected requisition. -->
          <ng-container detail-banners>
            @if (r.businessPurpose) {
              <p-message severity="info" [closable]="false">{{ r.businessPurpose }}</p-message>
            }
            @if (r.approvalNote) {
              <p-message severity="warn" [closable]="false">
                {{ 'requisitions.approvalNote' | translate }}: {{ r.approvalNote }}
              </p-message>
            }
          </ng-container>

          <gl-data-table [items]="r.lines" [columns]="lineColumns()" [lazy]="false" [rowKey]="'id'">
            <ng-template glCell="item" let-line>
              <div class="inventory-identity">
                <span class="inventory-identity__primary">{{ line.itemCode }}</span>
                <span class="inventory-identity__secondary">{{ line.itemName }}</span>
              </div>
            </ng-template>
            <ng-template glCell="lineActions" let-line>
              <his-inventory-row-actions
                [items]="lineActions(line)"
                [label]="'requisitions.lineActions' | translate: { item: line.itemCode }"
              />
            </ng-template>
          </gl-data-table>
        </his-inventory-detail-page>
      } @else if (loadError(); as error) {
        <div class="inventory-empty">
          <p class="inventory-empty__title">{{ error }}</p>
          <a routerLink="/requisitions">{{ 'requisitions.backToList' | translate }}</a>
        </div>
      } @else {
        <div class="inventory-skeleton" aria-busy="true">
          <p-skeleton height="2rem" width="18rem" />
          <p-skeleton height="4rem" />
          <p-skeleton height="20rem" />
        </div>
      }
    
      <!-- Approving is one click because it is the expected outcome. Returning and rejecting are
           not: the requester's only account of what happened is the note, and the banner that
           displays it could never populate while every decision sent null. -->
      <his-inventory-form-dialog
        [visible]="decisionTarget() !== null"
        (visibleChange)="!$event && decisionTarget.set(null)"
        [header]="(decisionTarget() === 'Reject' ? 'requisitions.reject' : 'requisitions.return') | translate"
        [saving]="acting()"
        [submitDisabled]="decisionForm.invalid"
        [submitLabel]="(decisionTarget() === 'Reject' ? 'requisitions.reject' : 'requisitions.return') | translate"
        (submitted)="submitDecision()"
      >
        <div [formGroup]="decisionForm" class="inventory-control-grid">
          <label class="inventory-field" for="decision-note">
            {{ 'requisitions.decisionNote' | translate }} <span aria-hidden="true">*</span>
            <input id="decision-note" pInputText formControlName="note" [placeholder]="'common.notesPlaceholder' | translate" />
          </label>
        </div>

        <p class="inventory-section-hint">{{ 'requisitions.decisionNoteHint' | translate }}</p>
      </his-inventory-form-dialog>

      <!-- Partial approval: an approver who wants eight of the ten asked for had to reject the
           whole requisition and ask for a new one. -->
      <his-inventory-form-dialog
        [visible]="reduceTarget() !== null"
        (visibleChange)="!$event && reduceTarget.set(null)"
        [header]="'requisitions.reduceLine' | translate"
        [saving]="acting()"
        [submitDisabled]="reduceForm.invalid"
        [submitLabel]="'requisitions.reduceLine' | translate"
        (submitted)="submitReduce()"
      >
        <p class="inventory-section-hint">
          {{ reduceTarget()?.itemCode }} &mdash;
          {{ 'requisitions.currentQuantity' | translate }}: {{ reduceTarget()?.quantity }}
        </p>

        <div [formGroup]="reduceForm" class="inventory-control-grid">
          <label class="inventory-field" for="reduce-quantity">
            {{ 'requisitions.newQuantity' | translate }} <span aria-hidden="true">*</span>
            <input id="reduce-quantity" pInputText type="number" min="0.0001" step="0.0001" formControlName="newQuantity" />
          </label>
        </div>

        <p class="inventory-section-hint">{{ 'requisitions.reduceLineHint' | translate }}</p>
      </his-inventory-form-dialog>

      <his-inventory-form-dialog
        [(visible)]="editing"
        [header]="'requisitions.editDraft' | translate"
        [saving]="acting()"
        [submitDisabled]="editForm.invalid"
        [submitLabel]="'common.save' | translate"
        (submitted)="submitEdit()"
      >
        <div [formGroup]="editForm" class="inventory-control-grid">
          <label class="inventory-field" for="edit-warehouse">
            {{ 'requisitions.departmentWarehouse' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="edit-warehouse"
              formControlName="departmentWarehouseId"
              [options]="warehouseOptions()"
              optionLabel="label"
              optionValue="value"
              [filter]="true"
              filterBy="label"
            />
          </label>
          <label class="inventory-field" for="edit-priority">
            {{ 'requisitions.priority' | translate }} <span aria-hidden="true">*</span>
            <p-select
              inputId="edit-priority"
              formControlName="priority"
              [placeholder]="'common.choosePlaceholder' | translate"
              [options]="priorityOptions()"
              optionLabel="label"
              optionValue="value"
            />
          </label>
          <label class="inventory-field" for="edit-purpose">
            {{ 'requisitions.businessPurpose' | translate }}
            <input id="edit-purpose" pInputText formControlName="businessPurpose" />
          </label>
        </div>
      </his-inventory-form-dialog>
    </his-inventory-page>
  `,
  styleUrl: './requisitions.page.scss',
})
export class RequisitionDetailPage {
  private readonly requisitionService = inject(RequisitionService);
  private readonly route = inject(ActivatedRoute);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly warehouseService = inject(WarehouseService);
  private readonly datePipe = inject(DatePipe);
  protected readonly permissionService = inject(PermissionService);

  protected readonly requisition = signal<PurchaseRequisition | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly acting = signal(false);

  private id = '';

  constructor() {
    this.id = this.route.snapshot.paramMap.get('id') ?? '';
    if (this.id) {
      this.load();
    }
  }

  /**
   * An approver looking at a submitted requisition had Approve, Reject and Return offered as three
   * buttons of near-equal weight. Approving is the expected outcome and the one the queue is sized
   * for; rejecting and returning are the exceptions, so they move behind the overflow -- with
   * Reject last, since it ends the request.
   */
  protected readonly actions = computed<RecordActions>(() => {
    const r = this.requisition();

    if (!r) {
      return { primary: null, overflow: [] };
    }

    const busy = this.acting();

    if (r.status === 'Draft') {
      return {
        primary: this.permissionService.hasPermission('inventory:requisitions:submit')
          ? { labelKey: 'requisitions.submit', busy, run: () => this.submit() }
          : null,
        overflow: this.permissionService.hasPermission('inventory:requisitions:write')
          ? [
              {
                label: this.translate.instant('requisitions.editDraft'),
                icon: 'pi pi-pencil',
                command: () => this.startEdit(),
              },
              {
                label: this.translate.instant('requisitions.cancel'),
                icon: 'pi pi-times',
                styleClass: 'inventory-menu-item--danger',
                command: () => this.cancel(),
              },
            ]
          : [],
      };
    }

    const awaitingDecision = r.status === 'Submitted' || r.status === 'PendingExternalApproval';

    if (awaitingDecision && this.permissionService.hasPermission('inventory:requisitions:approve')) {
      return {
        primary: { labelKey: 'requisitions.approve', busy, run: () => this.decide('Approve') },
        overflow: [
          {
            label: this.translate.instant('requisitions.return'),
            icon: 'pi pi-reply',
            command: () => this.startDecision('Return'),
          },
          {
            label: this.translate.instant('requisitions.reject'),
            icon: 'pi pi-ban',
            styleClass: 'inventory-menu-item--danger',
            command: () => this.startDecision('Reject'),
          },
        ],
      };
    }

    return { primary: null, overflow: [] };
  });

  protected readonly lineColumns = computed<DataTableColumn<PurchaseRequisitionLine>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'item', header: this.translate.instant('common.item'), alwaysVisible: true },
      { key: 'quantity', header: this.translate.instant('requisitions.quantity'), cell: (row) => String(row.quantity) },
      { key: 'urgency', header: this.translate.instant('requisitions.urgency'), cell: (row) => this.translate.instant('requisitionUrgency.' + row.urgency) },
      {
        key: 'requiredBy',
        header: this.translate.instant('requisitions.requiredBy'),
        cell: (row) => (row.requiredByDate ? (this.datePipe.transform(row.requiredByDate, 'yyyy-MM-dd') ?? '') : '—'),
      },
      { key: 'justification', header: this.translate.instant('requisitions.justification'), cell: (row) => row.justification || '—' },
      { key: 'lineStatus', header: this.translate.instant('common.status'), cell: (row) => this.translate.instant('requisitionLineStatus.' + row.lineStatus) },
      { key: 'lineActions', header: '', exportable: false },
    ];
  });

  protected submit(): void {
    this.run(this.requisitionService.submit(this.id));
  }

  protected cancel(): void {
    this.run(this.requisitionService.cancel(this.id));
  }

  /** Approve needs no explanation; the two exceptional outcomes do, so they go through a dialog. */
  protected decide(decision: RequisitionDecision): void {
    this.run(this.requisitionService.decision(this.id, decision, null));
  }

  // ---- A decision the requester can read back ------------------------------------------------------

  protected readonly decisionTarget = signal<RequisitionDecision | null>(null);

  protected readonly decisionForm = this.formBuilder.nonNullable.group({
    note: ['', [Validators.required, Validators.maxLength(1024)]],
  });

  protected startDecision(decision: RequisitionDecision): void {
    this.decisionForm.reset({ note: '' });
    this.decisionTarget.set(decision);
  }

  protected submitDecision(): void {
    const decision = this.decisionTarget();

    if (!decision || this.decisionForm.invalid) {
      return;
    }

    this.run(
      this.requisitionService.decision(this.id, decision, this.decisionForm.getRawValue().note.trim()),
      () => this.decisionTarget.set(null),
    );
  }

  // ---- Partial approval ----------------------------------------------------------------------------
  //
  // Both endpoints existed and neither had a caller, so an approver holding a requisition for ten of
  // something he would only grant eight of had one move available: reject the lot and ask for a new
  // requisition. Reducing and cancelling a line are what make an approval partial.

  protected readonly reduceTarget = signal<PurchaseRequisitionLine | null>(null);

  protected readonly reduceForm = this.formBuilder.nonNullable.group({
    newQuantity: [null as number | null, [Validators.required, Validators.min(0.0001)]],
  });

  /**
   * Only an open line: reducing sets the line to `Reduced` and cancelling to `Cancelled`, and the
   * domain refuses a second change to either. Offering the action anyway would put a menu item there
   * whose only outcome is a 400.
   */
  protected lineActions(line: PurchaseRequisitionLine): MenuItem[] {
    const r = this.requisition();
    const changeable = r !== null && r.status !== 'Closed' && r.status !== 'Cancelled';

    if (!changeable || line.lineStatus !== 'Open' || !this.permissionService.hasPermission('inventory:requisitions:write')) {
      return [];
    }

    return [
      {
        label: this.translate.instant('requisitions.reduceLine'),
        icon: 'pi pi-arrow-down',
        command: () => this.startReduce(line),
      },
      {
        label: this.translate.instant('requisitions.cancelLine'),
        icon: 'pi pi-times',
        styleClass: 'inventory-menu-item--danger',
        command: () => this.cancelLine(line),
      },
    ];
  }

  protected startReduce(line: PurchaseRequisitionLine): void {
    this.reduceForm.reset({ newQuantity: null });
    this.reduceTarget.set(line);
  }

  protected submitReduce(): void {
    const line = this.reduceTarget();

    if (!line || this.reduceForm.invalid) {
      return;
    }

    const newQuantity = Number(this.reduceForm.getRawValue().newQuantity);

    // The domain rejects a reduction that is not a reduction; saying so here beats a round trip.
    if (newQuantity >= line.quantity) {
      this.toastService.error(this.translate.instant('requisitions.reduceLineHint'));
      return;
    }

    this.run(this.requisitionService.reduceLine(this.id, line.id, newQuantity), () => this.reduceTarget.set(null));
  }

  protected async cancelLine(line: PurchaseRequisitionLine): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('requisitions.cancelLineConfirmTitle'),
      message: this.translate.instant('requisitions.cancelLineConfirmMessage', { item: line.itemCode }),
      confirmLabel: this.translate.instant('requisitions.cancelLine'),
      variant: 'danger',
    });

    if (confirmed) {
      this.run(this.requisitionService.cancelLine(this.id, line.id));
    }
  }

  // ---- Editing the draft header ---------------------------------------------------------------------
  //
  // A draft was immutable once created: a requisition raised against the wrong ward, or at the wrong
  // priority, had to be cancelled and retyped line by line.

  protected readonly editing = signal(false);
  protected readonly warehouses = signal<Warehouse[]>([]);

  protected readonly editForm = this.formBuilder.nonNullable.group({
    departmentWarehouseId: ['', Validators.required],
    priority: ['Routine' as PurchaseRequisition['priority'], Validators.required],
    businessPurpose: [''],
  });

  protected readonly warehouseOptions = computed(() =>
    this.warehouses().map((w) => ({ value: w.id, label: w.name })),
  );

  protected readonly priorityOptions = computed(() =>
    REQUISITION_PRIORITIES.map((value) => ({
      value,
      label: this.translate.instant(`requisitionPriority.${value}`),
    })),
  );

  protected startEdit(): void {
    const r = this.requisition();

    if (!r) {
      return;
    }

    this.editForm.reset({
      departmentWarehouseId: r.departmentWarehouseId,
      priority: r.priority,
      businessPurpose: r.businessPurpose ?? '',
    });

    if (!this.warehouses().length) {
      this.warehouseService.list().subscribe((warehouses) => this.warehouses.set([...warehouses]));
    }

    this.editing.set(true);
  }

  protected submitEdit(): void {
    if (this.editForm.invalid) {
      return;
    }

    const value = this.editForm.getRawValue();

    this.run(
      this.requisitionService.updateDraft(this.id, {
        departmentWarehouseId: value.departmentWarehouseId,
        businessPurpose: value.businessPurpose.trim() || null,
        priority: value.priority,
      }),
      () => this.editing.set(false),
    );
  }

  private run(call: Observable<void>, onSuccess?: () => void): void {
    this.acting.set(true);
    call.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('requisitions.actionSuccess'));
        this.acting.set(false);
        onSuccess?.();
        this.load();
      },
      error: (error: { error?: { detail?: string } }) => {
        this.toastService.error(error.error?.detail ?? this.translate.instant('requisitions.actionError'));
        this.acting.set(false);
      },
    });
  }

  private load(): void {
    this.requisitionService.getById(this.id).subscribe({
      next: (r) => {
        this.requisition.set(r);
        this.loadError.set(null);
      },
      error: () => {
        this.toastService.error(this.translate.instant('requisitions.loadError'));
        this.loadError.set(this.translate.instant('requisitions.loadError'));
      },
    });
  }
}
