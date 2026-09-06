import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, SkeletonComponent, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { OnboardingInstanceDetail, OnboardingTaskInstance } from './onboarding.models';
import { OnboardingService } from './onboarding.service';

@Component({
  selector: 'his-hr-onboarding-instance-detail-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, SkeletonComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      @if (instance(); as instance) {
        <div class="instance-detail">
          <h1>{{ translate.instant('onboarding.instanceDetail.title', { name: instance.employeeName }) }}</h1>

          <div class="instance-detail__status-bar">
            <span>{{ 'onboarding.instanceDetail.template' | translate }}: <strong>{{ instance.templateName }}</strong></span>
            <span>{{ 'onboarding.instanceDetail.started' | translate }}: {{ instance.startedOn }}</span>
            <span>{{ 'common.status' | translate }}: <strong>{{ ('onboarding.instanceStatuses.' + statusKey(instance.status)) | translate }}</strong></span>
            @if (instance.status === 'InProgress') {
              <gl-button variant="danger" [loading]="cancelling()" (pressed)="cancelOnboarding()">{{ 'common.cancel' | translate }}</gl-button>
            }
          </div>

          <div class="instance-detail__tasks">
            @for (task of instance.tasks; track task.id) {
              <div class="instance-detail__task">
                <div class="instance-detail__task-header">
                  <span class="instance-detail__task-name">
                    {{ task.taskName }}
                    @if (task.isMandatory) {
                      <span class="instance-detail__mandatory-badge">{{ 'onboarding.instanceDetail.mandatory' | translate }}</span>
                    }
                  </span>
                  <span class="instance-detail__status-badge" [attr.data-status]="task.status">{{ ('onboarding.taskStatuses.' + statusKey(task.status)) | translate }}</span>
                </div>

                @if (task.description) {
                  <p class="instance-detail__task-description">{{ task.description }}</p>
                }

                <div class="instance-detail__task-meta">
                  <span>{{ 'onboarding.instanceDetail.owner' | translate }}: {{ task.ownerRole }}</span>
                  <span>{{ 'onboarding.instanceDetail.due' | translate }}: {{ task.dueDate }}</span>
                  @if (task.requiredEvidence) {
                    <span>{{ 'onboarding.instanceDetail.evidenceRequired' | translate }}: {{ task.requiredEvidence }}</span>
                  }
                </div>

                @if (task.status === 'Completed' || task.status === 'Skipped') {
                  <p class="instance-detail__task-note">
                    {{
                      translate.instant('onboarding.instanceDetail.statusByOn', {
                        status: translate.instant('onboarding.taskStatuses.' + statusKey(task.status)),
                        by: task.completedBy,
                        on: task.completedAt,
                      })
                    }}
                    @if (task.evidenceNote) {
                      — {{ task.evidenceNote }}
                    }
                  </p>
                } @else {
                  <div class="instance-detail__task-actions">
                    <input
                      class="instance-detail__note-input"
                      [placeholder]="'onboarding.instanceDetail.evidenceNotePlaceholder' | translate"
                      [(ngModel)]="noteInputs[task.id]"
                    />
                    <gl-button variant="secondary" [loading]="actionLoading()" (pressed)="skipTask(task)">{{
                      'onboarding.instanceDetail.skip' | translate
                    }}</gl-button>
                    <gl-button [loading]="actionLoading()" (pressed)="completeTask(task)">{{
                      'onboarding.instanceDetail.complete' | translate
                    }}</gl-button>
                  </div>
                }
              </div>
            }
          </div>
        </div>
      } @else {
        <div class="instance-detail">
          <div class="instance-detail__status-bar">
            <gl-skeleton height="1.75rem" width="14rem" />
            <gl-skeleton height="1rem" width="20rem" />
          </div>
          <div class="instance-detail__task">
            <gl-skeleton height="1.25rem" width="10rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" />
            <gl-skeleton height="1rem" width="60%" />
          </div>
        </div>
      }
    </gl-app-shell-layout>
  `,
  styleUrl: './onboarding-instance-detail.page.scss',
})
export class OnboardingInstanceDetailPage {
  private readonly onboardingService = inject(OnboardingService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly translate = inject(TranslateService);

  protected readonly instance = signal<OnboardingInstanceDetail | null>(null);
  protected readonly actionLoading = signal(false);
  protected readonly cancelling = signal(false);
  protected readonly noteInputs: Record<string, string> = {};

  private instanceId: string;

  constructor() {
    this.instanceId = this.route.snapshot.paramMap.get('id') as string;
    this.load();
  }

  protected statusKey(status: string): string {
    return status.charAt(0).toLowerCase() + status.slice(1);
  }

  private load(): void {
    this.onboardingService.getInstanceById(this.instanceId).subscribe((instance) => this.instance.set(instance));
  }

  protected completeTask(task: OnboardingTaskInstance): void {
    this.actionLoading.set(true);

    this.onboardingService.completeTask(task.id, this.noteInputs[task.id] || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('onboarding.toast.taskCompleted'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('onboarding.toast.completeTaskFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected skipTask(task: OnboardingTaskInstance): void {
    this.actionLoading.set(true);

    this.onboardingService.skipTask(task.id, this.noteInputs[task.id] || null).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('onboarding.toast.taskSkipped'));
        this.actionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('onboarding.toast.skipTaskFailed'));
        this.actionLoading.set(false);
      },
    });
  }

  protected cancelOnboarding(): void {
    this.cancelling.set(true);

    this.onboardingService.cancel(this.instanceId).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('onboarding.toast.cancelled'));
        this.cancelling.set(false);
        this.router.navigate(['/onboarding']);
      },
      error: () => {
        this.toastService.error(this.translate.instant('onboarding.toast.cancelFailed'));
        this.cancelling.set(false);
      },
    });
  }
}
