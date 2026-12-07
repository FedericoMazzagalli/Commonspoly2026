import { LanguageCode } from '../types';
import { SUPPORTED_LANGUAGES } from '../languages';
import {
  CharacterUniqueBonus,
  DynamicWeatherEventKind,
  GameLogEntry,
  NeighborhoodDecision,
  Tile
} from '../../types/game';
import {
  AchievementId,
  CharacterId,
  CrisisId,
  EngineLogKey,
  GlobalCardId,
  LocaleContent,
  SituationCardId,
  SpeculatorId,
  TileContentId
} from './types';
import { esContent } from './es';
import { enContent } from './en';

export type {
  AchievementId,
  CharacterId,
  CrisisId,
  EngineLogKey,
  GlobalCardId,
  LocaleContent,
  SituationCardId,
  SpeculatorId,
  TileContentId,
  WeatherEventContentKind
} from './types';

export const LOCALE_CONTENTS: Partial<Record<LanguageCode, LocaleContent>> = {
  es: esContent,
  en: enContent
};

const pendingContentLoads = new Map<LanguageCode, Promise<LocaleContent>>();

export async function loadLocaleContent(code: LanguageCode): Promise<LocaleContent> {
  const cached = LOCALE_CONTENTS[code];
  if (cached) return cached;

  const existing = pendingContentLoads.get(code);
  if (existing) return existing;

  const promise = (async (): Promise<LocaleContent> => {
    let loaded: LocaleContent;
    switch (code) {
      case 'es':
        loaded = esContent;
        break;
      case 'en':
        loaded = enContent;
        break;
      case 'fr':
        loaded = (await import('./fr')).frContent;
        break;
      case 'pt':
        loaded = (await import('./pt')).ptContent;
        break;
      case 'it':
        loaded = (await import('./it')).itContent;
        break;
      case 'de':
        loaded = (await import('./de')).deContent;
        break;
      case 'ca':
        loaded = (await import('./ca')).caContent;
        break;
      case 'gl':
        loaded = (await import('./gl')).glContent;
        break;
      case 'eu':
        loaded = (await import('./eu')).euContent;
        break;
      case 'nl':
        loaded = (await import('./nl')).nlContent;
        break;
      case 'pl':
        loaded = (await import('./pl')).plContent;
        break;
      case 'ru':
        loaded = (await import('./ru')).ruContent;
        break;
      case 'ja':
        loaded = (await import('./ja')).jaContent;
        break;
      case 'ko':
        loaded = (await import('./ko')).koContent;
        break;
      case 'zh':
        loaded = (await import('./zh')).zhContent;
        break;
      case 'ar':
        loaded = (await import('./ar')).arContent;
        break;
      case 'hi':
        loaded = (await import('./hi')).hiContent;
        break;
      default:
        loaded = esContent;
        break;
    }
    LOCALE_CONTENTS[code] = loaded;
    return loaded;
  })().finally(() => {
    pendingContentLoads.delete(code);
  });

  pendingContentLoads.set(code, promise);
  return promise;
}

export async function loadAllLocaleContents(): Promise<Record<LanguageCode, LocaleContent>> {
  await Promise.all(SUPPORTED_LANGUAGES.map(meta => loadLocaleContent(meta.code)));
  return LOCALE_CONTENTS as Record<LanguageCode, LocaleContent>;
}

export function getLocaleContent(lang: LanguageCode = 'es'): LocaleContent {
  return LOCALE_CONTENTS[lang] ?? enContent ?? esContent;
}

export function interpolateTemplate(
  template: string,
  params?: Record<string, string | number>
): string {
  if (!params) return template;
  return template.replace(/\{([a-zA-Z0-9_]+)\}/g, (match, key) => {
    if (Object.prototype.hasOwnProperty.call(params, key) && params[key] !== undefined) {
      return String(params[key]);
    }
    return match;
  });
}

export function getLocalizedTile<T extends { id: number; name: string; description: string }>(
  tile: T,
  lang: LanguageCode
): T {
  const content = getLocaleContent(lang);
  const entry = content.tiles[tile.id as TileContentId];
  if (!entry) return tile;
  return {
    ...tile,
    name: entry.name,
    description: entry.description
  };
}

export function getLocalizedTileName(
  tileId: number | undefined,
  fallbackName: string,
  lang: LanguageCode
): string {
  if (tileId === undefined || tileId === null) return fallbackName;
  const content = getLocaleContent(lang);
  return content.tiles[tileId as TileContentId]?.name ?? fallbackName;
}

export function getLocalizedGlobalCard<
  T extends { id: string; title: string; quote?: string; description: string }
>(card: T, lang: LanguageCode): T {
  const content = getLocaleContent(lang);
  const entry = content.globalCards[card.id as GlobalCardId];
  if (!entry) return card;
  return {
    ...card,
    title: entry.title,
    quote: entry.quote,
    description: entry.description
  };
}

export function getLocalizedGlobalCardOutcome(
  cardId: string,
  outcomeKey: string | undefined,
  outcomeParams: Record<string, string | number> | undefined,
  fallback: string,
  lang: LanguageCode
): string {
  const content = getLocaleContent(lang);
  const card = content.globalCards[cardId as GlobalCardId];
  if (!card) return fallback;
  const key = outcomeKey ?? 'default';
  const template = card.outcomes[key] ?? card.outcomes.default;
  if (!template) return fallback;
  return interpolateTemplate(template, outcomeParams);
}

export function getLocalizedSituationCard<
  T extends { id: string; title: string; description: string; impactText: string }
>(card: T, lang: LanguageCode): T {
  const content = getLocaleContent(lang);
  const entry = content.situationCards[card.id as SituationCardId];
  if (!entry) return card;
  return {
    ...card,
    title: entry.title,
    description: entry.description,
    impactText: entry.impactText
  };
}

export function getLocalizedSituationCardOutcome(
  cardId: string,
  outcomeKey: string | undefined,
  outcomeParams: Record<string, string | number> | undefined,
  fallback: string,
  lang: LanguageCode
): string {
  const content = getLocaleContent(lang);
  const card = content.situationCards[cardId as SituationCardId];
  if (!card) return fallback;
  const key = outcomeKey ?? 'default';
  const template = card.outcomes[key] ?? card.outcomes.default;
  if (!template) return fallback;
  return interpolateTemplate(template, outcomeParams);
}

export function getLocalizedCharacter<
  T extends { id: string; bio: string; identityTag: string; uniqueBonus?: CharacterUniqueBonus }
>(char: T, lang: LanguageCode): T {
  const content = getLocaleContent(lang);
  const entry = content.characters[char.id as CharacterId];
  if (!entry) return char;
  return {
    ...char,
    bio: entry.bio,
    identityTag: entry.identityTag,
    uniqueBonus: char.uniqueBonus
      ? {
          ...char.uniqueBonus,
          title: entry.uniqueBonusTitle,
          shortLabel: entry.uniqueBonusShort,
          description: entry.uniqueBonusDesc
        }
      : char.uniqueBonus
  };
}

export function getLocalizedCrisis<
  T extends { id: string; title: string; description: string }
>(crisis: T, lang: LanguageCode): T {
  const content = getLocaleContent(lang);
  const entry = content.crises[crisis.id as CrisisId];
  if (!entry) return crisis;
  return {
    ...crisis,
    title: entry.title,
    description: entry.description
  };
}

export function getLocalizedWeatherEvent<
  T extends {
    kind: DynamicWeatherEventKind;
    title: string;
    description: string;
    alertMessage?: string;
    affectedTileIds?: number[];
    affectedTileNames?: string[];
  }
>(ev: T, lang: LanguageCode, tiles?: Tile[]): T {
  const content = getLocaleContent(lang);
  const entry = content.weatherEvents[ev.kind];
  if (!entry) return ev;

  const localizedTileNames = ev.affectedTileIds
    ? ev.affectedTileIds.map(id => {
        const fallbackTile = tiles?.find(t => t.id === id)?.name ?? `#${id}`;
        return getLocalizedTileName(id, fallbackTile, lang);
      })
    : ev.affectedTileNames;

  return {
    ...ev,
    title: entry.title,
    description: entry.description,
    affectedTileNames: localizedTileNames
  };
}

export function getLocalizedAchievement<
  T extends { id: string; title: string; description: string }
>(ach: T, lang: LanguageCode): T {
  const content = getLocaleContent(lang);
  const entry = content.achievements[ach.id as AchievementId];
  if (!entry) return ach;
  return {
    ...ach,
    title: entry.title,
    description: entry.description
  };
}

export function getLocalizedSpeculatorName(
  spec: { id: number; name: string },
  lang: LanguageCode
): string {
  const content = getLocaleContent(lang);
  return content.speculators[String(spec.id) as SpeculatorId] ?? spec.name;
}

export function getLocalizedNeighborhoodDecision(
  decision: NeighborhoodDecision,
  lang: LanguageCode
): NeighborhoodDecision {
  const content = getLocaleContent(lang);
  return {
    ...decision,
    title: content.neighborhoodDecision.title,
    description: content.neighborhoodDecision.description,
    rewardSummary: content.neighborhoodDecision.rewardSummary
  };
}

const CANONICAL_ACTOR_REVERSE_MAP: Record<string, keyof LocaleContent['actors']> = {
  'Máster de Juego': 'gameMaster',
  'Carta Global': 'globalCard',
  'Carta de Situación': 'situationCard',
  'Decisión Barrial': 'neighborhoodDecision',
  'Ágora Central': 'agoraCenter',
  'Ágora Asamblearia': 'agoraAssembly',
  'Crisis Inesperada': 'unexpectedCrisis',
  'Meteorología Dinámica': 'dynamicWeather',
  'Logro Cooperativo': 'cooperativeAchievement',
  'Protección Mutua': 'mutualProtection',
  Comunidad: 'community'
};

const CANONICAL_SPECULATOR_REVERSE_MAP: Record<string, SpeculatorId> = {
  'Fondo Buitre Inmobiliario': '1',
  'Corporación Farmacéutica': '2',
  'Monopolio Tecnológico': '3'
};

export function getLocalizedActorName(actor: string, lang: LanguageCode): string {
  const content = getLocaleContent(lang);
  if (actor === 'Referéndum Vecinal') {
    return content.neighborhoodDecision.referendumActor;
  }
  const actorKey = CANONICAL_ACTOR_REVERSE_MAP[actor];
  if (actorKey) {
    return content.actors[actorKey];
  }
  const specId = CANONICAL_SPECULATOR_REVERSE_MAP[actor];
  if (specId) {
    return content.speculators[specId];
  }
  return actor;
}

export function getLocalizedLogMessage(
  log: GameLogEntry,
  tiles: Tile[],
  lang: LanguageCode,
  goodCategoryLabels?: Partial<Record<'HEALTH' | 'URBAN' | 'KNOWLEDGE' | 'ENVIRONMENT', string>>
): string {
  if (!log.i18nKey) return log.message;
  const content = getLocaleContent(lang);
  const template = content.logs[log.i18nKey as EngineLogKey];
  if (!template) return log.message;

  const rawParams = log.i18nParams ?? {};
  const resolvedParams: Record<string, string | number> = { ...rawParams };

  if (log.actor && resolvedParams.actor === undefined) {
    resolvedParams.actor = getLocalizedActorName(log.actor, lang);
  } else if (typeof resolvedParams.actor === 'string') {
    resolvedParams.actor = getLocalizedActorName(resolvedParams.actor, lang);
  }

  if (log.target && resolvedParams.target === undefined) {
    resolvedParams.target = getLocalizedActorName(log.target, lang);
  }

  const tileId =
    log.targetTileId ??
    (typeof rawParams.tileId === 'number' ? rawParams.tileId : undefined);
  if (tileId !== undefined) {
    const fallbackName =
      typeof rawParams.tile === 'string'
        ? rawParams.tile
        : tiles.find(t => t.id === tileId)?.name ?? `#${tileId}`;
    resolvedParams.tile = getLocalizedTileName(tileId, fallbackName, lang);
  }

  if (typeof rawParams.tileIds === 'string' && rawParams.tileIds.trim().length > 0) {
    const localizedTiles = rawParams.tileIds
      .split(',')
      .map(idStr => Number(idStr.trim()))
      .filter(id => !Number.isNaN(id))
      .map(id => {
        const fallback = tiles.find(t => t.id === id)?.name ?? `#${id}`;
        return `"${getLocalizedTileName(id, fallback, lang)}"`;
      });
    if (localizedTiles.length > 0) {
      resolvedParams.tiles = localizedTiles.join(', ');
    }
  }

  if (rawParams.speculatorId !== undefined) {
    const sid = String(rawParams.speculatorId) as SpeculatorId;
    if (content.speculators[sid]) {
      resolvedParams.speculator = content.speculators[sid];
    }
  }

  if (log.i18nKey === 'globalCardApplied' && typeof rawParams.cardId === 'string') {
    const cid = rawParams.cardId as GlobalCardId;
    const cardContent = content.globalCards[cid];
    if (cardContent) {
      resolvedParams.title = cardContent.title;
      const outcomeKey =
        typeof rawParams.outcomeKey === 'string' ? rawParams.outcomeKey : 'default';
      resolvedParams.outcome = getLocalizedGlobalCardOutcome(
        cid,
        outcomeKey,
        resolvedParams,
        String(rawParams.outcome ?? ''),
        lang
      );
    }
  }

  if (log.i18nKey === 'situationCardApplied' && typeof rawParams.cardId === 'string') {
    const cid = rawParams.cardId as SituationCardId;
    const cardContent = content.situationCards[cid];
    if (cardContent) {
      resolvedParams.title = cardContent.title;
      const outcomeKey =
        typeof rawParams.outcomeKey === 'string' ? rawParams.outcomeKey : 'default';
      resolvedParams.outcome = getLocalizedSituationCardOutcome(
        cid,
        outcomeKey,
        resolvedParams,
        String(rawParams.outcome ?? ''),
        lang
      );
    }
  }

  if (
    (log.i18nKey === 'crisisStarted' || log.i18nKey === 'crisisExpired') &&
    typeof rawParams.crisisId === 'string'
  ) {
    const crisisContent = content.crises[rawParams.crisisId as CrisisId];
    if (crisisContent) {
      resolvedParams.title = crisisContent.title;
      resolvedParams.description = crisisContent.description;
    }
  }

  if (
    (log.i18nKey === 'weatherEventStarted' || log.i18nKey === 'weatherEventExpired') &&
    typeof rawParams.weatherKind === 'string'
  ) {
    const wContent = content.weatherEvents[rawParams.weatherKind as DynamicWeatherEventKind];
    if (wContent) {
      resolvedParams.title = wContent.title;
      resolvedParams.description = wContent.description;
    }
  }

  if (log.i18nKey === 'achievementUnlocked' && typeof rawParams.achievementId === 'string') {
    const achContent = content.achievements[rawParams.achievementId as AchievementId];
    if (achContent) {
      resolvedParams.title = achContent.title;
      resolvedParams.description = achContent.description;
    }
  }

  if (log.i18nKey === 'neighborhoodReferendumCalled') {
    resolvedParams.title = content.neighborhoodDecision.title;
  }

  if (
    log.i18nKey === 'agoraInsurrectionCompleted' &&
    typeof rawParams.goodType === 'string' &&
    goodCategoryLabels
  ) {
    const label =
      goodCategoryLabels[
        rawParams.goodType as 'HEALTH' | 'URBAN' | 'KNOWLEDGE' | 'ENVIRONMENT'
      ];
    if (label) {
      resolvedParams.category = label;
    }
  }

  return interpolateTemplate(template, resolvedParams);
}
