import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ErrorBoundaryComponent } from '@greenland/his-shared';

@Component({
  imports: [RouterOutlet, ErrorBoundaryComponent],
  selector: 'his-inventory-root',
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {}
