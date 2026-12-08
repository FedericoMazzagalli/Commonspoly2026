/**
 * multiplayerRooms.ts
 * Servicio de Salas Multijugador Cooperativas Online en Firebase Firestore.
 * Arquitectura host-autoritativa con latido (heartbeat), migración automática de anfitrión,
 * respaldo por bot ante desconexión y listas/mapas nativos alineados con firebase-blueprint.json y firestore.rules.
 */

import {
  collection,
  doc,
  getDoc,
  getDocs,
  limit,
  onSnapshot,
  query,
  serverTimestamp,
  setDoc,
  Timestamp,
  updateDoc,
  where,
  type Unsubscribe
} from 'firebase/firestore';
import { db, handleFirestoreError, OperationType, type User } from '../firebase';
import { OFFICIAL_CHARACTERS, createInitialCharacter } from '../data/characters';
import { INITIAL_TILES, applyInitialDifficultyToTiles } from '../data/tiles';
import {
  Character,
  CharacterSkills,
  CooperativeChatMessage,
  DifficultyLevel,
  DynamicWeatherEvent,
  DynamicWeatherEventKind,
  GameEngineState,
  GamePhase,
  GoodState,
  NeighborhoodDecision,
  RulesetMode,
  SetupInitialRolls,
  Speculator,
  WeatherMode
} from '../types/game';

export const ROOMS_COLLECTION = 'rooms';
export const ROOM_ACTIONS_SUBCOLLECTION = 'actions';
export const HOST_HEARTBEAT_STALE_MS = 25000;
export const HOST_HEARTBEAT_INTERVAL_MS = 10000;

export type RoomStatus = 'WAITING' | 'PLAYING' | 'FINISHED';
export type CompactTileState = 'PRIVATE' | 'PUBLIC' | 'COMMON' | 'NONE';

export type MultiplayerActionType =
  | 'ROLL_DICE'
  | 'UNLOCK_TILE'
  | 'PASS_TILE'
  | 'TRY_AGORA'
  | 'STAY_AGORA'
  | 'RESOLVE_CARD'
  | 'ACK_GLOBAL_CARD'
  | 'AGORA_INSURRECTION'
  | 'OPEN_DETENTION_RESCUE'
  | 'DETENTION_RESCUE'
  | 'TRAGEDY_SELECT'
  | 'BUREAUCRACY_TRANSFORM'
  | 'CROWDFUND_DONATE'
  | 'OPEN_NEIGHBORHOOD_DECISION'
  | 'NEIGHBORHOOD_VOTE'
  | 'CLOSE_MODAL'
  | 'RESCUE_PLAYER'
  | 'RECLAIM_SEAT'
  | 'CHAT';

export interface MultiplayerMember {
  uid: string;
  displayAlias: string;
  characterId: string;
  ready: boolean;
  isHost: boolean;
}

export interface CompactRoomPlayer {
  id: string;
  name: string;
  color: string;
  controller: 'HUMAN' | 'BOT';
  wellness: number;
  legitimacy: number;
  position: number;
  isDetained: boolean;
  detentionRoundsLeft: number;
  inAgora: boolean;
  roundsInAgora: number;
  skills?: CharacterSkills;
  neighborhoodReputation?: number;
}

export interface CompactRoomSpeculator {
  id: number;
  name: string;
  position: number;
  color: string;
}

export interface MultiplayerRoom {
  roomId: string;
  roomCode: string;
  hostUid: string;
  hostHeartbeatAtMs?: number;
  status: RoomStatus;
  isPublic: boolean;
  difficulty: DifficultyLevel;
  rulesetMode: RulesetMode;
  maxPlayers: number;
  memberUids: string[];
  members: MultiplayerMember[];
  disconnectedUids: string[];
  stateVersion: number;
  phase: GamePhase;
  round: number;
  activePlayerIndex: number;
  currentDiceRoll: number;
  activeModal: string;
  currentGlobalCardId: string;
  currentSituationCardId: string;
  weatherMode: WeatherMode;
  weatherIntensityPct: number;
  activeCrisisId: string;
  activeCrisisTurns: number;
  activeDecisionId: string;
  activeDecisionVotesCount: number;
  hasActiveDecisionVoteDetails?: boolean;
  activeDecisionVoterIds?: string[];
  activeDecisionTrustAccumulated?: number;
  activeDecisionRequiredTrust?: number;
  hasActiveWeatherEventDetails?: boolean;
  activeWeatherEvent?: DynamicWeatherEvent | null;
  turnsSinceLastWeatherEvent?: number;
  lastWeatherKind?: DynamicWeatherEventKind | null;
  turnsSinceLastCrisis?: number;
  lastCrisisId?: string;
  weatherEventFrequencyMultiplier?: number;
  weatherMinCooldownTurns?: number;
  recentChats: string[];
  playersSummary: CompactRoomPlayer[];
  speculatorsSummary: CompactRoomSpeculator[];
  tileStates: CompactTileState[];
  gameResult: 'NONE' | 'VICTORY' | 'DRAW' | 'DEFEAT';
  gameResultDetails: string;
  createdAtMs?: number;
  updatedAtMs?: number;
}

export interface MultiplayerActionIntent {
  actionId: string;
  uid: string;
  hostUid: string;
  displayAlias: string;
  actionType: MultiplayerActionType;
  payloadText: string;
  targetRound: number;
  processed: boolean;
  createdAtMs?: number;
}

function clampInt(val: number, min: number, max: number): number {
  if (!Number.isFinite(val)) return min;
  return Math.max(min, Math.min(max, Math.round(val)));
}

function sanitizeAlias(raw: string | undefined): string {
  const cleaned = (raw ?? '').trim().replace(/\s+/g, ' ');
  return (cleaned || 'Activista').slice(0, 32);
}

function sanitizeCharId(raw: string | undefined): string {
  const cleaned = (raw ?? 'carolina').toLowerCase().replace(/[^a-z0-9_-]/g, '').slice(0, 32);
  return OFFICIAL_CHARACTERS.some(c => c.id === cleaned) ? cleaned : 'carolina';
}

function normalizeWeatherMode(raw: unknown): WeatherMode {
  return raw === 'RAIN' || raw === 'SNOW' || raw === 'SUNNY' ? raw : 'AUTO';
}

function generateRoomCode(): string {
  const alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  let code = '';
  for (let i = 0; i < 6; i++) {
    code += alphabet[Math.floor(Math.random() * alphabet.length)];
  }
  return code;
}

function toMillis(ts: unknown): number | undefined {
  if (ts instanceof Timestamp) return ts.toMillis();
  if (ts && typeof ts === 'object' && 'toMillis' in ts && typeof (ts as { toMillis: () => number }).toMillis === 'function') {
    return (ts as { toMillis: () => number }).toMillis();
  }
  return undefined;
}

export function serializeRoomChatLine(msg: CooperativeChatMessage): string {
  const cleanId = (msg.id || `c_${Date.now()}`).replace(/[|\n\r[\]]/g, '').slice(0, 28);
  const cleanTs = (msg.timestamp || '').replace(/[|\n\r[\]]/g, '').slice(0, 10);
  const cleanSender = (msg.senderName || 'Comunidad').replace(/[|\n\r:[\]]/g, '').trim().slice(0, 24) || 'Comunidad';
  const cleanText = (msg.text || '').replace(/[\n\r]+/g, ' ').trim();
  if (!cleanText) return '';
  return `[${cleanId}|${cleanTs}] ${cleanSender}: ${cleanText}`.slice(0, 180);
}

export function parseRoomChatLines(
  recentChats: string[],
  players: Character[],
  round: number
): CooperativeChatMessage[] {
  const parsed: CooperativeChatMessage[] = [];
  recentChats.forEach((rawLine, idx) => {
    const line = rawLine.trim();
    if (!line) return;
    const structuredMatch = /^\[([^|\]]+)\|([^\]]*)\]\s*([^:]+):\s*(.*)$/.exec(line);
    if (structuredMatch) {
      const [, id, ts, senderRaw, text] = structuredMatch;
      const senderName = senderRaw.trim() || 'Comunidad';
      const matched = players.find(p => p.name === senderName);
      parsed.push({
        id: id.trim(),
        senderName,
        senderColor: matched?.color ?? '#14b8a6',
        controller: matched?.controller ?? 'HUMAN',
        text: text.trim(),
        round,
        timestamp: ts.trim()
      });
      return;
    }

    const colonIdx = line.indexOf(':');
    const senderName = colonIdx > 0 ? line.slice(0, colonIdx).trim() : 'Comunidad';
    const text = colonIdx > 0 ? line.slice(colonIdx + 1).trim() : line;
    const matched = players.find(p => p.name === senderName);
    parsed.push({
      id: `remote_chat_${round}_${idx}_${senderName}`,
      senderName,
      senderColor: matched?.color ?? '#14b8a6',
      controller: matched?.controller ?? 'HUMAN',
      text,
      round,
      timestamp: ''
    });
  });
  return parsed;
}

export function buildSetupRollsForDifficulty(
  difficulty: DifficultyLevel,
  rulesetMode: RulesetMode = 'EXPANDED'
): SetupInitialRolls {
  if (difficulty === 'MAD_MAX') {
    return {
      health: 2,
      urban: 2,
      knowledge: 3,
      environment: 2,
      totalSum: 9,
      difficulty,
      speculatorsCount: 1,
      rulesetMode
    };
  }
  if (difficulty === 'COMUNLANDIA') {
    return {
      health: 5,
      urban: 4,
      knowledge: 5,
      environment: 4,
      totalSum: 18,
      difficulty,
      speculatorsCount: 3,
      rulesetMode
    };
  }
  return {
    health: 3,
    urban: 3,
    knowledge: 4,
    environment: 4,
    totalSum: 14,
    difficulty: 'EN_TRANSICION',
    speculatorsCount: 2,
    rulesetMode
  };
}

export function serializeTilesToArray(tiles: GameEngineState['tiles']): CompactTileState[] {
  const arr: CompactTileState[] = [];
  for (let i = 0; i < 40; i++) {
    const t = tiles.find(tile => tile.id === i);
    const st = t?.state;
    if (st === 'COMMON' || st === 'PUBLIC' || st === 'PRIVATE') {
      arr.push(st);
    } else {
      arr.push('NONE');
    }
  }
  return arr;
}

export function tileArrayToStateMap(tileStates: CompactTileState[]): Record<string, GoodState> {
  const map: Record<string, GoodState> = {};
  tileStates.forEach((st, idx) => {
    if (st === 'COMMON' || st === 'PUBLIC' || st === 'PRIVATE') {
      map[String(idx)] = st;
    }
  });
  return map;
}

export function serializePlayersSummary(players: Character[]): CompactRoomPlayer[] {
  return players.slice(0, 8).map(p => ({
    id: sanitizeCharId(p.id),
    name: p.name.slice(0, 40),
    color: p.color.slice(0, 16),
    controller: p.controller,
    wellness: clampInt(p.wellness, 0, 99),
    legitimacy: clampInt(p.legitimacy, 0, 99),
    position: clampInt(p.position, 0, 100),
    isDetained: Boolean(p.isDetained),
    detentionRoundsLeft: clampInt(p.detentionRoundsLeft, 0, 10),
    inAgora: Boolean(p.inAgora),
    roundsInAgora: clampInt(p.roundsInAgora, 0, 10),
    skills: {
      care: clampInt(p.skills.care, 0, 6),
      occupy: clampInt(p.skills.occupy, 0, 6),
      share: clampInt(p.skills.share, 0, 6),
      regenerate: clampInt(p.skills.regenerate, 0, 6)
    },
    neighborhoodReputation: clampInt(p.neighborhoodReputation ?? 0, -20, 20)
  }));
}

export function rehydrateCharactersFromRoom(playersSummary: CompactRoomPlayer[]): Character[] {
  return playersSummary.map(ps => {
    const base = OFFICIAL_CHARACTERS.find(c => c.id === ps.id) || OFFICIAL_CHARACTERS[0];
    const hydrated = createInitialCharacter(base, ps.controller);
    return {
      ...hydrated,
      wellness: ps.wellness,
      legitimacy: ps.legitimacy,
      position: ps.position,
      isDetained: ps.isDetained,
      detentionRoundsLeft: ps.detentionRoundsLeft,
      inAgora: ps.inAgora,
      roundsInAgora: ps.roundsInAgora,
      skills: ps.skills ? { ...ps.skills } : hydrated.skills,
      neighborhoodReputation: ps.neighborhoodReputation ?? hydrated.neighborhoodReputation
    };
  });
}

export function serializeSpeculatorsSummary(speculators: Speculator[]): CompactRoomSpeculator[] {
  return speculators.slice(0, 3).map(s => ({
    id: clampInt(s.id, 1, 3),
    name: s.name.slice(0, 40),
    position: clampInt(s.position, 0, 39),
    color: (s.color || '#FFFFFF').slice(0, 16)
  }));
}

const DYNAMIC_WEATHER_KINDS: DynamicWeatherEventKind[] = [
  'DROUGHT', 'TORRENTIAL_RAIN', 'HEATWAVE', 'FROST_WAVE', 'SOLAR_BLOOM'
];
const WEATHER_TYPES = ['RAIN', 'SNOW', 'SUNNY', 'DROUGHT', 'TEMPERATE'] as const;
const WEATHER_GOODS = ['HEALTH', 'URBAN', 'KNOWLEDGE', 'ENVIRONMENT'] as const;

function finiteNumber(value: unknown, fallback: number): number {
  return typeof value === 'number' && Number.isFinite(value) ? value : fallback;
}

function sanitizeDynamicWeatherEvent(raw: unknown): DynamicWeatherEvent | null {
  if (!raw || typeof raw !== 'object') return null;
  const row = raw as Record<string, unknown>;
  if (typeof row.id !== 'string' || !row.id || row.id.length > 64 ||
      !DYNAMIC_WEATHER_KINDS.includes(row.kind as DynamicWeatherEventKind) ||
      !(WEATHER_TYPES as readonly unknown[]).includes(row.weatherType) ||
      (row.severity !== 'HAZARD' && row.severity !== 'WARNING' && row.severity !== 'BENEFICIAL') ||
      typeof row.title !== 'string' || !row.title.trim() || row.title.length > 64)
    return null;

  const tileIds = Array.isArray(row.affectedTileIds)
    ? row.affectedTileIds.filter((v): v is number =>
        typeof v === 'number' && Number.isInteger(v) && v >= 0 && v < 40).slice(0, 5)
    : [];
  const tileNames = Array.isArray(row.affectedTileNames)
    ? row.affectedTileNames.filter((v): v is string => typeof v === 'string').slice(0, 5).map(v => v.slice(0, 40))
    : [];
  const goods = Array.isArray(row.affectedGoodTypes)
    ? row.affectedGoodTypes.filter((v): v is typeof WEATHER_GOODS[number] =>
        (WEATHER_GOODS as readonly unknown[]).includes(v)).slice(0, 4)
    : [];
  const turnsRemaining = clampInt(finiteNumber(row.turnsRemaining, 0), 0, 20);
  const totalTurns = clampInt(finiteNumber(row.totalTurns, 0), 1, 20);
  if (tileIds.length < 1 || tileNames.length !== tileIds.length ||
      new Set(tileIds).size !== tileIds.length ||
      turnsRemaining < 1 || totalTurns < turnsRemaining)
    return null;

  return {
    id: row.id,
    kind: row.kind as DynamicWeatherEventKind,
    weatherType: row.weatherType as DynamicWeatherEvent['weatherType'],
    title: row.title.slice(0, 64),
    description: typeof row.description === 'string' ? row.description.slice(0, 240) : '',
    alertMessage: typeof row.alertMessage === 'string' ? row.alertMessage.slice(0, 180) : '',
    affectedTileIds: tileIds,
    affectedTileNames: tileNames,
    affectedGoodTypes: [...new Set(goods)],
    unlockCostDelta: clampInt(finiteNumber(row.unlockCostDelta, 0), -6, 6),
    resourceYieldDelta: clampInt(finiteNumber(row.resourceYieldDelta, 0), -3, 3),
    turnsRemaining,
    totalTurns,
    severity: row.severity,
    triggeredAtRound: clampInt(finiteNumber(row.triggeredAtRound, 1), 1, 20)
  };
}

function serializeDynamicWeatherEvent(event: DynamicWeatherEvent | null | undefined): DynamicWeatherEvent | null {
  return event ? {
    ...event,
    id: event.id.slice(0, 64),
    title: event.title.slice(0, 64),
    description: event.description.slice(0, 240),
    alertMessage: event.alertMessage.slice(0, 180),
    affectedTileIds: event.affectedTileIds.slice(0, 5).map(id => clampInt(id, 0, 39)),
    affectedTileNames: event.affectedTileNames.slice(0, 5).map(name => name.slice(0, 40)),
    affectedGoodTypes: event.affectedGoodTypes.slice(0, 4),
    unlockCostDelta: clampInt(event.unlockCostDelta, -6, 6),
    resourceYieldDelta: clampInt(event.resourceYieldDelta, -3, 3),
    turnsRemaining: clampInt(event.turnsRemaining, 0, 20),
    totalTurns: clampInt(event.totalTurns, 1, 20),
    triggeredAtRound: clampInt(event.triggeredAtRound, 1, 20)
  } : null;
}

export function docToRoom(id: string, data: Record<string, unknown>): MultiplayerRoom {
  const rawMembers = Array.isArray(data.members) ? data.members : [];
  const members: MultiplayerMember[] = rawMembers
    .filter((m): m is Record<string, unknown> => Boolean(m && typeof m === 'object'))
    .map(m => ({
      uid: typeof m.uid === 'string' ? m.uid : '',
      displayAlias: sanitizeAlias(typeof m.displayAlias === 'string' ? m.displayAlias : undefined),
      characterId: sanitizeCharId(typeof m.characterId === 'string' ? m.characterId : undefined),
      ready: Boolean(m.ready),
      isHost: Boolean(m.isHost)
    }));

  const rawPlayers = Array.isArray(data.playersSummary) ? data.playersSummary : [];
  const playersSummary: CompactRoomPlayer[] = rawPlayers
    .filter((p): p is Record<string, unknown> => Boolean(p && typeof p === 'object'))
    .map(p => {
      const rawSkills = p.skills && typeof p.skills === 'object'
        ? (p.skills as Record<string, unknown>)
        : undefined;
      return {
        id: sanitizeCharId(typeof p.id === 'string' ? p.id : undefined),
        name: (typeof p.name === 'string' ? p.name : 'Activista').slice(0, 40),
        color: (typeof p.color === 'string' ? p.color : '#14b8a6').slice(0, 16),
        controller: p.controller === 'BOT' ? 'BOT' : 'HUMAN',
        wellness: clampInt(Number(p.wellness ?? 5), 0, 99),
        legitimacy: clampInt(Number(p.legitimacy ?? 5), 0, 99),
        position: clampInt(Number(p.position ?? 0), 0, 100),
        isDetained: Boolean(p.isDetained),
        detentionRoundsLeft: clampInt(Number(p.detentionRoundsLeft ?? 0), 0, 10),
        inAgora: Boolean(p.inAgora),
        roundsInAgora: clampInt(Number(p.roundsInAgora ?? 0), 0, 10),
        skills: rawSkills
          ? {
              care: clampInt(Number(rawSkills.care ?? 2), 0, 6),
              occupy: clampInt(Number(rawSkills.occupy ?? 2), 0, 6),
              share: clampInt(Number(rawSkills.share ?? 2), 0, 6),
              regenerate: clampInt(Number(rawSkills.regenerate ?? 2), 0, 6)
            }
          : undefined,
        neighborhoodReputation:
          typeof p.neighborhoodReputation === 'number'
            ? clampInt(p.neighborhoodReputation, -20, 20)
            : 0
      };
    });

  const rawSpecs = Array.isArray(data.speculatorsSummary) ? data.speculatorsSummary : [];
  const speculatorsSummary: CompactRoomSpeculator[] = rawSpecs
    .filter((s): s is Record<string, unknown> => Boolean(s && typeof s === 'object'))
    .map(s => ({
      id: clampInt(Number(s.id ?? 1), 1, 3),
      name: (typeof s.name === 'string' ? s.name : 'Especulador').slice(0, 40),
      position: clampInt(Number(s.position ?? 0), 0, 39),
      color: (typeof s.color === 'string' ? s.color : '#FFFFFF').slice(0, 16)
    }));

  const rawTiles = Array.isArray(data.tileStates) ? data.tileStates : [];
  const tileStates: CompactTileState[] = Array.from({ length: 40 }, (_, i) => {
    const val = rawTiles[i];
    return val === 'COMMON' || val === 'PUBLIC' || val === 'PRIVATE' ? val : 'NONE';
  });

  const validStatus: RoomStatus =
    data.status === 'PLAYING' || data.status === 'FINISHED' ? data.status : 'WAITING';
  const validDifficulty: DifficultyLevel =
    data.difficulty === 'MAD_MAX' || data.difficulty === 'COMUNLANDIA'
      ? data.difficulty
      : 'EN_TRANSICION';

  const validRuleset: RulesetMode = data.rulesetMode === 'OFFICIAL' ? 'OFFICIAL' : 'EXPANDED';
  const rawChats = Array.isArray(data.recentChats) ? data.recentChats : [];
  const recentChats = rawChats
    .filter((entry): entry is string => typeof entry === 'string' && entry.trim().length > 0)
    .slice(-12)
    .map(entry => entry.slice(0, 180));

  const disconnectedUids = Array.isArray(data.disconnectedUids)
    ? data.disconnectedUids.filter((u): u is string => typeof u === 'string').slice(0, 4)
    : [];
  const activeDecisionVoterIds = Array.isArray(data.activeDecisionVoterIds)
    ? data.activeDecisionVoterIds.filter((v): v is string => typeof v === 'string' && v.length > 0).slice(0, 8)
    : [];
  const activeDecisionVotesCount = clampInt(Number(data.activeDecisionVotesCount ?? 0), 0, 8);
  const hasActiveDecisionVoteDetails =
    data.hasActiveDecisionVoteDetails === true &&
    activeDecisionVoterIds.length === activeDecisionVotesCount;
  const parsedActiveWeatherEvent = data.hasActiveWeatherEventDetails === true
    ? sanitizeDynamicWeatherEvent(data.activeWeatherEvent)
    : null;
  const hasActiveWeatherEventDetails =
    data.hasActiveWeatherEventDetails === true &&
    (data.activeWeatherEvent == null || parsedActiveWeatherEvent !== null);
  const lastWeatherKind = DYNAMIC_WEATHER_KINDS.includes(data.lastWeatherKind as DynamicWeatherEventKind)
    ? data.lastWeatherKind as DynamicWeatherEventKind
    : null;

  return {
    roomId: id,
    roomCode: typeof data.roomCode === 'string' ? data.roomCode : id.slice(0, 6).toUpperCase(),
    hostUid: typeof data.hostUid === 'string' ? data.hostUid : '',
    hostHeartbeatAtMs: toMillis(data.hostHeartbeatAt),
    status: validStatus,
    isPublic: Boolean(data.isPublic),
    difficulty: validDifficulty,
    rulesetMode: validRuleset,
    maxPlayers: clampInt(Number(data.maxPlayers ?? 4), 2, 4),
    memberUids: Array.isArray(data.memberUids)
      ? data.memberUids.filter((u): u is string => typeof u === 'string')
      : [],
    members,
    disconnectedUids,
    stateVersion: clampInt(Number(data.stateVersion ?? 0), 0, 999999),
    phase: (typeof data.phase === 'string' ? data.phase : 'PLAYER_TURN_READY') as GamePhase,
    round: clampInt(Number(data.round ?? 1), 1, 20),
    activePlayerIndex: clampInt(Number(data.activePlayerIndex ?? 0), 0, 7),
    currentDiceRoll: clampInt(Number(data.currentDiceRoll ?? 0), 0, 6),
    activeModal: typeof data.activeModal === 'string' && data.activeModal.length > 0 ? data.activeModal.slice(0, 32) : 'NONE',
    currentGlobalCardId: typeof data.currentGlobalCardId === 'string' ? data.currentGlobalCardId.slice(0, 64) : '',
    currentSituationCardId: typeof data.currentSituationCardId === 'string' ? data.currentSituationCardId.slice(0, 64) : '',
    weatherMode: normalizeWeatherMode(data.weatherMode),
    weatherIntensityPct: clampInt(Number(data.weatherIntensityPct ?? 85), 20, 100),
    activeCrisisId: typeof data.activeCrisisId === 'string' ? data.activeCrisisId.slice(0, 64) : '',
    activeCrisisTurns: clampInt(Number(data.activeCrisisTurns ?? 0), 0, 20),
    activeDecisionId: typeof data.activeDecisionId === 'string' ? data.activeDecisionId.slice(0, 64) : '',
    activeDecisionVotesCount,
    hasActiveDecisionVoteDetails,
    activeDecisionVoterIds,
    activeDecisionTrustAccumulated: Math.max(0, Math.min(32, finiteNumber(data.activeDecisionTrustAccumulated, 0))),
    activeDecisionRequiredTrust: Math.max(0.1, Math.min(32, finiteNumber(data.activeDecisionRequiredTrust, 2))),
    hasActiveWeatherEventDetails,
    activeWeatherEvent: hasActiveWeatherEventDetails ? parsedActiveWeatherEvent : null,
    turnsSinceLastWeatherEvent: clampInt(finiteNumber(data.turnsSinceLastWeatherEvent, 0), 0, 20),
    lastWeatherKind,
    turnsSinceLastCrisis: clampInt(finiteNumber(data.turnsSinceLastCrisis, 0), 0, 20),
    lastCrisisId: typeof data.lastCrisisId === 'string' ? data.lastCrisisId.slice(0, 64) : '',
    weatherEventFrequencyMultiplier: Math.max(0, Math.min(2, finiteNumber(data.weatherEventFrequencyMultiplier, 1))),
    weatherMinCooldownTurns: clampInt(finiteNumber(data.weatherMinCooldownTurns, 2), 1, 6),
    recentChats,
    playersSummary,
    speculatorsSummary,
    tileStates,
    gameResult:
      data.gameResult === 'VICTORY' || data.gameResult === 'DRAW' || data.gameResult === 'DEFEAT'
        ? data.gameResult
        : 'NONE',
    gameResultDetails:
      typeof data.gameResultDetails === 'string' ? data.gameResultDetails.slice(0, 240) : '',
    createdAtMs: toMillis(data.createdAt),
    updatedAtMs: toMillis(data.updatedAt)
  };
}

export function rehydrateNeighborhoodDecisionFromRoom(
  room: Pick<MultiplayerRoom,
    'activeDecisionId' | 'activeDecisionVotesCount' | 'hasActiveDecisionVoteDetails' |
    'activeDecisionVoterIds' | 'activeDecisionTrustAccumulated' | 'activeDecisionRequiredTrust'>
): NeighborhoodDecision | null {
  if (!room.activeDecisionId) return null;
  const votesCast = room.hasActiveDecisionVoteDetails
    ? (room.activeDecisionVoterIds ?? []).slice(0, 8)
    : Array.from({ length: clampInt(room.activeDecisionVotesCount, 0, 8) }, (_, i) => `remote_vote_${i + 1}`);

  return {
    id: room.activeDecisionId,
    i18nKey: 'nd_referendum',
    title: 'Referéndum de Asignación de Espacios Vecinales',
    description: 'El vecindario convoca una votación in-situ para decidir el destino de los solares y locales comunes. Desplázate a las casillas de Urna habilitadas (Cooperativa [4], Red P2P [14], Centro Social [24], Tienda Ecológica [31]) para emitir tu voto. La confianza vecinal determina el peso de cada voto.',
    targetTileIds: [4, 14, 24, 31],
    votesCast,
    trustAccumulated: room.hasActiveDecisionVoteDetails
      ? Math.max(0, Math.min(32, finiteNumber(room.activeDecisionTrustAccumulated, 0)))
      : 0,
    requiredTrust: room.hasActiveDecisionVoteDetails
      ? Math.max(0.1, Math.min(32, finiteNumber(room.activeDecisionRequiredTrust, 2)))
      : 2,
    rewardSummary: '+2 Legitimidad, +2 Bienestar y conversión automática de 1 bien a Común.'
  };
}

export function isHostHeartbeatStale(room: MultiplayerRoom, nowMs = Date.now()): boolean {
  if (!room.memberUids.includes(room.hostUid)) return true;
  if (!room.hostHeartbeatAtMs) return false;
  return nowMs - room.hostHeartbeatAtMs > HOST_HEARTBEAT_STALE_MS;
}

export function electNextHostUid(room: MultiplayerRoom): string | null {
  const disconnected = new Set(room.disconnectedUids ?? []);
  const connectedCandidates = room.memberUids.filter(
    uid => uid !== room.hostUid && !disconnected.has(uid)
  );
  if (connectedCandidates.length > 0) {
    return connectedCandidates[0];
  }
  const anyRemaining = room.memberUids.filter(uid => uid !== room.hostUid);
  return anyRemaining[0] ?? null;
}

export async function createMultiplayerRoom(
  user: User,
  displayAlias: string,
  characterId: string,
  difficulty: DifficultyLevel,
  maxPlayers = 4,
  isPublic = true,
  rulesetMode: RulesetMode = 'EXPANDED'
): Promise<MultiplayerRoom> {
  if (!user.emailVerified) {
    throw new Error('Se requiere una cuenta de Google con correo verificado para crear una sala.');
  }

  const roomCode = generateRoomCode();
  const roomId = `room_${roomCode}`;
  const roomRef = doc(db, ROOMS_COLLECTION, roomId);
  const path = `${ROOMS_COLLECTION}/${roomId}`;

  const cleanCharId = sanitizeCharId(characterId);
  const baseChar = OFFICIAL_CHARACTERS.find(c => c.id === cleanCharId) || OFFICIAL_CHARACTERS[0];
  const initialPlayer = createInitialCharacter(baseChar, 'HUMAN');
  const rolls = buildSetupRollsForDifficulty(difficulty, rulesetMode);
  const initialTiles = applyInitialDifficultyToTiles(INITIAL_TILES, rolls);
  const initialSpeculators: Speculator[] = Array.from({ length: rolls.speculatorsCount }, (_, i) => ({
    id: i + 1,
    position: 0,
    name:
      i === 0
        ? 'Fondo Buitre Inmobiliario'
        : i === 1
        ? 'Corporación Farmacéutica'
        : 'Monopolio Tecnológico',
    color: i === 0 ? '#FFFFFF' : i === 1 ? '#E2E8F0' : '#CBD5E1'
  }));

  const member: MultiplayerMember = {
    uid: user.uid,
    displayAlias: sanitizeAlias(displayAlias || user.displayName || undefined),
    characterId: cleanCharId,
    ready: true,
    isHost: true
  };

  const payload = {
    roomCode,
    hostUid: user.uid,
    hostHeartbeatAt: serverTimestamp(),
    status: 'WAITING' as RoomStatus,
    isPublic: Boolean(isPublic),
    difficulty,
    rulesetMode,
    maxPlayers: clampInt(maxPlayers, 2, 4),
    memberUids: [user.uid],
    members: [member],
    disconnectedUids: [] as string[],
    stateVersion: 1,
    phase: 'PLAYER_TURN_READY' as GamePhase,
    round: 1,
    activePlayerIndex: 0,
    currentDiceRoll: 0,
    activeModal: 'NONE',
    currentGlobalCardId: '',
    currentSituationCardId: '',
    weatherMode: 'AUTO' as WeatherMode,
    weatherIntensityPct: 85,
    activeCrisisId: '',
    activeCrisisTurns: 0,
    activeDecisionId: '',
    activeDecisionVotesCount: 0,
    recentChats: [] as string[],
    playersSummary: serializePlayersSummary([initialPlayer]),
    speculatorsSummary: serializeSpeculatorsSummary(initialSpeculators),
    tileStates: serializeTilesToArray(initialTiles),
    gameResult: 'NONE' as const,
    gameResultDetails: '',
    createdAt: serverTimestamp(),
    updatedAt: serverTimestamp()
  };

  try {
    await setDoc(roomRef, payload);
  } catch (error) {
    handleFirestoreError(error, OperationType.CREATE, path);
  }

  return docToRoom(roomId, {
    ...payload,
    hostHeartbeatAt: Timestamp.now(),
    createdAt: Timestamp.now(),
    updatedAt: Timestamp.now()
  });
}

export async function joinMultiplayerRoomByCode(
  user: User,
  rawCode: string,
  displayAlias: string,
  preferredCharacterId: string
): Promise<MultiplayerRoom> {
  if (!user.emailVerified) {
    throw new Error('Inicia sesión con Google verificado para unirte a una sala.');
  }

  const normalized = rawCode.trim().toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, 6);
  if (normalized.length < 4) {
    throw new Error('Introduce un código de sala válido (ej. ABC123).');
  }

  const roomId = `room_${normalized}`;
  return joinMultiplayerRoomById(user, roomId, displayAlias, preferredCharacterId);
}

export async function joinMultiplayerRoomById(
  user: User,
  roomId: string,
  displayAlias: string,
  preferredCharacterId: string
): Promise<MultiplayerRoom> {
  if (!user.emailVerified) {
    throw new Error('Inicia sesión con Google verificado para unirte a una sala.');
  }

  const roomRef = doc(db, ROOMS_COLLECTION, roomId);
  const path = `${ROOMS_COLLECTION}/${roomId}`;

  let snap;
  try {
    snap = await getDoc(roomRef);
  } catch (error) {
    handleFirestoreError(error, OperationType.GET, path);
  }

  if (!snap.exists()) {
    throw new Error('No se encontró ninguna sala activa con ese código.');
  }

  const room = docToRoom(snap.id, snap.data() as Record<string, unknown>);
  if (room.memberUids.includes(user.uid)) {
    return room;
  }

  if (room.status !== 'WAITING') {
    throw new Error('Esta partida online ya está en curso o finalizada.');
  }

  if (room.memberUids.length >= room.maxPlayers) {
    throw new Error('La sala ha alcanzado el máximo de jugadoras.');
  }

  const usedChars = new Set(room.members.map(m => m.characterId));
  let chosenCharId = sanitizeCharId(preferredCharacterId);
  if (usedChars.has(chosenCharId)) {
    const fallback = OFFICIAL_CHARACTERS.find(c => !usedChars.has(c.id));
    if (fallback) chosenCharId = fallback.id;
  }

  const nextMember: MultiplayerMember = {
    uid: user.uid,
    displayAlias: sanitizeAlias(displayAlias || user.displayName || undefined),
    characterId: chosenCharId,
    ready: false,
    isHost: false
  };

  const nextMemberUids = [...room.memberUids, user.uid];
  const nextMembers = [...room.members, nextMember];

  try {
    await updateDoc(roomRef, {
      memberUids: nextMemberUids,
      members: nextMembers,
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }

  return {
    ...room,
    memberUids: nextMemberUids,
    members: nextMembers
  };
}

export async function updateRoomMemberSelection(
  room: MultiplayerRoom,
  uid: string,
  characterId: string,
  ready: boolean
): Promise<void> {
  const path = `${ROOMS_COLLECTION}/${room.roomId}`;
  const roomRef = doc(db, ROOMS_COLLECTION, room.roomId);
  const cleanChar = sanitizeCharId(characterId);
  const nextMembers = room.members.map(m =>
    m.uid === uid ? { ...m, characterId: cleanChar, ready } : m
  );

  try {
    await updateDoc(roomRef, {
      members: nextMembers,
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }
}

export async function leaveMultiplayerRoom(room: MultiplayerRoom, uid: string): Promise<void> {
  const path = `${ROOMS_COLLECTION}/${room.roomId}`;
  const roomRef = doc(db, ROOMS_COLLECTION, room.roomId);

  const nextMemberUids = room.memberUids.filter(id => id !== uid);
  const nextDisconnectedUids = (room.disconnectedUids ?? []).filter(id => id !== uid);
  const remainingMembers = room.members.filter(m => m.uid !== uid);

  const wasHost = room.hostUid === uid;
  const nextHostUid = wasHost && nextMemberUids.length > 0 ? nextMemberUids[0] : room.hostUid;
  const nextMembers = remainingMembers.map(m => ({
    ...m,
    isHost: m.uid === nextHostUid
  }));
  const nextStatus: RoomStatus = nextMemberUids.length === 0 ? 'FINISHED' : room.status;

  const updatePayload: Record<string, unknown> = {
    memberUids: nextMemberUids,
    members: nextMembers,
    hostUid: nextHostUid,
    status: nextStatus,
    disconnectedUids: nextDisconnectedUids,
    updatedAt: serverTimestamp()
  };

  if (wasHost && nextMemberUids.length > 0) {
    updatePayload.hostHeartbeatAt = serverTimestamp();
  }

  try {
    await updateDoc(roomRef, updatePayload);
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }
}

export async function sendRoomHostHeartbeat(roomId: string): Promise<void> {
  const path = `${ROOMS_COLLECTION}/${roomId}`;
  const roomRef = doc(db, ROOMS_COLLECTION, roomId);
  try {
    await updateDoc(roomRef, {
      hostHeartbeatAt: serverTimestamp(),
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }
}

export async function claimRoomHostTakeover(
  room: MultiplayerRoom,
  newHostUid: string
): Promise<MultiplayerRoom> {
  const path = `${ROOMS_COLLECTION}/${room.roomId}`;
  const roomRef = doc(db, ROOMS_COLLECTION, room.roomId);

  const previousHostUid = room.hostUid;
  const nextMembers = room.members.map(m => ({
    ...m,
    isHost: m.uid === newHostUid
  }));

  const prevHostMember = room.members.find(m => m.uid === previousHostUid);
  const nextDisconnectedSet = new Set(
    (room.disconnectedUids ?? []).filter(uid => uid !== newHostUid)
  );
  if (previousHostUid && previousHostUid !== newHostUid) {
    nextDisconnectedSet.add(previousHostUid);
  }
  const nextDisconnectedUids = Array.from(nextDisconnectedSet).slice(0, 4);

  const nextPlayersSummary = room.playersSummary.map(p => {
    if (prevHostMember && p.id === prevHostMember.characterId) {
      return { ...p, controller: 'BOT' as const };
    }
    return p;
  });

  const nextStateVersion = clampInt(room.stateVersion + 1, 1, 999999);

  try {
    await updateDoc(roomRef, {
      hostUid: newHostUid,
      hostHeartbeatAt: serverTimestamp(),
      members: nextMembers,
      disconnectedUids: nextDisconnectedUids,
      playersSummary: nextPlayersSummary,
      stateVersion: nextStateVersion,
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }

  return {
    ...room,
    hostUid: newHostUid,
    hostHeartbeatAtMs: Date.now(),
    members: nextMembers,
    disconnectedUids: nextDisconnectedUids,
    playersSummary: nextPlayersSummary,
    stateVersion: nextStateVersion
  };
}

export async function fetchPublicWaitingRooms(maxRows = 15): Promise<MultiplayerRoom[]> {
  try {
    const q = query(
      collection(db, ROOMS_COLLECTION),
      where('isPublic', '==', true),
      where('status', '==', 'WAITING'),
      limit(Math.min(25, Math.max(1, maxRows)))
    );
    const snap = await getDocs(q);
    return snap.docs
      .map(d => docToRoom(d.id, d.data() as Record<string, unknown>))
      .sort((a, b) => (b.updatedAtMs ?? 0) - (a.updatedAtMs ?? 0));
  } catch (error) {
    handleFirestoreError(error, OperationType.LIST, ROOMS_COLLECTION);
  }
}

export function subscribeToRoom(
  roomId: string,
  onData: (room: MultiplayerRoom) => void,
  onError?: (err: Error) => void
): Unsubscribe {
  const path = `${ROOMS_COLLECTION}/${roomId}`;
  const roomRef = doc(db, ROOMS_COLLECTION, roomId);
  return onSnapshot(
    roomRef,
    snap => {
      if (snap.exists()) {
        onData(docToRoom(snap.id, snap.data() as Record<string, unknown>));
      }
    },
    error => {
      try {
        handleFirestoreError(error, OperationType.GET, path);
      } catch (wrapped) {
        if (onError && wrapped instanceof Error) onError(wrapped);
      }
    }
  );
}

export async function launchRoomMatchByHost(
  room: MultiplayerRoom,
  roster: Array<{ baseCharId: string; controller: 'HUMAN' | 'BOT' }>,
  rolls: SetupInitialRolls
): Promise<void> {
  const path = `${ROOMS_COLLECTION}/${room.roomId}`;
  const roomRef = doc(db, ROOMS_COLLECTION, room.roomId);

  const players = roster.map(sc => {
    const base = OFFICIAL_CHARACTERS.find(c => c.id === sc.baseCharId) || OFFICIAL_CHARACTERS[0];
    return createInitialCharacter(base, sc.controller);
  });
  const tiles = applyInitialDifficultyToTiles(INITIAL_TILES, rolls);
  const speculators: Speculator[] = Array.from({ length: rolls.speculatorsCount }, (_, i) => ({
    id: i + 1,
    position: 0,
    name:
      i === 0
        ? 'Fondo Buitre Inmobiliario'
        : i === 1
        ? 'Corporación Farmacéutica'
        : 'Monopolio Tecnológico',
    color: '#FFFFFF'
  }));

  try {
    await updateDoc(roomRef, {
      status: 'PLAYING' as RoomStatus,
      hostHeartbeatAt: serverTimestamp(),
      disconnectedUids: [] as string[],
      stateVersion: room.stateVersion + 1,
      phase: 'PLAYER_TURN_READY' as GamePhase,
      round: 1,
      activePlayerIndex: 0,
      currentDiceRoll: 0,
      activeModal: 'NONE',
      currentGlobalCardId: '',
      currentSituationCardId: '',
      weatherMode: 'AUTO' as WeatherMode,
      weatherIntensityPct: 85,
      activeCrisisId: '',
      activeCrisisTurns: 0,
      activeDecisionId: '',
      activeDecisionVotesCount: 0,
      recentChats: [] as string[],
      playersSummary: serializePlayersSummary(players),
      speculatorsSummary: serializeSpeculatorsSummary(speculators),
      tileStates: serializeTilesToArray(tiles),
      gameResult: 'NONE',
      gameResultDetails: '',
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }
}

export async function syncHostGameStateToRoom(
  roomId: string,
  state: GameEngineState,
  nextVersion: number,
  disconnectedUids: string[] = []
): Promise<void> {
  const path = `${ROOMS_COLLECTION}/${roomId}`;
  const roomRef = doc(db, ROOMS_COLLECTION, roomId);
  const status: RoomStatus = state.phase === 'GAME_OVER' ? 'FINISHED' : 'PLAYING';
  const recentChats = (state.chatMessages ?? [])
    .slice(-12)
    .map(serializeRoomChatLine)
    .filter(Boolean);

  try {
    await updateDoc(roomRef, {
      status,
      hostHeartbeatAt: serverTimestamp(),
      stateVersion: clampInt(nextVersion, 1, 999999),
      phase: state.phase,
      round: clampInt(state.round, 1, 20),
      activePlayerIndex: clampInt(state.activePlayerIndex, 0, 7),
      currentDiceRoll: clampInt(state.currentDiceRoll ?? 0, 0, 6),
      activeModal: (state.activeModal ?? 'NONE').slice(0, 32),
      currentGlobalCardId: (state.currentGlobalCard?.id ?? '').slice(0, 64),
      currentSituationCardId: (state.currentSituationCard?.id ?? '').slice(0, 64),
      weatherMode: normalizeWeatherMode(state.weatherMode),
      weatherIntensityPct: clampInt(Math.round((state.weatherIntensity ?? 0.85) * 100), 20, 100),
      activeCrisisId: (state.activeCrisis?.id ?? '').slice(0, 64),
      activeCrisisTurns: clampInt(state.activeCrisis?.turnsRemaining ?? 0, 0, 20),
      activeDecisionId: (state.neighborhoodDecision?.id ?? '').slice(0, 64),
      activeDecisionVotesCount: clampInt(state.neighborhoodDecision?.votesCast.length ?? 0, 0, 8),
      hasActiveDecisionVoteDetails: true,
      activeDecisionVoterIds: (state.neighborhoodDecision?.votesCast ?? []).slice(0, 8),
      activeDecisionTrustAccumulated: Math.max(0, Math.min(32, finiteNumber(state.neighborhoodDecision?.trustAccumulated, 0))),
      activeDecisionRequiredTrust: Math.max(0.1, Math.min(32, finiteNumber(state.neighborhoodDecision?.requiredTrust, 2))),
      hasActiveWeatherEventDetails: true,
      activeWeatherEvent: serializeDynamicWeatherEvent(state.activeWeatherEvent),
      turnsSinceLastWeatherEvent: clampInt(state.turnsSinceLastWeatherEvent ?? 0, 0, 20),
      lastWeatherKind: state.lastWeatherKind ?? '',
      turnsSinceLastCrisis: clampInt(state.turnsSinceLastCrisis ?? 0, 0, 20),
      lastCrisisId: (state.lastCrisisId ?? '').slice(0, 64),
      weatherEventFrequencyMultiplier: Math.max(0, Math.min(2, finiteNumber(state.weatherAdvancedConfig?.eventFrequencyMultiplier, 1))),
      weatherMinCooldownTurns: clampInt(state.weatherAdvancedConfig?.minCooldownTurns ?? 2, 1, 6),
      disconnectedUids: disconnectedUids.slice(0, 4),
      recentChats,
      playersSummary: serializePlayersSummary(state.players),
      speculatorsSummary: serializeSpeculatorsSummary(state.speculators),
      tileStates: serializeTilesToArray(state.tiles),
      gameResult: state.gameResult ?? 'NONE',
      gameResultDetails: (state.gameResultDetails || '').slice(0, 240),
      updatedAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }
}

export async function submitRoomActionIntent(
  roomId: string,
  hostUid: string,
  user: User,
  displayAlias: string,
  actionType: MultiplayerActionType,
  targetRound: number,
  payloadText = ''
): Promise<void> {
  if (!user.emailVerified) return;
  const actionId = `act_${Date.now()}_${Math.random().toString(36).slice(2, 8)}`;
  const path = `${ROOMS_COLLECTION}/${roomId}/${ROOM_ACTIONS_SUBCOLLECTION}/${actionId}`;
  const actionRef = doc(db, ROOMS_COLLECTION, roomId, ROOM_ACTIONS_SUBCOLLECTION, actionId);

  try {
    await setDoc(actionRef, {
      uid: user.uid,
      hostUid,
      displayAlias: sanitizeAlias(displayAlias || user.displayName || undefined),
      actionType,
      payloadText: payloadText.trim().slice(0, 180),
      targetRound: clampInt(targetRound, 1, 20),
      processed: false,
      createdAt: serverTimestamp()
    });
  } catch (error) {
    handleFirestoreError(error, OperationType.CREATE, path);
  }
}

export function subscribeToPendingRoomActions(
  roomId: string,
  hostUid: string,
  onActions: (actions: MultiplayerActionIntent[]) => void,
  onError?: (err: Error) => void
): Unsubscribe {
  const path = `${ROOMS_COLLECTION}/${roomId}/${ROOM_ACTIONS_SUBCOLLECTION}`;
  const q = query(
    collection(db, ROOMS_COLLECTION, roomId, ROOM_ACTIONS_SUBCOLLECTION),
    where('hostUid', '==', hostUid),
    where('processed', '==', false),
    limit(25)
  );

  return onSnapshot(
    q,
    snap => {
      const actions: MultiplayerActionIntent[] = snap.docs
        .map(d => {
          const data = d.data() as Record<string, unknown>;
          return {
            actionId: d.id,
            uid: typeof data.uid === 'string' ? data.uid : '',
            hostUid: typeof data.hostUid === 'string' ? data.hostUid : hostUid,
            displayAlias: sanitizeAlias(typeof data.displayAlias === 'string' ? data.displayAlias : undefined),
            actionType: (typeof data.actionType === 'string' ? data.actionType : 'CHAT') as MultiplayerActionType,
            payloadText: typeof data.payloadText === 'string' ? data.payloadText : '',
            targetRound: clampInt(Number(data.targetRound ?? 1), 1, 20),
            processed: Boolean(data.processed),
            createdAtMs: toMillis(data.createdAt)
          };
        })
        .sort((a, b) => (a.createdAtMs ?? 0) - (b.createdAtMs ?? 0));
      onActions(actions);
    },
    error => {
      try {
        handleFirestoreError(error, OperationType.LIST, path);
      } catch (wrapped) {
        if (onError && wrapped instanceof Error) onError(wrapped);
      }
    }
  );
}

export async function markRoomActionProcessed(roomId: string, actionId: string): Promise<void> {
  const path = `${ROOMS_COLLECTION}/${roomId}/${ROOM_ACTIONS_SUBCOLLECTION}/${actionId}`;
  const actionRef = doc(db, ROOMS_COLLECTION, roomId, ROOM_ACTIONS_SUBCOLLECTION, actionId);
  try {
    await updateDoc(actionRef, { processed: true });
  } catch (error) {
    handleFirestoreError(error, OperationType.UPDATE, path);
  }
}

const ACTIVE_ROOM_STORAGE_KEY = 'commonspoly_active_room_id';

export function saveActiveRoomId(roomId: string | null): void {
  try {
    if (!roomId) {
      localStorage.removeItem(ACTIVE_ROOM_STORAGE_KEY);
    } else {
      localStorage.setItem(ACTIVE_ROOM_STORAGE_KEY, roomId);
    }
  } catch {
    // Ignorar en entornos sin localStorage disponible
  }
}

export function loadSavedActiveRoomId(): string | null {
  try {
    const raw = localStorage.getItem(ACTIVE_ROOM_STORAGE_KEY);
    return raw && /^room_[A-Z0-9]{4,8}$/.test(raw) ? raw : null;
  } catch {
    return null;
  }
}

export async function fetchMultiplayerRoomById(roomId: string): Promise<MultiplayerRoom | null> {
  if (!/^room_[A-Z0-9]{4,8}$/.test(roomId)) return null;
  try {
    const snap = await getDoc(doc(db, ROOMS_COLLECTION, roomId));
    if (!snap.exists()) return null;
    return docToRoom(snap.id, snap.data() as Record<string, unknown>);
  } catch {
    return null;
  }
}
