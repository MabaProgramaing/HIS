export interface PostingRule {
  id: string;
  event: string;
  debitAccountId: string | null;
  debitAccountCode: string | null;
  creditAccountId: string | null;
  creditAccountCode: string | null;
  taxAccountId: string | null;
  taxAccountCode: string | null;
  isActive: boolean;
}

export interface PostingRuleEventType {
  event: string;
  description: string;
}

export interface CreatePostingRuleRequest {
  event: string;
  debitAccountId: string | null;
  creditAccountId: string | null;
  taxAccountId: string | null;
}

export interface UpdatePostingRuleRequest {
  debitAccountId: string | null;
  creditAccountId: string | null;
  taxAccountId: string | null;
}
