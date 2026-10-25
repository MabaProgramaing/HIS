import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AppShellLayoutComponent, ButtonComponent, DataTableCellDirective, DataTableComponent, DataTableFiltersDirective,
  InputComponent, ToastService, type DataTableColumn,
} from '@greenland/his-shared';
import { FormsModule } from '@angular/forms';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { CheckboxModule } from 'primeng/checkbox';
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
    DataTableCellDirective,
    DataTableComponent,
    DataTableFiltersDirective,
    HrNavComponent,
    TranslatePipe,
  ],
  template: `
    <gl-app-shell-layout [showThemeToggle]="true">
      <div gl-sidebar-nav>
        <his-hr-nav />
      </div>

      <div class="contract-list">
        <gl-data-table
          [items]="candidates()"
          [columns]="columns()"
          [loading]="loading()"
          [totalCount]="totalCount()"
          [pageSize]="pageSize"
          [pageIndex]="pageNumber() - 1"
          [clickableRows]="true"
          [rowKey]="'id'"
          [title]="'candidates.list.title' | translate"
          [showFiltersButton]="true"
          [activeFilterSummary]="activeFilterSummary()"
          (clearFilters)="clearFilters()"
          (pageChange)="onPageChange($event)"
          (rowClick)="edit($event)"
        >
          <gl-button toolbar-actions routerLink="/candidates/new">{{ 'candidates.list.new' | translate }}</gl-button>
          <ng-template glFilters>
            <gl-input [label]="'candidates.list.searchLabel' | translate" [(ngModel)]="searchInput" (keyup.enter)="onSearch()" />
            <gl-button variant="secondary" (pressed)="onSearch()">{{ 'common.search' | translate }}</gl-button>
            <label class="contract-list__field" for="candidate-hide-blacklisted">
              <p-checkbox inputId="candidate-hide-blacklisted" [binary]="true" [(ngModel)]="hideBlacklisted" (ngModelChange)="load()" />
              {{ 'candidates.list.hideBlacklisted' | translate }}
            </label>
          </ng-template>
          <ng-template glCell="status" let-candidate>
            @if (candidate.isBlacklisted) {
              <span class="contract-list__status" data-status="Rejected">{{ 'candidates.status.blacklisted' | translate }}</span>
            } @else {
              <span class="contract-list__status" data-status="Published">{{ 'common.active' | translate }}</span>
            }
          </ng-template>
        </gl-data-table>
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
  protected readonly pageSize = PAGE_SIZE;

  protected searchInput = '';
  protected hideBlacklisted = false;
  private search: string | null = null;

  protected readonly activeFilterSummary = computed(() => {
    const summary: string[] = [];
    if (this.search) summary.push(this.search);
    if (this.hideBlacklisted) summary.push(this.translate.instant('candidates.list.hideBlacklisted'));
    return summary;
  });

  protected readonly columns = computed<DataTableColumn<Candidate>[]>(() => {
    this.translate.currentLang();
    return [
      { key: 'number', header: this.translate.instant('candidates.list.columnNumber'), alwaysVisible: true, cell: (row) => row.candidateNumber },
      { key: 'name', header: this.translate.instant('common.name'), cell: (row) => row.fullName },
      { key: 'email', header: this.translate.instant('candidates.list.columnEmail'), cell: (row) => row.email },
      { key: 'source', header: this.translate.instant('candidates.list.columnSource'), cell: (row) => this.translate.instant(this.sourceKey(row.recruitmentSource)) },
      { key: 'specialty', header: this.translate.instant('candidates.list.columnSpecialty'), cell: (row) => row.specialty ?? '—' },
      { key: 'status', header: this.translate.instant('common.status'), exportable: false },
    ];
  });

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

  protected onPageChange(pageIndex: number): void {
    this.pageNumber.set(pageIndex + 1);
    this.load();
  }

  protected clearFilters(): void {
    this.search = null;
    this.searchInput = '';
    this.hideBlacklisted = false;
    this.pageNumber.set(1);
    this.load();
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
          this.loading.set(false);
        },
        error: () => {
          this.toastService.error(this.translate.instant('candidates.toast.loadFailed'));
          this.loading.set(false);
        },
      });
  }
}
