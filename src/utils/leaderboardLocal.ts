/**
 * leaderboardLocal.ts
 * Tipos y respaldo local en localStorage para el Leaderboard Global de Commonspoly.
 * Libre de dependencias de Firebase para mantener liviano el bundle inicial.
 */

import { Character, GameEngineState } from '../types/game';
import { CooperativeEfficiencyBreakdown } from './cooperativeEfficiency';

export const LEADERBOARD_COLLECTION = 'leaderboard';
export const LOCAL_BEST_STORAGE_KEY = 'commonspoly_leaderboard_local_best_v1';
export const LEADERBOARD_ALIAS_STORAGE_KEY = 'commonspoly_leaderboard_alias_v1';

export type MatchResultType = 'VICTORY' | 'DRAW' | 'DEFEAT';

export interface LeaderboardMatchSnapshot {
  displayAlias: string;
  leadCharacterId: string;
  efficiencyPct: number;
  boardRecoveryPct: number;
  teamSynergyPct: number;
  tierLabel: string;
  result: MatchResultType;
  round: number;
  commonCount: number;
  totalResourceTiles: number;
  totalCooperativeActions: number;
  playersCount: number;
  teamSummary: string;
}

export interface LeaderboardEntry extends LeaderboardMatchSnapshot {
  uid: string;
  isPublic: true;
  createdAtMs?: number;
  updatedAtMs?: number;
}

export interface LocalBestRecord extends LeaderboardMatchSnapshot {
  achievedAtMs: number;
  pendingSync: boolean;
}

export type LeaderboardSubmissionStatus =
  | { state: 'IDLE' }
  | { state: 'SUBMITTING' }
  | { state: 'CREATED'; entry: LeaderboardEntry }
  | { state: 'UPDATED_RECORD'; entry: LeaderboardEntry; prevEfficiencyPct: number }
  | { state: 'NOT_HIGHER'; existingBestPct: number; matchPct: number }
  | { state: 'SAVED_LOCAL_PENDING'; record: LocalBestRecord }
  | { state: 'ERROR'; message: string };

export function clampLeaderboardInt(value: number, min: number, max: number): number {
  if (!Number.isFinite(value)) return min;
  return Math.max(min, Math.min(max, Math.round(value)));
}

export function sanitizeDisplayAlias(raw: string | undefined): string {
  const cleaned = (raw ?? '').trim().replace(/\s+/g, ' ');
  if (!cleaned) return 'Cooperativa Vecinal';
  return cleaned.slice(0, 48);
}

export function sanitizeCharacterId(raw: string | undefined): string {
  const normalized = (raw ?? 'carolina')
    .toLowerCase()
    .replace(/[^a-z0-9_-]/g, '')
    .slice(0, 32);
  return normalized || 'carolina';
}

export function sanitizeTeamSummary(players: Character[]): string {
  const names = players
    .map(p => p.name.trim().split(' ')[0])
    .filter(Boolean)
    .join(', ');
  const value = names || 'Equipo Cooperativo';
  return value.slice(0, 120);
}

export function loadSavedLeaderboardAlias(): string {
  try {
    return localStorage.getItem(LEADERBOARD_ALIAS_STORAGE_KEY) || '';
  } catch {
    return '';
  }
}

export function saveLeaderboardAlias(alias: string): void {
  try {
    const trimmed = alias.trim().slice(0, 48);
    if (trimmed) {
      localStorage.setItem(LEADERBOARD_ALIAS_STORAGE_KEY, trimmed);
    } else {
      localStorage.removeItem(LEADERBOARD_ALIAS_STORAGE_KEY);
    }
  } catch {
    // Ignorar errores de cuota de almacenamiento local
  }
}

export function buildLeaderboardSnapshotFromMatch(
  breakdown: CooperativeEfficiencyBreakdown,
  result: MatchResultType,
  round: number,
  players: Character[],
  preferredAlias?: string
): LeaderboardMatchSnapshot {
  const leadHuman = players.find(p => p.controller === 'HUMAN') ?? players[0];
  const savedAlias = loadSavedLeaderboardAlias();
  const displayAlias = sanitizeDisplayAlias(
    preferredAlias || savedAlias || (leadHuman ? `Equipo ${leadHuman.name.split(' ')[0]}` : 'Cooperativa Vecinal')
  );

  return {
    displayAlias,
    leadCharacterId: sanitizeCharacterId(leadHuman?.id),
    efficiencyPct: clampLeaderboardInt(breakdown.efficiencyPct, 0, 100),
    boardRecoveryPct: clampLeaderboardInt(breakdown.boardRecoveryPct, 0, 100),
    teamSynergyPct: clampLeaderboardInt(breakdown.teamSynergyPct, 0, 100),
    tierLabel: (breakdown.tierLabel.trim() || 'Transición Parcial').slice(0, 48),
    result,
    round: clampLeaderboardInt(round, 1, 20),
    commonCount: clampLeaderboardInt(breakdown.commonCount, 0, 40),
    totalResourceTiles: clampLeaderboardInt(breakdown.totalResourceTiles, 1, 40),
    totalCooperativeActions: clampLeaderboardInt(breakdown.totalCooperativeActions, 0, 9999),
    playersCount: clampLeaderboardInt(players.length, 2, 8),
    teamSummary: sanitizeTeamSummary(players)
  };
}

export function isRecordBetter(
  candidate: Pick<LeaderboardMatchSnapshot, 'efficiencyPct' | 'round' | 'totalCooperativeActions'>,
  existing: Pick<LeaderboardMatchSnapshot, 'efficiencyPct' | 'round' | 'totalCooperativeActions'>
): boolean {
  if (candidate.efficiencyPct !== existing.efficiencyPct) {
    return candidate.efficiencyPct > existing.efficiencyPct;
  }
  if (candidate.round !== existing.round) {
    return candidate.round < existing.round;
  }
  return candidate.totalCooperativeActions > existing.totalCooperativeActions;
}

export function sortLeaderboardEntries(entries: LeaderboardEntry[]): LeaderboardEntry[] {
  return [...entries].sort((a, b) => {
    if (b.efficiencyPct !== a.efficiencyPct) return b.efficiencyPct - a.efficiencyPct;
    if (a.round !== b.round) return a.round - b.round;
    if (b.totalCooperativeActions !== a.totalCooperativeActions) {
      return b.totalCooperativeActions - a.totalCooperativeActions;
    }
    return (a.updatedAtMs ?? 0) - (b.updatedAtMs ?? 0);
  });
}

export function loadLocalBestRecord(): LocalBestRecord | null {
  try {
    const raw = localStorage.getItem(LOCAL_BEST_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<LocalBestRecord>;
    if (typeof parsed.efficiencyPct !== 'number' || typeof parsed.round !== 'number') {
      return null;
    }
    return {
      displayAlias: sanitizeDisplayAlias(parsed.displayAlias),
      leadCharacterId: sanitizeCharacterId(parsed.leadCharacterId),
      efficiencyPct: clampLeaderboardInt(parsed.efficiencyPct, 0, 100),
      boardRecoveryPct: clampLeaderboardInt(parsed.boardRecoveryPct ?? 0, 0, 100),
      teamSynergyPct: clampLeaderboardInt(parsed.teamSynergyPct ?? 0, 0, 100),
      tierLabel: (parsed.tierLabel || 'Transición Parcial').slice(0, 48),
      result:
        parsed.result === 'VICTORY' || parsed.result === 'DRAW' || parsed.result === 'DEFEAT'
          ? parsed.result
          : 'DRAW',
      round: clampLeaderboardInt(parsed.round, 1, 20),
      commonCount: clampLeaderboardInt(parsed.commonCount ?? 0, 0, 40),
      totalResourceTiles: clampLeaderboardInt(parsed.totalResourceTiles ?? 22, 1, 40),
      totalCooperativeActions: clampLeaderboardInt(parsed.totalCooperativeActions ?? 0, 0, 9999),
      playersCount: clampLeaderboardInt(parsed.playersCount ?? 4, 2, 8),
      teamSummary: (parsed.teamSummary || 'Equipo Cooperativo').slice(0, 120),
      achievedAtMs: typeof parsed.achievedAtMs === 'number' ? parsed.achievedAtMs : Date.now(),
      pendingSync: Boolean(parsed.pendingSync)
    };
  } catch {
    return null;
  }
}

export function saveLocalBestRecordIfBetter(
  snapshot: LeaderboardMatchSnapshot,
  pendingSync: boolean
): { record: LocalBestRecord; improved: boolean } {
  const existing = loadLocalBestRecord();
  if (!existing || isRecordBetter(snapshot, existing)) {
    const nextRecord: LocalBestRecord = {
      ...snapshot,
      achievedAtMs: Date.now(),
      pendingSync
    };
    try {
      localStorage.setItem(LOCAL_BEST_STORAGE_KEY, JSON.stringify(nextRecord));
    } catch {
      // Ignorar errores de cuota
    }
    return { record: nextRecord, improved: true };
  }
  return { record: existing, improved: false };
}

export function markLocalBestSynced(syncedSnapshot?: LeaderboardMatchSnapshot): LocalBestRecord | null {
  const existing = loadLocalBestRecord();
  const base = syncedSnapshot
    ? {
        ...syncedSnapshot,
        achievedAtMs: existing?.achievedAtMs ?? Date.now(),
        pendingSync: false
      }
    : existing
    ? { ...existing, pendingSync: false }
    : null;

  if (!base) return null;
  try {
    localStorage.setItem(LOCAL_BEST_STORAGE_KEY, JSON.stringify(base));
  } catch {
    // Ignorar errores de cuota
  }
  return base;
}

export function formatLeaderboardResultLabel(result: GameEngineState['gameResult'] | MatchResultType): string {
  switch (result) {
    case 'VICTORY':
      return 'Victoria Común';
    case 'DRAW':
      return 'Empate Social';
    case 'DEFEAT':
    default:
      return 'Avance Privado';
  }
}
