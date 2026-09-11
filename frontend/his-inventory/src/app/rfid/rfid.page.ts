import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DatePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ConfirmDialogService, LocalizedNamePipe, PermissionService, SelectComponent, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import { forkJoin } from 'rxjs';
import { AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { InventoryFormDialogComponent } from '../shared/inventory-form-dialog.component';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Item, StockLot, StockSerial } from '../items/item.models';
import { ItemService } from '../items/item.service';
import { EpcResolution, RFID_TAG_STATUSES, RfidRead, RfidTag, RfidTagStatus } from './rfid.models';
import { RfidService } from './rfid.service';

@Component({
  selector: 'his-inventory-rfid-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    ReactiveFormsModule,
    InventoryPageComponent,
    InventoryFormDialogComponent,
    SelectComponent,
    DatePipe,
    AutoCompleteModule,
    ButtonModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    MessageModule,
    SelectModule,
    TableModule,
    TabsModule,
    TagModule,
    ToggleSwitchModule,
    TranslatePipe,
    LocalizedNamePipe,
  ],
  template: `
    <his-inventory-page [title]="'nav.rfid' | translate" [subtitle]="'rfid.subtitle' | translate">
      <p-tabs [value]="activeTab()" (valueChange)="onTabChange($event)">
        <p-tablist>
          <p-tab value="resolve">{{ 'rfid.resolveTab' | translate }}</p-tab>
          <p-tab value="tags">{{ 'rfid.tagsTab' | translate }}</p-tab>
          <p-tab value="reads">{{ 'rfid.readsTab' | translate }}</p-tab>
        </p-tablist>

        <p-tabpanels>
          <!-- Resolve ------------------------------------------------------------------------ -->
          <p-tabpanel value="resolve">
            <div class="rfid__resolve-box">
              <p-iconfield class="rfid__resolve-input">
                <p-inputicon styleClass="pi pi-wifi" />
                <input
                  #epcInput
                  pInputText
                  [placeholder]="'rfid.epcPlaceholder' | translate"
                  [ngModel]="epc()"
                  (ngModelChange)="epc.set($event)"
                  (keyup.enter)="submitResolve()"
                />
              </p-iconfield>
              <p-button [label]="'rfid.resolve' | translate" [loading]="resolving()" (onClick)="submitResolve()" />
            </div>

            <p class="rfid__hint">{{ 'rfid.resolveHint' | translate }}</p>

            @if (resolution(); as result) {
              <div class="rfid__result">
                @for (warning of result.warnings; track warning) {
                  <p-message severity="warn" [closable]="false">{{ warning }}</p-message>
                }

                <div class="rfid__result-card">
                  <dl class="rfid__facts">
                    <div>
                      <dt>{{ 'rfid.epc' | translate }}</dt>
                      <dd class="rfid__epc">{{ result.epc }}</dd>
                    </div>
                    <div>
                      <dt>{{ 'rfid.scheme' | translate }}</dt>
                      <dd>{{ 'rfid.schemeValue.' + result.scheme | translate }}</dd>
                    </div>
                    <div>
                      <dt>{{ 'barcodes.gtin' | translate }}</dt>
                      <dd>{{ result.gtin ?? '—' }}</dd>
                    </div>
                    <div>
                      <dt>{{ 'rfid.sscc' | translate }}</dt>
                      <dd>{{ result.sscc ?? '—' }}</dd>
                    </div>
                    <div>
                      <dt>{{ 'barcodes.serial' | translate }}</dt>
                      <dd>{{ result.serial ?? '—' }}</dd>
                    </div>
                    <div>
                      <dt>{{ 'common.item' | translate }}</dt>
                      <dd>
                        @if (result.itemId) {
                          {{ result.itemCode }} — {{ result.itemName }}
                        } @else {
                          —
                        }
                      </dd>
                    </div>
                  </dl>
                </div>

                @if (!result.registered && permissionService.hasPermission('inventory:rfid:write')) {
                  <div>
                    <p-button
                      [label]="'rfid.registerThisTag' | translate"
                      icon="pi pi-plus"
                      (onClick)="openRegisterFor(result)"
                    />
                  </div>
                }
              </div>
            }
          </p-tabpanel>

          <!-- Tags --------------------------------------------------------------------------- -->
          <p-tabpanel value="tags">
            <div class="rfid__filters">
              <input
                pInputText
                [placeholder]="'rfid.searchPlaceholder' | translate"
                [ngModel]="tagSearch()"
                (ngModelChange)="tagSearch.set($event)"
                (keyup.enter)="loadTags()"
              />

              <p-select
                [ngModel]="statusFilter()"
                (ngModelChange)="onStatusFilterChange($event)"
                [options]="statusOptions()"
                optionLabel="label"
                optionValue="value"
                [showClear]="true"
                [placeholder]="'common.status' | translate"
              />

              <p-button [label]="'common.search' | translate" [text]="true" (onClick)="loadTags()" />

              @if (permissionService.hasPermission('inventory:rfid:write')) {
                <p-button [label]="'rfid.registerTag' | translate" (onClick)="openRegister()" />
              }
            </div>

            <div class="rfid__card">
              <p-table [value]="tags()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'rfid.epc' | translate }}</th>
                    <th>{{ 'common.item' | translate }}</th>
                    <th>{{ 'rfid.boundTo' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'rfid.lastSeen' | translate }}</th>
                    <th></th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>
                      <strong class="rfid__epc">{{ row.epc }}</strong>
                      <small class="rfid__cell-note">{{ 'rfid.schemeValue.' + row.scheme | translate }}</small>
                    </td>
                    <td>
                      @if (row.itemId) {
                        {{ row.itemCode }} — {{ row.itemName | localizedName: row.itemArabicName }}
                      } @else {
                        —
                      }
                    </td>
                    <td>
                      @if (row.serialNumber) {
                        {{ 'rfid.boundToSerial' | translate: { serial: row.serialNumber } }}
                      } @else if (row.lotNumber) {
                        {{ 'rfid.boundToLot' | translate: { lot: row.lotNumber } }}
                      } @else if (row.itemId) {
                        {{ 'rfid.boundToItem' | translate }}
                      } @else {
                        —
                      }
                    </td>
                    <td>
                      <p-tag
                        [severity]="statusSeverity(row.status)"
                        [value]="'rfid.statusValue.' + row.status | translate"
                      />
                    </td>
                    <td>
                      @if (row.lastSeenAt) {
                        {{ row.lastSeenAt | date: 'short' }}
                        @if (row.lastSeenWarehouseName) {
                          <small class="rfid__cell-note">{{ row.lastSeenWarehouseName }}</small>
                        }
                      } @else {
                        {{ 'rfid.neverSeen' | translate }}
                      }
                    </td>
                    <td class="rfid__row-actions">
                      @if (row.status !== 'Retired' && permissionService.hasPermission('inventory:rfid:write')) {
                        <p-button
                          severity="secondary"
                          [text]="true"
                          icon="pi pi-link"
                          [label]="'rfid.bind' | translate"
                          (onClick)="openBind(row)"
                        />
                        <p-button
                          severity="danger"
                          [text]="true"
                          [label]="'rfid.retire' | translate"
                          (onClick)="retire(row)"
                        />
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="6">
                      <div class="inventory-empty">
                        <i class="pi pi-wifi"></i>
                        <p>{{ 'rfid.noTags' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </div>
          </p-tabpanel>

          <!-- Reads -------------------------------------------------------------------------- -->
          <p-tabpanel value="reads">
            <div class="rfid__filters">
              <input
                pInputText
                [placeholder]="'rfid.readerPlaceholder' | translate"
                [ngModel]="readerFilter()"
                (ngModelChange)="readerFilter.set($event)"
                (keyup.enter)="loadReads()"
              />

              <label class="inventory-field" for="rfid-unknown-only">
                {{ 'rfid.unknownOnly' | translate }}
                <p-toggleswitch
                  inputId="rfid-unknown-only"
                  [ngModel]="unknownOnly()"
                  (ngModelChange)="onUnknownOnlyChange($event)"
                />
              </label>

              <p-button [label]="'common.search' | translate" [text]="true" (onClick)="loadReads()" />
            </div>

            <p class="rfid__hint">{{ 'rfid.readsHint' | translate }}</p>

            <div class="rfid__card">
              <p-table [value]="reads()" [loading]="loading()" dataKey="id" styleClass="inventory-table">
                <ng-template #header>
                  <tr>
                    <th>{{ 'rfid.readAt' | translate }}</th>
                    <th>{{ 'rfid.epc' | translate }}</th>
                    <th>{{ 'rfid.reader' | translate }}</th>
                    <th>{{ 'common.warehouse' | translate }}</th>
                    <th>{{ 'common.item' | translate }}</th>
                  </tr>
                </ng-template>
                <ng-template #body let-row>
                  <tr>
                    <td>{{ row.readAt | date: 'short' }}</td>
                    <td class="rfid__epc">
                      {{ row.epc }}
                      @if (row.isUnknownTag) {
                        <p-tag severity="warn" [value]="'rfid.unknownTag' | translate" />
                      }
                    </td>
                    <td>{{ row.readerCode }}</td>
                    <td>{{ row.warehouseName ?? '—' }}</td>
                    <td>
                      @if (row.itemId) {
                        {{ row.itemCode }} — {{ row.itemName }}
                      } @else {
                        —
                      }
                    </td>
                  </tr>
                </ng-template>
                <ng-template #emptymessage>
                  <tr>
                    <td colspan="5">
                      <div class="inventory-empty">
                        <i class="pi pi-wifi"></i>
                        <p>{{ 'rfid.noReads' | translate }}</p>
                      </div>
                    </td>
                  </tr>
                </ng-template>
              </p-table>
            </div>
          </p-tabpanel>
        </p-tabpanels>
      </p-tabs>
    </his-inventory-page>

    <p-dialog
      [visible]="registerOpen()"
      (visibleChange)="registerOpen.set($event)"
      [modal]="true"
      [style]="{ width: '32rem' }"
      [header]="'rfid.registerTag' | translate"
    >
      <form [formGroup]="registerForm" class="rfid__form">
        <label class="inventory-field">
          {{ 'rfid.epc' | translate }} <span aria-hidden="true">*</span>
          <input pInputText formControlName="epc" [placeholder]="'rfid.epcPlaceholder' | translate" />
        </label>

        <label class="inventory-field" for="rfid-register-item">
          {{ 'common.item' | translate }}
          <p-select
            inputId="rfid-register-item"
            formControlName="itemId"
            [options]="itemOptions()"
            optionLabel="label"
            optionValue="value"
            [filter]="true"
            filterBy="label"
            [showClear]="true"
            [placeholder]="'rfid.itemFromGtin' | translate"
          />
        </label>

        <p class="rfid__hint">{{ 'rfid.registerHint' | translate }}</p>

        <div class="inventory-dialog-actions">
          <p-button severity="secondary" [text]="true" [label]="'common.cancel' | translate" (onClick)="registerOpen.set(false)" />
          <p-button
            [label]="'common.save' | translate"
            [loading]="saving()"
            [disabled]="registerForm.invalid"
            (onClick)="register()"
          />
        </div>
      </form>
    </p-dialog>

    <!-- Binding is three optional levels on purpose: a tag on a pallet of gauze binds to the item, one
         on a carton to the lot, one on an implant to the serial. Lot and serial are auto-complete over
         the item's real lots and serials, and only a selection is accepted -- what is stored is an
         identifier, never the text somebody typed. -->
    <his-inventory-form-dialog
      [(visible)]="bindOpen"
      [header]="'rfid.bindTag' | translate"
      [saving]="saving()"
      [submitDisabled]="bindForm.invalid"
      [error]="bindError()"
      [submitLabel]="'rfid.bind' | translate"
      (submitted)="bind()"
      (cancelled)="bindOpen.set(false)"
    >
      <form [formGroup]="bindForm" class="rfid__form">
        @if (bindingTag(); as tag) {
          <p class="rfid__hint">
            <span class="rfid__epc">{{ tag.epc }}</span>
            @if (tag.decodedGtin) {
              · {{ 'barcodes.gtin' | translate }} {{ tag.decodedGtin }}
            }
          </p>
        }

        <gl-select
          formControlName="itemId"
          [label]="'common.item' | translate"
          [options]="itemOptions()"
          optionLabel="label"
          optionValue="value"
          [filter]="true"
          filterBy="label"
          [showClear]="true"
          [placeholder]="'rfid.itemFromGtin' | translate"
          [required]="true"
        />

        <label class="inventory-field" for="rfid-bind-lot">
          {{ 'recalls.lotNumber' | translate }}
          <p-autocomplete
            inputId="rfid-bind-lot"
            formControlName="lot"
            [suggestions]="lotSuggestions()"
            optionLabel="lotNumber"
            [dropdown]="true"
            [forceSelection]="true"
            [showClear]="true"
            fluid
            [disabled]="!bindForm.controls.itemId.value"
            [placeholder]="'rfid.lotPlaceholder' | translate"
            (completeMethod)="searchLots($event.query)"
          >
            <ng-template #item let-lot>
              {{ lot.lotNumber }}
              <small class="rfid__cell-note">
                @if (lot.expiryDate) {
                  {{ 'barcodes.expiry' | translate }} {{ lot.expiryDate }} ·
                }
                {{ lot.quantityOnHand }} {{ 'rfid.onHand' | translate }}
              </small>
            </ng-template>
          </p-autocomplete>
        </label>

        <label class="inventory-field" for="rfid-bind-serial">
          {{ 'barcodes.serial' | translate }}
          <p-autocomplete
            inputId="rfid-bind-serial"
            formControlName="serial"
            [suggestions]="serialSuggestions()"
            optionLabel="serialNumber"
            [dropdown]="true"
            [forceSelection]="true"
            [showClear]="true"
            fluid
            [disabled]="!bindForm.controls.itemId.value"
            [placeholder]="'rfid.serialPlaceholder' | translate"
            (completeMethod)="searchSerials($event.query)"
            (onSelect)="onSerialSelected($event.value)"
          />
        </label>

        <p class="rfid__hint">{{ 'rfid.bindHint' | translate }}</p>
      </form>
    </his-inventory-form-dialog>
  `,
  styleUrl: './rfid.page.scss',
})
export class RfidPage {
  private readonly rfidService = inject(RfidService);
  private readonly itemService = inject(ItemService);
  private readonly toastService = inject(ToastService);
  private readonly confirmDialogService = inject(ConfirmDialogService);
  private readonly translate = inject(TranslateService);
  private readonly formBuilder = inject(FormBuilder);
  protected readonly permissionService = inject(PermissionService);

  private readonly epcInput = viewChild<ElementRef<HTMLInputElement>>('epcInput');

  protected readonly tags = signal<RfidTag[]>([]);
  protected readonly reads = signal<RfidRead[]>([]);
  protected readonly items = signal<Item[]>([]);
  protected readonly resolution = signal<EpcResolution | null>(null);

  protected readonly activeTab = signal<string>('resolve');
  protected readonly epc = signal('');
  protected readonly tagSearch = signal('');
  protected readonly readerFilter = signal('');
  protected readonly statusFilter = signal<RfidTagStatus | null>(null);
  protected readonly unknownOnly = signal(false);
  protected readonly loading = signal(false);
  protected readonly resolving = signal(false);
  protected readonly saving = signal(false);
  protected readonly registerOpen = signal(false);

  protected readonly registerForm = this.formBuilder.nonNullable.group({
    epc: ['', [Validators.required, Validators.maxLength(128)]],
    itemId: [null as string | null],
  });

  // ---- Bind dialog --------------------------------------------------------------------------
  //
  // Lot and serial are held as the selected records, not as ids, because that is what the
  // auto-complete needs to display the chosen value; the ids are read off them on submit.
  protected readonly bindOpen = signal(false);
  protected readonly bindingTag = signal<RfidTag | null>(null);
  protected readonly bindError = signal<string | null>(null);
  protected readonly lotSuggestions = signal<StockLot[]>([]);
  protected readonly serialSuggestions = signal<StockSerial[]>([]);

  private itemLots: StockLot[] = [];
  private itemSerials: StockSerial[] = [];

  protected readonly bindForm = this.formBuilder.nonNullable.group({
    itemId: [null as string | null, Validators.required],
    lot: [null as StockLot | null],
    serial: [null as StockSerial | null],
  });

  protected readonly statusOptions = computed(() =>
    RFID_TAG_STATUSES.map((value) => ({ value, label: this.translate.instant(`rfid.statusValue.${value}`) })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));

    // Changing the item invalidates any lot or serial already picked -- they belong to the old one.
    this.bindForm.controls.itemId.valueChanges.pipe(takeUntilDestroyed()).subscribe((itemId) => {
      this.bindForm.patchValue({ lot: null, serial: null }, { emitEvent: false });
      this.loadBindTargets(itemId);
    });
  }

  protected onTabChange(value: string | number | undefined): void {
    const tab = String(value ?? 'resolve');
    this.activeTab.set(tab);

    if (tab === 'tags') {
      this.loadTags();
    } else if (tab === 'reads') {
      this.loadReads();
    }
  }

  protected statusSeverity(status: RfidTagStatus): 'success' | 'warn' | 'secondary' {
    if (status === 'Active') {
      return 'success';
    }

    return status === 'Lost' ? 'warn' : 'secondary';
  }

  protected submitResolve(): void {
    const epc = this.epc().trim();

    if (!epc) {
      return;
    }

    this.resolving.set(true);

    this.rfidService.resolve(epc).subscribe({
      next: (result) => {
        this.resolution.set(result);
        this.resolving.set(false);

        // Clear and refocus: a handheld reader types and presses enter, so the next read goes
        // straight in without anyone touching the keyboard.
        this.epc.set('');
        this.epcInput()?.nativeElement.focus();
      },
      error: () => this.resolving.set(false),
    });
  }

  protected onStatusFilterChange(status: RfidTagStatus | null): void {
    this.statusFilter.set(status);
    this.loadTags();
  }

  protected onUnknownOnlyChange(value: boolean): void {
    this.unknownOnly.set(value);
    this.loadReads();
  }

  protected loadTags(): void {
    this.loading.set(true);

    this.rfidService
      .listTags({ search: this.tagSearch(), status: this.statusFilter() })
      .subscribe({
        next: (tags) => {
          this.tags.set(tags);
          this.loading.set(false);
        },
        error: () => this.loading.set(false),
      });
  }

  protected loadReads(): void {
    this.loading.set(true);

    this.rfidService
      .listReads({ readerCode: this.readerFilter(), unknownTagsOnly: this.unknownOnly() })
      .subscribe({
        next: (reads) => {
          this.reads.set(reads);
          this.loading.set(false);
        },
        error: () => this.loading.set(false),
      });
  }

  protected openRegister(): void {
    this.registerForm.reset({ epc: '', itemId: null });
    this.registerOpen.set(true);
  }

  /** Registering straight off a resolve, with the EPC already in hand. */
  protected openRegisterFor(resolution: EpcResolution): void {
    this.registerForm.reset({ epc: resolution.epc, itemId: resolution.itemId });
    this.registerOpen.set(true);
  }

  protected register(): void {
    if (this.registerForm.invalid) {
      return;
    }

    const value = this.registerForm.getRawValue();
    this.saving.set(true);

    this.rfidService
      .registerTag(
        { epc: value.epc, itemId: value.itemId, stockLotId: null, stockSerialId: null },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.registerOpen.set(false);
          this.toastService.success(this.translate.instant('rfid.registered'));
          this.activeTab.set('tags');
          this.loadTags();
        },
        error: () => this.saving.set(false),
      });
  }

  // ---- Bind -----------------------------------------------------------------------------------

  protected openBind(tag: RfidTag): void {
    this.bindingTag.set(tag);
    this.bindError.set(null);
    this.itemLots = [];
    this.itemSerials = [];
    this.lotSuggestions.set([]);
    this.serialSuggestions.set([]);

    // Setting the item through the form fires the valueChanges load; the existing lot/serial are then
    // restored once the lists are in, so the dialog opens showing what the tag is bound to today.
    this.bindForm.reset({ itemId: tag.itemId, lot: null, serial: null });
    this.bindOpen.set(true);
  }

  private loadBindTargets(itemId: string | null): void {
    if (!itemId) {
      this.itemLots = [];
      this.itemSerials = [];
      return;
    }

    // Exhausted lots included: a tag on a carton whose last unit was issued is still on that lot.
    forkJoin({
      lots: this.itemService.listStockLots(itemId, true),
      serials: this.itemService.listStockSerials(itemId),
    }).subscribe(({ lots, serials }) => {
      this.itemLots = lots;
      this.itemSerials = serials;

      const tag = this.bindingTag();

      if (tag && tag.itemId === itemId) {
        this.bindForm.patchValue(
          {
            lot: lots.find((l) => l.id === tag.stockLotId) ?? null,
            serial: serials.find((s) => s.id === tag.stockSerialId) ?? null,
          },
          { emitEvent: false },
        );
      }
    });
  }

  protected searchLots(query: string): void {
    const q = query.trim().toLowerCase();
    this.lotSuggestions.set(q ? this.itemLots.filter((l) => l.lotNumber.toLowerCase().includes(q)) : [...this.itemLots]);
  }

  protected searchSerials(query: string): void {
    const q = query.trim().toLowerCase();
    const lot = this.bindForm.controls.lot.value;

    // A chosen lot narrows the serials to the ones in it; nothing chosen shows them all.
    const pool = lot ? this.itemSerials.filter((s) => s.stockLotId === lot.id) : this.itemSerials;

    this.serialSuggestions.set(q ? pool.filter((s) => s.serialNumber.toLowerCase().includes(q)) : [...pool]);
  }

  /** A serial knows its own lot; picking the serial fills the lot rather than asking twice. */
  protected onSerialSelected(serial: StockSerial | null): void {
    if (!serial?.stockLotId || this.bindForm.controls.lot.value) {
      return;
    }

    const lot = this.itemLots.find((l) => l.id === serial.stockLotId) ?? null;
    this.bindForm.patchValue({ lot }, { emitEvent: false });
  }

  protected bind(): void {
    const tag = this.bindingTag();

    if (!tag || this.bindForm.invalid) {
      return;
    }

    const value = this.bindForm.getRawValue();
    this.saving.set(true);
    this.bindError.set(null);

    this.rfidService
      .bindTag({
        id: tag.id,
        itemId: value.itemId,
        stockLotId: value.lot?.id ?? null,
        stockSerialId: value.serial?.id ?? null,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.bindOpen.set(false);
          this.toastService.success(this.translate.instant('rfid.bound'));
          this.loadTags();
        },
        error: (err: { error?: { detail?: string } }) => {
          this.saving.set(false);
          this.bindError.set(err?.error?.detail ?? this.translate.instant('rfid.bindFailed'));
        },
      });
  }

  protected async retire(tag: RfidTag): Promise<void> {
    const confirmed = await this.confirmDialogService.confirm({
      title: this.translate.instant('rfid.retire'),
      message: this.translate.instant('rfid.retireConfirm', { epc: tag.epc }),
      confirmLabel: this.translate.instant('rfid.retire'),
    });

    if (!confirmed) {
      return;
    }

    this.rfidService.retireTag(tag.id, crypto.randomUUID()).subscribe(() => {
      this.toastService.success(this.translate.instant('rfid.retired'));
      this.loadTags();
    });
  }
}
