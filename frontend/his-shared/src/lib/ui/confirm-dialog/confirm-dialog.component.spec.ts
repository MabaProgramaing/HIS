import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ConfirmationService } from 'primeng/api';
import { ConfirmDialogComponent } from './confirm-dialog.component';
import { ConfirmDialogService } from './confirm-dialog.service';

/**
 * What a screen reader meets: nothing while no confirmation is showing (the outlet's permanent
 * `role="alertdialog"` used to announce an empty, unnamed dialog on every page), and a dialog
 * named by its own title once one is.
 */
describe('ConfirmDialogComponent', () => {
  let fixture: ComponentFixture<ConfirmDialogComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ConfirmDialogComponent],
      providers: [provideNoopAnimations(), ConfirmationService],
    }).compileComponents();

    fixture = TestBed.createComponent(ConfirmDialogComponent);
    fixture.detectChanges();
  });

  afterEach(() => {
    document.querySelectorAll('.p-dialog-mask').forEach((mask) => mask.remove());
  });

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('is hidden from assistive technology while nothing is being confirmed', () => {
    const host = fixture.nativeElement as HTMLElement;

    expect(host.getAttribute('aria-hidden')).toBe('true');
    // The empty outlet is exactly what needed hiding.
    expect(host.querySelector('p-dialog')?.getAttribute('role')).toBe('alertdialog');
  });

  it('announces an open confirmation by its title, and comes back out of hiding', async () => {
    const host = fixture.nativeElement as HTMLElement;

    const answered = TestBed.inject(ConfirmDialogService).confirm({ title: 'Delete item', message: 'Really?' });
    await settle();

    expect(host.getAttribute('aria-hidden')).toBeNull();

    const dialog = document.body.querySelector('.p-dialog-mask [role="alertdialog"]') as HTMLElement;
    expect(dialog).not.toBeNull();
    expect(dialog.getAttribute('aria-modal')).toBe('true');

    const labelledBy = dialog.getAttribute('aria-labelledby');
    expect(labelledBy).toBeTruthy();
    expect(document.getElementById(labelledBy as string)?.textContent?.trim()).toBe('Delete item');

    (document.body.querySelector('.p-confirmdialog-reject-button, .p-confirmdialog .p-dialog-footer button') as HTMLButtonElement | null)?.click();
    await settle();

    await expect(answered).resolves.toBe(false);
    expect(host.getAttribute('aria-hidden')).toBe('true');
  });
});
