// @vitest-environment node
import { describe, expect, it } from 'vitest';
import {
  LOCALE_DICTIONARIES,
  SUPPORTED_LANGUAGES,
  loadAllLocaleDictionaries
} from '../i18n';
import {
  getLocalizedGlobalCard,
  getLocalizedLogMessage,
  getLocalizedSituationCard,
  getLocalizedTile,
  loadAllLocaleContents
} from '../i18n/content';
import { GLOBAL_CARDS, SITUATION_CARDS } from '../data/cards';
import { INITIAL_TILES } from '../data/tiles';

function flattenKeys(obj: unknown, prefix = ''): Array<{ key: string; value: unknown }> {
  if (!obj || typeof obj !== 'object' || Array.isArray(obj)) {
    return prefix ? [{ key: prefix, value: obj }] : [];
  }
  return Object.entries(obj as Record<string, unknown>).flatMap(([k, v]) => {
    const nextPrefix = prefix ? `${prefix}.${k}` : k;
    if (v && typeof v === 'object' && !Array.isArray(v)) {
      return flattenKeys(v, nextPrefix);
    }
    return [{ key: nextPrefix, value: v }];
  });
}

describe('17-Locale Translation Completeness & Parity', () => {
  it('exposes exactly 17 supported languages with RTL strictly on Arabic', () => {
    expect(SUPPORTED_LANGUAGES).toHaveLength(17);
    const codes = SUPPORTED_LANGUAGES.map(l => l.code);
    expect(codes).toEqual([
      'es',
      'en',
      'fr',
      'pt',
      'it',
      'de',
      'ca',
      'gl',
      'eu',
      'nl',
      'pl',
      'ru',
      'ja',
      'ko',
      'zh',
      'ar',
      'hi'
    ]);
    const rtlLocales = SUPPORTED_LANGUAGES.filter(l => l.dir === 'rtl').map(l => l.code);
    expect(rtlLocales).toEqual(['ar']);
  });

  it('loads all 17 locale dictionaries dynamically and validates full key parity and non-empty values', async () => {
    const dictionaries = await loadAllLocaleDictionaries();
    const esDict = dictionaries.es;
    const enDict = dictionaries.en;
    expect(esDict).toBeDefined();
    expect(enDict).toBeDefined();

    const esEntries = flattenKeys(esDict);
    const esKeySet = new Set(esEntries.map(e => e.key));
    expect(esKeySet.size).toBeGreaterThan(1500);

    const requiredNamespaces = [
      'quickTour',
      'chatHistoryPanel',
      'insightHud',
      'hud',
      'multiplayer',
      'pwa',
      'boardFallback',
      'cinema',
      'chatLog',
      'coopLog',
      'toastHud',
      'weatherCtrl',
      'bitacora',
      'historySidebar',
      'tutorial',
      'weatherData',
      'reputation',
      'efficiency',
      'timelineData'
    ] as const;

    for (const meta of SUPPORTED_LANGUAGES) {
      const dict = dictionaries[meta.code] ?? LOCALE_DICTIONARIES[meta.code];
      expect(dict, `Missing dictionary for ${meta.code}`).toBeDefined();

      for (const ns of requiredNamespaces) {
        expect(dict[ns], `Missing namespace ${ns} in ${meta.code}`).toBeDefined();
      }

      const entries = flattenKeys(dict);
      const keySet = new Set(entries.map(e => e.key));

      const missing = [...esKeySet].filter(k => !keySet.has(k));
      const extra = [...keySet].filter(k => !esKeySet.has(k));

      expect(missing, `Missing keys in ${meta.code}`).toEqual([]);
      expect(extra, `Extra keys in ${meta.code}`).toEqual([]);

      for (const { key, value } of entries) {
        if (typeof value === 'string') {
          expect(value.trim().length, `Empty string at ${meta.code}.${key}`).toBeGreaterThan(0);
        } else if (Array.isArray(value)) {
          expect(value.length, `Empty array at ${meta.code}.${key}`).toBeGreaterThan(0);
        }
      }

      if (meta.code !== 'en') {
        expect(dict.quickTour.guideHeader).not.toBe(enDict.quickTour.guideHeader);
        expect(dict.chatHistoryPanel.title).not.toBe(enDict.chatHistoryPanel.title);
        expect(dict.pwa.updateNowBtn).not.toBe(enDict.pwa.updateNowBtn);
        expect(dict.boardFallback.title2D).not.toBe(enDict.boardFallback.title2D);
      }
      if (meta.code !== 'es') {
        expect(dict.quickTour.guideHeader).not.toBe(esDict.quickTour.guideHeader);
        expect(dict.multiplayer.reclaimSeatBtn).not.toBe(esDict.multiplayer.reclaimSeatBtn);
      }
    }
  });

  it('loads all 17 dynamic content bundles with full parity for tiles, cards, characters, crises, and logs', async () => {
    const contents = await loadAllLocaleContents();
    const esContent = contents.es;
    const enContent = contents.en;
    expect(esContent).toBeDefined();
    expect(enContent).toBeDefined();

    const esKeys = new Set(flattenKeys(esContent).map(e => e.key));

    for (const meta of SUPPORTED_LANGUAGES) {
      const content = contents[meta.code];
      expect(content, `Missing dynamic content for ${meta.code}`).toBeDefined();

      const entries = flattenKeys(content);
      const keySet = new Set(entries.map(e => e.key));
      const missing = [...esKeys].filter(k => !keySet.has(k));
      const extra = [...keySet].filter(k => !esKeys.has(k));

      expect(missing, `Missing content keys in ${meta.code}`).toEqual([]);
      expect(extra, `Extra content keys in ${meta.code}`).toEqual([]);

      for (const { key, value } of entries) {
        if (typeof value === 'string') {
          expect(value.trim().length, `Empty content string at ${meta.code}.${key}`).toBeGreaterThan(0);
        }
      }
    }

    const localizedTileEn = getLocalizedTile(INITIAL_TILES[0], 'en');
    expect(localizedTileEn.name).not.toBe(INITIAL_TILES[0].name);

    const localizedGlobalJa = getLocalizedGlobalCard(GLOBAL_CARDS[0], 'ja');
    expect(localizedGlobalJa.title).not.toBe(GLOBAL_CARDS[0].title);

    const localizedSitAr = getLocalizedSituationCard(SITUATION_CARDS[0], 'ar');
    expect(localizedSitAr.title).not.toBe(SITUATION_CARDS[0].title);

    const localizedLogEn = getLocalizedLogMessage(
      {
        id: 'test_log',
        round: 1,
        timestamp: '10:00',
        actor: 'Carolina',
        message: 'fallback',
        type: 'ACTION',
        i18nKey: 'unlockCommon',
        i18nParams: { actor: 'Carolina', tileId: 2 }
      },
      INITIAL_TILES,
      'en'
    );
    expect(localizedLogEn).toContain('Carolina');
    expect(localizedLogEn).not.toBe('fallback');
  });
});
