import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideTranslateService } from '@ngx-translate/core';
import { InventoryFormPageComponent } from './inventory-form-page.component';

@Component({
  imports: [InventoryFormPageComponent],
  template: `
    <his-inventory-form-page
      title="New adjustment"
      backLink="/adjustments"
      backLabel="Adjustments"
      [saving]="saving()"
      [submitDisabled]="disabled()"
      [error]="error()"
      (submitted)="submitCount = submitCount + 1"
      (cancelled)="cancelCount = cancelCount + 1"
    >
      <p class="body-marker">fields</p>
    </his-inventory-form-page>
  `,
})
class HostComponent {
  readonly saving = signal(false);
  readonly disabled = signal(false);
  readonly error = signal<string | null>(null);
  submitCount = 0;
  cancelCount = 0;
}

describe('InventoryFormPageComponent', () => {
  let fixture: ComponentFixture<HostComponent>;

  const query = (selector: string) => fixture.nativeElement.querySelector(selector) as HTMLElement | null;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [provideRouter([]), provideTranslateService({ lang: 'en', fallbackLang: 'en' })],
    }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
  });

  it('projects the page body and renders the head', () => {
    expect(query('.body-marker')?.textContent).toBe('fields');
    expect(query('.inventory-form__title')?.textContent?.trim()).toBe('New adjustment');
    expect(query('.inventory-form__back')?.getAttribute('href')).toBe('/adjustments');
  });

  it('asks the page to save rather than relying on form submission', () => {
    // PrimeNG's button does not forward the native `form` attribute, and the footer deliberately
    // sits outside the <form> so it can be sticky. The output is what actually connects them.
    query('.inventory-form__footer-actions p-button:last-of-type button')?.click();

    expect(fixture.componentInstance.submitCount).toBe(1);
  });

  it('reports cancellation without navigating on its own', () => {
    query('.inventory-form__footer-actions p-button:first-of-type button')?.click();

    expect(fixture.componentInstance.cancelCount).toBe(1);
  });

  it('shows a save failure in the footer instead of leaving it to a toast', () => {
    // A toast is gone by the time someone looks up from the field they were filling in.
    expect(query('.inventory-form__footer p-message')).toBeNull();

    fixture.componentInstance.error.set('Could not save the adjustment');
    fixture.detectChanges();

    expect(query('.inventory-form__footer p-message')?.textContent).toContain('Could not save the adjustment');
  });

  it('blocks submission while saving or while the form is invalid', () => {
    const submit = () =>
      fixture.nativeElement.querySelector(
        '.inventory-form__footer-actions p-button:last-of-type button',
      ) as HTMLButtonElement;

    expect(submit().disabled).toBe(false);

    fixture.componentInstance.disabled.set(true);
    fixture.detectChanges();
    expect(submit().disabled).toBe(true);

    fixture.componentInstance.disabled.set(false);
    fixture.componentInstance.saving.set(true);
    fixture.detectChanges();
    expect(submit().disabled).toBe(true);
  });
});
