import { TestBed } from '@angular/core/testing';
import { DirectionService } from './direction.service';

const STORAGE_KEY = 'gl-direction';

describe('DirectionService', () => {
  beforeEach(() => {
    localStorage.removeItem(STORAGE_KEY);
    document.documentElement.removeAttribute('dir');
    document.documentElement.removeAttribute('lang');
  });

  function create(): DirectionService {
    TestBed.resetTestingModule();
    const service = TestBed.inject(DirectionService);
    TestBed.flushEffects();
    return service;
  }

  it('defaults to ltr and applies it to the document root', () => {
    const service = create();

    expect(service.direction()).toBe('ltr');
    expect(document.documentElement.getAttribute('dir')).toBe('ltr');
    expect(document.documentElement.getAttribute('lang')).toBe('en');
  });

  it('toggle flips the signal and updates the document root', () => {
    const service = create();

    service.toggle();
    TestBed.flushEffects();

    expect(service.direction()).toBe('rtl');
    expect(document.documentElement.getAttribute('dir')).toBe('rtl');
    expect(document.documentElement.getAttribute('lang')).toBe('ar');

    service.toggle();
    TestBed.flushEffects();

    expect(service.direction()).toBe('ltr');
    expect(document.documentElement.getAttribute('dir')).toBe('ltr');
    expect(document.documentElement.getAttribute('lang')).toBe('en');
  });

  it('setDirection sets an explicit direction', () => {
    const service = create();

    service.setDirection('rtl');
    TestBed.flushEffects();

    expect(service.direction()).toBe('rtl');
    expect(document.documentElement.getAttribute('dir')).toBe('rtl');
  });

  it('persists the chosen direction to localStorage', () => {
    const service = create();

    service.setDirection('rtl');
    TestBed.flushEffects();

    expect(localStorage.getItem(STORAGE_KEY)).toBe('rtl');
  });

  it('reads the persisted direction back when the service is reconstructed', () => {
    localStorage.setItem(STORAGE_KEY, 'rtl');

    const service = create();

    expect(service.direction()).toBe('rtl');
    expect(document.documentElement.getAttribute('dir')).toBe('rtl');
    expect(document.documentElement.getAttribute('lang')).toBe('ar');
  });
});
