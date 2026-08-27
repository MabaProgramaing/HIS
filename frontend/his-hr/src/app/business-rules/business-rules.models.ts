export interface BusinessRuleAction {
  actionType: string;
  value: string;
}

export interface BusinessRuleDefinition {
  id: string;
  key: string;
  name: string;
  category: string;
  conditionJson: string;
  actionsJson: string;
  priority: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  isActive: boolean;
  version: number;
  createdAt: string;
}

export interface CreateBusinessRuleDefinitionRequest {
  key: string;
  name: string;
  category: string;
  conditionJson: string;
  actionsJson: string;
  priority: number;
  effectiveFrom: string;
  effectiveTo: string | null;
}

export interface UpdateBusinessRuleDefinitionRequest {
  name: string;
  category: string;
  conditionJson: string;
  actionsJson: string;
  priority: number;
  effectiveFrom: string;
  effectiveTo: string | null;
}
