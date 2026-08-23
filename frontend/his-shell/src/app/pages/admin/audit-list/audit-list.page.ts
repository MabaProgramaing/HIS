import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MessageModule } from 'primeng/message';
import {
  AdminPageLayoutComponent,
  AuditAdminService,
  DataTableComponent,
  type AppError,
  type AuditEvent,
  type DataTableColumn,
} from '@greenland/his-shared';

const PAGE_SIZE = 25;

@Component({
  selector: 'his-shell-audit-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AdminPageLayoutComponent, DataTableComponent, MessageModule],
  templateUrl: './audit-list.page.html',
  styleUrl: './audit-list.page.scss',
})
export class AuditListPage {
  private readonly auditService = inject(AuditAdminService);

  protected readonly events = signal<readonly AuditEvent[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly pageIndex = signal(0);
  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly columns: readonly DataTableColumn<AuditEvent>[] = [
    { key: 'occurredAt', header: 'Time', cell: (row) => new Date(row.occurredAt).toLocaleString() },
    { key: 'eventType', header: 'Event' },
    { key: 'actorUsername', header: 'Actor', cell: (row) => row.actorUsername ?? '—' },
    { key: 'result', header: 'Result' },
    { key: 'ipAddress', header: 'IP', cell: (row) => row.ipAddress ?? '—' },
  ];

  constructor() {
    this.loadEvents();
  }

  protected onPageChange(pageIndex: number): void {
    this.pageIndex.set(pageIndex);
    this.loadEvents();
  }

  private loadEvents(): void {
    this.loading.set(true);

    this.auditService.list(this.pageIndex() + 1, PAGE_SIZE).subscribe({
      next: (page) => {
        this.events.set(page.items);
        this.totalCount.set(page.totalCount);
        this.loading.set(false);
      },
      error: (error: AppError) => {
        this.loading.set(false);
        this.errorMessage.set(error.detail);
      },
    });
  }
}
