import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService, type AppError } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Committee } from './committee.models';
import { CommitteeService } from './committee.service';

@Component({
  selector: 'his-hr-committee-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, ReactiveFormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'committees.list.title' | translate }}</h1>

        <div class="master-data-page__grid">
          <section class="master-data-page__card">
            <h2 class="master-data-page__card-title">{{ 'committees.list.newCommitteeTitle' | translate }}</h2>

            <form [formGroup]="form" (ngSubmit)="create()" class="master-data-page__form">
              <gl-input [label]="'common.name' | translate" formControlName="name" [required]="true" [placeholder]="'committees.list.namePlaceholder' | translate" />
              <gl-input [label]="'committees.list.description' | translate" formControlName="description" [placeholder]="'committees.list.descriptionPlaceholder' | translate" />

              <div class="master-data-page__form-actions">
                <gl-button [loading]="creating()" [disabled]="form.invalid" (pressed)="create()">{{ 'committees.list.createCommittee' | translate }}</gl-button>
              </div>
            </form>
          </section>

          <section class="master-data-page__card">
            <div class="master-data-page__card-header">
              <h2 class="master-data-page__card-title">{{ 'committees.list.committeesTitle' | translate }}</h2>
              <label class="master-data-page__toggle">
                <input type="checkbox" [checked]="showInactive()" (change)="toggleShowInactive()" />
                {{ 'common.showInactive' | translate }}
              </label>
            </div>

            @if (committees().length === 0) {
              <p class="master-data-page__empty">{{ 'committees.list.noResults' | translate }}</p>
            } @else {
              <div class="master-data-page__table-wrap">
                <table class="master-data-page__table">
                  <thead>
                    <tr>
                      <th>{{ 'common.name' | translate }}</th>
                      <th>{{ 'committees.list.description' | translate }}</th>
                      <th>{{ 'common.status' | translate }}</th>
                      <th class="master-data-page__actions-col">{{ 'common.actions' | translate }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (committee of committees(); track committee.id) {
                      <tr (click)="open(committee)" class="master-data-page__row">
                        <td>{{ committee.name }}</td>
                        <td>{{ committee.description ?? '—' }}</td>
                        <td>{{ (committee.isActive ? 'common.active' : 'common.inactive') | translate }}</td>
                        <td class="master-data-page__actions-col" (click)="$event.stopPropagation()">
                          @if (committee.isActive) {
                            <gl-button variant="ghost" (pressed)="deactivate(committee)">{{ 'common.deactivate' | translate }}</gl-button>
                          }
                        </td>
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
export class CommitteeListPage {
  private readonly committeeService = inject(CommitteeService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly translate = inject(TranslateService);

  protected readonly committees = signal<Committee[]>([]);
  protected readonly creating = signal(false);
  protected readonly showInactive = signal(false);

  protected readonly form = this.formBuilder.nonNullable.group({
    name: ['', Validators.required],
    description: [null as string | null],
  });

  constructor() {
    this.load();
  }

  protected create(): void {
    if (this.form.invalid) {
      return;
    }

    const value = this.form.getRawValue();
    this.creating.set(true);

    this.committeeService.create({ name: value.name, description: value.description }, crypto.randomUUID()).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('committees.toast.created'));
        this.form.reset();
        this.creating.set(false);
        this.load();
      },
      error: (error: AppError) => {
        this.toastService.error(error.detail);
        this.creating.set(false);
      },
    });
  }

  protected toggleShowInactive(): void {
    this.showInactive.update((value) => !value);
    this.load();
  }

  protected open(committee: Committee): void {
    this.router.navigate(['/committees', committee.id]);
  }

  protected deactivate(committee: Committee): void {
    this.committeeService.deactivate(committee.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('committees.toast.deactivated'));
        this.load();
      },
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }

  private load(): void {
    this.committeeService.list(this.showInactive() ? null : true, 1, 100).subscribe({
      next: (page) => this.committees.set([...page.items]),
      error: (error: AppError) => this.toastService.error(error.detail),
    });
  }
}
