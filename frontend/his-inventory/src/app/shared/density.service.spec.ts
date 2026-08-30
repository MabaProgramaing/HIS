import { TestBed } from '@angular/core/testing';
import { DensityService } from './density.service';

describe('DensityService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-density');
    TestBed.configureTestingModule({});
  });

  it('starts comfortable', () => {
    const service = TestBed.inject(DensityService);

    expect(service.density()).toBe('comfortable');
  });

  it('writes the attribute the density tokens key off', () => {
    // The whole mechanism: [data-density='compact'] re-declares the padding tokens, so this one
    // attribute re-rows every table in the module. If it stops being written, nothing happens.
    const service = TestBed.inject(DensityService);
    TestBed.tick();

    service.setDensity('compact');
    TestBed.tick();

    expect(document.documentElement.getAttribute('data-density')).toBe('compact');
  });

  it('toggles back and forth', () => {
    const service = TestBed.inject(DensityService);

    service.toggle();
    expect(service.density()).toBe('compact');

    service.toggle();
    expect(service.density()).toBe('comfortable');
  });

  it('remembers the choice across a reload', () => {
    const service = TestBed.inject(DensityService);
    TestBed.tick();
    service.setDensity('compact');
    TestBed.tick();

    expect(localStorage.getItem('gl-inventory-density')).toBe('compact');
  });
});
