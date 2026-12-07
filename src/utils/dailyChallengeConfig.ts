/**
 * dailyChallengeConfig.ts
 * Configuración determinista de Retos Diarios por Semilla UTC (YYYY-MM-DD) y respaldo local.
 * Sin dependencias de Firebase para evitar arrastrar el SDK en el bundle inicial.
 */

import { OFFICIAL_CHARACTERS } from '../data/characters';
import { DifficultyLevel, SetupInitialRolls, WeatherMode } from '../types/game';
import type { MatchResultType } from './leaderboardLocal';
import { createMulberry32, getUtcDateKey, hashStringToSeed, rollSeededDice } from './prng';

export const DAILY_CHALLENGES_COLLECTION = 'dailyChallenges';
export const DAILY_LOCAL_CACHE_KEY = 'commonspoly_daily_local_v1';

export interface DailyChallengeConfig {
  challengeDate: string;
  seedNumber: number;
  title: string;
  themeSubtitle: string;
  weatherMode: WeatherMode;
  rolls: SetupInitialRolls;
  roster: Array<{ baseCharId: string; controller: 'HUMAN' | 'BOT' }>;
}

export interface DailyChallengeEntry {
  uid: string;
  challengeDate: string;
  seedNumber: number;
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
  isPublic: true;
  createdAtMs?: number;
  updatedAtMs?: number;
}

const DAILY_THEMES: Array<{ title: string; subtitle: string; weather: WeatherMode }> = [
  {
    title: 'Asamblea bajo Lluvia Fértil',
    subtitle: 'Clima húmedo favorable al cuidado y regeneración de acuíferos.',
    weather: 'RAIN'
  },
  {
    title: 'Solsticio de Bienes Comunes',
    subtitle: 'Jornada luminosa propicia para la cooperación vecinal y el Ágora.',
    weather: 'SUNNY'
  },
  {
    title: 'Resistencia frente a la Sequía',
    subtitle: 'Tensión climática que exige priorizar alianzas y evitar detenciones.',
    weather: 'DROUGHT'
  },
  {
    title: 'Equilibrio del Barrio Verde',
    subtitle: 'Condiciones templadas para optimizar rutas en equipo.',
    weather: 'TEMPERATE'
  },
  {
    title: 'Marea Ciudadana en Transición',
    subtitle: 'Clima dinámico según el estado ambiental del tablero.',
    weather: 'AUTO'
  }
];

export function getDailyChallengeConfig(dateKey: string = getUtcDateKey()): DailyChallengeConfig {
  const seedNumber = hashStringToSeed(`commonspoly-daily-v1-${dateKey}`);
  const rng = createMulberry32(seedNumber);

  const health = rollSeededDice(rng);
  const urban = rollSeededDice(rng);
  const knowledge = rollSeededDice(rng);
  const environment = rollSeededDice(rng);
  const totalSum = health + urban + knowledge + environment;

  const difficulty: DifficultyLevel =
    totalSum <= 10 ? 'MAD_MAX' : totalSum <= 16 ? 'EN_TRANSICION' : 'COMUNLANDIA';
  const speculatorsCount = difficulty === 'MAD_MAX' || rng() < 0.45 ? 3 : 2;

  const theme = DAILY_THEMES[Math.floor(rng() * DAILY_THEMES.length)] ?? DAILY_THEMES[0];

  const pool = [...OFFICIAL_CHARACTERS];
  for (let i = pool.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [pool[i], pool[j]] = [pool[j], pool[i]];
  }
  const picked = pool.slice(0, 4);
  const roster = picked.map((c, idx) => ({
    baseCharId: c.id,
    controller: idx === 0 ? ('HUMAN' as const) : ('BOT' as const)
  }));

  return {
    challengeDate: dateKey,
    seedNumber,
    title: theme.title,
    themeSubtitle: theme.subtitle,
    weatherMode: theme.weather,
    rolls: {
      health,
      urban,
      knowledge,
      environment,
      totalSum,
      difficulty,
      speculatorsCount
    },
    roster
  };
}

export function sortDailyEntries(entries: DailyChallengeEntry[]): DailyChallengeEntry[] {
  return [...entries].sort((a, b) => {
    if (b.efficiencyPct !== a.efficiencyPct) return b.efficiencyPct - a.efficiencyPct;
    if (a.round !== b.round) return a.round - b.round;
    if (b.totalCooperativeActions !== a.totalCooperativeActions) {
      return b.totalCooperativeActions - a.totalCooperativeActions;
    }
    return (a.updatedAtMs ?? 0) - (b.updatedAtMs ?? 0);
  });
}

export function saveLocalDailyResult(
  challengeDate: string,
  efficiencyPct: number,
  result: MatchResultType
): void {
  try {
    const raw = localStorage.getItem(DAILY_LOCAL_CACHE_KEY);
    const parsed = raw ? (JSON.parse(raw) as Record<string, { efficiencyPct: number; result: MatchResultType }>) : {};
    const prev = parsed[challengeDate];
    if (!prev || efficiencyPct >= prev.efficiencyPct) {
      parsed[challengeDate] = { efficiencyPct, result };
      localStorage.setItem(DAILY_LOCAL_CACHE_KEY, JSON.stringify(parsed));
    }
  } catch {
    // Ignorar errores de cuota
  }
}

export function loadLocalDailyResult(
  challengeDate: string
): { efficiencyPct: number; result: MatchResultType } | null {
  try {
    const raw = localStorage.getItem(DAILY_LOCAL_CACHE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Record<string, { efficiencyPct: number; result: MatchResultType }>;
    return parsed[challengeDate] ?? null;
  } catch {
    return null;
  }
}
