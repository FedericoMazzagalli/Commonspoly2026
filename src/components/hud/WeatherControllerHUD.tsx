/**
 * WeatherControllerHUD.tsx
 * Controlador de clima dinámico integrado en el HUD de Commonspoly.
 * Refleja el estado de los recursos medioambientales (Costas, Bosques, Parques, etc.)
 * y permite controlar o consultar las condiciones atmosféricas del tablero 3D:
 * - Lluvia Regenerativa (RAIN)
 * - Nevada Invernal (SNOW)
 * - Día Soleado (SUNNY)
 * - Auto Ecológico (AUTO)
 */

import React, { useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import {
  CloudRain,
  Snowflake,
  Sun,
  Wind,
  Sparkles,
  ChevronDown,
  ChevronUp,
  Droplets,
  Flame,
  Info,
  Clock,
  Sunrise,
  Sunset,
  Moon,
  Radar,
  SlidersHorizontal
} from 'lucide-react';
import { GameEngineState, TimeOfDayMode, WeatherMode } from '../../types/game';
import { resolveWeather } from '../../utils/weather';
import { resolveCardAtmosphere, resolveGameTimeOfDay } from '../../utils/atmosphere';
import { formatWeatherImpactSummary } from '../../utils/weatherEvents';
import { playSound } from '../../utils/audio';
import { HUD_EASE, isReducedMotionActive } from '../ui/MotionPrimitives';
import { useI18n } from '../../i18n';
import { getLocalizedWeatherEvent } from '../../i18n/content';

interface WeatherControllerHUDProps {
  state: GameEngineState;
  onSetWeatherMode: (mode: WeatherMode) => void;
  onSetWeatherIntensity?: (intensity: number) => void;
  onSetTimeOfDayMode?: (mode: TimeOfDayMode) => void;
  isMeteorologicalInsightOpen?: boolean;
  onToggleMeteorologicalInsight?: () => void;
  onOpenAdvancedWeatherSettings?: () => void;
}

export const WeatherControllerHUD: React.FC<WeatherControllerHUDProps> = ({
  state,
  onSetWeatherMode,
  onSetWeatherIntensity,
  onSetTimeOfDayMode,
  isMeteorologicalInsightOpen = false,
  onToggleMeteorologicalInsight,
  onOpenAdvancedWeatherSettings
}) => {
  const { t, language } = useI18n();
  const [isExpanded, setIsExpanded] = useState(false);
  const localizedWeatherEvent = state.activeWeatherEvent
    ? getLocalizedWeatherEvent(state.activeWeatherEvent, language, state.tiles)
    : null;
  const condition = resolveWeather(
    state.tiles,
    state.weatherMode,
    state.weatherIntensity ?? 0.85,
    state.round,
    state.activePlayerIndex,
    localizedWeatherEvent
  );
  const timeInfo = resolveGameTimeOfDay(
    state.round,
    state.activePlayerIndex,
    state.players.length || 4,
    state.timeOfDayMode ?? 'AUTO'
  );
  const cardInfo = resolveCardAtmosphere({
    phase: state.phase,
    activeModal: state.activeModal,
    currentGlobalCard: state.currentGlobalCard,
    currentSituationCard: state.currentSituationCard
  });

  const getTheme = () => {
    switch (condition.type) {
      case 'RAIN':
        return {
          icon: <CloudRain className="w-3.5 h-3.5 text-cyan-400 shrink-0" />,
          accent: 'border-cyan-500/60 bg-cyan-950/40 text-cyan-200',
          badgeBg: 'bg-cyan-500/20 text-cyan-300 border-cyan-500/40',
          dot: 'bg-cyan-400'
        };
      case 'SNOW':
        return {
          icon: <Snowflake className="w-3.5 h-3.5 text-sky-200 shrink-0" />,
          accent: 'border-sky-300/60 bg-sky-950/40 text-sky-100',
          badgeBg: 'bg-sky-400/20 text-sky-200 border-sky-300/50',
          dot: 'bg-sky-200'
        };
      case 'SUNNY':
        return {
          icon: <Sun className="w-3.5 h-3.5 text-amber-400 shrink-0" />,
          accent: 'border-amber-500/60 bg-amber-950/40 text-amber-200',
          badgeBg: 'bg-amber-500/20 text-amber-300 border-amber-500/40',
          dot: 'bg-amber-400'
        };
      case 'DROUGHT':
        return {
          icon: <Flame className="w-3.5 h-3.5 text-orange-400 shrink-0" />,
          accent: 'border-orange-500/60 bg-orange-950/40 text-orange-200',
          badgeBg: 'bg-orange-500/20 text-orange-300 border-orange-500/40',
          dot: 'bg-orange-400'
        };
      case 'TEMPERATE':
      default:
        return {
          icon: <Wind className="w-3.5 h-3.5 text-emerald-400 shrink-0" />,
          accent: 'border-emerald-500/60 bg-emerald-950/40 text-emerald-200',
          badgeBg: 'bg-emerald-500/20 text-emerald-300 border-emerald-500/40',
          dot: 'bg-emerald-400'
        };
    }
  };

  const theme = getTheme();

  const handleSelectMode = (mode: WeatherMode) => {
    playSound.uiToggle(true);
    onSetWeatherMode(mode);
  };

  const intensityPct = Math.round(condition.intensity * 100);

  return (
    <div
      aria-label={t.weatherCtrl.ariaLabel}
      className="hud-surface pointer-events-auto bg-slate-900/90 border border-slate-800 rounded-2xl shadow-xl text-slate-100 overflow-hidden transition-all text-xs"
    >
      {/* Barra principal compacta con accesos directos rápidos */}
      <div className="flex items-center justify-between gap-2 px-3 py-1.5">
        <button
          type="button"
          onClick={() => {
            playSound.uiToggle(!isExpanded);
            setIsExpanded(!isExpanded);
          }}
          className="flex items-center gap-2 hover:opacity-90 transition-opacity text-start cursor-pointer min-w-0 min-h-[44px] md:min-h-0"
        >
          <div className={`p-1 rounded-lg border ${theme.badgeBg}`}>
            {theme.icon}
          </div>
          <div className="flex flex-col leading-tight min-w-0">
            <span className="font-bold text-white text-[11px] truncate">
              {condition.label}
            </span>
            <span className="text-[10px] text-slate-400 tabular-nums truncate">
              {timeInfo.formattedHour} · {timeInfo.phaseLabel} · {intensityPct}% · {condition.envCommonCount}/{condition.totalEnvTiles} {t.weatherCtrl.commonsLabel}
            </span>
          </div>
        </button>

        {/* Acceso rápido a modos climáticos en barra compacta */}
        <div className="flex items-center gap-1 ps-1 shrink-0">
          <button
            type="button"
            onClick={() => handleSelectMode('AUTO')}
            className={`min-w-[44px] min-h-[44px] md:min-w-0 md:min-h-0 flex items-center justify-center p-1.5 md:p-1 rounded-lg transition-colors ${
              condition.mode === 'AUTO'
                ? 'bg-teal-700 text-white shadow-sm'
                : 'text-slate-400 hover:text-white hover:bg-slate-800'
            }`}
            title={t.weatherCtrl.quickAutoTitle.replace('{desc}', condition.description)}
            aria-label={t.weatherCtrl.quickAutoAria}
          >
            <Sparkles className="w-3.5 h-3.5" />
          </button>

          <button
            type="button"
            onClick={() => handleSelectMode('RAIN')}
            className={`min-w-[44px] min-h-[44px] md:min-w-0 md:min-h-0 flex items-center justify-center p-1.5 md:p-1 rounded-lg transition-colors ${
              condition.mode === 'RAIN'
                ? 'bg-cyan-700 text-white shadow-sm'
                : 'text-slate-400 hover:text-cyan-300 hover:bg-slate-800'
            }`}
            title={t.weatherCtrl.quickRainTitle}
            aria-label={t.weatherCtrl.quickRainAria}
          >
            <CloudRain className="w-3.5 h-3.5" />
          </button>

          <button
            type="button"
            onClick={() => handleSelectMode('SNOW')}
            className={`min-w-[44px] min-h-[44px] md:min-w-0 md:min-h-0 flex items-center justify-center p-1.5 md:p-1 rounded-lg transition-colors ${
              condition.mode === 'SNOW'
                ? 'bg-sky-600 text-white shadow-sm'
                : 'text-slate-400 hover:text-sky-200 hover:bg-slate-800'
            }`}
            title={t.weatherCtrl.quickSnowTitle}
            aria-label={t.weatherCtrl.quickSnowAria}
          >
            <Snowflake className="w-3.5 h-3.5" />
          </button>

          <button
            type="button"
            onClick={() => handleSelectMode('SUNNY')}
            className={`min-w-[44px] min-h-[44px] md:min-w-0 md:min-h-0 flex items-center justify-center p-1.5 md:p-1 rounded-lg transition-colors ${
              condition.mode === 'SUNNY'
                ? 'bg-amber-600 text-white shadow-sm'
                : 'text-slate-400 hover:text-amber-300 hover:bg-slate-800'
            }`}
            title={t.weatherCtrl.quickSunnyTitle}
            aria-label={t.weatherCtrl.quickSunnyAria}
          >
            <Sun className="w-3.5 h-3.5" />
          </button>

          {onToggleMeteorologicalInsight && (
            <button
              type="button"
              onClick={() => {
                playSound.uiToggle(!isMeteorologicalInsightOpen);
                onToggleMeteorologicalInsight();
              }}
              className={`min-w-[44px] min-h-[44px] md:min-w-0 md:min-h-0 flex items-center justify-center p-1.5 md:p-1 rounded-lg transition-colors ${
                isMeteorologicalInsightOpen
                  ? 'bg-cyan-600 text-white shadow-sm'
                  : 'text-cyan-300 hover:text-white hover:bg-slate-800'
              }`}
              title={t.weatherCtrl.insightTitle}
              aria-label={t.weatherCtrl.insightAria}
              aria-expanded={isMeteorologicalInsightOpen}
            >
              <Radar className="w-3.5 h-3.5" />
            </button>
          )}

          {/* Botón expandir/contraer panel completo */}
          <button
            type="button"
            onClick={() => {
              playSound.uiToggle(!isExpanded);
              setIsExpanded(!isExpanded);
            }}
            className="min-w-[44px] min-h-[44px] md:min-w-0 md:min-h-0 flex items-center justify-center p-1.5 md:p-1 rounded-lg text-slate-400 hover:text-white hover:bg-slate-800 transition-colors ms-0.5"
            title={isExpanded ? t.weatherCtrl.expandHide : t.weatherCtrl.expandShow}
            aria-label={isExpanded ? t.weatherCtrl.expandHide : t.weatherCtrl.expandShow}
          >
            {isExpanded ? <ChevronUp className="w-3.5 h-3.5" /> : <ChevronDown className="w-3.5 h-3.5" />}
          </button>
        </div>
      </div>

      {/* Panel expandido con detalles y selectores */}
      <AnimatePresence initial={false}>
      {isExpanded && (
        <motion.div
          initial={isReducedMotionActive() ? { opacity: 0 } : { opacity: 0, y: -4 }}
          animate={isReducedMotionActive() ? { opacity: 1 } : { opacity: 1, y: 0 }}
          exit={isReducedMotionActive() ? { opacity: 0 } : { opacity: 0, y: -4 }}
          transition={{ duration: isReducedMotionActive() ? 0.01 : 0.18, ease: HUD_EASE }}
          className="p-3 border-t border-slate-800/80 bg-slate-950/60 space-y-2.5"
        >
          <p className="text-[11px] text-slate-300 leading-relaxed flex items-start gap-1.5">
            <Info className="w-3.5 h-3.5 text-teal-400 shrink-0 mt-0.5" />
            <span>{condition.description}</span>
          </p>

          {localizedWeatherEvent && (
            <div
              className={`p-2 rounded-xl border text-[10px] space-y-1 ${
                localizedWeatherEvent.severity === 'BENEFICIAL'
                  ? 'bg-emerald-950/60 border-emerald-600/50 text-emerald-100'
                  : 'bg-orange-950/60 border-orange-600/50 text-orange-100'
              }`}
            >
              <div className="flex items-center justify-between gap-2 font-bold">
                <span>{localizedWeatherEvent.title}</span>
                <span className="tabular-nums">
                  {localizedWeatherEvent.turnsRemaining}{t.hud.turnShortUnit} ·{' '}
                  {formatWeatherImpactSummary(localizedWeatherEvent, t.weatherData)}
                </span>
              </div>
              <p className="opacity-90 leading-snug">
                {t.hud.affectedTilesLabel}: {localizedWeatherEvent.affectedTileNames.join(', ')}.
              </p>
            </div>
          )}

          {/* Desglose de bienes ambientales */}
          <div className="p-2 rounded-xl bg-slate-900/80 border border-slate-800 flex items-center justify-between text-[10px] tabular-nums">
            <span className="text-emerald-300 font-semibold flex items-center gap-1">
              <Droplets className="w-3 h-3" />
              {condition.envCommonCount} {t.hud.commonPlural}
            </span>
            <span className="text-slate-500">·</span>
            <span className="text-sky-300 font-semibold">
              {condition.envPublicCount} {t.hud.publicPlural}
            </span>
            <span className="text-slate-500">·</span>
            <span className="text-rose-300 font-semibold flex items-center gap-1">
              <Flame className="w-3 h-3" />
              {condition.envPrivateCount} {t.hud.privatePlural}
            </span>
          </div>

          {/* Selector de modo de clima con botones nombrados */}
          <div className="space-y-1">
            <div className="flex items-center gap-1 text-[10px] font-bold text-teal-300 uppercase tracking-wider">
              <Sparkles className="w-3 h-3" />
              <span>{t.weatherCtrl.sectorTitle}</span>
            </div>
            <div className="grid grid-cols-4 gap-1 text-[10px]">
              <button
                type="button"
                onClick={() => handleSelectMode('AUTO')}
                className={`min-h-[44px] md:min-h-0 py-1.5 px-1 rounded-lg border font-semibold truncate transition-colors flex items-center justify-center gap-1 ${
                  condition.mode === 'AUTO'
                    ? 'bg-teal-700 text-white border-teal-500'
                    : 'bg-slate-800/80 text-slate-300 hover:text-white border-slate-700'
                }`}
                title={t.weatherCtrl.autoTooltip}
              >
                <Sparkles className="w-3 h-3 shrink-0" />
                <span>{t.weatherCtrl.autoLabel}</span>
              </button>

              <button
                type="button"
                onClick={() => handleSelectMode('RAIN')}
                className={`min-h-[44px] md:min-h-0 py-1.5 px-1 rounded-lg border font-semibold truncate transition-colors flex items-center justify-center gap-1 ${
                  condition.mode === 'RAIN'
                    ? 'bg-cyan-700 text-white border-cyan-500'
                    : 'bg-slate-800/80 text-slate-300 hover:text-cyan-200 border-slate-700'
                }`}
                title={t.weatherCtrl.rainTooltip}
              >
                <CloudRain className="w-3 h-3 shrink-0" />
                <span>{t.weatherCtrl.rainLabel}</span>
              </button>

              <button
                type="button"
                onClick={() => handleSelectMode('SNOW')}
                className={`min-h-[44px] md:min-h-0 py-1.5 px-1 rounded-lg border font-semibold truncate transition-colors flex items-center justify-center gap-1 ${
                  condition.mode === 'SNOW'
                    ? 'bg-sky-600 text-white border-sky-400'
                    : 'bg-slate-800/80 text-slate-300 hover:text-sky-200 border-slate-700'
                }`}
                title={t.weatherCtrl.snowTooltip}
              >
                <Snowflake className="w-3 h-3 shrink-0" />
                <span>{t.weatherCtrl.snowLabel}</span>
              </button>

              <button
                type="button"
                onClick={() => handleSelectMode('SUNNY')}
                className={`min-h-[44px] md:min-h-0 py-1.5 px-1 rounded-lg border font-semibold truncate transition-colors flex items-center justify-center gap-1 ${
                  condition.mode === 'SUNNY'
                    ? 'bg-amber-600 text-white border-amber-400'
                    : 'bg-slate-800/80 text-slate-300 hover:text-amber-200 border-slate-700'
                }`}
                title={t.weatherCtrl.sunnyTooltip}
              >
                <Sun className="w-3 h-3 shrink-0" />
                <span>{t.weatherCtrl.sunnyLabel}</span>
              </button>
            </div>
          </div>

          {/* Control gradual de intensidad ambiental */}
          {onSetWeatherIntensity && (
            <div className="pt-1 space-y-1">
              <div className="flex items-center justify-between text-[10px]">
                <span className="text-slate-400 font-semibold">
                  {t.weatherCtrl.intensityLbl}
                </span>
                <span className="text-teal-300 font-bold tabular-nums">
                  {condition.mode === 'AUTO'
                    ? t.weatherCtrl.intensityAuto.replace('{pct}', String(intensityPct))
                    : t.weatherCtrl.intensityManual.replace('{pct}', String(intensityPct))}
                </span>
              </div>
              <input
                type="range"
                min={20}
                max={100}
                step={5}
                value={Math.round((condition.mode === 'AUTO' ? condition.intensity : state.weatherIntensity ?? 0.85) * 100)}
                onChange={(e) => {
                  const nextVal = Number(e.target.value) / 100;
                  if (condition.mode === 'AUTO') {
                    onSetWeatherMode(condition.type);
                  }
                  onSetWeatherIntensity(nextVal);
                }}
                aria-label={t.weatherCtrl.intensityAria}
                className="w-full h-2 md:h-1.5 bg-slate-800 rounded-lg appearance-none cursor-pointer accent-teal-400"
              />
            </div>
          )}

          {/* Selector de Hora del Juego & Shader de Iluminación Global */}
          {onSetTimeOfDayMode && (
            <div className="pt-2 border-t border-slate-800/80 space-y-1.5">
              <div className="flex items-center justify-between text-[10px] tabular-nums">
                <span className="font-bold text-teal-300 uppercase tracking-wider flex items-center gap-1">
                  <Clock className="w-3 h-3" />
                  <span>{t.weatherCtrl.globalLightTitle}</span>
                </span>
                <span className="text-slate-300 font-semibold">
                  {timeInfo.formattedHour} · {timeInfo.phaseLabel}
                </span>
              </div>

              <div className="grid grid-cols-5 gap-1 text-[10px]">
                {([
                  { id: 'AUTO', label: t.weatherCtrl.todAuto, icon: <Sparkles className="w-3 h-3 shrink-0" /> },
                  { id: 'DAWN', label: t.weatherCtrl.todDawn, icon: <Sunrise className="w-3 h-3 shrink-0" /> },
                  { id: 'NOON', label: t.weatherCtrl.todNoon, icon: <Sun className="w-3 h-3 shrink-0" /> },
                  { id: 'SUNSET', label: t.weatherCtrl.todSunset, icon: <Sunset className="w-3 h-3 shrink-0" /> },
                  { id: 'NIGHT', label: t.weatherCtrl.todNight, icon: <Moon className="w-3 h-3 shrink-0" /> }
                ] as const).map(opt => {
                  const active = (state.timeOfDayMode ?? 'AUTO') === opt.id;
                  return (
                    <button
                      key={opt.id}
                      type="button"
                      onClick={() => onSetTimeOfDayMode(opt.id)}
                      className={`min-h-[44px] md:min-h-0 py-1.5 px-1 rounded-lg border font-semibold truncate transition-colors flex flex-col items-center justify-center gap-0.5 ${
                        active
                          ? 'bg-teal-700 text-white border-teal-500'
                          : 'bg-slate-800/80 text-slate-300 hover:text-white border-slate-700'
                      }`}
                    >
                      {opt.icon}
                      <span>{opt.label}</span>
                    </button>
                  );
                })}
              </div>

              {cardInfo.kind !== 'NONE' && (
                <div className="text-[10px] text-amber-200/90 leading-snug pt-0.5">
                  <span className="font-semibold">{t.weatherCtrl.activeEventPrefix}</span> {cardInfo.label} · {cardInfo.description}
                </div>
              )}
            </div>
          )}

          {onOpenAdvancedWeatherSettings && (
            <div className="pt-2 border-t border-slate-800/80">
              <button
                type="button"
                onClick={() => {
                  playSound.modalOpen();
                  onOpenAdvancedWeatherSettings();
                }}
                className="w-full min-h-[44px] md:min-h-[34px] py-2 px-3 rounded-xl bg-slate-900 hover:bg-slate-800 border border-slate-700 text-sky-300 font-bold text-[11px] flex items-center justify-center gap-1.5 transition-colors whitespace-nowrap"
              >
                <SlidersHorizontal className="w-3.5 h-3.5 shrink-0" />
                <span>{t.weatherCtrl.advSettingsBtn}</span>
              </button>
            </div>
          )}
        </motion.div>
      )}
      </AnimatePresence>
    </div>
  );
};
