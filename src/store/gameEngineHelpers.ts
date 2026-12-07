/**
 * gameEngineHelpers.ts
 * Helpers puros extraídos de gameEngine.ts para reducir el tamaño del hook principal
 * y facilitar pruebas unitarias de snapshots, decisiones barriales e hidratación multijugador.
 */

import {
  Character,
  CooperativeChatMessage,
  NeighborhoodDecision,
  PlayerContributionStats,
  RoundPerformanceSnapshot,
  Tile,
  TurnCommonsSnapshot,
  UnexpectedCrisisEvent
} from '../types/game';
import { UNEXPECTED_CRISIS_TEMPLATES } from '../utils/crisisEngine';
import { DEFAULT_REFERENDUM_REQUIRED_TRUST } from '../utils/reputation';

export function createInitialPlayerStats(
  players: Character[]
): Record<string, PlayerContributionStats> {
  const stats: Record<string, PlayerContributionStats> = {};
  players.forEach(p => {
    stats[p.id] = {
      playerId: p.id,
      playerName: p.name,
      color: p.color,
      commonsUnlocked: 0,
      publicsUnlocked: 0,
      cooperativeActions: 0,
      wellnessInvested: 0,
      totalResourcesEarned: p.wellness + p.legitimacy
    };
  });
  return stats;
}

export function buildRoundSnapshot(
  round: number,
  players: Character[],
  tiles: Tile[],
  playerStats: Record<string, PlayerContributionStats>
): RoundPerformanceSnapshot {
  const commonCount = tiles.filter(
    t => t.state === 'COMMON' || t.category === 'INALIENABLE_COMMON'
  ).length;
  const publicCount = tiles.filter(t => t.state === 'PUBLIC').length;
  const privateCount = tiles.filter(t => t.state === 'PRIVATE').length;

  return {
    round,
    commonCount,
    publicCount,
    privateCount,
    players: players.map(p => {
      const st = playerStats[p.id];
      return {
        playerId: p.id,
        playerName: p.name,
        color: p.color,
        wellness: p.wellness,
        legitimacy: p.legitimacy,
        totalResources: p.wellness + p.legitimacy,
        commonsContributed: st?.commonsUnlocked ?? 0,
        publicsContributed: st?.publicsUnlocked ?? 0,
        cooperativeActions: st?.cooperativeActions ?? 0
      };
    })
  };
}

export function upsertRoundSnapshot(
  history: RoundPerformanceSnapshot[] | undefined,
  snapshot: RoundPerformanceSnapshot
): RoundPerformanceSnapshot[] {
  const base = history ? [...history] : [];
  const idx = base.findIndex(s => s.round === snapshot.round);
  if (idx >= 0) {
    base[idx] = snapshot;
    return base;
  }
  return [...base, snapshot].sort((a, b) => a.round - b.round);
}

export function buildTurnCommonsSnapshot(
  turn: number,
  round: number,
  actorName: string,
  actorColor: string | undefined,
  tiles: Tile[],
  baselineCommonCount?: number,
  eventSummary?: string
): TurnCommonsSnapshot {
  const resourceTiles = tiles.filter(
    t => t.category === 'RESOURCE' || t.category === 'AGORA_ENTRY'
  );
  const commonCount = resourceTiles.filter(t => t.state === 'COMMON').length;
  const publicCount = resourceTiles.filter(t => t.state === 'PUBLIC').length;
  const privateCount = resourceTiles.filter(t => t.state === 'PRIVATE').length;
  const baseCommon = baselineCommonCount ?? commonCount;

  return {
    turn,
    round,
    label: turn === 0 ? 'Inicio' : `T${turn}`,
    actorName,
    actorColor,
    eventSummary,
    commonCount,
    recoveredDelta: commonCount - baseCommon,
    publicCount,
    privateCount,
    totalResourceTiles: resourceTiles.length || 1
  };
}

export function appendTurnSnapshot(
  history: TurnCommonsSnapshot[] | undefined,
  round: number,
  actorName: string,
  actorColor: string | undefined,
  tiles: Tile[],
  eventSummary?: string
): TurnCommonsSnapshot[] {
  const base = history ? [...history] : [];
  const nextTurn = base.length;
  const baselineCommon = base[0]?.commonCount;
  const snap = buildTurnCommonsSnapshot(
    nextTurn,
    round,
    actorName,
    actorColor,
    tiles,
    baselineCommon,
    eventSummary
  );
  return [...base, snap];
}

export function createNeighborhoodReferendumDecision(
  id = `nd_${Date.now()}`,
  votesCast: string[] = []
): NeighborhoodDecision {
  return {
    id,
    i18nKey: 'nd_referendum',
    title: 'Referéndum de Asignación de Espacios Vecinales',
    description:
      'El vecindario convoca una votación in-situ para decidir el destino de los solares y locales comunes. Desplázate a las casillas de Urna habilitadas (Cooperativa [4], Red P2P [14], Centro Social [24], Tienda Ecológica [31]) para emitir tu voto. La confianza vecinal determina el peso de cada voto.',
    targetTileIds: [4, 14, 24, 31],
    votesCast,
    trustAccumulated: 0,
    requiredTrust: DEFAULT_REFERENDUM_REQUIRED_TRUST,
    rewardSummary: '+2 Legitimidad, +2 Bienestar y conversión automática de 1 bien a Común.'
  };
}

export function resolveCrisisFromRemoteRoom(
  crisisId: string | undefined,
  turnsRemaining: number | undefined,
  round: number
): UnexpectedCrisisEvent | null {
  if (!crisisId || !turnsRemaining || turnsRemaining <= 0) return null;
  const tpl = UNEXPECTED_CRISIS_TEMPLATES.find(c => c.id === crisisId);
  if (!tpl) return null;
  return {
    ...tpl,
    turnsRemaining,
    triggeredAtRound: round
  };
}

export function mergeCooperativeChatMessages(
  existing: CooperativeChatMessage[],
  incoming: CooperativeChatMessage[] | undefined,
  maxMessages = 60
): CooperativeChatMessage[] {
  if (!incoming || incoming.length === 0) return existing;
  const seenIds = new Set<string>();
  const seenSignatures = new Set<string>();
  const merged: CooperativeChatMessage[] = [];

  for (const msg of [...existing, ...incoming]) {
    const cleanId = msg.id.trim();
    const signature = `${msg.senderName.trim()}::${msg.text.trim()}`;
    if (seenIds.has(cleanId) || seenSignatures.has(signature)) {
      continue;
    }
    seenIds.add(cleanId);
    seenSignatures.add(signature);
    merged.push(msg);
  }

  return merged.slice(-maxMessages);
}
