const STORAGE_PREFIX = 'gl-table-columns:';

/** Reads a table's saved column-visibility choice. Returns null if there is none, or storage is unavailable (private browsing). */
export function loadVisibleColumnKeys(tableId: string): readonly string[] | null {
  try {
    const raw = localStorage.getItem(STORAGE_PREFIX + tableId);

    if (!raw) {
      return null;
    }

    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed.filter((key): key is string => typeof key === 'string') : null;
  } catch {
    return null;
  }
}

/** Persists a table's column-visibility choice. Silently no-ops if storage is unavailable -- the picker still works for the session. */
export function saveVisibleColumnKeys(tableId: string, keys: ReadonlySet<string>): void {
  try {
    localStorage.setItem(STORAGE_PREFIX + tableId, JSON.stringify([...keys]));
  } catch {
    // Private browsing / storage disabled.
  }
}
