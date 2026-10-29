import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent,
  ToastService, type DataTableColumn, type DataTableRowAction,
} from '@greenland/his-shared';
import type { FieldDefinition, FieldOption, FormDefinition } from '@greenland/forms';
import { DynamicFormComponent, FieldRegistryService, buildFormGroup, registerDefaultFields, trackFormInstanceState } from '@greenland/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { HR_REQUEST_INITIATORS, HrRequestType } from './hr-request-type.models';
import { HrRequestTypeService } from './hr-request-type.service';

@Component({
  selector: 'his-hr-request-types-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent, ButtonComponent, DynamicFormComponent,
    DataTableCellDirective, DataTableComponent, TagModule, HrNavComponent, TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'hrRequestTypes.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'hrRequestTypes.newTitle' | translate }}</h2>

            <form (ngSubmit)="create()" class="master-data-page__form">
              <pf-dynamic-form [definition]="formDefinition()" [form]="form" />
              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="!formState.valid()" (pressed)="create()">{{ 'hrRequestTypes.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <gl-data-table
              [items]="requestTypes()"
              [columns]="columns()"
              [lazy]="false"
              [rowKey]="'id'"
              [title]="'hrRequestTypes.listTitle' | translate"
              [rowActions]="rowActions()"
            >
              <ng-template glCell="status" let-t>
                <p-tag [severity]="t.isActive ? 'success' : 'secondary'" [value]="(t.isActive ? 'common.active' : 'common.inactive') | translate" />
              </ng-template>
            </gl-data-table>
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class HrRequestTypesPage {
  private readonly requestTypeService = inject(HrRequestTypeService);
  private readonly toastService = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly initiators = computed(() => {
    this.translate.currentLang();
    return HR_REQUEST_INITIATORS.map((i) => ({ value: i.value, label: this.translate.instant(`hrRequestTypes.initiators.${i.translationKey}`) }));
  });
  protected readonly initiatorFieldOptions = computed<readonly FieldOption[]>(() => this.initiators().map((i) => ({ id: String(i.value), label: i.label })));
  protected readonly requestTypes = signal<HrRequestType[]>([]);
  protected readonly creating = signal(false);

  protected readonly columns = computed<DataTableColumn<HrRequestType>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'code', header: this.translate.instant('common.code'), alwaysVisible: true, cell: (row) => row.code },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.name },
      { key: 'allowedInitiator', header: this.translate.instant('hrRequestTypes.allowedInitiator'), cell: (row) => this.initiatorLabel(row.allowedInitiator) },
      {
        key: 'requiresAttachment',
        header: this.translate.instant('hrRequestTypes.requiresAttachment'),
        cell: (row) => this.translate.instant(row.requiresAttachment ? 'common.yes' : 'common.no'),
      },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

  protected readonly rowActions = computed<DataTableRowAction<HrRequestType>[]>(() => {
    this.translate.currentLang();
    return [
      { icon: 'pi pi-ban', label: this.translate.instant('common.deactivate'), visible: (row) => row.isActive, onClick: (row) => this.toggleActive(row) },
      { icon: 'pi pi-check', label: this.translate.instant('common.activate'), visible: (row) => !row.isActive, onClick: (row) => this.toggleActive(row) },
    ];
  });

  private static readonly FIELDS: readonly FieldDefinition[] = [
    { key: 'code', fieldType: 'text', required: true },
    { key: 'name', fieldType: 'text', required: true },
    { key: 'arabicName', fieldType: 'text', props: { dir: 'rtl' } },
    { key: 'allowedInitiator', fieldType: 'select', required: true },
    { key: 'requiresAttachment', fieldType: 'checkbox' },
    { key: 'description', fieldType: 'textarea' },
  ];

  protected readonly form = buildFormGroup({ id: 'hr-request-type', fields: HrRequestTypesPage.FIELDS }, { allowedInitiator: '1', requiresAttachment: false });
  protected readonly formState = trackFormInstanceState(this.form);

  protected readonly formDefinition = computed<FormDefinition>(() => {
    this.translate.currentLang();
    return {
      id: 'hr-request-type',
      fields: [
        { ...HrRequestTypesPage.FIELDS[0], label: this.translate.instant('common.code'), props: { placeholder: 'e.g. RESIGNATION' } },
        { ...HrRequestTypesPage.FIELDS[1], label: this.translate.instant('common.nameEnglish') },
        { ...HrRequestTypesPage.FIELDS[2], label: this.translate.instant('common.nameArabic'), props: { dir: 'rtl' } },
        { ...HrRequestTypesPage.FIELDS[3], label: this.translate.instant('hrRequestTypes.allowedInitiator'), props: { options: this.initiatorFieldOptions() } },
        { ...HrRequestTypesPage.FIELDS[4], label: this.translate.instant('hrRequestTypes.requiresAttachment') },
        { ...HrRequestTypesPage.FIELDS[5], label: this.translate.instant('common.description') },
      ],
    };
  });

  constructor() {
    registerDefaultFields(inject(FieldRegistryService));
    this.load();
  }

  protected initiatorLabel(name: string): string {
    const match = HR_REQUEST_INITIATORS.find((i) => i.name === name);
    return match ? this.translate.instant(`hrRequestTypes.initiators.${match.translationKey}`) : name;
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.requestTypeService
      .create(
        {
          code: value.code,
          name: value.name,
          allowedInitiator: Number(value.allowedInitiator),
          requiresAttachment: value.requiresAttachment,
          arabicName: value.arabicName || null,
          description: value.description || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('hrRequestTypes.toast.created'));
          this.form.reset({ allowedInitiator: '1', requiresAttachment: false });
          this.creating.set(false);
          this.load();
        },
        error: () => {
          this.toastService.error(this.translate.instant('hrRequestTypes.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected toggleActive(requestType: HrRequestType): void {
    const nextActive = !requestType.isActive;

    this.requestTypeService.setActive(requestType.id, nextActive).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(nextActive ? 'hrRequestTypes.toast.activated' : 'hrRequestTypes.toast.deactivated'));
        this.load();
      },
      error: () => this.toastService.error(this.translate.instant('hrRequestTypes.toast.updateStatusFailed')),
    });
  }

  private load(): void {
    this.requestTypeService.list(true).subscribe((types) => this.requestTypes.set([...types]));
  }
}
