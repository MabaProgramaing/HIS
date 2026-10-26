import type { FieldRule } from '../../../contracts/rule';

/**
 * A rule depending (even transitively) on its own target is a cycle -- it would never reach a
 * stable resolved state. Thrown eagerly, at setup time, rather than left to recompute forever.
 */
export function detectRuleCycles(rules: readonly FieldRule[]): void {
  const dependsOnByTarget = new Map<string, string[]>();

  for (const rule of rules) {
    const existing = dependsOnByTarget.get(rule.targetKey) ?? [];
    dependsOnByTarget.set(rule.targetKey, [...existing, ...rule.dependsOn]);
  }

  for (const target of dependsOnByTarget.keys()) {
    if (hasCycle(target, dependsOnByTarget, new Set())) {
      throw new Error(`Cyclic field rule dependency detected involving "${target}".`);
    }
  }
}

function hasCycle(key: string, graph: ReadonlyMap<string, readonly string[]>, visiting: Set<string>): boolean {
  if (visiting.has(key)) {
    return true;
  }

  const dependsOn = graph.get(key);

  if (!dependsOn) {
    return false;
  }

  visiting.add(key);

  for (const dependency of dependsOn) {
    if (hasCycle(dependency, graph, visiting)) {
      return true;
    }
  }

  visiting.delete(key);
  return false;
}
