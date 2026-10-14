import { Component, signal } from '@angular/core';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { InventoryEditSectionComponent, withSectionChanges } from './inventory-edit-section.component';
import { InventoryInlineEditComponent } from './inventory-inline-edit.component';

@Component({
  imports: [InventoryEditSectionComponent, InventoryInlineEditComponent],
  template: `
    <his-inventory-edit-section
      title="Identification"
      [form]="form"
      permission="inventory:items:write"
      [saving]="saving()"
      [error]="error()"
      (save)="saved = saved + 1"
    >
      <his-inventory-inline-edit
        label="Name"
        [display]="form.controls.name.value"
        [required]="required()"
        [hint]="hint()"
        controlId="editor-name"
      >
        <span editor id="editor-name">EDITOR</span>
      </his-inventory-inline-edit>

      <his-inventory-inline-edit label="Note" [display]="null" />
    </his-inventory-edit-section>
  `,
})
class HostPage {
  readonly form = new FormGroup({
    name: new FormControl('Paracetamol', { nonNullable: true, validators: [Validators.required] }),
  });

  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly required = signal(false);
  readonly hint = signal<string | null>(null);
  saved = 0;
}

/**
 * Section-at-a-time editing is what lets a 698-line, nine-section form live inside a tabbed
 * workspace without a page-level Save whose scope nobody can see. The three decisions that makes
 * safe -- no write permission means no button, Cancel restores rather than just closes, and Save is
 * only offered when there is something valid to send -- are what this pins.
 */
describe('InventoryEditSectionComponent', () => {
  let permissions: Set<string>;

  function createHost() {
    TestBed.configureTestingModule({
      imports: [HostPage],
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PermissionService, useValue: { hasPermission: (code: string) => permissions.has(code) } },
      ],
    });

    const fixture = TestBed.createComponent(HostPage);
    fixture.detectChanges();
    return fixture;
  }

  function section(fixture: ReturnType<typeof createHost>): InventoryEditSectionComponent {
    return fixture.debugElement.children[0].componentInstance as InventoryEditSectionComponent;
  }

  function buttonLabels(fixture: ReturnType<typeof createHost>): string[] {
    return Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).map((button) =>
      (button.textContent ?? '').trim(),
    );
  }

  beforeEach(() => {
    permissions = new Set<string>(['inventory:items:write']);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  describe('who may edit', () => {
    it('offers no Edit button without the write permission', () => {
      // The server re-checks regardless; this spares the user a button that only ever 403s.
      permissions = new Set<string>();
      const fixture = createHost();

      expect(buttonLabels(fixture)).toEqual([]);
    });

    it('offers Edit once the permission is held', () => {
      const fixture = createHost();

      expect(buttonLabels(fixture)).toEqual(['common.edit']);
    });

    it('ignores a programmatic beginEdit from an unauthorised user', () => {
      permissions = new Set<string>();
      const fixture = createHost();

      section(fixture).beginEdit();
      fixture.detectChanges();

      expect(section(fixture).editing()).toBe(false);
    });
  });

  describe('the edit cycle', () => {
    it('swaps Edit for Cancel and Save on entering edit mode', () => {
      const fixture = createHost();

      section(fixture).beginEdit();
      fixture.detectChanges();

      expect(buttonLabels(fixture)).toEqual(['common.cancel', 'common.save']);
    });

    it('withholds Save until something has actually changed', () => {
      const fixture = createHost();
      section(fixture).beginEdit();
      fixture.detectChanges();

      const save = () =>
        Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).find(
          (button) => (button.textContent ?? '').trim() === 'common.save',
        );

      expect(save()?.disabled).toBe(true);

      fixture.componentInstance.form.controls.name.setValue('Paracetamol 500mg');
      fixture.componentInstance.form.markAsDirty();
      fixture.detectChanges();

      expect(save()?.disabled).toBe(false);
    });

    it('withholds Save while the section is invalid', () => {
      const fixture = createHost();
      section(fixture).beginEdit();
      fixture.componentInstance.form.controls.name.setValue('');
      fixture.componentInstance.form.markAsDirty();
      fixture.detectChanges();

      const save = Array.from(
        fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>,
      ).find((button) => (button.textContent ?? '').trim() === 'common.save');

      expect(save?.disabled).toBe(true);
    });

    it('restores the values it started with on Cancel', () => {
      // Otherwise an abandoned edit sits in the form and rides along with the next section's save.
      const fixture = createHost();
      section(fixture).beginEdit();
      fixture.componentInstance.form.controls.name.setValue('Typo');
      fixture.detectChanges();

      section(fixture).cancel();
      fixture.detectChanges();

      expect(fixture.componentInstance.form.controls.name.value).toBe('Paracetamol');
      expect(fixture.componentInstance.form.dirty).toBe(false);
      expect(section(fixture).editing()).toBe(false);
    });

    it('asks the page to save rather than saving itself', () => {
      const fixture = createHost();
      section(fixture).beginEdit();
      fixture.componentInstance.form.controls.name.setValue('Paracetamol 500mg');
      fixture.componentInstance.form.markAsDirty();
      fixture.detectChanges();

      section(fixture)['requestSave']();

      expect(fixture.componentInstance.saved).toBe(1);
    });

    it('drops back to the read view once the page reports success', () => {
      const fixture = createHost();
      section(fixture).beginEdit();
      fixture.componentInstance.form.markAsDirty();
      fixture.detectChanges();

      section(fixture).editCompleted();
      fixture.detectChanges();

      expect(section(fixture).editing()).toBe(false);
      expect(fixture.componentInstance.form.dirty).toBe(false);
    });

    it('shows a save failure beside the fields it belongs to', () => {
      const fixture = createHost();
      fixture.componentInstance.error.set('Could not save');
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).textContent).toContain('Could not save');
    });
  });
});

describe('InventoryInlineEditComponent', () => {
  let permissions: Set<string>;

  function createHost() {
    TestBed.configureTestingModule({
      imports: [HostPage],
      providers: [
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PermissionService, useValue: { hasPermission: (code: string) => permissions.has(code) } },
      ],
    });

    const fixture = TestBed.createComponent(HostPage);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    permissions = new Set<string>(['inventory:items:write']);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('reads as text, with no control in the document, until its section is edited', () => {
    // A workspace tab is mostly a thing to read; thirty focusable boxes invite a stray keystroke
    // into a storage temperature.
    const fixture = createHost();

    expect(fixture.nativeElement.querySelector('#editor-name')).toBeNull();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Paracetamol');
  });

  it('shows the page-supplied control once the section is in edit mode', () => {
    const fixture = createHost();
    const section = fixture.debugElement.children[0].componentInstance as InventoryEditSectionComponent;

    section.beginEdit();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('#editor-name')).not.toBeNull();
  });

  it('takes its edit state from the section without the page threading a binding', () => {
    const fixture = createHost();
    const field = fixture.debugElement.query(By.directive(InventoryInlineEditComponent))
      .componentInstance as InventoryInlineEditComponent;

    expect(field).toBeTruthy();
    expect(field['editing']()).toBe(false);

    (fixture.debugElement.children[0].componentInstance as InventoryEditSectionComponent).beginEdit();
    fixture.detectChanges();

    expect(field['editing']()).toBe(true);
  });

  it('marks an empty value rather than rendering a blank row', () => {
    const fixture = createHost();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('—');
  });

  // The regression this file exists to prevent from coming back. Edit mode used to project the
  // control alone and render the label only in the read branch, so pressing Edit turned a named
  // list of values into a column of anonymous boxes -- at precisely the moment you most need to
  // know which field you are about to overwrite.
  it('keeps the label on screen in edit mode, above the control', () => {
    const fixture = createHost();
    const section = fixture.debugElement.children[0].componentInstance as InventoryEditSectionComponent;

    section.beginEdit();
    fixture.detectChanges();

    const label = fixture.nativeElement.querySelector('.gl-field__label') as HTMLElement | null;
    expect(label?.textContent?.trim()).toBe('Name');

    // Above, not beside: the control follows the label in document order.
    const wrapper = fixture.nativeElement.querySelector('.gl-field') as HTMLElement;
    const children = Array.from(wrapper.children) as HTMLElement[];
    expect(children[0]).toBe(label);
    expect(wrapper.querySelector('#editor-name')).not.toBeNull();
  });

  it('passes a required marker and a hint through to the field while editing', () => {
    const fixture = createHost();
    fixture.componentInstance.required.set(true);
    fixture.componentInstance.hint.set('Shown on labels and reports');
    const section = fixture.debugElement.children[0].componentInstance as InventoryEditSectionComponent;

    section.beginEdit();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.gl-field__required')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.gl-field__hint')?.textContent).toContain(
      'Shown on labels and reports',
    );
  });

  it('shows no label chrome in read mode, where the definition list carries it instead', () => {
    const fixture = createHost();

    expect(fixture.nativeElement.querySelector('.gl-field')).toBeNull();
    expect(fixture.nativeElement.querySelector('.inventory-inline-edit__label')?.textContent?.trim()).toBe('Name');
  });
});

describe('withSectionChanges', () => {
  it('lays one section over the record as last read, so untouched fields survive', () => {
    // The endpoint takes the whole item, so a section save still has to send the fields it does
    // not render -- exactly as they were read.
    const current = { id: 'i1', name: 'Paracetamol', storage: 'Refrigerated', cartonSize: 24 };

    expect(withSectionChanges(current, { name: 'Paracetamol 500mg' })).toEqual({
      id: 'i1',
      name: 'Paracetamol 500mg',
      storage: 'Refrigerated',
      cartonSize: 24,
    });
  });
});
