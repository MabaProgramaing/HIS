import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import type { FormPresentation } from '../../../contracts/presentation';
import { PresentationHostComponent } from './presentation-host.component';

@Component({
  imports: [PresentationHostComponent],
  template: `
    <pf-presentation-host [presentation]="presentation()" [visible]="true" [title]="'A Form'">
      <p class="marker">projected content</p>
    </pf-presentation-host>
  `,
})
class HostComponent {
  readonly presentation = signal<FormPresentation>('page');
}

describe('PresentationHostComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function hasMarker(): boolean {
    return fixture.nativeElement.querySelector('.marker') !== null;
  }

  it.each<[FormPresentation, string]>([
    ['page', 'pf-page-presentation'],
    ['dialog', 'pf-dialog-presentation'],
    ['drawer', 'pf-drawer-presentation'],
    ['inline', 'pf-inline-presentation'],
  ])('renders %s inside %s and still projects the content through', (presentation, selector) => {
    host.presentation.set(presentation);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector(selector)).not.toBeNull();
    expect(hasMarker()).toBe(true);
  });

  it('shows the page presentation title', () => {
    expect(fixture.nativeElement.querySelector('.pf-page-presentation__title').textContent).toContain('A Form');
  });
});
