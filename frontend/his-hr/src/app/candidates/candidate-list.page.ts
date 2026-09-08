import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
import { TableModule } from 'primeng/table';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Candidate, RECRUITMENT_SOURCES } from './candidate.models';
import { CandidateService } from './candidate.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-candidate-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AppShellLayoutComponent,
    ButtonComponent,
    InputComponent,
    FormsModule,
    RouterLink,
    CheckboxModule,
    TableModule,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>{{ 'candidates.list.title' | translate }}</h1>
          <gl-button routerLink="/candidates/new">{{ 'candidates.list.new' | translate }}</gl-button>
        </header>

        <div class="contract-list__filters">
          <gl-input [label]="'candidates.list.searchLabel' | translate" [(ngModel)]="searchInput" (keyup.enter)="onSearch()" />
          <gl-button variant="secondary" (pressed)="onSearch()">{{ 'common.search' | translate }}</gl-button>
          <label class="contract-list__field" for="candidate-hide-blacklisted">
            <p-checkbox inputId="candidate-hide-blacklisted" [binary]="true" [(ngModel)]="hideBlacklisted" (ngModelChange)="load()" />
            {{ 'candidates.list.hideBlacklisted' | translate }}
          </label>
        </div>

        <p-table [value]="candidates()" [loading]="loading()" [rowHover]="true">
          <ng-template #header>
            <tr>
              <th>{{ 'candidates.list.columnNumber' | translate }}</th>
              <th>{{ 'common.name' | translate }}</th>
              <th>{{ 'candidates.list.columnEmail' | translate }}</th>
              <th>{{ 'candidates.list.columnSource' | translate }}</th>
              <th>{{ 'candidates.list.columnSpecialty' | translate }}</th>
              <th>{{ 'common.status' | translate }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-candidate>
            <tr (click)="edit(candidate)" class="contract-list__row">
              <td class="contract-list__code">{{ candidate.candidateNumber }}</td>
              <td>{{ candidate.fullName }}</td>
              <td>{{ candidate.email }}</td>
              <td>{{ sourceKey(candidate.recruitmentSource) | translate }}</td>
              <td>{{ candidate.specialty ?? '—' }}</td>
              <td>
                @if (candidate.isBlacklisted) {
                  <span class="contract-list__status" data-status="Rejected">{{ 'candidates.status.blacklisted' | translate }}</span>
                } @else {
                  <span class="contract-list__status" data-status="Published">{{ 'common.active' | translate }}</span>
                }
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr><td colspan="6" class="contract-list__loading">{{ 'candidates.list.noResults' | translate }}</td></tr>
          </ng-template>
        </p-table>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">{{ 'common.previous' | translate }}</gl-button>
            <span class="contract-list__pager-label">{{ translate.instant('common.pageOf', { page: pageNumber(), total: totalPages() }) }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">{{ 'common.next' | translate }}</gl-button>
          </div>
        }
      </div>
    </gl-app-shell-layout>
  `,
  styleUrl: '../requisitions/requisition-list.page.scss',
})
export class CandidateListPage {
  private readonly candidateService = inject(CandidateService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly translate = inject(TranslateService);

  protected readonly candidates = signal<Candidate[]>([]);
  protected readonly loading = signal(false);
  protected readonly pageNumber = signal(1);
  protected readonly totalCount = signal(0);
  protected readonly totalPages = signal(1);

  protected searchInput = '';
  protected hideBlacklisted = false;
  private search: string | null = null;

  constructor() {
    this.load();
  }

  protected sourceKey(name: string): string {
    const match = RECRUITMENT_SOURCES.find((s) => s.name === name);
    return match ? `candidates.sources.${match.translationKey}` : name;
  }

  protected onSearch(): void {
    this.search = this.searchInput.trim() || null;
    this.pageNumber.set(1);
    this.load();
  }

  protected previousPage(): void {
    if (this.pageNumber() > 1) {
      this.pageNumber.update((page) => page - 1);
      this.load();
    }
  }

  protected nextPage(): void {
    if (this.pageNumber() < this.totalPages()) {
      this.pageNumber.update((page) => page + 1);
      this.load();
    }
  }

  protected edit(candidate: Candidate): void {
    this.router.navigate(['/candidates', candidate.id]);
  }

  protected load(): void {
    this.loading.set(true);

    this.candidateService
      .list(this.search, null, this.hideBlacklisted ? false : null, this.pageNumber(), PAGE_SIZE)
      .subscribe({
        next: (page) => {
          this.candidates.set([...page.items]);
          this.totalCount.set(page.totalCount);
          this.totalPages.set(Math.max(page.totalPages, 1));
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('candidates.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
