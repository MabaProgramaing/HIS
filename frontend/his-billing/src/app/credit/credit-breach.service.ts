import { Injectable, computed, inject } from '@angular/core';
import { AuthService, ConfirmDialogService, ToastService } from '@greenland/his-shared';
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

    const detail = err?.error?.detail ?? 'This document is over the customer credit limit.';

    if (this.canOverride()) {
      const overridden = await this.confirm.confirm({
        title: 'Credit limit exceeded',
        message: `${detail} Override the limit? The override is recorded against your name.`,
        confirmLabel: 'Override',
        variant: 'danger',
      });

      if (overridden) {
        retryWithOverride().subscribe({
          next: () => {
            this.toast.success('Credit limit overridden.');
            onDone();
          },
          error: (e) => this.toast.error(e?.error?.detail ?? 'Override failed.'),
        });
        return true;
      }
    }

    if (code.endsWith('.CreditApprovalRequired')) {
      const request = await this.confirm.confirm({
        title: 'Credit approval required',
        message: `${detail} Send it to the credit approval workflow?`,
        confirmLabel: 'Request approval',
      });

      if (request) {
        this.credit.requestApproval(documentType, documentId, crypto.randomUUID()).subscribe({
          next: () => this.toast.success('Credit approval requested. Try again once it is approved.'),
          error: (e) => this.toast.error(e?.error?.detail ?? 'Failed to request credit approval.'),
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
