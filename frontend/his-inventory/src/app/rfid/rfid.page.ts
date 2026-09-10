import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ConfirmDialogService, LocalizedNamePipe, PermissionService, ToastService } from '@greenland/his-shared';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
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
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Item } from '../items/item.models';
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
    DatePipe,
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
                    <td>{{ row.serialNumber ?? row.lotNumber ?? (row.itemId ? ('rfid.boundToItem' | translate) : '—') }}</td>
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

  protected readonly statusOptions = computed(() =>
    RFID_TAG_STATUSES.map((value) => ({ value, label: this.translate.instant(`rfid.statusValue.${value}`) })),
  );

  protected readonly itemOptions = computed(() =>
    this.items().map((item) => ({ value: item.id, label: `${item.code} — ${item.name}` })),
  );

  constructor() {
    this.itemService.list(null, null).subscribe((page) => this.items.set([...page.items]));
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
