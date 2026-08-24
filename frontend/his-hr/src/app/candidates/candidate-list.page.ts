import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AppShellLayoutComponent, ButtonComponent, InputComponent, ToastService } from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { HrNavComponent } from '../shared/hr-nav.component';
import { Candidate } from './candidate.models';
import { CandidateService } from './candidate.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'his-hr-candidate-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AppShellLayoutComponent, ButtonComponent, InputComponent, FormsModule, RouterLink, HrNavComponent],
  template: `
    <gl-app-shell-layout>
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <header class="contract-list__header">
          <h1>Candidates</h1>
          <gl-button routerLink="/candidates/new">+ New Candidate</gl-button>
        </header>

        <div class="contract-list__filters">
          <gl-input label="Search name / email / number" [(ngModel)]="searchInput" (keyup.enter)="onSearch()" />
          <gl-button variant="secondary" (pressed)="onSearch()">Search</gl-button>
          <label class="contract-list__field">
            <input type="checkbox" [(ngModel)]="hideBlacklisted" (ngModelChange)="load()" />
            Hide blacklisted
          </label>
        </div>

        <div class="contract-list__table-wrap">
          <table class="contract-list__table">
            <thead>
              <tr>
                <th>Candidate #</th>
                <th>Name</th>
                <th>Email</th>
                <th>Source</th>
                <th>Specialty</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (loading()) {
                <tr><td colspan="6" class="contract-list__loading">Loading...</td></tr>
              } @else if (candidates().length === 0) {
                <tr><td colspan="6" class="contract-list__loading">No candidates found.</td></tr>
              } @else {
                @for (candidate of candidates(); track candidate.id) {
                  <tr (click)="edit(candidate)" class="contract-list__row">
                    <td class="contract-list__code">{{ candidate.candidateNumber }}</td>
                    <td>{{ candidate.fullName }}</td>
                    <td>{{ candidate.email }}</td>
                    <td>{{ candidate.recruitmentSource }}</td>
                    <td>{{ candidate.specialty ?? '—' }}</td>
                    <td>
                      @if (candidate.isBlacklisted) {
                        <span class="contract-list__status" data-status="Rejected">Blacklisted</span>
                      } @else {
                        <span class="contract-list__status" data-status="Published">Active</span>
                      }
                    </td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>

        @if (totalCount() > 0) {
          <div class="contract-list__pager">
            <gl-button variant="secondary" [disabled]="pageNumber() === 1" (pressed)="previousPage()">Previous</gl-button>
            <span class="contract-list__pager-label">Page {{ pageNumber() }} of {{ totalPages() }}</span>
            <gl-button variant="secondary" [disabled]="pageNumber() >= totalPages()" (pressed)="nextPage()">Next</gl-button>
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
          this.toastService.error('Failed to load candidates.');
          this.loading.set(false);
        },
      });
  }
}
