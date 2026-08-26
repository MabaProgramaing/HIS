export type AccountType = 'Asset' | 'Liability' | 'Equity' | 'Revenue' | 'Expense';

export type NormalBalance = 'Debit' | 'Credit';

export type CashFlowCategory = 'Operating' | 'Investing' | 'Financing';

export interface Account {
  id: string;
  code: string;
  name: string;
  type: AccountType;
  normalBalance: NormalBalance;
  isPostingAccount: boolean;
  parentAccountId: string | null;
  isActive: boolean;
  isCashAccount: boolean;
  cashFlowCategory: CashFlowCategory | null;
}

export interface CreateAccountRequest {
  code: string;
  name: string;
  type: AccountType;
  isPostingAccount: boolean;
  parentAccountId: string | null;
  isCashAccount?: boolean;
  cashFlowCategory?: CashFlowCategory | null;
}

export interface ReclassifyAccountCashFlowRequest {
  isCashAccount: boolean;
  cashFlowCategory: CashFlowCategory | null;
}

export const ACCOUNT_TYPES: AccountType[] = ['Asset', 'Liability', 'Equity', 'Revenue', 'Expense'];

export const CASH_FLOW_CATEGORIES: CashFlowCategory[] = ['Operating', 'Investing', 'Financing'];
