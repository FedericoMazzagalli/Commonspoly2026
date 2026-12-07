/**
 * meteorologicalInsightApi.ts
 * Validación de payloads, instrucciones multilingües en los 17 idiomas y normalización
 * de respuestas para /api/meteorological-insight.
 * Utiliza sintaxis TypeScript borrable compatible con Node 22 strip-types.
 */

export interface MeteorologicalInsightRequestBody {
  language?: string;
  languageName?: string;
  round: number;
  phase: string;
  activePlayer: {
    name: string;
    wellness: number;
    legitimacy: number;
    positionName: string;
    inAgora: boolean;
    skills: {
      care: number;
      occupy: number;
      share: number;
      regenerate: number;
    };
  };
  collectiveLegitimacy: number;
  requiredLegitimacyForAgora: number;
  currentWeather: {
    type: string;
    mode: string;
    intensity: number;
    label: string;
    description: string;
    envCommonCount: number;
    envPublicCount: number;
    envPrivateCount: number;
    totalEnvTiles: number;
  };
  forecast: Array<{
    turnOffset: number;
    round: number;
    weatherType: string;
    label: string;
    intensity: number;
    situationSuccessPercent: number;
  }>;
  resourceBreakdown: Array<{
    category: string;
    common: number;
    publicCount: number;
    privateCount: number;
    total: number;
    priorityPrivateNames: string[];
  }>;
  neighborhoodDecision: {
    title: string;
    description: string;
    targetTileNames: string[];
    votesCastCount: number;
    totalPlayers: number;
    rewardSummary: string;
  } | null;
  currentGlobalCard: {
    title: string;
    description: string;
  } | null;
  activeCrisis?: {
    title: string;
    affectedGoodType: string;
    unlockCostDelta: number;
    commonYieldDelta: number;
    turnsRemaining: number;
  } | null;
  recentLogs: Array<{
    round: number;
    actor: string;
    type: string;
    message: string;
  }>;
}

export type CanonicalRiskLevel = 'FAVORABLE' | 'CAUTION' | 'CRITICAL';

const SUPPORTED_LANGUAGE_NAMES: Record<string, string> = {
  es: 'Spanish (Español)',
  en: 'English',
  fr: 'French (Français)',
  pt: 'Portuguese (Português)',
  it: 'Italian (Italiano)',
  de: 'German (Deutsch)',
  ca: 'Catalan (Català)',
  gl: 'Galician (Galego)',
  eu: 'Basque (Euskara)',
  nl: 'Dutch (Nederlands)',
  pl: 'Polish (Polski)',
  ru: 'Russian (Русский)',
  ja: 'Japanese (日本語)',
  ko: 'Korean (한국어)',
  zh: 'Simplified Chinese (简体中文)',
  ar: 'Arabic (العربية)',
  hi: 'Hindi (हिन्दी)'
};

export function resolveInsightLanguageLabel(language?: string, languageName?: string): {
  code: string;
  name: string;
} {
  const normalizedCode = (language || 'es').trim().toLowerCase().slice(0, 5);
  const baseCode = normalizedCode.split('-')[0] || 'es';
  const resolvedCode = SUPPORTED_LANGUAGE_NAMES[baseCode] ? baseCode : 'es';
  const cleanProvided = typeof languageName === 'string' ? languageName.trim().slice(0, 48) : '';
  return {
    code: resolvedCode,
    name: cleanProvided || SUPPORTED_LANGUAGE_NAMES[resolvedCode]
  };
}

export function validateMeteorologicalInsightBody(
  raw: unknown
): { ok: true; body: MeteorologicalInsightRequestBody } | { ok: false; error: string } {
  if (!raw || typeof raw !== 'object') {
    return {
      ok: false,
      error: 'Missing match or weather state payload to generate insight.'
    };
  }
  const candidate = raw as Partial<MeteorologicalInsightRequestBody>;
  if (!candidate.currentWeather || typeof candidate.currentWeather !== 'object') {
    return {
      ok: false,
      error: 'Missing currentWeather snapshot in request payload.'
    };
  }
  if (!candidate.activePlayer || typeof candidate.activePlayer !== 'object') {
    return {
      ok: false,
      error: 'Missing activePlayer snapshot in request payload.'
    };
  }
  return {
    ok: true,
    body: candidate as MeteorologicalInsightRequestBody
  };
}

export function buildMeteorologicalSystemInstruction(
  language?: string,
  languageName?: string
): string {
  const targetLang = resolveInsightLanguageLabel(language, languageName);
  return (
    'You are the Strategic Meteorological Observatory of Commonspoly (Original Edition). ' +
    'You analyze the current board state, recent turn logs, and the 3-turn weather forecast. ' +
    'Key game rules: in favorable weather (RAIN, SUNNY, TEMPERATE), Situation Cards have a 92% success rate; ' +
    'in adverse weather (SNOW, DROUGHT), success drops to 68%. Communalizing Environment (ENVIRONMENT) tiles stabilizes the climate toward rain/sun in AUTO mode; ' +
    'if 4 or more environmental tiles remain private, weather drifts toward Extreme Drought or Snow. ' +
    'In-situ Neighborhood Decisions require moving pawns onto the target polling tiles before voting. ' +
    'For the riskLevel field, output EXACTLY one canonical token from: FAVORABLE, CAUTION, CRITICAL. ' +
    `Respond in clear, concise, actionable ${targetLang.name} (locale code "${targetLang.code}") for all human-readable fields ` +
    '(headline, forecastSummary, prioritizedResources[*].target/action/reason, neighborhoodAdvice, nextTurnAction), ' +
    'using exclusively the provided game telemetry.'
  );
}

export function buildMeteorologicalPromptPayload(body: MeteorologicalInsightRequestBody): string {
  const targetLang = resolveInsightLanguageLabel(body.language, body.languageName);
  const promptPayload = {
    responseLanguage: `${targetLang.name} (${targetLang.code})`,
    round: `${body.round ?? 1}/20`,
    phase: body.phase,
    activePlayer: body.activePlayer,
    collectiveLegitimacy: `${body.collectiveLegitimacy}/${body.requiredLegitimacyForAgora}`,
    currentWeather: body.currentWeather,
    forecastNextTurns: body.forecast ?? [],
    resourceBreakdown: body.resourceBreakdown ?? [],
    activeNeighborhoodDecision: body.neighborhoodDecision ?? null,
    activeGlobalCard: body.currentGlobalCard ?? null,
    activeUnexpectedCrisis: body.activeCrisis ?? null,
    recentLogs: (body.recentLogs ?? []).slice(0, 12)
  };

  return (
    `Analyze the following Commonspoly match telemetry and weather forecast, and emit a tactical brief in ${targetLang.name}:\n` +
    JSON.stringify(promptPayload, null, 2)
  );
}

export function normalizeInsightRiskLevel(rawRiskLevel: unknown): CanonicalRiskLevel {
  const val = String(rawRiskLevel ?? '').trim().toUpperCase();
  if (
    val === 'CRITICAL' ||
    val.includes('CRÍTIC') ||
    val.includes('CRITIC') ||
    val.includes('HIGH') ||
    val.includes('ALTO') ||
    val.includes('SEVERE') ||
    val.includes('حرج') ||
    val.includes('危険') ||
    val.includes('위험') ||
    val.includes('危急') ||
    val.includes('КРИТ')
  ) {
    return 'CRITICAL';
  }
  if (
    val === 'CAUTION' ||
    val.includes('PRECAUC') ||
    val.includes('WARN') ||
    val.includes('MODERAT') ||
    val.includes('ATTENTION') ||
    val.includes('CUIDADO') ||
    val.includes('ACHTUNG') ||
    val.includes('VORSICHT') ||
    val.includes('UWAGA') ||
    val.includes('تحذير') ||
    val.includes('注意') ||
    val.includes('주의') ||
    val.includes('ВНИМ')
  ) {
    return 'CAUTION';
  }
  return 'FAVORABLE';
}
