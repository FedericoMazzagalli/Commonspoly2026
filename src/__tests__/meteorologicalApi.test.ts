// @vitest-environment node
import { describe, expect, it, vi } from 'vitest';
import {
  buildMeteorologicalPromptPayload,
  buildMeteorologicalSystemInstruction,
  normalizeInsightRiskLevel,
  resolveInsightLanguageLabel,
  validateMeteorologicalInsightBody,
  type MeteorologicalInsightRequestBody
} from '../utils/meteorologicalInsightApi';

function makeValidPayload(language = 'es'): MeteorologicalInsightRequestBody {
  return {
    language,
    round: 4,
    phase: 'PLAYER_TURN_READY',
    activePlayer: {
      name: 'Carolina',
      wellness: 6,
      legitimacy: 5,
      positionName: 'Agua Comunal',
      inAgora: false,
      skills: { care: 3, occupy: 2, share: 3, regenerate: 2 }
    },
    collectiveLegitimacy: 14,
    requiredLegitimacyForAgora: 24,
    currentWeather: {
      type: 'RAIN',
      mode: 'AUTO',
      intensity: 0.78,
      label: 'Lluvia Fértil',
      description: 'Clima propicio para regenerar bienes.',
      envCommonCount: 3,
      envPublicCount: 1,
      envPrivateCount: 2,
      totalEnvTiles: 6
    },
    forecast: [
      {
        turnOffset: 1,
        round: 4,
        weatherType: 'SUNNY',
        label: 'Sol Templado',
        intensity: 0.65,
        situationSuccessPercent: 92
      }
    ],
    resourceBreakdown: [
      {
        category: 'ENVIRONMENT',
        common: 3,
        publicCount: 1,
        privateCount: 2,
        total: 6,
        priorityPrivateNames: ['Parque Fluvial']
      }
    ],
    neighborhoodDecision: null,
    currentGlobalCard: null,
    activeCrisis: null,
    recentLogs: [{ round: 4, actor: 'Carolina', type: 'ACTION', message: 'Desbloquea solar vecinal.' }]
  };
}

describe('Meteorological Insight API Validation & Multilingual Responses', () => {
  it('validates payloads and returns descriptive errors when missing state', () => {
    expect(validateMeteorologicalInsightBody(null).ok).toBe(false);
    expect(validateMeteorologicalInsightBody({}).ok).toBe(false);
    expect(
      validateMeteorologicalInsightBody({ currentWeather: { type: 'RAIN' } }).ok
    ).toBe(false);

    const okRes = validateMeteorologicalInsightBody(makeValidPayload('en'));
    expect(okRes.ok).toBe(true);
  });

  it('normalizes localized risk levels into canonical FAVORABLE/CAUTION/CRITICAL tokens', () => {
    expect(normalizeInsightRiskLevel('CRITICAL')).toBe('CRITICAL');
    expect(normalizeInsightRiskLevel('Crítico')).toBe('CRITICAL');
    expect(normalizeInsightRiskLevel('حرج')).toBe('CRITICAL');
    expect(normalizeInsightRiskLevel('危険')).toBe('CRITICAL');
    expect(normalizeInsightRiskLevel('Precaución')).toBe('CAUTION');
    expect(normalizeInsightRiskLevel('Achtung')).toBe('CAUTION');
    expect(normalizeInsightRiskLevel('Favorable')).toBe('FAVORABLE');
  });

  it('generates multilingual system instructions and handles mocked API responses for es, en, ar, ja', async () => {
    const targetLocales = ['es', 'en', 'ar', 'ja'] as const;

    const handleSimulatedInsight = async (
      rawBody: unknown,
      mockGenerator: (systemInstruction: string, prompt: string) => Promise<Record<string, unknown>>
    ): Promise<{ status: number; json: Record<string, unknown> }> => {
      const validation = validateMeteorologicalInsightBody(rawBody);
      if (!validation.ok) {
        return { status: 400, json: { error: validation.error } };
      }
      const sys = buildMeteorologicalSystemInstruction(
        validation.body.language,
        validation.body.languageName
      );
      const prompt = buildMeteorologicalPromptPayload(validation.body);
      const modelOut = await mockGenerator(sys, prompt);
      return {
        status: 200,
        json: {
          ...modelOut,
          riskLevel: normalizeInsightRiskLevel(modelOut.riskLevel)
        }
      };
    };

    const invalidResp = await handleSimulatedInsight({ round: 1 }, vi.fn());
    expect(invalidResp.status).toBe(400);

    for (const code of targetLocales) {
      const resolved = resolveInsightLanguageLabel(code);
      const mockGemini = vi.fn(async (sys: string, prompt: string) => {
        expect(sys).toContain(resolved.code);
        expect(prompt).toContain(resolved.name);
        return {
          headline: `Briefing (${code})`,
          riskLevel: code === 'ar' ? 'تحذير' : code === 'ja' ? '危険' : 'FAVORABLE',
          forecastSummary: `Summary in ${code}`,
          prioritizedResources: [
            { target: 'Parque Fluvial', action: 'Comunalizar', reason: 'Estabiliza el clima' }
          ],
          neighborhoodAdvice: `Advice in ${code}`,
          nextTurnAction: `Action in ${code}`
        };
      });

      const res = await handleSimulatedInsight(makeValidPayload(code), mockGemini);
      expect(res.status).toBe(200);
      expect(mockGemini).toHaveBeenCalledTimes(1);
      expect(res.json.headline).toBe(`Briefing (${code})`);
      if (code === 'ar') expect(res.json.riskLevel).toBe('CAUTION');
      if (code === 'ja') expect(res.json.riskLevel).toBe('CRITICAL');
      if (code === 'es' || code === 'en') expect(res.json.riskLevel).toBe('FAVORABLE');
    }
  });
});
