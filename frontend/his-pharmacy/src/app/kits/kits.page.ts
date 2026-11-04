import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppShellLayoutComponent,
  DataTableCellDirective,
  DataTableComponent,
  PermissionService,
  ToastService,
  type DataTableColumn,
  type DataTableRowAction,
} from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TagModule } from 'primeng/tag';
import { PharmacyStaffMember } from '../queue/queue.models';
import { QueueService } from '../queue/queue.service';
import { PharmacyNavComponent } from '../shared/pharmacy-nav.component';
import { writeErrorMessage } from '../shared/write-conflict';
import { KitComponent as KitComponentModel, MedicationKit } from './kits.models';
import { MedicationKitService } from './kits.service';

/**
 * The kit board (spec §38, §14; HIS-079): every emergency cart and procedure kit, its seal, where it
 * stands, and what is about to expire inside it.
 *
 * Opening a kit and counting it back in are the two moments that matter, so both are on this page.
 * The reconcile dialog asks for used and returned per lot because that is what the ledger needs: what
 * the patient got stays issued, what came back goes back on the shelf, and a kit holding controlled
 * stock cannot be counted by one person.
 */
@Component({
  selector: 'his-pharmacy-kits-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonModule,
    DataTableCellDirective,
    DataTableComponent,
    DialogModule,
    FormsModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    PharmacyNavComponent,
    SelectModule,
    TagModule,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-pharmacy-nav />
      </div>

      <div class="kits">
        <header class="kits__header">
          <div>
            <h1>{{ 'kits.title' | translate }}</h1>
            <p class="kits__subtitle">{{ 'kits.subtitle' | translate }}</p>
          </div>
          <p-button icon="pi pi-refresh" [text]="true" [label]="'queue.refresh' | translate" (onClick)="load()" />
        </header>

        @if (error(); as message) {
          <p-message severity="error" [closable]="false">{{ message }}</p-message>
        }

        <gl-data-table
          [items]="kits()"
          [columns]="columns()"
          [loading]="loading()"
          [lazy]="false"
          [rowKey]="'id'"
          [rowActions]="rowActions()"
        >
          <ng-template glCell="kit" let-kit>
            {{ kit.templateNameEn }}
            <div class="kits__meta">{{ kit.code }} · {{ 'kits.kinds.' + kit.kind | translate }}</div>
          </ng-template>
          <ng-template glCell="where" let-kit>
            {{ kit.wardNameEn ?? kit.pharmacyLocationName }}
            @if (kit.locationNote) {
              <div class="kits__meta">{{ kit.locationNote }}</div>
            }
          </ng-template>
          <ng-template glCell="status" let-kit>
            <p-tag [severity]="statusSeverity(kit.status)" [value]="'kits.statuses.' + kit.status | translate" />
            @if (kit.requiresWitness) {
              <p-tag severity="danger" [value]="'kits.witnessRequired' | translate" />
            }
            @if (kit.status === 'InUse' && kit.patientName) {
              <div class="kits__meta">{{ kit.patientName }}</div>
            }
            @if (kit.procedureReference) {
              <div class="kits__meta">{{ kit.procedureReference }}</div>
            }
          </ng-template>
          <ng-template glCell="seal" let-kit>
            {{ kit.sealNumber ?? '—' }}
            <div class="kits__meta">{{ 'kits.cycle' | translate: { count: kit.cycleCount } }}</div>
          </ng-template>
          <ng-template glCell="earliestExpiry" let-kit>
            {{ kit.earliestComponentExpiry ?? '—' }}
            @if (kit.isExpiringSoon) {
              <p-tag severity="warn" [value]="'kits.expiringSoon' | translate" />
            }
          </ng-template>
        </gl-data-table>
      </div>

      <p-dialog
        [visible]="!!breaking()"
        (visibleChange)="$event ? null : closeDialogs()"
        [modal]="true"
        [style]="{ width: '30rem' }"
        [header]="'kits.breakSeal' | translate"
      >
        @if (breaking(); as kit) {
          <div class="kits__dialog">
            <p class="kits__meta">{{ kit.templateNameEn }} · {{ kit.code }} · {{ 'kits.seal' | translate }} {{ kit.sealNumber }}</p>

            <label class="kits__field" for="kits-procedure">
              {{ 'kits.procedureReference' | translate }}
              <input pInputText id="kits-procedure" [ngModel]="procedureReference()" (ngModelChange)="procedureReference.set($event)" />
            </label>

            <label class="kits__field" for="kits-reason">
              {{ 'kits.useReason' | translate }}
              <input pInputText id="kits-reason" [ngModel]="useReason()" (ngModelChange)="useReason.set($event)" />
            </label>

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeDialogs()" />
          <p-button severity="danger" [label]="'kits.confirmBreakSeal' | translate" [disabled]="submitting()" (onClick)="breakSeal()" />
        </ng-template>
      </p-dialog>

      <p-dialog
        [visible]="!!reconciling()"
        (visibleChange)="$event ? null : closeDialogs()"
        [modal]="true"
        [style]="{ width: '46rem' }"
        [header]="'kits.reconcile' | translate"
      >
        @if (reconciling(); as kit) {
          <div class="kits__dialog">
            <p class="kits__meta">{{ kit.templateNameEn }} · {{ kit.code }}</p>

            <gl-data-table [items]="kit.components" [columns]="componentColumns()" [lazy]="false" [rowKey]="'id'">
              <ng-template glCell="lot" let-component>
                {{ component.lotNumber ?? '—' }}
                <div class="kits__meta">{{ component.expiryDate ?? '' }}</div>
              </ng-template>
              <ng-template glCell="used" let-component>
                <p-inputnumber
                  [ngModel]="usedFor(component)"
                  (ngModelChange)="setUsed(component, $event)"
                  [min]="0"
                  [max]="component.quantity"
                  [showButtons]="true"
                  inputStyleClass="kits__count"
                />
              </ng-template>
              <ng-template glCell="returned" let-component>
                <p-inputnumber
                  [ngModel]="returnedFor(component)"
                  (ngModelChange)="setReturned(component, $event)"
                  [min]="0"
                  [max]="component.quantity"
                  [showButtons]="true"
                  inputStyleClass="kits__count"
                />
              </ng-template>
            </gl-data-table>

            @if (kit.requiresWitness) {
              <label class="kits__field" for="kits-witness">
                {{ 'floorStock.witness' | translate }}
                <p-select
                  inputId="kits-witness"
                  [ngModel]="witnessUserId()"
                  (ngModelChange)="witnessUserId.set($event)"
                  [options]="staff()"
                  optionLabel="name"
                  optionValue="id"
                  [showClear]="true"
                  [placeholder]="'floorStock.witnessHint' | translate"
                  appendTo="body"
                />
              </label>
            }

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeDialogs()" />
          <p-button [label]="'kits.confirmReconcile' | translate" [disabled]="submitting()" (onClick)="reconcile()" />
        </ng-template>
      </p-dialog>

      <p-dialog
        [visible]="!!assembling()"
        (visibleChange)="$event ? null : closeDialogs()"
        [modal]="true"
        [style]="{ width: '28rem' }"
        [header]="'kits.refill' | translate"
      >
        @if (assembling(); as kit) {
          <div class="kits__dialog">
            <p class="kits__meta">{{ kit.templateNameEn }} · {{ kit.code }}</p>

            <label class="kits__field" for="kits-seal">
              {{ 'kits.newSeal' | translate }}
              <input pInputText id="kits-seal" [ngModel]="sealNumber()" (ngModelChange)="sealNumber.set($event)" />
            </label>

            @if (dialogError(); as message) {
              <p-message severity="error" [closable]="false">{{ message }}</p-message>
            }
          </div>
        }

        <ng-template #footer>
          <p-button [text]="true" [label]="'common.cancel' | translate" (onClick)="closeDialogs()" />
          <p-button [label]="'kits.confirmRefill' | translate" [disabled]="submitting() || !sealNumber()" (onClick)="assemble()" />
        </ng-template>
      </p-dialog>
    </gl-app-shell-layout>
  `,
  styleUrl: './kits.page.scss',
  providers: [DecimalPipe],
})
export class MedicationKitsPage {
  private readonly kitService = inject(MedicationKitService);
  private readonly queueService = inject(QueueService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly decimalPipe = inject(DecimalPipe);

  protected readonly kits = signal<MedicationKit[]>([]);
  protected readonly staff = signal<PharmacyStaffMember[]>([]);
  protected readonly breaking = signal<MedicationKit | null>(null);
  protected readonly reconciling = signal<MedicationKit | null>(null);
  protected readonly assembling = signal<MedicationKit | null>(null);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dialogError = signal<string | null>(null);

  protected readonly procedureReference = signal<string | null>(null);
  protected readonly useReason = signal<string | null>(null);
  protected readonly sealNumber = signal<string | null>(null);
  protected readonly witnessUserId = signal<string | null>(null);
  private readonly outcomes = signal<Record<string, { used: number; returned: number }>>({});

  protected readonly canUse = computed(() => this.permissionService.hasPermission('pharmacy:kits:use'));
  protected readonly canAssemble = computed(() => this.permissionService.hasPermission('pharmacy:kits:assemble'));

  protected readonly columns = computed<DataTableColumn<MedicationKit>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'kit', header: this.translate.instant('kits.kit'), alwaysVisible: true },
      { key: 'where', header: this.translate.instant('kits.where') },
      { key: 'status', header: this.translate.instant('common.status') },
      { key: 'seal', header: this.translate.instant('kits.seal') },
      { key: 'earliestExpiry', header: this.translate.instant('kits.earliestExpiry') },
      { key: 'contents', header: this.translate.instant('kits.contents'), cell: (row) => String(row.components.length) },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<MedicationKit>[]>(() => [
    {
      icon: 'pi pi-lock-open',
      label: this.translate.instant('kits.breakSeal'),
      severity: 'danger',
      visible: (kit) => kit.status === 'Sealed' && this.canUse(),
      onClick: (kit) => this.openBreakSeal(kit),
    },
    {
      icon: 'pi pi-list-check',
      label: this.translate.instant('kits.reconcile'),
      visible: (kit) => kit.status === 'InUse' && this.canUse(),
      onClick: (kit) => this.openReconcile(kit),
    },
    {
      icon: 'pi pi-refresh',
      label: this.translate.instant('kits.refill'),
      visible: (kit) => kit.status !== 'Sealed' && this.canAssemble(),
      onClick: (kit) => this.openAssemble(kit),
    },
  ]);

  protected readonly componentColumns = computed<DataTableColumn<KitComponentModel>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'medication', header: this.translate.instant('products.medication'), alwaysVisible: true, cell: (row) => row.medicationGenericName },
      { key: 'lot', header: this.translate.instant('review.lot'), exportable: false },
      { key: 'inKit', header: this.translate.instant('kits.inKit'), cell: (row) => this.decimalPipe.transform(row.quantity, '1.0-2') ?? '' },
      { key: 'used', header: this.translate.instant('kits.used'), exportable: false },
      { key: 'returned', header: this.translate.instant('kits.returned'), exportable: false },
    ];
  });

  constructor() {
    this.load();

    this.queueService.searchStaff(null).subscribe({
      next: (staff) => this.staff.set(staff),
      error: () => this.staff.set([]),
    });
  }

  protected statusSeverity(status: MedicationKit['status']): 'success' | 'warn' | 'secondary' {
    if (status === 'Sealed') {
      return 'success';
    }

    return status === 'InUse' ? 'warn' : 'secondary';
  }

  protected usedFor(component: KitComponentModel): number {
    return this.outcomes()[component.id]?.used ?? 0;
  }

  protected returnedFor(component: KitComponentModel): number {
    return this.outcomes()[component.id]?.returned ?? component.quantity;
  }

  protected setUsed(component: KitComponentModel, value: number): void {
    this.outcomes.update((all) => ({
      ...all,
      [component.id]: { used: value ?? 0, returned: this.returnedFor(component) },
    }));
  }

  protected setReturned(component: KitComponentModel, value: number): void {
    this.outcomes.update((all) => ({
      ...all,
      [component.id]: { used: this.usedFor(component), returned: value ?? 0 },
    }));
  }

  protected openBreakSeal(kit: MedicationKit): void {
    this.closeDialogs();
    this.breaking.set(kit);
  }

  protected openReconcile(kit: MedicationKit): void {
    this.closeDialogs();
    // Everything is assumed to have come back until somebody says otherwise: a count that starts at
    // "all used" would be the wrong default in every case but one.
    this.outcomes.set(
      Object.fromEntries(kit.components.map((component) => [component.id, { used: 0, returned: component.quantity }])),
    );
    this.reconciling.set(kit);
  }

  protected openAssemble(kit: MedicationKit): void {
    this.closeDialogs();
    this.assembling.set(kit);
  }

  protected closeDialogs(): void {
    this.breaking.set(null);
    this.reconciling.set(null);
    this.assembling.set(null);
    this.dialogError.set(null);
    this.procedureReference.set(null);
    this.useReason.set(null);
    this.sealNumber.set(null);
    this.witnessUserId.set(null);
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.kitService.kits().subscribe({
      next: (kits) => {
        this.kits.set(kits);
        this.loading.set(false);
      },
      error: (error: { message?: string }) => {
        this.error.set(error?.message || this.translate.instant('kits.loadError'));
        this.loading.set(false);
      },
    });
  }

  protected breakSeal(): void {
    const kit = this.breaking();

    if (!kit) {
      return;
    }

    this.submitting.set(true);

    this.kitService
      .breakSeal(kit.id, {
        patientId: kit.patientId,
        procedureReference: this.procedureReference(),
        reason: this.useReason(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('kits.sealBrokenToast'));
          this.submitting.set(false);
          this.closeDialogs();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.dialogError.set(writeErrorMessage(this.translate, error, this.translate.instant('kits.breakSealError')));
          this.submitting.set(false);
        },
      });
  }

  protected reconcile(): void {
    const kit = this.reconciling();

    if (!kit) {
      return;
    }

    this.submitting.set(true);

    this.kitService
      .reconcile(kit.id, {
        components: kit.components.map((component) => ({
          componentId: component.id,
          usedQuantity: this.usedFor(component),
          returnedQuantity: this.returnedFor(component),
        })),
        witnessUserId: this.witnessUserId(),
      })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('kits.reconciledToast'));
          this.submitting.set(false);
          this.closeDialogs();
          this.load();
        },
        error: (error: { message?: string }) => {
          // The server says what does not add up, or which witness is missing.
          this.dialogError.set(writeErrorMessage(this.translate, error, this.translate.instant('kits.reconcileError')));
          this.submitting.set(false);
        },
      });
  }

  protected assemble(): void {
    const kit = this.assembling();
    const seal = this.sealNumber();

    if (!kit || !seal) {
      return;
    }

    this.submitting.set(true);

    this.kitService
      .assemble({ kitTemplateId: kit.kitTemplateId, code: kit.code, sealNumber: seal, kitInstanceId: kit.id })
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('kits.refilledToast'));
          this.submitting.set(false);
          this.closeDialogs();
          this.load();
        },
        error: (error: { message?: string }) => {
          this.dialogError.set(writeErrorMessage(this.translate, error, this.translate.instant('kits.refillError')));
          this.submitting.set(false);
        },
      });
  }
}
