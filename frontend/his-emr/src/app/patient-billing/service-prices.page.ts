import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, ToastService } from '@greenland/his-shared';
import { SelectModule } from 'primeng/select';
import { Observable } from 'rxjs';
import { EmrNavComponent } from '../shared/emr-nav.component';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource } from '../clinical-reference/clinical-reference.service';
import { PatientBillingService } from './patient-billing.service';
import { BillableService, ORDERABLE_FOR, SERVICE_CATEGORIES, ServiceCategory, categoryKey, money } from './patient-billing.models';

/**
 * The hospital's service price list: what patients are charged for and at what price. A consultation
 * fee tied to a department is what every visit to that department is charged automatically when it
 * opens. Services are switched off rather than deleted, so charges already made keep their meaning.
 */
@Component({
  selector: 'his-emr-service-prices-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, PageHeaderComponent, EmrNavComponent, ClinicalLookupComponent, SelectModule, FormsModule, TranslatePipe],
  styleUrl: './service-prices.page.scss',
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-emr-nav />
      </div>

      <div class="sp">
        <gl-page-header icon="pi-tags" [title]="'emr.nav.servicePrices' | translate" [subtitle]="'emr.s.servicePricesSubtitle' | translate">
          @if (!formOpen()) {
            <div gl-page-header-actions>
              <gl-button (pressed)="openNew()">{{ 'emr.s.addService' | translate }}</gl-button>
            </div>
          }
        </gl-page-header>

        @if (formOpen()) {
          <section class="sp__form pf-card">
            <h2 class="sp__title">{{ (editing() ? 'emr.s.editService' : 'emr.s.addService') | translate }}</h2>
            <div class="sp__grid">
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.code' | translate }} <span class="sp__req">*</span></span>
                <input class="sp__input" dir="ltr" maxlength="40" [disabled]="!!editing()" [ngModel]="code()" (ngModelChange)="code.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.nameEnglish' | translate }} <span class="sp__req">*</span></span>
                <input class="sp__input" dir="ltr" maxlength="200" [ngModel]="nameEn()" (ngModelChange)="nameEn.set($event)" />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.nameArabic' | translate }}</span>
                <input class="sp__input" dir="rtl" maxlength="200" [ngModel]="nameAr()" (ngModelChange)="nameAr.set($event)" />
              </label>
              <label class="sp__field" for="sp-category">
                <span class="sp__label">{{ 'emr.s.serviceCategory' | translate }} <span class="sp__req">*</span></span>
                <p-select
                  inputId="sp-category"
                  [options]="categoryOptions()"
                  optionLabel="label"
                  optionValue="value"
                  [ngModel]="category()"
                  (ngModelChange)="setCategory($event)"
                  appendTo="body"
                  fluid
                />
              </label>
              <label class="sp__field">
                <span class="sp__label">{{ 'emr.s.priceIls' | translate }} <span class="sp__req">*</span></span>
                <input type="number" class="sp__input" dir="ltr" min="0" step="0.01" [ngModel]="price()" (ngModelChange)="price.set(+$event)" />
              </label>
              @if (orderableSource(); as source) {
                <his-emr-clinical-lookup
                  [source]="source"
                  [label]="'emr.s.chargedWhenOrdered' | translate"
                  [placeholder]="'emr.s.notAutomatic' | translate"
                  [item]="orderable()"
                  (itemChange)="orderable.set($event)"
                />
              }
              @if (category() === 'Consultation') {
                <his-emr-clinical-lookup
                  [source]="departmentSource"
                  [label]="'emr.s.chargedOnVisitsTo' | translate"
                  [placeholder]="'emr.s.noDepartment' | translate"
                  [item]="department()"
                  (itemChange)="department.set($event)"
                />
              }
            </div>
            @if (orderableSource()) {
              <p class="sp__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.orderFeeHint' | translate }}</p>
            }
            @if (category() === 'Consultation') {
              <p class="sp__hint"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ 'emr.s.consultationFeeHint' | translate }}</p>
            }
            <div class="sp__actions">
              <gl-button variant="secondary" (pressed)="formOpen.set(false)">{{ 'emr.s.cancel' | translate }}</gl-button>
              <gl-button [disabled]="!canSave() || saving()" (pressed)="save()">{{ 'emr.s.save' | translate }}</gl-button>
            </div>
          </section>
        }

        <section class="sp__list pf-card">
          <div class="sp__filters">
            <input
              class="sp__input sp__search"
              type="search"
              [attr.aria-label]="'emr.s.search' | translate"
              [placeholder]="'emr.s.searchServices' | translate"
              [ngModel]="search()"
              (ngModelChange)="search.set($event)"
            />
            <p-select
              class="sp__filter"
              [options]="categoryFilterOptions()"
              optionLabel="label"
              optionValue="value"
              [ngModel]="categoryFilter()"
              (ngModelChange)="categoryFilter.set($event)"
              [ariaLabel]="'emr.s.serviceCategory' | translate"
              appendTo="body"
            />
            <label class="sp__check">
              <input type="checkbox" [ngModel]="includeInactive()" (ngModelChange)="includeInactive.set($event); load()" />
              {{ 'emr.s.showInactive' | translate }}
            </label>
          </div>

          @if (loading()) {
            <p class="sp__empty">{{ 'emr.s.loading' | translate }}</p>
          } @else if (visible().length === 0) {
            <div class="sp__empty">
              <i class="pi pi-tags" aria-hidden="true"></i>
              <p>{{ 'emr.s.noServices' | translate }}</p>
            </div>
          } @else {
            <div class="sp__table-wrap">
              <table class="sp__table">
                <thead>
                  <tr>
                    <th scope="col">{{ 'emr.s.code' | translate }}</th>
                    <th scope="col">{{ 'emr.s.service' | translate }}</th>
                    <th scope="col">{{ 'emr.s.serviceCategory' | translate }}</th>
                    <th scope="col">{{ 'emr.s.chargedAutomaticallyFor' | translate }}</th>
                    <th scope="col" class="sp__num">{{ 'emr.s.price' | translate }}</th>
                    <th scope="col">{{ 'emr.s.status' | translate }}</th>
                    <th scope="col"><span class="sp__sr">{{ 'emr.s.actions' | translate }}</span></th>
                  </tr>
                </thead>
                <tbody>
                  @for (s of visible(); track s.id) {
                    <tr [class.sp__row--off]="!s.isActive">
                      <td class="sp__code" dir="ltr">{{ s.code }}</td>
                      <td>
                        <span class="sp__name">{{ s.nameEn }}</span>
                        @if (s.nameAr) {
                          <span class="sp__muted" dir="rtl">{{ s.nameAr }}</span>
                        }
                      </td>
                      <td><span class="sp__chip">{{ categoryKey(s.category) | translate }}</span></td>
                      <td>
                        @if (s.department) {
                          {{ s.department }}
                        } @else if (s.orderable) {
                          <span class="sp__auto"><i class="pi pi-bolt" aria-hidden="true"></i>{{ s.orderable }}</span>
                        } @else {
                          —
                        }
                      </td>
                      <td class="sp__num" dir="ltr">{{ money(s.price) }}</td>
                      <td>
                        <span class="sp__status" [class.sp__status--on]="s.isActive">{{ (s.isActive ? 'emr.s.active' : 'emr.s.inactive') | translate }}</span>
                      </td>
                      <td class="sp__row-actions">
                        <button type="button" class="sp__btn" (click)="openEdit(s)">
                          <i class="pi pi-pencil" aria-hidden="true"></i>{{ 'emr.s.edit' | translate }}
                        </button>
                        <button type="button" class="sp__btn" [disabled]="saving()" (click)="toggleActive(s)">
                          {{ (s.isActive ? 'emr.s.deactivate' : 'emr.s.activate') | translate }}
                        </button>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      </div>
    </gl-app-shell-layout>
  `,
})
export class ServicePricesPage {
  private readonly billingService = inject(PatientBillingService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly money = money;
  protected readonly categoryKey = categoryKey;
  protected readonly departmentSource: ClinicalLookupSource = { kind: 'catalog', catalog: 'department' };

  protected readonly services = signal<BillableService[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly search = signal('');
  protected readonly categoryFilter = signal<ServiceCategory | null>(null);
  protected readonly includeInactive = signal(false);

  protected readonly formOpen = signal(false);
  protected readonly editing = signal<BillableService | null>(null);
  protected readonly code = signal('');
  protected readonly nameEn = signal('');
  protected readonly nameAr = signal('');
  protected readonly category = signal<ServiceCategory>('Consultation');
  protected readonly price = signal(0);
  protected readonly department = signal<ClinicalLookupItem | null>(null);
  protected readonly orderable = signal<ClinicalLookupItem | null>(null);

  /** Lab, imaging and procedure services can be tied to the test, study or procedure whose orders they charge. */
  protected readonly orderableSource = computed<ClinicalLookupSource | null>(() => {
    const target = ORDERABLE_FOR[this.category()];
    return target ? ({ kind: target.source } as ClinicalLookupSource) : null;
  });

  protected readonly categoryOptions = computed(() => {
    this.translate.currentLang();
    return SERVICE_CATEGORIES.map((value) => ({ value, label: this.translate.instant(categoryKey(value)) }));
  });

  protected readonly categoryFilterOptions = computed(() => [
    { value: null, label: this.translate.instant('emr.s.allCategories') },
    ...this.categoryOptions(),
  ]);

  protected readonly visible = computed(() => {
    const term = this.search().trim().toLowerCase();
    const category = this.categoryFilter();
    return this.services().filter(
      (s) =>
        (!category || s.category === category) &&
        (!term || s.code.toLowerCase().includes(term) || s.nameEn.toLowerCase().includes(term) || (s.nameAr ?? '').includes(term)),
    );
  });

  protected readonly canSave = computed(
    () => /^[A-Za-z0-9._-]+$/.test(this.code().trim()) && this.nameEn().trim().length > 0 && this.price() >= 0,
  );

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.billingService
      .services({ includeInactive: this.includeInactive() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (services) => {
          this.services.set(services);
          this.loading.set(false);
        },
        error: () => {
          this.loading.set(false);
          this.toastService.error(this.translate.instant('emr.s.servicesLoadFailed'));
        },
      });
  }

  protected setCategory(category: ServiceCategory): void {
    if (category !== this.category()) {
      this.orderable.set(null);
    }
    this.category.set(category);
    if (category !== 'Consultation') {
      this.department.set(null);
    }
  }

  protected openNew(): void {
    this.editing.set(null);
    this.code.set('');
    this.nameEn.set('');
    this.nameAr.set('');
    this.category.set('Consultation');
    this.price.set(0);
    this.department.set(null);
    this.orderable.set(null);
    this.formOpen.set(true);
  }

  protected openEdit(service: BillableService): void {
    this.editing.set(service);
    this.code.set(service.code);
    this.nameEn.set(service.nameEn);
    this.nameAr.set(service.nameAr ?? '');
    this.category.set(service.category);
    this.price.set(service.price);
    this.department.set(
      service.departmentItemId
        ? { id: service.departmentItemId, code: '', nameEn: service.department ?? '', nameAr: null, detail: null }
        : null,
    );
    this.orderable.set(
      service.orderableDefinitionId
        ? { id: service.orderableDefinitionId, code: '', nameEn: service.orderable ?? '', nameAr: null, detail: null }
        : null,
    );
    this.formOpen.set(true);
  }

  protected save(): void {
    if (!this.canSave() || this.saving()) {
      return;
    }
    const editing = this.editing();
    const request = {
      nameEn: this.nameEn().trim(),
      nameAr: this.nameAr().trim() || null,
      category: this.category(),
      price: this.price(),
      departmentItemId: this.category() === 'Consultation' ? (this.department()?.id ?? null) : null,
      revenueAccountId: editing?.revenueAccountId ?? null,
      orderableKind: this.orderable() ? (ORDERABLE_FOR[this.category()]?.kind ?? null) : null,
      orderableDefinitionId: this.orderableSource() ? (this.orderable()?.id ?? null) : null,
    };
    this.run(
      editing ? this.billingService.updateService(editing.id, request) : this.billingService.createService({ ...request, code: this.code().trim() }),
      'emr.s.serviceSaved',
      () => this.formOpen.set(false),
    );
  }

  protected toggleActive(service: BillableService): void {
    this.run(this.billingService.setServiceActive(service.id, !service.isActive), service.isActive ? 'emr.s.serviceDeactivated' : 'emr.s.serviceActivated');
  }

  private run(request: Observable<unknown>, successKey: string, after?: () => void): void {
    this.saving.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.saving.set(false);
        this.toastService.success(this.translate.instant(successKey));
        after?.();
        this.load();
      },
      error: (error: { message?: string }) => {
        this.saving.set(false);
        this.toastService.error(error?.message || this.translate.instant('emr.s.actionFailed'));
      },
    });
  }
}
