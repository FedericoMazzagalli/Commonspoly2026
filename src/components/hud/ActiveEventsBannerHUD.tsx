/**
 * ActiveEventsBannerHUD.tsx
 * Muestra las alertas activas de Crisis Inesperada y Evento Climático Dinámico
 * tanto en versión escritorio/tablet horizontal como en versión compacta móvil.
 */

import React from 'react';
import { AlertTriangle, CloudRain, Flame, Snowflake, Sun, Wind } from 'lucide-react';
import type { DynamicWeatherEvent, UnexpectedCrisisEvent } from '../../types/game';
import { formatWeatherImpactSummary } from '../../utils/weatherEvents';
import type { TranslationDict } from '../../i18n/types';

interface ActiveEventsBannerHUDProps {
  localizedActiveCrisis: UnexpectedCrisisEvent | null;
  localizedActiveWeatherEvent: DynamicWeatherEvent | null;
  compact: boolean;
  t: TranslationDict;
}

export const ActiveEventsBannerHUD: React.FC<ActiveEventsBannerHUDProps> = ({
  localizedActiveCrisis,
  localizedActiveWeatherEvent,
  compact,
  t
}) => {
  if (!localizedActiveCrisis && !localizedActiveWeatherEvent) {
    return null;
  }

  if (compact) {
    return (
      <>
        {localizedActiveCrisis && (
          <div
            role="status"
            aria-label={t.hud.crisisActiveAria}
            className={`pointer-events-auto w-full rounded-xl border px-3 py-1.5 shadow-lg text-[11px] flex items-center gap-2 ${
              localizedActiveCrisis.severity === 'OPPORTUNITY'
                ? 'bg-emerald-950/90 border-emerald-600/70 text-emerald-100'
                : localizedActiveCrisis.severity === 'WARNING'
                ? 'bg-amber-950/90 border-amber-600/70 text-amber-100'
                : 'bg-rose-950/90 border-rose-600/70 text-rose-100'
            }`}
          >
            <AlertTriangle className="w-3.5 h-3.5 shrink-0" />
            <span className="font-bold truncate flex-1">{localizedActiveCrisis.title}</span>
            <span className="px-1.5 py-0.5 rounded bg-slate-950/70 text-[10px] font-bold tabular-nums shrink-0">
              {localizedActiveCrisis.turnsRemaining}
              {t.hud.turnShortUnit}
            </span>
          </div>
        )}
        {localizedActiveWeatherEvent && (
          <div
            role="status"
            aria-label={t.hud.weatherAlertActiveAria}
            className={`pointer-events-auto w-full rounded-xl border px-3 py-1.5 shadow-lg text-[11px] flex items-center gap-2 ${
              localizedActiveWeatherEvent.severity === 'BENEFICIAL'
                ? 'bg-emerald-950/90 border-emerald-500/70 text-emerald-100'
                : localizedActiveWeatherEvent.severity === 'WARNING'
                ? 'bg-cyan-950/90 border-cyan-500/70 text-cyan-100'
                : 'bg-orange-950/90 border-orange-500/70 text-orange-100'
            }`}
          >
            <CloudRain className="w-3.5 h-3.5 shrink-0" />
            <span className="font-bold truncate flex-1">
              {localizedActiveWeatherEvent.title} ·{' '}
              {formatWeatherImpactSummary(localizedActiveWeatherEvent, t.weatherData)}
            </span>
            <span className="text-[10px] font-bold tabular-nums shrink-0">
              {localizedActiveWeatherEvent.turnsRemaining}
              {t.hud.turnShortUnit}
            </span>
          </div>
        )}
      </>
    );
  }

  return (
    <>
      {localizedActiveCrisis && (
        <div
          role="status"
          aria-label={t.hud.crisisActiveAria}
          className={`pointer-events-auto max-w-md rounded-xl border px-3 py-2 shadow-lg text-xs flex items-start gap-2.5 ${
            localizedActiveCrisis.severity === 'OPPORTUNITY'
              ? 'bg-emerald-950/90 border-emerald-600/70 text-emerald-100'
              : localizedActiveCrisis.severity === 'WARNING'
              ? 'bg-amber-950/90 border-amber-600/70 text-amber-100'
              : 'bg-rose-950/90 border-rose-600/70 text-rose-100'
          }`}
        >
          <AlertTriangle
            className={`w-4 h-4 shrink-0 mt-0.5 ${
              localizedActiveCrisis.severity === 'OPPORTUNITY'
                ? 'text-emerald-400'
                : localizedActiveCrisis.severity === 'WARNING'
                ? 'text-amber-400'
                : 'text-rose-400'
            }`}
          />
          <div className="min-w-0 flex-1 space-y-0.5 text-start">
            <div className="flex items-center justify-between gap-2">
              <span className="font-bold truncate">{localizedActiveCrisis.title}</span>
              <span className="px-1.5 py-0.5 rounded bg-slate-950/70 text-[10px] font-bold tabular-nums shrink-0">
                {localizedActiveCrisis.turnsRemaining}{' '}
                {localizedActiveCrisis.turnsRemaining === 1
                  ? t.hud.turnShortUnit
                  : t.hud.turnsPluralUnit}
              </span>
            </div>
            <p className="text-[11px] opacity-90 leading-snug">
              {localizedActiveCrisis.description}
            </p>
          </div>
        </div>
      )}

      {localizedActiveWeatherEvent && (
        <div
          role="status"
          aria-label={t.hud.weatherAlertActiveAria}
          className={`pointer-events-auto max-w-md rounded-xl border px-3 py-2 shadow-lg text-xs flex items-start gap-2.5 ${
            localizedActiveWeatherEvent.severity === 'BENEFICIAL'
              ? 'bg-emerald-950/90 border-emerald-500/70 text-emerald-100'
              : localizedActiveWeatherEvent.severity === 'WARNING'
              ? 'bg-cyan-950/90 border-cyan-500/70 text-cyan-100'
              : 'bg-orange-950/90 border-orange-500/70 text-orange-100'
          }`}
        >
          {localizedActiveWeatherEvent.weatherType === 'RAIN' ? (
            <CloudRain className="w-4 h-4 text-cyan-300 shrink-0 mt-0.5" />
          ) : localizedActiveWeatherEvent.weatherType === 'SNOW' ? (
            <Snowflake className="w-4 h-4 text-sky-200 shrink-0 mt-0.5" />
          ) : localizedActiveWeatherEvent.weatherType === 'SUNNY' ? (
            <Sun className="w-4 h-4 text-amber-300 shrink-0 mt-0.5" />
          ) : localizedActiveWeatherEvent.weatherType === 'DROUGHT' ? (
            <Flame className="w-4 h-4 text-orange-300 shrink-0 mt-0.5" />
          ) : (
            <Wind className="w-4 h-4 text-emerald-300 shrink-0 mt-0.5" />
          )}
          <div className="min-w-0 flex-1 space-y-0.5 text-start">
            <div className="flex items-center justify-between gap-2">
              <span className="font-bold truncate">
                {localizedActiveWeatherEvent.title} ·{' '}
                {formatWeatherImpactSummary(localizedActiveWeatherEvent, t.weatherData)}
              </span>
              <span className="text-[10px] font-bold tabular-nums shrink-0 opacity-90">
                {localizedActiveWeatherEvent.turnsRemaining}{' '}
                {localizedActiveWeatherEvent.turnsRemaining === 1
                  ? t.hud.turnShortUnit
                  : t.hud.turnsPluralUnit}
              </span>
            </div>
            <p className="text-[11px] opacity-90 leading-snug">
              {t.hud.affectedTilesLabel}: {localizedActiveWeatherEvent.affectedTileNames.join(', ')}.
            </p>
          </div>
        </div>
      )}
    </>
  );
};
