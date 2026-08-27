import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface ItemLookup {
  id: string;
  code: string;
  name: string;
}

interface CursorPage<T> {
  items: T[];
}

@Injectable({ providedIn: 'root' })
export class ItemLookupService {
  private readonly apiClient = inject(ApiClient);

  list(search: string | null = null): Observable<CursorPage<ItemLookup>> {
    return this.apiClient.get<CursorPage<ItemLookup>>('/inventory/items', { search: search ?? undefined, pageSize: 200 });
  }
}
