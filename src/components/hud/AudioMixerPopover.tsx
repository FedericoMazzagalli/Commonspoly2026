/**
 * AudioMixerPopover.tsx
 * Popover modular para control de Audio Espacial 3D (HRTF), mezcla dinámica Naturaleza Urbana,
 * volúmenes independientes, háptica y post-procesado 3D.
 */

import React from 'react';
import { AnimatePresence, motion } from 'motion/react';
import {
  SlidersHorizontal,
  Headphones,
  X,
  Vibrate,
  Sparkles,
  CloudRain
} from 'lucide-react';
import { AmbientSoundscape, WeatherType } from '../../types/game';
import { useI18n } from '../../i18n';
import { audioManager, playSound } from '../../utils/audio';
import { AudioVisualizer } from './AudioVisualizer';
import { HUD_EASE, isReducedMotionActive } from '../ui/MotionPrimitives';

export interface AudioMixerPopoverProps {
  isOpen: boolean;
  onToggle: () => void;
  onClose: () => void;
  soundEnabled: boolean;
  activeSoundscape: AmbientSoundscape;
  activeWeather: {
    type: WeatherType;
    label: string;
    intensity: number;
  };
  urbanNatureMix: {
    birdsLevel: number;
    breezeLevel: number;
    trafficLevel: number;
  };
  spatialEnabled: boolean;
  onToggleSpatial: () => void;
  ambientVol: number;
  onChangeAmbientVol: (value: number) => void;
  sfxVol: number;
  onChangeSfxVol: (value: number) => void;
  hapticsEnabled: boolean;
  hapticsSupported: boolean;
  onToggleHaptics?: () => void;
  postProcessingEnabled: boolean;
  onTogglePostProcessing?: () => void;
  weatherFrequencyMultiplier?: number;
  onOpenWeatherSettings?: () => void;
}

export const AudioMixerPopover: React.FC<AudioMixerPopoverProps> = ({
  isOpen,
  onToggle,
  onClose,
  soundEnabled,
  activeSoundscape,
  activeWeather,
  urbanNatureMix,
  spatialEnabled,
  onToggleSpatial,
  ambientVol,
  onChangeAmbientVol,
  sfxVol,
  onChangeSfxVol,
  hapticsEnabled,
  hapticsSupported,
  onToggleHaptics,
  postProcessingEnabled,
  onTogglePostProcessing,
  weatherFrequencyMultiplier = 1,
  onOpenWeatherSettings
}) => {
  const { t } = useI18n();
  const reducedMotion = isReducedMotionActive();

  const soundscapeLabel =
    activeSoundscape === 'NATURE'
      ? t.hud.envNature
      : activeSoundscape === 'AGORA'
      ? t.hud.envAgora
      : t.hud.envUrban;

  return (
    <div className="relative">
      <button
        type="button"
        onClick={() => {
          audioManager.unlock();
          playSound.uiToggle(!isOpen);
          onToggle();
        }}
        className={`min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px] p-2 rounded-xl flex items-center justify-center transition-colors ${
          isOpen
            ? 'bg-teal-600 text-white'
            : 'text-slate-300 hover:text-white hover:bg-slate-800'
        }`}
        title={t.hud.mixerBtnTitle}
        aria-label={t.hud.mixerBtnTitle}
        aria-expanded={isOpen}
      >
        <SlidersHorizontal className="w-4 h-4" />
      </button>

      <AnimatePresence>
        {isOpen && (
          <motion.div
            initial={reducedMotion ? { opacity: 0 } : { opacity: 0, y: -8, scale: 0.98 }}
            animate={reducedMotion ? { opacity: 1 } : { opacity: 1, y: 0, scale: 1 }}
            exit={reducedMotion ? { opacity: 0 } : { opacity: 0, y: -6, scale: 0.98 }}
            transition={{ duration: reducedMotion ? 0.01 : 0.18, ease: HUD_EASE }}
            className="hud-surface absolute end-0 top-full mt-2 w-72 bg-slate-900/95 border border-slate-700/90 rounded-2xl shadow-2xl p-3.5 z-40 text-slate-100 space-y-3 text-start"
          >
            <div className="flex items-center justify-between gap-2 pb-2 border-b border-slate-800">
              <div className="flex items-center gap-2 min-w-0">
                <Headphones className="w-4 h-4 text-teal-400 shrink-0" />
                <span className="text-xs font-bold text-white tracking-wide truncate">
                  {t.hud.mixerTitle}
                </span>
              </div>
              <button
                type="button"
                onClick={onClose}
                className="min-w-[36px] min-h-[36px] flex items-center justify-center rounded-lg text-slate-400 hover:text-white hover:bg-slate-800 transition-colors shrink-0"
                aria-label={t.hud.mixerCloseAria}
              >
                <X className="w-3.5 h-3.5" />
              </button>
            </div>

            <div className="text-[11px] text-slate-400 flex items-center justify-between gap-2 tabular-nums">
              <span className="truncate">
                {t.hud.weatherLbl}: <strong className="text-slate-200">{activeWeather.label}</strong>
              </span>
              <span className="text-slate-600" aria-hidden="true">·</span>
              <span className="shrink-0">
                {Math.round(activeWeather.intensity * 100)}%
              </span>
            </div>

            <div className="text-[11px] text-slate-400 flex items-center justify-between gap-2">
              <span>{t.hud.baseEnvLbl}:</span>
              <span className="font-semibold text-teal-300">{soundscapeLabel}</span>
            </div>

            <AudioVisualizer
              soundEnabled={soundEnabled}
              soundscape={activeSoundscape}
              weatherType={activeWeather.type}
              className="w-full"
              canvasClassName="w-full h-7"
            />

            {/* Mezcla dinámica Naturaleza Urbana según weatherMode */}
            <div className="rounded-xl bg-slate-950/80 border border-slate-800/80 p-2.5 space-y-1.5">
              <div className="flex items-center justify-between text-[10px] text-slate-400">
                <span className="font-semibold text-slate-200">{t.hud.urbanNatureCard}</span>
                <span className="tabular-nums text-teal-300">{activeWeather.label}</span>
              </div>
              {[
                { label: t.hud.birdsStem, value: urbanNatureMix.birdsLevel, color: 'bg-emerald-400' },
                { label: t.hud.breezeStem, value: urbanNatureMix.breezeLevel, color: 'bg-teal-400' },
                { label: t.hud.trafficStem, value: urbanNatureMix.trafficLevel, color: 'bg-amber-400' }
              ].map((stem) => (
                <div key={stem.label} className="space-y-0.5">
                  <div className="flex items-center justify-between text-[10px] text-slate-400 tabular-nums">
                    <span>{stem.label}</span>
                    <span className="text-slate-300 font-medium">{Math.round(stem.value * 100)}%</span>
                  </div>
                  <div className="h-1 w-full rounded-full bg-slate-800 overflow-hidden">
                    <motion.div
                      animate={{ scaleX: stem.value }}
                      transition={{ duration: 0.4, ease: 'easeOut' }}
                      className={`h-full w-full ltr:origin-left rtl:origin-right rounded-full ${stem.color}`}
                    />
                  </div>
                </div>
              ))}
            </div>

            <button
              type="button"
              onClick={onToggleSpatial}
              className={`w-full min-h-[40px] px-3 py-2 rounded-xl text-xs font-semibold flex items-center justify-between gap-2 border transition-colors whitespace-nowrap ${
                spatialEnabled
                  ? 'bg-teal-950/60 border-teal-600/70 text-teal-200'
                  : 'bg-slate-950 border-slate-800 text-slate-400 hover:text-slate-200'
              }`}
            >
              <span>{t.hud.spatialAudioHrtf}</span>
              <span className="font-bold">
                {spatialEnabled ? t.hud.enabledLbl : t.hud.stereo2d}
              </span>
            </button>

            <label className="block space-y-1">
              <div className="flex items-center justify-between text-[11px] text-slate-300 tabular-nums">
                <span>{t.hud.ambientVol}</span>
                <span className="font-semibold text-teal-300">{Math.round(ambientVol * 100)}%</span>
              </div>
              <input
                type="range"
                min={0}
                max={1}
                step={0.05}
                value={ambientVol}
                onChange={(e) => {
                  audioManager.unlock();
                  onChangeAmbientVol(parseFloat(e.target.value));
                }}
                className="w-full accent-teal-400 cursor-pointer h-1.5 bg-slate-800 rounded-lg"
              />
            </label>

            <label className="block space-y-1">
              <div className="flex items-center justify-between text-[11px] text-slate-300 tabular-nums">
                <span>{t.hud.sfxVol}</span>
                <span className="font-semibold text-teal-300">{Math.round(sfxVol * 100)}%</span>
              </div>
              <input
                type="range"
                min={0}
                max={1}
                step={0.05}
                value={sfxVol}
                onChange={(e) => {
                  audioManager.unlock();
                  onChangeSfxVol(parseFloat(e.target.value));
                }}
                className="w-full accent-teal-400 cursor-pointer h-1.5 bg-slate-800 rounded-lg"
              />
            </label>

            {onToggleHaptics && (
              <div className="pt-2 border-t border-slate-800 space-y-1.5">
                <button
                  type="button"
                  onClick={onToggleHaptics}
                  className={`w-full min-h-[40px] px-3 py-2 rounded-xl text-xs font-semibold flex items-center justify-between gap-2 border transition-colors whitespace-nowrap ${
                    hapticsEnabled
                      ? 'bg-teal-950/60 border-teal-600/70 text-teal-200'
                      : 'bg-slate-950 border-slate-800 text-slate-400 hover:text-slate-200'
                  }`}
                >
                  <span className="flex items-center gap-1.5">
                    <Vibrate className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.hud.hapticsTitle}</span>
                  </span>
                  <span className="font-bold">
                    {hapticsEnabled ? t.hud.hapticsOn : t.hud.hapticsOff}
                  </span>
                </button>
                <div className="text-[10px] text-slate-400 flex items-center gap-1.5">
                  <span>{t.hud.deviceLbl}:</span>
                  <span aria-hidden="true">·</span>
                  <span className={hapticsSupported ? 'text-emerald-400' : 'text-slate-400'}>
                    {hapticsSupported ? t.hud.hapticsSupported : t.hud.hapticsUnsupported}
                  </span>
                </div>
              </div>
            )}

            {onTogglePostProcessing && (
              <div className="pt-2 border-t border-slate-800 space-y-1.5">
                <button
                  type="button"
                  onClick={onTogglePostProcessing}
                  className={`w-full min-h-[40px] px-3 py-2 rounded-xl text-xs font-semibold flex items-center justify-between gap-2 border transition-colors whitespace-nowrap ${
                    postProcessingEnabled
                      ? 'bg-teal-950/60 border-teal-600/70 text-teal-200'
                      : 'bg-slate-950 border-slate-800 text-slate-400 hover:text-slate-200'
                  }`}
                >
                  <span className="flex items-center gap-1.5">
                    <Sparkles className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.hud.postProcTitle}</span>
                  </span>
                  <span className="font-bold">
                    {postProcessingEnabled ? t.hud.cinematic : t.accessibility.modeStandardShort}
                  </span>
                </button>
                <div className="text-[10px] text-slate-400 flex items-center gap-1.5">
                  <span>{t.hud.effectsLbl}:</span>
                  <span aria-hidden="true">·</span>
                  <span className="text-slate-300">{t.hud.bloomColor}</span>
                </div>
              </div>
            )}

            {onOpenWeatherSettings && (
              <div className="pt-2 border-t border-slate-800">
                <button
                  type="button"
                  onClick={() => {
                    onClose();
                    playSound.modalOpen();
                    onOpenWeatherSettings();
                  }}
                  className="w-full min-h-[40px] px-3 py-2 rounded-xl text-xs font-semibold flex items-center justify-between gap-2 border bg-slate-950 hover:bg-slate-900 border-slate-700 text-sky-300 transition-colors whitespace-nowrap"
                >
                  <span className="flex items-center gap-1.5">
                    <CloudRain className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.hud.advWeatherBtn}</span>
                  </span>
                  <span className="text-[10px] font-bold text-slate-400 tabular-nums">
                    {Math.round(weatherFrequencyMultiplier * 100)}%
                  </span>
                </button>
              </div>
            )}
          </motion.div>
        )}
      </AnimatePresence>
    </div>
  );
};
