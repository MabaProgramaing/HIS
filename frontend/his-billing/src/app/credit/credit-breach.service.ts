import { Injectable, computed, inject } from '@angular/core';
import { AuthService, ConfirmDialogService, ToastService } from '@greenland/his-shared';
import { TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { CreditDocumentType } from './credit.models';
import { CreditService } from './credit.service';

const OVERRIDE_PERMISSION = 'billing:credit:override';

/**
 * Turns a credit-limit refusal from the API into the two ways past it (spec §13): an override for users who hold
 * the permission, or a request to the credit approval workflow when the customer is on Require Approval. Returns
 * false for any other error so the page shows it as usual.
 */
@Injectable({ providedIn: 'root' })
export class CreditBreachService {
  private readonly auth = inject(AuthService);
  private readonly credit = inject(CreditService);
  private readonly confirm = inject(ConfirmDialogService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly canOverride = computed(() => this.auth.currentUser()?.permissions.includes(OVERRIDE_PERMISSION) ?? false);

  async resolve(
    err: { error?: { title?: string; detail?: string } } | null,
    documentType: CreditDocumentType,
    documentId: string,
    retryWithOverride: () => Observable<void>,
    onDone: () => void,
  ): Promise<boolean> {
    const code = err?.error?.title ?? '';
    const breach = code.endsWith('.CreditLimitExceeded') || code.endsWith('.CreditApprovalRequired');

    if (!breach) {
      return false;
    }

    const detail = err?.error?.detail ?? this.translate.instant('credit.breach.overLimit');

    if (this.canOverride()) {
      const overridden = await this.confirm.confirm({
        title: this.translate.instant('credit.breach.exceededTitle'),
        message: `${detail} ${this.translate.instant('credit.breach.overridePrompt')}`,
        confirmLabel: this.translate.instant('credit.breach.override'),
        variant: 'danger',
      });

      if (overridden) {
        retryWithOverride().subscribe({
          next: () => {
            this.toast.success(this.translate.instant('credit.breach.overridden'));
            onDone();
          },
          error: (e) => this.toast.error(e?.error?.detail ?? this.translate.instant('credit.breach.overrideFailed')),
        });
        return true;
      }
    }

    if (code.endsWith('.CreditApprovalRequired')) {
      const request = await this.confirm.confirm({
        title: this.translate.instant('credit.breach.approvalTitle'),
        message: `${detail} ${this.translate.instant('credit.breach.approvalPrompt')}`,
        confirmLabel: this.translate.instant('credit.breach.requestApproval'),
      });

      if (request) {
        this.credit.requestApproval(documentType, documentId, crypto.randomUUID()).subscribe({
          next: () => this.toast.success(this.translate.instant('credit.breach.approvalRequested')),
          error: (e) => this.toast.error(e?.error?.detail ?? this.translate.instant('credit.breach.approvalFailed')),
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
