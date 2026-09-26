import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideTranslateService } from '@ngx-translate/core';
import { InventoryFormDialogComponent } from './inventory-form-dialog.component';

@Component({
  imports: [InventoryFormDialogComponent],
  template: `
    <his-inventory-form-dialog
      [(visible)]="open"
      header="Edit manufacturer"
      [size]="size()"
      [saving]="saving()"
      [error]="error()"
      [readonly]="readonly()"
      (submitted)="submitCount = submitCount + 1"
      (cancelled)="cancelCount = cancelCount + 1"
    >
      <p class="body-marker">fields</p>
    </his-inventory-form-dialog>
  `,
})
class HostComponent {
  readonly open = signal(true);
  readonly size = signal<'standard' | 'wide'>('standard');
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly readonly = signal(false);
  submitCount = 0;
  cancelCount = 0;
}

describe('InventoryFormDialogComponent', () => {
  let fixture: ComponentFixture<HostComponent>;

  // PrimeNG renders the dialog into an overlay outside the component's own element.
  const query = (selector: string) => document.querySelector(selector) as HTMLElement | null;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [provideTranslateService({ lang: 'en', fallbackLang: 'en' })],
    }).compileComponents();

    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
  });

  afterEach(() => fixture.destroy());

  it('projects the form body', () => {
    expect(query('.body-marker')?.textContent).toBe('fields');
  });

  it('offers exactly two widths', () => {
    // Ten widths across 46 dialogs was drift, not variation: two opened in sequence jumped around
    // the screen for no reason a person could perceive.
    expect(query('.p-dialog')?.style.width).toBe('32rem');

    fixture.componentInstance.size.set('wide');
    fixture.detectChanges();

    expect(query('.p-dialog')?.style.width).toBe('60rem');
  });

  it('shows a save failure inside the dialog rather than behind it', () => {
    // A toast fires while the dialog still covers the screen and can be gone before it is closed.
    expect(query('.p-dialog p-message')).toBeNull();

    fixture.componentInstance.error.set('Code already in use');
    fixture.detectChanges();

    expect(query('.p-dialog p-message')?.textContent).toContain('Code already in use');
  });

  it('refuses to close while a save is in flight', () => {
    // The record is mid-write; closing would leave the person unable to see whether it succeeded.
    fixture.componentInstance.saving.set(true);
    fixture.detectChanges();

    const cancel = query('.inventory-dialog-actions p-button button') as HTMLButtonElement;
    expect(cancel.disabled).toBe(true);

    fixture.componentInstance.open.set(false);
    fixture.detectChanges();
    expect(fixture.componentInstance.cancelCount).toBe(0);
  });

  it('drops the primary button and says Close when readonly', () => {
    // A view shares the frame with the form that edits the same record, so it must not offer a
    // Save that does nothing -- and "Cancel" on a view implies an edit that never happened.
    fixture.componentInstance.readonly.set(true);
    fixture.detectChanges();

    const buttons = document.querySelectorAll('.inventory-dialog-actions p-button button');
    expect(buttons).toHaveLength(1);
    // No catalogue is loaded here, so the pipe echoes the key; the key itself names the intent.
    expect(buttons[0].textContent).toMatch(/close/i);
  });

  it('reports cancellation and closes itself', () => {
    (query('.inventory-dialog-actions p-button button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(fixture.componentInstance.cancelCount).toBe(1);
    expect(fixture.componentInstance.open()).toBe(false);
  });
});
