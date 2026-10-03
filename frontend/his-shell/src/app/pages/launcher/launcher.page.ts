import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ApiClient, AuthService, LanguageService, ModuleIconComponent, type ModuleCode } from '@greenland/his-shared';
import { environment } from '../../../environments/environment';

type Category = 'clinical' | 'operations' | 'administration';
type SortOrder = 'name-asc' | 'name-desc' | 'most-used';
type ViewMode = 'grid' | 'list';

interface ModuleInfo {
  label: { en: string; ar: string };
  description: { en: string; ar: string };
  category: Category;
}

interface ModuleUserCount {
  moduleCode: string;
  activeUsers: number;
}

const MODULE_INFO: Record<string, ModuleInfo> = {
  emr: {
    label: { en: 'Electronic Medical Records', ar: 'السجلات الطبية الإلكترونية' },
    description: { en: 'Patient charts, encounters, and clinical history.', ar: 'ملفات المرضى والزيارات والتاريخ السريري.' },
    category: 'clinical',
  },
  lab: {
    label: { en: 'Laboratory', ar: 'المختبر' },
    description: { en: 'Test orders, samples, and lab results.', ar: 'طلبات الفحوص والعينات والنتائج.' },
    category: 'clinical',
  },
  pharmacy: {
    label: { en: 'Pharmacy', ar: 'الصيدلية' },
    description: { en: 'Prescriptions, dispensing, and drug stock.', ar: 'الوصفات والصرف ومخزون الأدوية.' },
    category: 'clinical',
  },
  inventory: {
    label: { en: 'Inventory', ar: 'المخزون' },
    description: { en: 'Warehouses, purchase orders, and stock levels.', ar: 'المستودعات وأوامر الشراء ومستويات المخزون.' },
    category: 'operations',
  },
  billing: {
    label: { en: 'Billing', ar: 'الفوترة' },
    description: { en: 'Invoices, payments, and insurance claims.', ar: 'الفواتير والمدفوعات ومطالبات التأمين.' },
    category: 'operations',
  },
  hr: {
    label: { en: 'Human Resources', ar: 'الموارد البشرية' },
    description: { en: 'Staff records, attendance, and payroll.', ar: 'سجلات الموظفين والحضور والرواتب.' },
    category: 'administration',
  },
  workflow: {
    label: { en: 'Workflow', ar: 'سير العمل' },
    description: { en: 'Approvals, tasks, delegations, and notifications.', ar: 'الموافقات والمهام والتفويضات والإشعارات.' },
    category: 'administration',
  },
};

const OPENS_KEY = 'gl-launcher-opens';
const VIEW_KEY = 'gl-launcher-view';

/**
 * Screen: Launcher (Figma "Launcher"). The modules this account can open, as cards with what each
 * is for and how many people use it, with search, a category filter, a grid/list switch and a sort.
 * "Most used" marks the module this browser has opened most -- a per-viewer convenience kept in
 * local storage, so it is about you and never about anyone else.
 */
@Component({
  selector: 'his-shell-launcher-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModuleIconComponent],
  templateUrl: './launcher.page.html',
  styleUrl: './launcher.page.scss',
})
export class LauncherPage {
  private readonly authService = inject(AuthService);
  private readonly languageService = inject(LanguageService);
  private readonly api = inject(ApiClient);

  protected readonly query = signal('');
  protected readonly category = signal<Category | 'all'>('all');
  protected readonly sort = signal<SortOrder>('name-asc');
  protected readonly view = signal<ViewMode>(readStorage(VIEW_KEY) === 'list' ? 'list' : 'grid');

  private readonly opens = signal<Record<string, number>>(readOpens());
  private readonly userCounts = signal<Map<string, number> | null>(null);

  protected readonly ar = computed(() => this.languageService.language() === 'ar');

  protected readonly greeting = computed(() => {
    const hour = new Date().getHours();
    const name = firstName(this.authService.currentUser()?.username ?? '');
    const [en, ar] = hour < 12 ? ['Good Morning', 'صباح الخير'] : hour < 18 ? ['Good Afternoon', 'مساء الخير'] : ['Good Evening', 'مساء الخير'];
    return `${this.ar() ? ar : en}${name ? `, ${name}` : ''}`;
  });

  /** The module this browser opens most, once it has been opened more than once. */
  private readonly mostUsed = computed(() => {
    const ranked = Object.entries(this.opens()).sort((a, b) => b[1] - a[1]);
    return ranked.length > 0 && ranked[0][1] > 1 && ranked[0][1] !== ranked[1]?.[1] ? ranked[0][0] : null;
  });

  private readonly tiles = computed(() => {
    const user = this.authService.currentUser();
    const ar = this.ar();
    const counts = this.userCounts();

    return (user?.moduleAccess ?? [])
      .filter((code) => code !== 'shell' && code in environment.moduleUrls)
      .map((code) => {
        const info = MODULE_INFO[code];
        return {
          code: code as ModuleCode,
          label: info ? (ar ? info.label.ar : info.label.en) : code,
          description: info ? (ar ? info.description.ar : info.description.en) : '',
          category: info?.category ?? 'administration',
          url: environment.moduleUrls[code],
          users: counts?.get(code) ?? null,
          mostUsed: code === this.mostUsed(),
          opens: this.opens()[code] ?? 0,
        };
      });
  });

  protected readonly visibleTiles = computed(() => {
    const needle = this.query().trim().toLowerCase();
    const category = this.category();
    const locale = this.ar() ? 'ar' : 'en';

    const tiles = this.tiles().filter(
      (tile) =>
        (category === 'all' || tile.category === category) &&
        (!needle || tile.label.toLowerCase().includes(needle) || tile.description.toLowerCase().includes(needle)),
    );

    switch (this.sort()) {
      case 'name-desc':
        return tiles.sort((a, b) => b.label.localeCompare(a.label, locale));
      case 'most-used':
        return tiles.sort((a, b) => b.opens - a.opens || a.label.localeCompare(b.label, locale));
      default:
        return tiles.sort((a, b) => a.label.localeCompare(b.label, locale));
    }
  });

  protected readonly hasModules = computed(() => this.tiles().length > 0);

  constructor() {
    this.api.get<ModuleUserCount[]>('/auth/module-user-counts').subscribe({
      next: (counts) => this.userCounts.set(new Map(counts.map((count) => [count.moduleCode, count.activeUsers]))),
      error: () => this.userCounts.set(null),
    });
  }

  protected t(en: string, ar: string): string {
    return this.ar() ? ar : en;
  }

  protected usersLabel(count: number): string {
    const formatted = new Intl.NumberFormat(this.ar() ? 'ar' : 'en').format(count);
    return this.ar() ? `${formatted} مستخدم` : `${formatted} ${count === 1 ? 'user' : 'users'}`;
  }

  protected setView(view: ViewMode): void {
    this.view.set(view);
    writeStorage(VIEW_KEY, view);
  }

  protected setCategory(value: string): void {
    this.category.set(value as Category | 'all');
  }

  protected setSort(value: string): void {
    this.sort.set(value as SortOrder);
  }

  protected recordOpen(code: string): void {
    const next = { ...this.opens(), [code]: (this.opens()[code] ?? 0) + 1 };
    this.opens.set(next);
    writeStorage(OPENS_KEY, JSON.stringify(next));
  }
}

/** "ahmad.hassan" -> "Ahmad": the greeting uses the first name only. */
function firstName(username: string): string {
  const first = username.split(/[._\s-]+/).find(Boolean) ?? '';
  return first.charAt(0).toUpperCase() + first.slice(1);
}

function readOpens(): Record<string, number> {
  try {
    const parsed = JSON.parse(readStorage(OPENS_KEY) ?? '{}');
    return parsed && typeof parsed === 'object' ? parsed : {};
  } catch {
    return {};
  }
}

function readStorage(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeStorage(key: string, value: string): void {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Private windows and blocked storage: the launcher still works, it just forgets.
  }
}
