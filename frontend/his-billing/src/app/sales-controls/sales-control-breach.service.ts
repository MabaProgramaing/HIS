import { Injectable, computed, inject } from '@angular/core';
import { AuthService, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { SalesControlDocumentType, SalesControlService } from './sales-control.service';

const OVERRIDE_PERMISSION = 'billing:sales-control:override';

/**
 * Turns a sales-control refusal from the API (spec §124-125) into the two ways past it -- an override for holders of the
 * permission, or a request to the sales control approval workflow -- the same shape as the credit-limit dialog. Returns
 * false for any other error so the page shows it as usual.
 */
@Injectable({ providedIn: 'root' })
export class SalesControlBreachService {
  private readonly auth = inject(AuthService);
  private readonly controls = inject(SalesControlService);
  private readonly confirm = inject(ConfirmDialogService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly canOverride = computed(() => this.auth.currentUser()?.permissions.includes(OVERRIDE_PERMISSION) ?? false);

  async resolve(
    err: { error?: { title?: string; detail?: string } } | null,
    documentType: SalesControlDocumentType,
    documentId: string,
    retryWithOverride: () => Observable<void>,
    onDone: () => void,
  ): Promise<boolean> {
    const code = err?.error?.title ?? '';
    const breach = code.endsWith('.SalesControlBreached') || code.endsWith('.SalesControlApprovalRequired');

    if (code.endsWith('.SalesControlApprovalPending')) {
      this.toast.error(err?.error?.detail ?? this.translate.instant('salesControls.breach.pending'));
      return true;
    }

    if (!breach) {
      return false;
    }

    const detail = err?.error?.detail ?? this.translate.instant('salesControls.breach.breaks');

    if (this.canOverride()) {
      const overridden = await this.confirm.confirm({
        title: this.translate.instant('salesControls.breach.breachedTitle'),
        message: `${detail} ${this.translate.instant('salesControls.breach.overridePrompt')}`,
        confirmLabel: this.translate.instant('salesControls.breach.override'),
        variant: 'danger',
      });

      if (overridden) {
        retryWithOverride().subscribe({
          next: () => {
            this.toast.success(this.translate.instant('salesControls.breach.overridden'));
            onDone();
          },
          error: (e) => this.toast.error(e?.error?.detail ?? this.translate.instant('salesControls.breach.overrideFailed')),
        });
        return true;
      }
    }

    if (code.endsWith('.SalesControlApprovalRequired')) {
      const request = await this.confirm.confirm({
        title: this.translate.instant('salesControls.breach.approvalTitle'),
        message: `${detail} ${this.translate.instant('salesControls.breach.approvalPrompt')}`,
        confirmLabel: this.translate.instant('salesControls.breach.requestApproval'),
      });

      if (request) {
        this.controls.requestApproval(documentType, documentId, crypto.randomUUID()).subscribe({
          next: () => this.toast.success(this.translate.instant('salesControls.breach.approvalRequested')),
          error: (e) => this.toast.error(e?.error?.detail ?? this.translate.instant('salesControls.breach.approvalFailed')),
        });
      }
      return true;
    }

    if (!this.canOverride()) {
      this.toast.error(detail);
    }
    return true;
  }
}
