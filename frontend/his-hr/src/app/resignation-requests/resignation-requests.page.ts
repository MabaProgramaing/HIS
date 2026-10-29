import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, statusBadgeTone, ToastService } from '@greenland/his-shared';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { HrNavComponent } from '../shared/hr-nav.component';
import { RESIGNATION_REQUEST_STATUSES, ResignationRequest } from './resignation-requests.models';
import { ResignationRequestsService } from './resignation-requests.service';

type DecisionKind = 'acknowledge' | 'reject';

@Component({
  selector: 'his-hr-resignation-requests-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, HrNavComponent, TranslatePipe],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="master-data-page">
        <h1>{{ 'resignationRequests.list.title' | translate }}</h1>

        <section class="master-data-page__card">
          <div class="master-data-page__card-header">
            <h2 class="master-data-page__card-title">{{ 'resignationRequests.list.sectionTitle' | translate }}</h2>
            <label class="master-data-page__field">
              {{ 'common.status' | translate }}
              <select class="master-data-page__select" [ngModel]="statusFilter()" (ngModelChange)="onStatusFilterChange($event)">
                <option [ngValue]="null">{{ 'ess.common.allStatuses' | translate }}</option>
                @for (s of statusOptions; track s.value) {
                  <option [ngValue]="s.value">{{ translate.instant('resignationRequests.statuses.' + s.translationKey) }}</option>
                }
              </select>
            </label>
          </div>

          @if (requests().length === 0) {
            <p class="master-data-page__empty">{{ 'resignationRequests.list.empty' | translate }}</p>
          } @else {
            <div class="master-data-page__table-wrap">
              <table class="master-data-page__table">
                <thead>
                  <tr>
                    <th>{{ 'resignationRequests.fields.employee' | translate }}</th>
                    <th>{{ 'resignationRequests.fields.lastWorkingDate' | translate }}</th>
                    <th>{{ 'resignationRequests.fields.reason' | translate }}</th>
                    <th>{{ 'common.status' | translate }}</th>
                    <th>{{ 'resignationRequests.fields.decisionComments' | translate }}</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  @for (r of requests(); track r.id) {
                    <tr>
                      <td>{{ r.employeeName }}</td>
                      <td>{{ r.requestedLastWorkingDate }}</td>
                      <td>{{ r.reason ?? '—' }}</td>
                      <td><span class="master-data-page__badge" [class]="'master-data-page__badge--' + badgeTone(r.status)">{{ statusLabel(r.status) }}</span></td>
                      <td>{{ r.decisionComments ?? '—' }}</td>
                      <td class="master-data-page__actions-col">
                        @if (activeRowId() === r.id && activeRowKind()) {
                          <div class="contract-form__row">
                            <gl-input [multiline]="true"
                              [label]="'resignationRequests.detail.comments' | translate"
                              [(ngModel)]="commentsInput"
                              [ngModelOptions]="{ standalone: true }"
                              [placeholder]="'ess.common.optional' | translate"
                            />
                            <gl-button
                              [variant]="activeRowKind() === 'reject' ? 'danger' : 'primary'"
                              [loading]="rowActionLoading()"
                              (pressed)="confirmDecision(r)"
                            >
                              {{ 'resignationRequests.detail.confirm' | translate }}
                            </gl-button>
                            <gl-button variant="secondary" (pressed)="cancelRowAction()">{{ 'common.cancel' | translate }}</gl-button>
                          </div>
                        } @else if (r.status === 'Submitted') {
                          <gl-button variant="ghost" (pressed)="startRowAction(r, 'acknowledge')">{{ 'resignationRequests.detail.acknowledge' | translate }}</gl-button>
                          <gl-button variant="ghost" (pressed)="startRowAction(r, 'reject')">{{ 'resignationRequests.detail.reject' | translate }}</gl-button>
                        } @else if (r.status === 'Acknowledged') {
                          <gl-button [loading]="rowActionLoading()" (pressed)="process(r)">{{ 'resignationRequests.detail.process' | translate }}</gl-button>
                        } @else if (r.status === 'Processed' && r.offboardingCaseId) {
                          <gl-button variant="ghost" (pressed)="openOffboardingCase(r)">{{ 'resignationRequests.detail.viewOffboardingCase' | translate }}</gl-button>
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
    </gl-app-shell-layout>
  `,
  styleUrl: '../privileges/privileges.page.scss',
})
export class ResignationRequestsPage {
  private readonly resignationRequestsService = inject(ResignationRequestsService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);
  protected readonly badgeTone = statusBadgeTone;

  protected readonly statusOptions = RESIGNATION_REQUEST_STATUSES;
  protected readonly requests = signal<ResignationRequest[]>([]);
  protected readonly statusFilter = signal<number | null>(null);
  protected readonly rowActionLoading = signal(false);
  protected readonly activeRowId = signal<string | null>(null);
  protected readonly activeRowKind = signal<DecisionKind | null>(null);
  protected commentsInput = '';

  constructor() {
    this.load();
  }

  protected onStatusFilterChange(value: number | null): void {
    this.statusFilter.set(value);
    this.load();
  }

  protected statusLabel(name: string): string {
    const match = RESIGNATION_REQUEST_STATUSES.find((s) => s.name === name);
    return match ? this.translate.instant(`resignationRequests.statuses.${match.translationKey}`) : name;
  }

  protected startRowAction(request: ResignationRequest, kind: DecisionKind): void {
    this.activeRowId.set(request.id);
    this.activeRowKind.set(kind);
    this.commentsInput = '';
  }

  protected cancelRowAction(): void {
    this.activeRowId.set(null);
    this.activeRowKind.set(null);
  }

  protected confirmDecision(request: ResignationRequest): void {
    const kind = this.activeRowKind();
    if (!kind) {
      return;
    }

    this.rowActionLoading.set(true);

    const decision$ =
      kind === 'acknowledge'
        ? this.resignationRequestsService.acknowledge(request.id, this.commentsInput || null)
        : this.resignationRequestsService.reject(request.id, this.commentsInput || null);

    decision$.subscribe({
      next: () => {
        this.toastService.success(this.translate.instant(kind === 'acknowledge' ? 'resignationRequests.toast.acknowledged' : 'resignationRequests.toast.rejected'));
        this.rowActionLoading.set(false);
        this.cancelRowAction();
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('resignationRequests.toast.actionFailed'));
        this.rowActionLoading.set(false);
      },
    });
  }

  protected process(request: ResignationRequest): void {
    this.rowActionLoading.set(true);

    this.resignationRequestsService.process(request.id).subscribe({
      next: () => {
        this.toastService.success(this.translate.instant('resignationRequests.toast.processed'));
        this.rowActionLoading.set(false);
        this.load();
      },
      error: () => {
        this.toastService.error(this.translate.instant('resignationRequests.toast.actionFailed'));
        this.rowActionLoading.set(false);
      },
    });
  }

  protected openOffboardingCase(request: ResignationRequest): void {
    if (request.offboardingCaseId) {
      this.router.navigate(['/offboarding-cases', request.offboardingCaseId]);
    }
  }

  private load(): void {
    this.resignationRequestsService.list(null, this.statusFilter()).subscribe((requests) => this.requests.set([...requests]));
  }
}
