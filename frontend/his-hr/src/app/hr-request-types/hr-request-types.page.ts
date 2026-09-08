import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { HrNavComponent } from '../shared/hr-nav.component';
import { HR_REQUEST_INITIATORS, HrRequestType } from './hr-request-type.models';
import { HrRequestTypeService } from './hr-request-type.service';

@Component({
  selector: 'his-hr-request-types-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, CheckboxModule, SelectModule, TableModule, TagModule, HrNavComponent, TranslatePipe],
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

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input [label]="'common.code' | translate" formControlName="code" [required]="true" placeholder="e.g. RESIGNATION" />
              <gl-input [label]="'common.nameEnglish' | translate" formControlName="name" [required]="true" />
              <gl-input [label]="'common.nameArabic' | translate" formControlName="arabicName" dir="rtl" />

              <label class="master-data-page__field" for="request-type-initiator">
                {{ 'hrRequestTypes.allowedInitiator' | translate }}
                <p-select
                  inputId="request-type-initiator"
                  formControlName="allowedInitiator"
                  [options]="initiators()"
                  optionLabel="label"
                  optionValue="value"
                  fluid
                />
              </label>

              <label class="master-data-page__toggle" for="request-type-requires-attachment">
                <p-checkbox inputId="request-type-requires-attachment" [binary]="true" formControlName="requiresAttachment" />
                {{ 'hrRequestTypes.requiresAttachment' | translate }}
              </label>

              <gl-input [label]="'common.description' | translate" formControlName="description" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'hrRequestTypes.createButton' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'hrRequestTypes.listTitle' | translate }}</h2>

            <p-table [value]="requestTypes()" [rowHover]="true">
              <ng-template #header>
                <tr>
                  <th>{{ 'common.code' | translate }}</th>
                  <th>{{ 'common.name' | translate }}</th>
                  <th>{{ 'hrRequestTypes.allowedInitiator' | translate }}</th>
                  <th>{{ 'hrRequestTypes.requiresAttachment' | translate }}</th>
                  <th>{{ 'common.status' | translate }}</th>
                  <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                </tr>
              </ng-template>
              <ng-template #body let-t>
                <tr>
                  <td>{{ t.code }}</td>
                  <td>{{ t.name }}</td>
                  <td>{{ initiatorLabel(t.allowedInitiator) }}</td>
                  <td>{{ (t.requiresAttachment ? 'common.yes' : 'common.no') | translate }}</td>
                  <td><p-tag [severity]="t.isActive ? 'success' : 'secondary'" [value]="(t.isActive ? 'common.active' : 'common.inactive') | translate" /></td>
                  <td class="master-data-page__actions-col">
                    <gl-button variant="ghost" (pressed)="toggleActive(t)">{{ (t.isActive ? 'common.deactivate' : 'common.activate') | translate }}</gl-button>
                  </td>
                </tr>
              </ng-template>
              <ng-template #emptymessage>
                <tr><td colspan="6" class="master-data-page__empty">{{ 'hrRequestTypes.empty' | translate }}</td></tr>
              </ng-template>
            </p-table>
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
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly initiators = computed(() => {
    this.translate.currentLang();
    return HR_REQUEST_INITIATORS.map((i) => ({ value: i.value, label: this.translate.instant(`hrRequestTypes.initiators.${i.translationKey}`) }));
  });
  protected readonly requestTypes = signal<HrRequestType[]>([]);
  protected readonly creating = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    code: ['', Validators.required],
    name: ['', Validators.required],
    arabicName: [''],
    allowedInitiator: [1, Validators.required],
    requiresAttachment: [false],
    description: [''],
  });

  constructor() {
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
          allowedInitiator: value.allowedInitiator,
          requiresAttachment: value.requiresAttachment,
          arabicName: value.arabicName || null,
          description: value.description || null,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: () => {
          this.toastService.success(this.translate.instant('hrRequestTypes.toast.created'));
          this.form.reset({ allowedInitiator: 1, requiresAttachment: false });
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
