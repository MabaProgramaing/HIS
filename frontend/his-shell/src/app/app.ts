import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ConfirmDialogComponent, ErrorBoundaryComponent, ToastContainerComponent } from '@greenland/his-shared';

@Component({
  imports: [RouterOutlet, ErrorBoundaryComponent, ToastContainerComponent, ConfirmDialogComponent],
  selector: 'his-shell-root',
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {}
