export type AccountType = 'Asset' | 'Liability' | 'Equity' | 'Revenue' | 'Expense';

export type NormalBalance = 'Debit' | 'Credit';

export interface Account {
  id: string;
  code: string;
  name: string;
  type: AccountType;
  normalBalance: NormalBalance;
  isPostingAccount: boolean;
  parentAccountId: string | null;
  isActive: boolean;
}

export interface CreateAccountRequest {
  code: string;
  name: string;
  type: AccountType;
  isPostingAccount: boolean;
  parentAccountId: string | null;
}

export const ACCOUNT_TYPES: AccountType[] = ['Asset', 'Liability', 'Equity', 'Revenue', 'Expense'];
