/**
 * QuickStartHUDGuide.tsx
 * Guía de inicio rápido dentro del juego para novatas y novatos:
 * - Resalta visualmente los elementos esenciales del HUD mediante un foco temporal inteligente (spotlight).
 * - Modos: temporizado automático con barra de progreso (foco temporal de 6s por botón) y control manual paso a paso.
 * - Pausa/reanudación del temporizador, atajos de teclado y tips amigables.
 * - Multi-idioma completo con soporte para los 17 idiomas de Commonspoly.
 */

import React, { useState, useEffect, useCallback, useRef, useMemo } from 'react';
import {
  Dices,
  Sparkles,
  X,
  ChevronRight,
  ChevronLeft,
  Play,
  Pause,
  Users,
  Award,
  Droplets,
  MessageSquare,
  History,
  Flame,
  Zap,
  Check,
  Compass,
  Hand
} from 'lucide-react';
import { motion } from 'motion/react';
import { playSound } from '../../utils/audio';
import { useI18n } from '../../i18n';
import { isReducedMotionActive } from '../ui/MotionPrimitives';

export interface QuickStartHUDGuideProps {
  isOpen: boolean;
  onClose: () => void;
  onOpenRules?: () => void;
  onSwitchToInteractive?: () => void;
  stepDurationSeconds?: number;
}

interface TourStepDef {
  id: string;
  icon: React.ReactNode;
  domSelector: string;
  fallbackSelector?: string;
  shortcut?: string;
}

interface MeasuredRect {
  top: number;
  left: number;
  width: number;
  height: number;
}

const TOUR_STEPS: TourStepDef[] = [
  {
    id: 'roll_dice',
    icon: <Dices className="w-5 h-5 text-teal-400" />,
    domSelector: '[data-tour-target="roll-dice-btn"]',
    fallbackSelector: '[data-tutorial-target="bottom-dock"]',
    shortcut: 'R'
  },
  {
    id: 'dock_actions',
    icon: <Sparkles className="w-5 h-5 text-amber-400" />,
    domSelector: '[data-tour-target="unlock-tile-btn"]',
    fallbackSelector: '[data-tutorial-target="bottom-dock"]',
    shortcut: 'D / P'
  },
  {
    id: 'player_indicator',
    icon: <Users className="w-5 h-5 text-sky-400" />,
    domSelector: '[data-tutorial-target="player-indicator"]'
  },
  {
    id: 'global_mission',
    icon: <Award className="w-5 h-5 text-amber-300" />,
    domSelector: '[data-tutorial-target="top-status"]'
  },
  {
    id: 'commons_tracker',
    icon: <Droplets className="w-5 h-5 text-emerald-400" />,
    domSelector: '[data-tutorial-target="resources-tracker"]',
    fallbackSelector: '[data-tutorial-target="mobile-menu-btn"]'
  },
  {
    id: 'coop_chat',
    icon: <MessageSquare className="w-5 h-5 text-teal-300" />,
    domSelector: '[data-tutorial-target="coop-chat"]',
    fallbackSelector: '[data-tour-target="sheet-chat"]'
  },
  {
    id: 'history_log',
    icon: <History className="w-5 h-5 text-indigo-400" />,
    domSelector: '[data-tour-target="history-btn"]',
    shortcut: 'G'
  },
  {
    id: 'agora_goal',
    icon: <Flame className="w-5 h-5 text-pink-400" />,
    domSelector: '[data-tour-target="agora-btn"]',
    fallbackSelector: '[data-tutorial-target="bottom-dock"]',
    shortcut: 'A'
  }
];

export const QuickStartHUDGuide: React.FC<QuickStartHUDGuideProps> = ({
  isOpen,
  onClose,
  onSwitchToInteractive,
  stepDurationSeconds = 6
}) => {
  const { t } = useI18n();
  const dict = t.quickTour;
  const reducedMotion = isReducedMotionActive();

  const [currentStepIndex, setCurrentStepIndex] = useState<number>(0);
  const [isPlaying, setIsPlaying] = useState<boolean>(!reducedMotion);
  const [secondsRemaining, setSecondsRemaining] = useState<number>(stepDurationSeconds);
  const [targetRect, setTargetRect] = useState<MeasuredRect | null>(null);
  const [viewportSize, setViewportSize] = useState<{ w: number; h: number }>(() => ({
    w: typeof window !== 'undefined' ? window.innerWidth : 1280,
    h: typeof window !== 'undefined' ? window.innerHeight : 800
  }));

  const timerRef = useRef<number | null>(null);
  const currentStep = TOUR_STEPS[currentStepIndex] || TOUR_STEPS[0];

  // Medir posición del elemento objetivo en pantalla
  const measureCurrentTarget = useCallback(() => {
    if (typeof window === 'undefined' || !isOpen) return;
    setViewportSize({ w: window.innerWidth, h: window.innerHeight });

    const findRect = (selector: string): MeasuredRect | null => {
      try {
        const el = document.querySelector(selector);
        if (!el) return null;
        const r = el.getBoundingClientRect();
        if (r.width < 10 || r.height < 10) return null;
        return { top: r.top, left: r.left, width: r.width, height: r.height };
      } catch {
        return null;
      }
    };

    const primary = findRect(currentStep.domSelector);
    const fallback = currentStep.fallbackSelector ? findRect(currentStep.fallbackSelector) : null;
    const resolved = primary || fallback;

    setTargetRect(resolved);
  }, [isOpen, currentStep.domSelector, currentStep.fallbackSelector]);

  // Manejar cambio de paso y reseteo de tiempo
  const goToStep = useCallback(
    (index: number) => {
      playSound.uiClick();
      const validIndex = Math.max(0, Math.min(TOUR_STEPS.length - 1, index));
      setCurrentStepIndex(validIndex);
      setSecondsRemaining(stepDurationSeconds);
    },
    [stepDurationSeconds]
  );

  const handleNext = useCallback(() => {
    if (currentStepIndex < TOUR_STEPS.length - 1) {
      goToStep(currentStepIndex + 1);
    } else {
      playSound.voiceSuccess();
      onClose();
    }
  }, [currentStepIndex, goToStep, onClose]);

  const handlePrev = useCallback(() => {
    if (currentStepIndex > 0) {
      goToStep(currentStepIndex - 1);
    }
  }, [currentStepIndex, goToStep]);

  // Actualizar medición cuando cambie el paso o tamaño de pantalla
  useEffect(() => {
    measureCurrentTarget();
    if (!isOpen) return;

    const raf = window.requestAnimationFrame(measureCurrentTarget);
    window.addEventListener('resize', measureCurrentTarget);
    return () => {
      window.cancelAnimationFrame(raf);
      window.removeEventListener('resize', measureCurrentTarget);
    };
  }, [measureCurrentTarget, isOpen, currentStepIndex]);

  // Temporizador de foco automático (Foco temporal)
  useEffect(() => {
    if (!isOpen || !isPlaying || reducedMotion) {
      if (timerRef.current) window.clearInterval(timerRef.current);
      return;
    }

    timerRef.current = window.setInterval(() => {
      setSecondsRemaining((prev) => {
        if (prev <= 1) {
          // Avanzar al siguiente paso automáticamente
          if (currentStepIndex < TOUR_STEPS.length - 1) {
            setCurrentStepIndex((idx) => idx + 1);
            return stepDurationSeconds;
          } else {
            // Fin del tour temporal
            setIsPlaying(false);
            return 0;
          }
        }
        return prev - 1;
      });
    }, 1000);

    return () => {
      if (timerRef.current) window.clearInterval(timerRef.current);
    };
  }, [isOpen, isPlaying, currentStepIndex, stepDurationSeconds, reducedMotion]);

  // Atajos de teclado para la guía rápida
  useEffect(() => {
    if (!isOpen) return;

    const handleKeyDown = (e: KeyboardEvent) => {
      if (['INPUT', 'TEXTAREA'].includes((e.target as HTMLElement)?.tagName)) return;

      if (e.key === 'Escape') {
        e.preventDefault();
        playSound.uiToggle(false);
        onClose();
      } else if (e.key === 'ArrowRight' || e.key === 'Enter') {
        e.preventDefault();
        handleNext();
      } else if (e.key === 'ArrowLeft') {
        e.preventDefault();
        handlePrev();
      } else if (e.key === ' ') {
        e.preventDefault();
        playSound.uiClick();
        setIsPlaying((p) => !p);
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, handleNext, handlePrev, onClose]);

  // Cálculo de posición de la tarjeta de explicación
  const cardPlacementStyle = useMemo<React.CSSProperties>(() => {
    const isMobile = viewportSize.w < 640;
    const margin = isMobile ? 12 : 24;

    if (!targetRect) {
      return {
        bottom: margin,
        left: '50%',
        transform: 'translateX(-50%)'
      };
    }

    const spaceBelow = viewportSize.h - (targetRect.top + targetRect.height);
    const spaceAbove = targetRect.top;

    // Si hay suficiente espacio abajo, colocamos la tarjeta abajo
    if (spaceBelow >= 310 || spaceBelow >= spaceAbove) {
      const clampedTop = Math.min(
        Math.max(margin, targetRect.top + targetRect.height + 16),
        Math.max(margin, viewportSize.h - 360)
      );
      return {
        top: clampedTop,
        left: '50%',
        transform: 'translateX(-50%)'
      };
    }

    // Si el elemento está en la parte inferior, colocamos la tarjeta arriba
    const clampedBottom = Math.min(
      Math.max(margin, viewportSize.h - targetRect.top + 16),
      Math.max(margin, viewportSize.h - 360)
    );
    return {
      bottom: clampedBottom,
      left: '50%',
      transform: 'translateX(-50%)'
    };
  }, [targetRect, viewportSize.w, viewportSize.h]);

  if (!isOpen) return null;

  const stepText = dict.steps[currentStepIndex] || dict.steps[0];
  const currentBadgeLabel = stepText?.badgeLabel || currentStep.id;
  const currentTitle = stepText?.title || currentBadgeLabel;
  const currentDesc = stepText?.desc || '';
  const currentTip = stepText?.tip || '';

  // Porcentaje del tiempo restante para la barra de progreso
  const progressPercent = Math.max(
    0,
    Math.min(100, ((stepDurationSeconds - secondsRemaining + 1) / stepDurationSeconds) * 100)
  );

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label={dict.guideHeader}
      className="fixed inset-0 z-50 pointer-events-none select-none"
    >
      {/* 1. Scrim translúcido que enfoca visualmente el área */}
      <div
        className="absolute inset-0 bg-slate-950/65 backdrop-blur-xs transition-opacity duration-300 pointer-events-auto"
        onClick={onClose}
      />

      {/* 2. Spotlight focal activo medido sobre el botón o elemento del HUD */}
      {targetRect && (
        <motion.div
          aria-hidden="true"
          className="absolute border-2 border-amber-400 rounded-2xl shadow-[0_0_36px_rgba(251,191,36,0.55)] pointer-events-none"
          initial={false}
          animate={
            reducedMotion
              ? {}
              : {
                  boxShadow: [
                    '0 0 18px rgba(251,191,36,0.35)',
                    '0 0 42px rgba(251,191,36,0.75)',
                    '0 0 18px rgba(251,191,36,0.35)'
                  ]
                }
          }
          transition={{ repeat: Infinity, duration: 1.8, ease: 'easeInOut' }}
          style={{
            top: Math.max(4, targetRect.top - 6),
            left: Math.max(4, targetRect.left - 6),
            width: targetRect.width + 12,
            height: targetRect.height + 12
          }}
        >
          {/* Halo de pulso táctil exterior */}
          {!reducedMotion && (
            <motion.div
              className="absolute -inset-2 rounded-3xl border-2 border-teal-400/75"
              animate={{ opacity: [0.85, 0.15, 0.85], scale: [1, 1.08, 1] }}
              transition={{ repeat: Infinity, duration: 1.6, ease: 'easeInOut' }}
            />
          )}

          {/* Badge flotante indicador del botón */}
          <div className="absolute -top-3 start-3 px-2.5 py-0.5 rounded-full bg-amber-400 text-slate-950 text-[10px] font-black uppercase tracking-wider shadow-md flex items-center gap-1 whitespace-nowrap">
            <Zap className="w-3 h-3 fill-slate-950" />
            <span>{currentBadgeLabel}</span>
          </div>

          {/* Pulso visual táctil claro */}
          <div className="absolute -bottom-3 end-3 px-2 py-0.5 rounded-full bg-teal-500 text-slate-950 text-[10px] font-extrabold shadow-md flex items-center gap-1 whitespace-nowrap">
            <Hand className="w-3 h-3" />
            <span>{dict.touchTapPrompt}</span>
          </div>
        </motion.div>
      )}

      {/* 3. Tarjeta Explicativa de la Guía Rápida */}
      <div
        style={cardPlacementStyle}
        className="absolute pointer-events-auto w-[94vw] max-w-lg transition-all duration-300 ease-out"
      >
        <div className="bg-slate-950/95 border-2 border-teal-500/80 rounded-2xl shadow-2xl p-4 sm:p-5 text-slate-100 backdrop-blur-md flex flex-col gap-3">
          {/* Barra de progreso del foco temporal */}
          <div className="w-full bg-slate-800/80 h-1.5 rounded-full overflow-hidden">
            <motion.div
              className="bg-gradient-to-r from-teal-400 to-amber-400 h-full rounded-full"
              initial={false}
              animate={{ width: `${progressPercent}%` }}
              transition={{ duration: 0.3, ease: 'easeOut' }}
            />
          </div>

          {/* Header de la tarjeta */}
          <div className="flex items-start justify-between gap-2.5 pb-2 border-b border-slate-800">
            <div className="flex items-center gap-2.5 min-w-0">
              <div className="p-2 rounded-xl bg-teal-950/80 border border-teal-600/60 shrink-0">
                {currentStep.icon}
              </div>
              <div className="min-w-0">
                <div className="flex items-center gap-2 text-[11px] font-semibold text-teal-300 flex-wrap">
                  <span className="tabular-nums">
                    {dict.stepOf
                      .replace('{current}', String(currentStepIndex + 1))
                      .replace('{total}', String(TOUR_STEPS.length))}
                  </span>
                  <span className="text-slate-600" aria-hidden="true">·</span>
                  <span className="px-1.5 py-0.2 rounded bg-amber-950/80 border border-amber-600/50 text-amber-300 text-[10px] font-bold">
                    {dict.temporalFocusBadge} ({dict.autoSecondsLeft.replace('{sec}', String(secondsRemaining))})
                  </span>
                </div>
                <h3 className="text-sm sm:text-base font-extrabold text-white leading-tight truncate">
                  {currentTitle}
                </h3>
              </div>
            </div>

            {/* Controles de reproducción y cierre */}
            <div className="flex items-center gap-1 shrink-0">
              <button
                type="button"
                onClick={() => {
                  playSound.uiClick();
                  setIsPlaying((prev) => !prev);
                }}
                className={`min-w-[44px] min-h-[44px] sm:min-w-[34px] sm:min-h-[34px] flex items-center justify-center rounded-xl border transition-colors ${
                  isPlaying
                    ? 'bg-amber-950/70 border-amber-600/60 text-amber-300 hover:bg-amber-900/80'
                    : 'bg-slate-800 border-slate-700 text-slate-300 hover:text-white'
                }`}
                title={isPlaying ? dict.pauseAria : dict.playAria}
                aria-label={isPlaying ? dict.pauseAria : dict.playAria}
              >
                {isPlaying ? <Pause className="w-3.5 h-3.5" /> : <Play className="w-3.5 h-3.5 ms-0.5" />}
              </button>

              <button
                type="button"
                onClick={() => {
                  playSound.uiToggle(false);
                  onClose();
                }}
                className="min-w-[44px] min-h-[44px] sm:min-w-[34px] sm:min-h-[34px] flex items-center justify-center rounded-xl text-slate-400 hover:text-white hover:bg-slate-800 transition-colors"
                title={dict.skipBtn}
                aria-label={dict.skipBtn}
              >
                <X className="w-4 h-4" />
              </button>
            </div>
          </div>

          {/* Explicación concisa */}
          <div className="space-y-2 text-xs sm:text-sm text-slate-200 leading-relaxed">
            <p className="font-normal text-start">{currentDesc}</p>

            {!targetRect && (
              <div className="px-3 py-1.5 rounded-lg bg-slate-900 border border-slate-700 text-[11px] text-slate-300">
                {dict.missingTargetHint}
              </div>
            )}

            {currentStep.shortcut && (
              <div className="flex items-center gap-1.5 text-xs text-slate-300">
                <span className="text-slate-400">{dict.shortcutLabel}:</span>
                <kbd className="px-2 py-0.5 rounded bg-slate-900 border border-slate-700 font-mono font-bold text-teal-300 text-[11px]">
                  {currentStep.shortcut}
                </kbd>
              </div>
            )}

            {currentTip && (
              <div className="px-3 py-2 rounded-xl bg-slate-900/90 border border-teal-800/60 text-[11px] text-teal-200 flex items-start gap-2 text-start">
                <span className="font-bold text-amber-400 shrink-0">{dict.proTipLabel}</span>
                <span>{currentTip}</span>
              </div>
            )}
          </div>

          {/* Cambio a tutorial interactivo + Navegación */}
          <div className="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-slate-800">
            <div className="flex items-center gap-2">
              <div className="flex items-center gap-1.5">
                {TOUR_STEPS.map((step, idx) => {
                  const sLabel = dict.steps[idx]?.badgeLabel || step.id;
                  return (
                    <button
                      key={step.id}
                      type="button"
                      onClick={() => goToStep(idx)}
                      className={`h-2.5 rounded-full transition-all ${
                        idx === currentStepIndex
                          ? 'w-6 bg-amber-400'
                          : idx < currentStepIndex
                          ? 'w-2.5 bg-teal-600'
                          : 'w-2 bg-slate-700 hover:bg-slate-500'
                      }`}
                      title={sLabel}
                      aria-label={sLabel}
                    />
                  );
                })}
              </div>

              {onSwitchToInteractive && (
                <button
                  type="button"
                  onClick={() => {
                    playSound.uiClick();
                    onSwitchToInteractive();
                  }}
                  className="min-h-[36px] px-2.5 rounded-lg bg-slate-900 hover:bg-slate-800 border border-teal-800/70 text-[11px] font-semibold text-teal-300 flex items-center gap-1 transition-colors"
                >
                  <Compass className="w-3.5 h-3.5 shrink-0" />
                  <span className="truncate max-w-[140px]">{dict.switchToInteractiveBtn}</span>
                </button>
              )}
            </div>

            <div className="flex items-center gap-1.5 ms-auto">
              {currentStepIndex > 0 && (
                <button
                  type="button"
                  onClick={handlePrev}
                  className="min-h-[44px] sm:min-h-[40px] px-3 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-200 text-xs font-semibold flex items-center gap-1 transition-colors border border-slate-700"
                >
                  <ChevronLeft className="w-3.5 h-3.5 rtl:rotate-180" />
                  <span>{dict.prevBtn}</span>
                </button>
              )}

              <button
                type="button"
                onClick={handleNext}
                className="min-h-[44px] sm:min-h-[40px] px-4 rounded-xl bg-teal-600 hover:bg-teal-500 text-white text-xs font-bold flex items-center gap-1.5 transition-colors shadow-md"
              >
                <span>
                  {currentStepIndex === TOUR_STEPS.length - 1 ? dict.finishBtn : dict.nextBtn}
                </span>
                {currentStepIndex === TOUR_STEPS.length - 1 ? (
                  <Check className="w-3.5 h-3.5" />
                ) : (
                  <ChevronRight className="w-3.5 h-3.5 rtl:rotate-180" />
                )}
              </button>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};
