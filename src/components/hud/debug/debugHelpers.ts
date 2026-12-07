/**
 * debugHelpers.ts
 * Tipos y utilidades visuales compartidas para las pestañas modulares de EconomyDebugHUD.
 */

import type {
  BoardDangerZoneTier,
  GoodState,
  SpeculatorActionKind
} from '../../../types/game';
import type {
  SpeculatorIntendedTarget,
  SpeculatorPathStep
} from '../../../utils/economyDebugMetrics';
import type { TranslationDict } from '../../../i18n/types';

export type DebugTab = 'SPECULATION' | 'TILES' | 'BALANCE' | 'SIMULATOR' | 'LOG' | 'BOTS';
export type EventLogFilter = 'ALL' | 'SPECULATOR' | 'TILES' | 'GLOBAL' | 'ACTION';
export type SpecActionFilter = 'ALL' | 'BUY' | 'VANDALIZE' | 'ATTACK' | 'MOVE';
export type TileFilter = 'ALL' | 'COMMON' | 'PUBLIC' | 'PRIVATE' | 'THREATENED';
export type TileSort = 'IMPACT' | 'COST_ASC' | 'THREAT';

export function getDifficultyLabel(difficulty: string, setup: TranslationDict['setup']): string {
  if (difficulty === 'MAD_MAX') return setup.diffMadMax;
  if (difficulty === 'COMUNLANDIA') return setup.diffComunlandia;
  return setup.diffTransition;
}

export function getStateLabel(
  tileState: GoodState,
  isInalienable: boolean,
  common: TranslationDict['common']
): string {
  if (isInalienable) return common.inalienable;
  if (tileState === 'COMMON') return common.common;
  if (tileState === 'PUBLIC') return common.public;
  return common.private;
}

export function getStateTextClass(tileState: GoodState, isInalienable: boolean): string {
  if (isInalienable) return 'text-pink-300';
  if (tileState === 'COMMON') return 'text-emerald-300';
  if (tileState === 'PUBLIC') return 'text-sky-300';
  return 'text-rose-300';
}

export function getRiskSeverityStyle(
  pct: number,
  debug: TranslationDict['debug']
): {
  label: string;
  textClass: string;
  barClass: string;
} {
  if (pct >= 45) {
    return { label: debug.riskCritical, textClass: 'text-rose-300', barClass: 'bg-rose-400' };
  }
  if (pct >= 20) {
    return { label: debug.riskHigh, textClass: 'text-amber-300', barClass: 'bg-amber-400' };
  }
  if (pct > 0) {
    return { label: debug.riskMod, textClass: 'text-sky-300', barClass: 'bg-sky-400' };
  }
  return { label: debug.riskNone, textClass: 'text-emerald-300', barClass: 'bg-emerald-400' };
}

export function getIntendedTargetLabel(target: SpeculatorIntendedTarget): {
  tag: string;
  toneClass: string;
} {
  if (target.reason === 'IN_RANGE_ATTACK') {
    return {
      tag: `Ataque a ${target.targetPlayerName} (${target.probabilityPct}%)`,
      toneClass: 'text-rose-300'
    };
  }
  if (target.reason === 'BLOCKED_MUTUAL_PROTECTION') {
    return {
      tag: `Bloqueado por ${target.targetPlayerName}`,
      toneClass: 'text-emerald-300'
    };
  }
  if (target.reason === 'NEAREST_ISOLATED_CHASE') {
    return {
      tag: `Próximo alcance a ${target.targetPlayerName} (+${target.distance})`,
      toneClass: 'text-amber-300'
    };
  }
  return {
    tag: 'Media esperada 1d6 (+3)',
    toneClass: 'text-slate-300'
  };
}

export function getStepOutcomeText(step: SpeculatorPathStep): {
  label: string;
  toneClass: string;
} {
  if (step.outcome === 'VULNERABLE_PLAYER') {
    return {
      label: `Ataca: ${step.occupantNames[0]}${step.supersededByPriorAttack ? ' (sup.)' : ''}`,
      toneClass: 'text-rose-300'
    };
  }
  if (step.outcome === 'MUTUAL_PROTECTION') {
    return {
      label: `Protegida (${step.occupantNames.length})`,
      toneClass: 'text-emerald-300'
    };
  }
  if (step.outcome === 'RESOURCE_TILE') {
    if (step.tileState === 'COMMON') return { label: 'Bien Común', toneClass: 'text-emerald-300' };
    if (step.tileState === 'PUBLIC') return { label: 'Bien Público', toneClass: 'text-sky-300' };
    return { label: 'Bien Privado', toneClass: 'text-slate-400' };
  }
  return { label: 'Casilla Especial', toneClass: 'text-slate-400' };
}

export function getDangerTierStyle(
  tier: BoardDangerZoneTier,
  debug: TranslationDict['debug']
): {
  label: string;
  textClass: string;
  swatchClass: string;
} {
  if (tier === 'CRITICAL') {
    return { label: debug.critical, textClass: 'text-rose-300', swatchClass: 'bg-rose-500' };
  }
  if (tier === 'HIGH') {
    return { label: debug.high, textClass: 'text-orange-300', swatchClass: 'bg-orange-500' };
  }
  if (tier === 'PROTECTED') {
    return { label: debug.protectedLbl, textClass: 'text-emerald-300', swatchClass: 'bg-emerald-500' };
  }
  return { label: debug.moderate, textClass: 'text-amber-300', swatchClass: 'bg-amber-400' };
}

export function getSpecActionBadgeMeta(
  kind: SpeculatorActionKind,
  debug: TranslationDict['debug']
): { label: string; badgeClass: string; cardClass: string } {
  switch (kind) {
    case 'BUY_TILE':
      return {
        label: debug.specLogKindBuy ?? 'COMPRA',
        badgeClass: 'bg-rose-500/25 border-rose-500/60 text-rose-200',
        cardClass: 'bg-rose-950/35 border-rose-800/60'
      };
    case 'VANDALIZE_TILE':
      return {
        label: debug.specLogKindVandal ?? 'VANDALISMO',
        badgeClass: 'bg-amber-500/25 border-amber-500/60 text-amber-200',
        cardClass: 'bg-amber-950/35 border-amber-800/60'
      };
    case 'DETAIN_PLAYER':
      return {
        label: debug.specLogKindDetain ?? 'DETENCIÓN',
        badgeClass: 'bg-red-600/30 border-red-500/70 text-red-200',
        cardClass: 'bg-red-950/40 border-red-800/60'
      };
    case 'ATTACK_PLAYER':
      return {
        label: debug.specLogKindAttack ?? 'ATAQUE',
        badgeClass: 'bg-orange-500/25 border-orange-500/60 text-orange-200',
        cardClass: 'bg-orange-950/30 border-orange-800/60'
      };
    case 'BLOCKED':
      return {
        label: debug.specLogKindBlocked ?? 'BLOQUEO',
        badgeClass: 'bg-emerald-500/20 border-emerald-500/60 text-emerald-200',
        cardClass: 'bg-emerald-950/25 border-emerald-800/50'
      };
    case 'MOVE':
    default:
      return {
        label: debug.specLogKindMove ?? 'AVANCE',
        badgeClass: 'bg-slate-800 border-slate-700 text-slate-300',
        cardClass: 'bg-slate-900/90 border-slate-800'
      };
  }
}
