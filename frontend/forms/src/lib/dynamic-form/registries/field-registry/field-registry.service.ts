import { Injectable } from '@angular/core';
import type { FieldRegistryEntry } from '../../../contracts/registry';

/**
 * Registers and resolves field types by key. Lazy registration is just calling `register` later
 * (e.g. from a lazy-loaded feature's own provider) -- there is no separate "lazy" code path,
 * nothing here assumes every type is known up front.
 */
@Injectable({ providedIn: 'root' })
export class FieldRegistryService {
  private readonly entries = new Map<string, FieldRegistryEntry>();

  register(fieldType: string, entry: FieldRegistryEntry): void {
    this.entries.set(fieldType, entry);
  }

  resolve(fieldType: string): FieldRegistryEntry {
    const entry = this.entries.get(fieldType);

    if (!entry) {
      throw new Error(`No field registered for type "${fieldType}". Register it via FieldRegistryService.register() before rendering a form that uses it.`);
    }

    return entry;
  }

  has(fieldType: string): boolean {
    return this.entries.has(fieldType);
  }
}
