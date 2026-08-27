import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ConfirmationService, MessageService } from 'primeng/api';
import { GREENLAND_APP_CONFIG, type GreenLandAppConfig } from '@greenland/his-shared';
import { App } from './app';

const testConfig: GreenLandAppConfig = {
  apiBaseUrl: 'http://localhost:5080/api/v1',
  shellUrl: 'http://localhost:4200',
  moduleCode: 'shell',
  production: false,
};

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
        MessageService,
        ConfirmationService,
      ],
    }).compileComponents();
  });

  it('creates the root component', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('renders the router outlet inside the error boundary', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('router-outlet')).toBeTruthy();
  });
});
