import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { WorkflowDefinitionSummary } from './workflow-definitions.models';
import { WorkflowDefinitionsService } from './workflow-definitions.service';

@Component({
  selector: 'his-hr-workflow-definitions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'workflowDefinitions.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'workflowDefinitions.list.newDefinitionTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input
                [label]="'workflowDefinitions.list.key' | translate"
                formControlName="key"
                [required]="true"
                [placeholder]="'workflowDefinitions.list.keyPlaceholder' | translate"
              />
              <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" />
              <gl-input
                [label]="'workflowDefinitions.list.description' | translate"
                formControlName="description"
                [placeholder]="'workflowDefinitions.list.optionalPlaceholder' | translate"
              />
              <gl-input
                [label]="'workflowDefinitions.list.entityType' | translate"
                formControlName="entityType"
                [required]="true"
                [placeholder]="'workflowDefinitions.list.entityTypePlaceholder' | translate"
              />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{
                  'workflowDefinitions.list.createDefinition' | translate
                }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'workflowDefinitions.list.definitionsTitle' | translate }}</h2>

            <div class="master-data-page__form" style="flex-direction: row; flex-wrap: wrap; gap: var(--gl-space-4);">
              <gl-input
                [label]="'workflowDefinitions.list.entityType' | translate"
                [placeholder]="'workflowDefinitions.list.entityTypeFilterPlaceholder' | translate"
                [ngModel]="entityTypeFilter()"
                (ngModelChange)="onEntityTypeFilterChange($event)"
                [ngModelOptions]="{ standalone: true }"
              />

              <label class="master-data-page__field">
                {{ 'common.status' | translate }}
                <select class="master-data-page__select" [ngModel]="activeFilter()" (ngModelChange)="onActiveFilterChange($event)">
                  <option [ngValue]="null">{{ 'workflowDefinitions.list.allStatuses' | translate }}</option>
                  <option [ngValue]="true">{{ 'common.active' | translate }}</option>
                  <option [ngValue]="false">{{ 'workflowDefinitions.list.unpublished' | translate }}</option>
                </select>
              </label>
            </div>

            @if (loading()) {
              <p class="master-data-page__empty">{{ 'workflowDefinitions.list.loading' | translate }}</p>
            } @else if (definitions().length === 0) {
              <p class="master-data-page__empty">{{ 'workflowDefinitions.list.noResults' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'workflowDefinitions.list.key' | translate }}</th>
                      <th>{{ 'common.name' | translate }}</th>
                      <th>{{ 'workflowDefinitions.list.entityType' | translate }}</th>
                      <th>{{ 'workflowDefinitions.list.stepsColumn' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (d of definitions(); track d.id) {
                      <tr (click)="open(d)" class="master-data-page__row">
                        <td class="master-data-page__code">{{ d.key }}</td>
                        <td>{{ d.name }}</td>
                        <td>{{ d.entityType }}</td>
                        <td>{{ d.stepCount }}</td>
                        <td>{{ (d.isActive ? 'common.active' : 'workflowDefinitions.list.unpublished') | translate }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </section>
        </div>
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class WorkflowDefinitionsPage {
  private readonly definitionsService = inject(WorkflowDefinitionsService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly definitions = signal<WorkflowDefinitionSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly creating = signal(false);
  protected readonly entityTypeFilter = signal<string>('');
  protected readonly activeFilter = signal<boolean | null>(null);

  protected readonly form = this.formBuilder.nonNullable.group({
    key: ['', Validators.required],
    name: ['', Validators.required],
    description: [''],
    entityType: ['', Validators.required],
  });

  private filterDebounce: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    this.load();
  }

  protected onEntityTypeFilterChange(value: string): void {
    this.entityTypeFilter.set(value);
    clearTimeout(this.filterDebounce);
    this.filterDebounce = setTimeout(() => this.load(), 300);
  }

  protected onActiveFilterChange(value: boolean | null): void {
    this.activeFilter.set(value);
    this.load();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.definitionsService
      .create(
        {
          key: value.key,
          name: value.name,
          description: value.description || null,
          entityType: value.entityType,
        },
        crypto.randomUUID(),
      )
      .subscribe({
        next: (result) => {
          this.toastService.success(this.translate.instant('workflowDefinitions.toast.created'));
          this.creating.set(false);
          this.router.navigate(['/workflow-definitions', result.id]);
        },
        error: (err) => {
          this.toastService.error(err?.title ?? this.translate.instant('workflowDefinitions.toast.createFailed'));
          this.creating.set(false);
        },
      });
  }

  protected open(definition: WorkflowDefinitionSummary): void {
    this.router.navigate(['/workflow-definitions', definition.id]);
  }

  private load(): void {
    this.loading.set(true);

    this.definitionsService.list(this.entityTypeFilter() || null, this.activeFilter()).subscribe({
      next: (definitions) => {
        this.definitions.set([...definitions]);
        this.loading.set(false);
      },
      error: (err) => {
        this.toastService.error(err?.title ?? this.translate.instant('workflowDefinitions.toast.loadListFailed'));
        this.loading.set(false);
      },
    });
  }
}
