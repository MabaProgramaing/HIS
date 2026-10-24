import * as fs from 'fs';
import * as path from 'path';
import { Provider, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Observable, of } from 'rxjs';
import { TranslateLoader, TranslationObject, provideTranslateService } from '@ngx-translate/core';
import { PermissionService, ToastService } from '@greenland/his-shared';
import { ClinicalLookupComponent } from '../clinical-reference/clinical-lookup.component';
import { ClinicalLookupItem, ClinicalLookupSource, ClinicalReferenceService } from '../clinical-reference/clinical-reference.service';

/**
 * Test harness for the chart's clinical tabs. A tab renders for real -- template, PrimeNG controls, the
 * English catalogue -- and only its edges are replaced: the domain services (each spec passes its own
 * mocks), permissions, toasts and the reference-data lookup. Interactions go through the DOM (a click on
 * the button a clinician would press, a value typed into the input) so a test fails when the screen stops
 * doing what it shows, not when a private method is renamed.
 */

const english: TranslationObject = JSON.parse(
  fs.readFileSync(path.join(__dirname, '../../../public/i18n/en.json'), 'utf-8'),
) as TranslationObject;

class EnglishLoader implements TranslateLoader {
  getTranslation(): Observable<TranslationObject> {
    return of(english);
  }
}

export interface ToastSpy {
  success: jest.Mock;
  error: jest.Mock;
  info: jest.Mock;
  warning: jest.Mock;
}

export interface ChartTab<T> {
  fixture: ComponentFixture<T>;
  toast: ToastSpy;
  element: HTMLElement;
  /** Change detection plus pending microtasks -- call after every interaction. */
  settle(): Promise<void>;
}

export async function renderChartTab<T>(
  component: Type<T>,
  options: {
    inputs: Record<string, unknown>;
    permissions: string[];
    providers: Provider[];
    /** Runs once the test module is configured and before the tab is created (e.g. to seed a root service). */
    before?: () => void;
  },
): Promise<ChartTab<T>> {
  const toast: ToastSpy = { success: jest.fn(), error: jest.fn(), info: jest.fn(), warning: jest.fn() };
  const granted = new Set(options.permissions);

  TestBed.configureTestingModule({
    imports: [component],
    providers: [
      provideNoopAnimations(),
      provideTranslateService({ lang: 'en', fallbackLang: 'en', loader: { provide: TranslateLoader, useClass: EnglishLoader } }),
      { provide: PermissionService, useValue: { hasPermission: (code: string) => granted.has(code) } },
      { provide: ToastService, useValue: toast },
      { provide: ClinicalReferenceService, useValue: { lookup: () => of([]) } },
      ...options.providers,
    ],
  });

  options.before?.();
  const fixture = TestBed.createComponent(component);
  for (const [name, value] of Object.entries(options.inputs)) {
    fixture.componentRef.setInput(name, value);
  }

  const settle = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  await settle();
  return { fixture, toast, element: fixture.nativeElement as HTMLElement, settle };
}

/** Every visible button whose text matches, in document order. */
export function buttons(element: HTMLElement, text: string): HTMLButtonElement[] {
  return Array.from(element.querySelectorAll<HTMLButtonElement>('gl-button button')).filter(
    (button) => (button.textContent ?? '').trim() === text,
  );
}

/** Presses the first button with this text; fails the test if there is none. */
export function press(element: HTMLElement, text: string, index = 0): HTMLButtonElement {
  const button = buttons(element, text)[index];
  if (!button) {
    throw new Error(`No button "${text}" on screen. Buttons: ${listButtons(element)}`);
  }
  button.click();
  return button;
}

function listButtons(element: HTMLElement): string {
  return Array.from(element.querySelectorAll('gl-button button'))
    .map((button) => `"${(button.textContent ?? '').trim()}"`)
    .join(', ');
}

/** Picks an item in the reference-data lookup bound to this source, as choosing a suggestion would. */
export function pick<T>(fixture: ComponentFixture<T>, source: Partial<ClinicalLookupSource>, item: ClinicalLookupItem | null): void {
  const lookups = fixture.debugElement
    .queryAll(By.directive(ClinicalLookupComponent))
    .map((debug) => debug.componentInstance as ClinicalLookupComponent)
    .filter((lookup) => Object.entries(source).every(([key, value]) => (lookup.source as Record<string, unknown>)[key] === value));

  if (lookups.length !== 1) {
    throw new Error(`Expected one lookup for ${JSON.stringify(source)}, found ${lookups.length}.`);
  }
  lookups[0].itemChange.emit(item);
}

/** Types into a native input or textarea, as the user would. */
export function type(element: HTMLElement, selector: string, value: string): void {
  const input = element.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector);
  if (!input) {
    throw new Error(`No input matches ${selector}.`);
  }
  input.value = value;
  input.dispatchEvent(new Event('input'));
  input.dispatchEvent(new Event('change'));
}

export function catalogItem(code: string, nameEn: string, id = `id-${code}`): ClinicalLookupItem {
  return { id, code, nameEn, nameAr: null, detail: null };
}

export function page<T>(items: T[]) {
  return of({ items, nextCursor: null, hasMore: false });
}
