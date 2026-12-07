/**
 * EconomySandboxTab.tsx
 * Pestaña de Sandbox de Probabilidades en vivo, cargador de ReplayFrames y simulador Monte Carlo.
 */

import React from 'react';
import { Dices, History, Play, RotateCcw, Route, Zap } from 'lucide-react';
import type {
  DifficultyLevel,
  GameEngineState,
  ProbabilitySandboxConfig,
  SandboxDiceProfile,
  SandboxSpeculatorMovementLogic,
  TurnReplayFrame
} from '../../../types/game';
import type { EconomyDebugSnapshot } from '../../../utils/economyDebugMetrics';
import type { MonteCarloSimulationResult } from '../../../utils/economySimulator';
import type { SandboxMutation } from '../../../store/gameEngine';
import type { TranslationDict } from '../../../i18n/types';

export interface ReplayFrameMetaItem {
  frame: TurnReplayFrame;
  privateDelta: number;
  isCritical: boolean;
  criticalScore: number;
}

interface EconomySandboxTabProps {
  state: GameEngineState;
  snapshot: EconomyDebugSnapshot;
  t: TranslationDict;
  sandboxConfig: ProbabilitySandboxConfig;
  isProbabilitySandboxEnabled: boolean;
  playerDiceDistribution: number[];
  replayFramesMeta: {
    orderedNewestFirst: ReplayFrameMetaItem[];
    mostCritical: ReplayFrameMetaItem | null;
    latest: ReplayFrameMetaItem | null;
  };
  loadedReplayFrameIndex: number | null;
  onSelectReplayFrameIndex: (index: number | null) => void;
  simIterations: number;
  onChangeSimIterations: (iterations: number) => void;
  simHorizonRounds: number;
  onChangeSimHorizonRounds: (rounds: number) => void;
  simResult: MonteCarloSimulationResult | null;
  onRunSimulation: () => void;
  onApplySandboxMutation?: (mutation: SandboxMutation) => void;
  onSimulateDiceRoll?: (forcedRoll?: number) => void;
  onSimulateSpeculatorsTurn?: () => void;
  onRestorePreSandbox?: () => void;
  canRestoreSandbox: boolean;
}

export const EconomySandboxTab: React.FC<EconomySandboxTabProps> = ({
  state,
  snapshot,
  t,
  sandboxConfig,
  isProbabilitySandboxEnabled,
  playerDiceDistribution,
  replayFramesMeta,
  loadedReplayFrameIndex,
  onSelectReplayFrameIndex,
  simIterations,
  onChangeSimIterations,
  simHorizonRounds,
  onChangeSimHorizonRounds,
  simResult,
  onRunSimulation,
  onApplySandboxMutation,
  onSimulateDiceRoll,
  onSimulateSpeculatorsTurn,
  onRestorePreSandbox,
  canRestoreSandbox
}) => {
  const { speculation, economySummary } = snapshot;

  return (
    <>
      <section className="rounded-xl border border-sky-500/40 bg-slate-900/90 p-3 space-y-3">
        <div className="flex items-start justify-between gap-2">
          <div className="min-w-0">
            <div className="text-xs font-extrabold text-white flex items-center gap-1.5">
              <span
                className={`w-2 h-2 rounded-full shrink-0 ${
                  isProbabilitySandboxEnabled
                    ? 'bg-sky-400'
                    : state.isSandboxSession
                    ? 'bg-amber-400'
                    : 'bg-emerald-400'
                }`}
                aria-hidden="true"
              />
              <span>
                {isProbabilitySandboxEnabled
                  ? t.debug.probSandboxActive
                  : state.isSandboxSession
                  ? t.debug.sandboxActiveNoRank
                  : t.debug.realMatchSandboxOff}
              </span>
            </div>
            <p className="text-[11px] text-slate-400 mt-0.5 leading-snug">
              {isProbabilitySandboxEnabled ? t.debug.probSandboxDescOn : t.debug.probSandboxDescOff}
            </p>
          </div>
          <div className="flex items-center gap-1.5 shrink-0">
            {canRestoreSandbox && onRestorePreSandbox && (
              <button
                type="button"
                onClick={() => {
                  onSelectReplayFrameIndex(null);
                  onRestorePreSandbox();
                }}
                className="min-h-[34px] px-2.5 rounded-lg bg-slate-800 hover:bg-slate-700 border border-slate-700 text-amber-200 font-bold text-[11px] flex items-center gap-1 shrink-0"
                title={t.debug.restoreReal}
              >
                <RotateCcw className="w-3.5 h-3.5" />
                <span>{t.debug.restoreReal}</span>
              </button>
            )}
          </div>
        </div>

        {onApplySandboxMutation && (
          <div className="space-y-3 pt-2 border-t border-slate-800">
            {/* 1. Simulador Interactivo de Dado del Jugador */}
            <div className="space-y-2">
              <div className="flex items-center justify-between gap-2">
                <h4 className="text-[11px] font-bold text-sky-300 flex items-center gap-1.5">
                  <Dices className="w-3.5 h-3.5 shrink-0" />
                  <span>{t.debug.diceSimTitle}</span>
                </h4>
                <span className="text-[10px] text-slate-400">
                  {state.phase === 'PLAYER_TURN_READY' ? t.debug.phaseReady : state.phase}
                </span>
              </div>

              <div className="grid grid-cols-4 gap-1">
                {(
                  [
                    { id: 'FAIR', label: t.debug.diceFair },
                    { id: 'LOW_BIASED', label: t.debug.diceLow },
                    { id: 'HIGH_BIASED', label: t.debug.diceHigh },
                    { id: 'FORCED', label: t.debug.diceForced }
                  ] as Array<{ id: SandboxDiceProfile; label: string }>
                ).map(profile => {
                  const selected =
                    isProbabilitySandboxEnabled && sandboxConfig.playerDiceProfile === profile.id;
                  return (
                    <button
                      key={profile.id}
                      type="button"
                      onClick={() =>
                        onApplySandboxMutation({
                          type: 'UPDATE_PROBABILITY_SANDBOX',
                          patch: { playerDiceProfile: profile.id }
                        })
                      }
                      className={`py-1.5 px-1 rounded-lg text-[10px] font-bold border transition-colors ${
                        selected
                          ? 'bg-sky-400 text-slate-950 border-sky-300'
                          : 'bg-slate-950 text-slate-300 border-slate-800 hover:bg-slate-800'
                      }`}
                    >
                      {profile.label}
                    </button>
                  );
                })}
              </div>

              <div className="grid grid-cols-6 gap-1">
                {[1, 2, 3, 4, 5, 6].map((face, idx) => {
                  const pct = Math.round((playerDiceDistribution[idx] ?? 0) * 100);
                  const isForcedSelected =
                    isProbabilitySandboxEnabled &&
                    sandboxConfig.playerDiceProfile === 'FORCED' &&
                    sandboxConfig.forcedPlayerDice === face;
                  const canRollNow = state.phase === 'PLAYER_TURN_READY';
                  return (
                    <button
                      key={face}
                      type="button"
                      onClick={() => {
                        onApplySandboxMutation({
                          type: 'UPDATE_PROBABILITY_SANDBOX',
                          patch: {
                            playerDiceProfile: 'FORCED',
                            forcedPlayerDice: face
                          }
                        });
                        if (canRollNow && onSimulateDiceRoll) {
                          onSimulateDiceRoll(face);
                        }
                      }}
                      title={
                        canRollNow
                          ? `Fijar y lanzar tirada real ${face} ahora en el tablero 3D`
                          : `Fijar próximo dado a ${face} (resuelve el paso actual para tirar)`
                      }
                      className={`py-1.5 rounded-lg border flex flex-col items-center justify-center transition-colors ${
                        isForcedSelected
                          ? 'bg-amber-400 text-slate-950 border-amber-300'
                          : 'bg-slate-950 text-slate-200 border-slate-800 hover:bg-slate-800'
                      }`}
                    >
                      <span className="text-xs font-black leading-none">{face}</span>
                      <span
                        className={`text-[9px] mt-0.5 ${
                          isForcedSelected ? 'text-slate-900 font-bold' : 'text-slate-400'
                        }`}
                      >
                        {pct}%
                      </span>
                    </button>
                  );
                })}
              </div>

              {onSimulateDiceRoll && (
                <button
                  type="button"
                  disabled={state.phase !== 'PLAYER_TURN_READY'}
                  onClick={() => onSimulateDiceRoll()}
                  className={`w-full min-h-[36px] px-3 rounded-lg font-black text-[11px] flex items-center justify-center gap-1.5 transition-colors ${
                    state.phase === 'PLAYER_TURN_READY'
                      ? 'bg-sky-500 hover:bg-sky-400 text-slate-950'
                      : 'bg-slate-800 text-slate-400 cursor-not-allowed'
                  }`}
                >
                  <Zap className="w-3.5 h-3.5" />
                  <span>
                    {state.phase === 'PLAYER_TURN_READY'
                      ? `${t.debug.executeRoll} (${
                          sandboxConfig.playerDiceProfile === 'FORCED'
                            ? `${sandboxConfig.forcedPlayerDice}`
                            : sandboxConfig.playerDiceProfile === 'LOW_BIASED'
                            ? t.debug.diceLow
                            : sandboxConfig.playerDiceProfile === 'HIGH_BIASED'
                            ? t.debug.diceHigh
                            : '1d6'
                        })`
                      : t.debug.resolveTurnFirst}
                  </span>
                </button>
              )}
            </div>

            {/* 2. Simulador de Lógica de Movimiento de Especuladores */}
            <div className="space-y-2 pt-2.5 border-t border-slate-800">
              <div className="flex items-center justify-between gap-2">
                <h4 className="text-[11px] font-bold text-rose-300 flex items-center gap-1.5">
                  <Route className="w-3.5 h-3.5 shrink-0" />
                  <span>{t.debug.specLogicTitle}</span>
                </h4>
                <span className="text-[10px] text-slate-400">
                  {state.speculators.length} {t.debug.botsCount}
                </span>
              </div>

              <div className="grid grid-cols-2 gap-1">
                {(
                  [
                    { id: 'STANDARD_1D6', label: t.debug.logicStandard },
                    { id: 'CHASE_NEAREST', label: t.debug.logicChase },
                    { id: 'AGGRESSIVE_MAX', label: t.debug.logicAggressive },
                    { id: 'FROZEN', label: t.debug.logicFrozen }
                  ] as Array<{ id: SandboxSpeculatorMovementLogic; label: string }>
                ).map(mode => {
                  const selected =
                    isProbabilitySandboxEnabled && sandboxConfig.speculatorMovementLogic === mode.id;
                  return (
                    <button
                      key={mode.id}
                      type="button"
                      onClick={() =>
                        onApplySandboxMutation({
                          type: 'UPDATE_PROBABILITY_SANDBOX',
                          patch: { speculatorMovementLogic: mode.id }
                        })
                      }
                      className={`py-1.5 px-2 rounded-lg text-[10px] font-bold border text-left transition-colors ${
                        selected
                          ? 'bg-rose-500 text-white border-rose-400'
                          : 'bg-slate-950 text-slate-300 border-slate-800 hover:bg-slate-800'
                      }`}
                    >
                      {mode.label}
                    </button>
                  );
                })}
              </div>

              <div className="flex items-center justify-between gap-2">
                <span className="text-[10px] text-slate-400 shrink-0">{t.debug.botsDiceLabel}</span>
                <div className="flex items-center gap-1 flex-1 justify-end">
                  <button
                    type="button"
                    onClick={() =>
                      onApplySandboxMutation({
                        type: 'UPDATE_PROBABILITY_SANDBOX',
                        patch: { forcedSpeculatorDice: null }
                      })
                    }
                    className={`px-2 py-1 rounded text-[10px] font-bold border ${
                      !isProbabilitySandboxEnabled || sandboxConfig.forcedSpeculatorDice === null
                        ? 'bg-teal-400 text-slate-950 border-teal-300'
                        : 'bg-slate-950 text-slate-300 border-slate-800 hover:bg-slate-800'
                    }`}
                  >
                    {t.common.auto}
                  </button>
                  {[1, 2, 3, 4, 5, 6].map(step => (
                    <button
                      key={step}
                      type="button"
                      onClick={() =>
                        onApplySandboxMutation({
                          type: 'UPDATE_PROBABILITY_SANDBOX',
                          patch: { forcedSpeculatorDice: step }
                        })
                      }
                      className={`w-6 py-1 rounded text-[10px] font-bold border ${
                        isProbabilitySandboxEnabled && sandboxConfig.forcedSpeculatorDice === step
                          ? 'bg-rose-500 text-white border-rose-400'
                          : 'bg-slate-950 text-slate-300 border-slate-800 hover:bg-slate-800'
                      }`}
                    >
                      {step}
                    </button>
                  ))}
                </div>
              </div>

              <div className="flex items-center justify-between gap-2">
                <span className="text-[10px] text-slate-400 shrink-0">
                  {t.debug.detentionLabel}
                </span>
                <div className="flex items-center gap-1 flex-1 justify-end">
                  {[
                    { label: t.common.auto, val: null },
                    { label: '0%', val: 0 },
                    { label: '25%', val: 25 },
                    { label: '50%', val: 50 },
                    { label: '100%', val: 100 }
                  ].map(opt => {
                    const active =
                      opt.val === null
                        ? !isProbabilitySandboxEnabled ||
                          sandboxConfig.detentionChanceOverridePct === null
                        : isProbabilitySandboxEnabled &&
                          sandboxConfig.detentionChanceOverridePct === opt.val;
                    return (
                      <button
                        key={opt.label}
                        type="button"
                        onClick={() =>
                          onApplySandboxMutation({
                            type: 'UPDATE_PROBABILITY_SANDBOX',
                            patch: { detentionChanceOverridePct: opt.val }
                          })
                        }
                        className={`px-2 py-1 rounded text-[10px] font-bold border ${
                          active
                            ? 'bg-amber-400 text-slate-950 border-amber-300'
                            : 'bg-slate-950 text-slate-300 border-slate-800 hover:bg-slate-800'
                        }`}
                      >
                        {opt.label}
                      </button>
                    );
                  })}
                </div>
              </div>

              <div className="space-y-1">
                {state.speculators.map((spec, idx) => (
                  <div
                    key={spec.id}
                    className="flex items-center justify-between gap-2 px-2 py-1 rounded-lg bg-slate-950 border border-slate-800 text-[10px]"
                  >
                    <span className="truncate text-slate-200 font-semibold">
                      Bot #{idx + 1} · Casilla #{spec.position}
                    </span>
                    <div className="flex items-center gap-1 shrink-0">
                      <button
                        type="button"
                        onClick={() =>
                          onApplySandboxMutation({
                            type: 'MOVE_SPECULATOR',
                            speculatorId: spec.id,
                            deltaSteps: -1
                          })
                        }
                        className="px-2 py-0.5 rounded bg-slate-800 hover:bg-slate-700 font-bold text-slate-200"
                        title="Retroceder especulador 1 casilla"
                      >
                        -1
                      </button>
                      <button
                        type="button"
                        onClick={() =>
                          onApplySandboxMutation({
                            type: 'MOVE_SPECULATOR',
                            speculatorId: spec.id,
                            deltaSteps: 1
                          })
                        }
                        className="px-2 py-0.5 rounded bg-slate-800 hover:bg-slate-700 font-bold text-slate-200"
                        title="Avanzar especulador 1 casilla"
                      >
                        +1
                      </button>
                    </div>
                  </div>
                ))}
              </div>

              {onSimulateSpeculatorsTurn && (
                <button
                  type="button"
                  disabled={state.phase === 'DICE_ROLLING' || state.phase === 'GAME_OVER'}
                  onClick={onSimulateSpeculatorsTurn}
                  className={`w-full min-h-[36px] px-3 rounded-lg font-black text-[11px] flex items-center justify-center gap-1.5 transition-colors ${
                    state.phase !== 'DICE_ROLLING' && state.phase !== 'GAME_OVER'
                      ? 'bg-rose-500 hover:bg-rose-400 text-white'
                      : 'bg-slate-800 text-slate-400 cursor-not-allowed'
                  }`}
                >
                  <Play className="w-3.5 h-3.5 fill-current" />
                  <span>{t.debug.executeSpecWave}</span>
                </button>
              )}
            </div>
          </div>
        )}
      </section>

      {/* Cargar Estado Previo desde Historial (ReplayFrames) */}
      {onApplySandboxMutation && (
        <section className="border-t border-slate-800 pt-3 space-y-2.5">
          <div className="flex items-start justify-between gap-2">
            <div className="min-w-0">
              <h3 className="text-xs font-bold text-amber-300 flex items-center gap-1.5">
                <History className="w-3.5 h-3.5 shrink-0" />
                <span>{t.debug.replayLoaderTitle ?? 'Cargar Estado Previo (ReplayFrames)'}</span>
              </h3>
              <p className="text-[11px] text-slate-400 mt-0.5 leading-snug">
                {t.debug.replayLoaderDesc ??
                  'Restaura un fotograma del historial en el Sandbox para reproducir y balancear momentos críticos de especulación.'}
              </p>
            </div>
            <span className="text-[10px] text-slate-400 tabular-nums shrink-0">
              {replayFramesMeta.orderedNewestFirst.length} frames
            </span>
          </div>

          {replayFramesMeta.orderedNewestFirst.length === 0 ? (
            <div className="p-2.5 rounded-lg bg-slate-900 border border-slate-800 text-[11px] text-slate-400">
              {t.debug.replayLoaderEmpty ??
                'Aún no hay fotogramas registrados en el historial de esta partida.'}
            </div>
          ) : (
            <>
              <div className="grid grid-cols-2 gap-1.5 text-[10px]">
                {replayFramesMeta.mostCritical && (
                  <button
                    type="button"
                    onClick={() => {
                      const idx = replayFramesMeta.mostCritical!.frame.frameIndex;
                      onSelectReplayFrameIndex(idx);
                      onApplySandboxMutation({
                        type: 'LOAD_REPLAY_FRAME',
                        frameIndex: idx
                      });
                    }}
                    className="py-1.5 px-2 rounded-lg bg-rose-950/60 hover:bg-rose-900/70 border border-rose-700/60 text-rose-200 font-bold flex items-center justify-between gap-1"
                  >
                    <span className="truncate">{t.debug.replayMostCriticalBtn ?? 'Más Crítico'}</span>
                    <span className="font-mono shrink-0">
                      #{replayFramesMeta.mostCritical.frame.frameIndex} · R
                      {replayFramesMeta.mostCritical.frame.round}
                    </span>
                  </button>
                )}
                {replayFramesMeta.latest && (
                  <button
                    type="button"
                    onClick={() => {
                      const idx = replayFramesMeta.latest!.frame.frameIndex;
                      onSelectReplayFrameIndex(idx);
                      onApplySandboxMutation({
                        type: 'LOAD_REPLAY_FRAME',
                        frameIndex: idx
                      });
                    }}
                    className="py-1.5 px-2 rounded-lg bg-sky-950/60 hover:bg-sky-900/70 border border-sky-700/60 text-sky-200 font-bold flex items-center justify-between gap-1"
                  >
                    <span className="truncate">{t.debug.replayLatestBtn ?? 'Último Frame'}</span>
                    <span className="font-mono shrink-0">
                      #{replayFramesMeta.latest.frame.frameIndex} · R
                      {replayFramesMeta.latest.frame.round}
                    </span>
                  </button>
                )}
              </div>

              <div className="space-y-1.5 max-h-48 overflow-y-auto pr-1">
                {replayFramesMeta.orderedNewestFirst.map(({ frame, privateDelta, isCritical }) => {
                  const isLoaded = loadedReplayFrameIndex === frame.frameIndex;
                  return (
                    <div
                      key={frame.frameIndex}
                      className={`p-2 rounded-xl border text-[10px] space-y-1 transition-colors ${
                        isLoaded
                          ? 'bg-amber-950/40 border-amber-500/70'
                          : isCritical
                          ? 'bg-rose-950/25 border-rose-800/50'
                          : 'bg-slate-900/80 border-slate-800'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-2">
                        <div className="flex items-center gap-1.5 min-w-0">
                          <span className="px-1.5 py-0.5 rounded bg-slate-950 text-amber-300 font-mono font-bold shrink-0">
                            #{frame.frameIndex} · R{frame.round}
                          </span>
                          <span className="font-bold text-white truncate">{frame.actorName}</span>
                          {isCritical && (
                            <span className="px-1.5 py-0.5 rounded bg-rose-500/20 border border-rose-500/40 text-rose-200 font-bold shrink-0">
                              {t.debug.replayCriticalTag ?? 'Crítico'}
                            </span>
                          )}
                        </div>

                        <button
                          type="button"
                          onClick={() => {
                            onSelectReplayFrameIndex(frame.frameIndex);
                            onApplySandboxMutation({
                              type: 'LOAD_REPLAY_FRAME',
                              frameIndex: frame.frameIndex
                            });
                          }}
                          className={`px-2 py-1 rounded-md font-bold shrink-0 transition-colors ${
                            isLoaded
                              ? 'bg-amber-400 text-slate-950'
                              : 'bg-slate-800 hover:bg-sky-500 hover:text-slate-950 text-slate-100'
                          }`}
                        >
                          {isLoaded
                            ? t.debug.replayLoadedBadge ?? 'Cargado'
                            : t.debug.replayLoadBtn ?? 'Cargar'}
                        </button>
                      </div>

                      <p className="text-slate-300 leading-snug line-clamp-2">{frame.eventSummary}</p>

                      <div className="flex items-center justify-between gap-2 text-[10px] text-slate-400 tabular-nums">
                        <span>
                          {t.common.common}: {frame.commonCount} · {t.common.public}:{' '}
                          {frame.publicCount} · {t.common.private}: {frame.privateCount}
                          {privateDelta > 0 ? ` (+${privateDelta})` : ''}
                        </span>
                        <span>
                          {frame.speculators.length} {t.debug.botsCount}
                          {frame.activeCrisisTitle ? ` · ${frame.activeCrisisTitle}` : ''}
                        </span>
                      </div>
                    </div>
                  );
                })}
              </div>
            </>
          )}
        </section>
      )}

      {/* Simulador Probabilístico Monte Carlo */}
      <section className="border-t border-slate-800 pt-3 space-y-2.5">
        <div className="flex items-center justify-between gap-2">
          <h3 className="text-xs font-bold text-slate-200">
            {t.debug.monteCarloTitle}{' '}
            {isProbabilitySandboxEnabled ? t.debug.withSandbox : t.debug.fromCurrentState}
          </h3>
          <span className="text-[10px] text-slate-400">
            {t.hud.roundLabel} {state.round}/20
          </span>
        </div>

        <div className="flex items-center gap-2 flex-wrap">
          <div className="flex items-center gap-1 bg-slate-900 border border-slate-800 rounded-lg p-0.5">
            {[100, 200, 500].map(n => (
              <button
                key={n}
                type="button"
                onClick={() => onChangeSimIterations(n)}
                className={`px-2 py-1 rounded-md text-[11px] font-bold transition-colors ${
                  simIterations === n
                    ? 'bg-sky-400 text-slate-950'
                    : 'text-slate-300 hover:bg-slate-800'
                }`}
              >
                {n}x
              </button>
            ))}
          </div>

          <div className="flex items-center gap-1 bg-slate-900 border border-slate-800 rounded-lg p-0.5">
            {[
              { label: '+5R', val: 5 },
              { label: 'R20', val: 20 }
            ].map(h => (
              <button
                key={h.val}
                type="button"
                onClick={() => onChangeSimHorizonRounds(h.val)}
                className={`px-2 py-1 rounded-md text-[11px] font-bold transition-colors ${
                  simHorizonRounds === h.val
                    ? 'bg-teal-400 text-slate-950'
                    : 'text-slate-300 hover:bg-slate-800'
                }`}
              >
                {h.label}
              </button>
            ))}
          </div>

          <button
            type="button"
            onClick={onRunSimulation}
            className="flex-1 min-h-[36px] px-3 rounded-lg bg-sky-500 hover:bg-sky-400 text-slate-950 font-black text-xs flex items-center justify-center gap-1.5 transition-colors"
          >
            <Play className="w-3.5 h-3.5 fill-current" />
            <span>
              {t.debug.simulateBtn} ({simIterations})
            </span>
          </button>
        </div>

        {simResult && (
          <div className="rounded-xl border border-slate-800 bg-slate-900/90 p-3 space-y-2.5">
            <div className="grid grid-cols-3 gap-2 text-center">
              <div className="p-2 rounded-lg bg-slate-950 border border-emerald-900/50">
                <div className="text-[10px] text-slate-400">{t.debug.victoryLbl}</div>
                <div className="text-base font-black text-emerald-300">{simResult.victoryPct}%</div>
              </div>
              <div className="p-2 rounded-lg bg-slate-950 border border-sky-900/50">
                <div className="text-[10px] text-slate-400">{t.debug.drawLbl}</div>
                <div className="text-base font-black text-sky-300">{simResult.drawPct}%</div>
              </div>
              <div className="p-2 rounded-lg bg-slate-950 border border-rose-900/50">
                <div className="text-[10px] text-slate-400">{t.debug.defeatLbl}</div>
                <div className="text-base font-black text-rose-300">{simResult.defeatPct}%</div>
              </div>
            </div>

            <div className="grid grid-cols-2 gap-x-4 gap-y-1 text-[11px]">
              <div className="flex justify-between py-0.5 border-b border-slate-800/70">
                <span className="text-slate-400">{t.debug.avgEfficiency}</span>
                <strong className="text-teal-300">{simResult.avgFinalEfficiencyPct}%</strong>
              </div>
              <div className="flex justify-between py-0.5 border-b border-slate-800/70">
                <span className="text-slate-400">{t.debug.avgEndRound}</span>
                <strong className="text-white">{simResult.avgFinalRound}/20</strong>
              </div>
              <div className="flex justify-between py-0.5 border-b border-slate-800/70">
                <span className="text-slate-400">{t.debug.finalCommons}</span>
                <strong className="text-emerald-300">{simResult.avgFinalCommonCount}</strong>
              </div>
              <div className="flex justify-between py-0.5 border-b border-slate-800/70">
                <span className="text-slate-400">{t.debug.finalPrivates}</span>
                <strong className="text-rose-300">{simResult.avgFinalPrivateCount}</strong>
              </div>
              <div className="flex justify-between py-0.5 border-b border-slate-800/70">
                <span className="text-slate-400">{t.debug.detentionsPerSim}</span>
                <strong className="text-amber-300">{simResult.avgDetentionsPerMatch}</strong>
              </div>
              <div className="flex justify-between py-0.5 border-b border-slate-800/70">
                <span className="text-slate-400">{t.debug.wellnessFlow}</span>
                <strong className="text-slate-100">
                  {simResult.expectedRoundWellnessDelta >= 0
                    ? `+${simResult.expectedRoundWellnessDelta}`
                    : simResult.expectedRoundWellnessDelta}
                </strong>
              </div>
            </div>

            <div className="text-[10px] text-slate-500 flex justify-between">
              <span>
                {simResult.iterations}x · {simResult.horizonRounds}R
              </span>
              <span>{simResult.durationMs} ms</span>
            </div>
          </div>
        )}
      </section>

      {/* Sandbox en Vivo */}
      {onApplySandboxMutation && (
        <section className="border-t border-slate-800 pt-3 space-y-2.5">
          <h3 className="text-xs font-bold text-slate-200">{t.debug.liveMutationsTitle}</h3>

          <div className="grid grid-cols-2 gap-2">
            <div className="p-2 rounded-lg bg-slate-900 border border-slate-800 space-y-1">
              <div className="flex justify-between text-[10px] text-slate-400">
                <span>{t.debug.currentRound}</span>
                <strong className="text-white">{state.round}/20</strong>
              </div>
              <div className="flex items-center gap-1">
                <button
                  type="button"
                  onClick={() =>
                    onApplySandboxMutation({ type: 'SET_ROUND', round: state.round - 1 })
                  }
                  className="flex-1 py-1 rounded bg-slate-800 hover:bg-slate-700 font-bold text-[11px]"
                >
                  -1R
                </button>
                <button
                  type="button"
                  onClick={() =>
                    onApplySandboxMutation({ type: 'SET_ROUND', round: state.round + 1 })
                  }
                  className="flex-1 py-1 rounded bg-slate-800 hover:bg-slate-700 font-bold text-[11px]"
                >
                  +1R
                </button>
              </div>
            </div>

            <div className="p-2 rounded-lg bg-slate-900 border border-slate-800 space-y-1">
              <div className="flex justify-between text-[10px] text-slate-400">
                <span>{t.debug.speculatorsLbl}</span>
                <strong className="text-rose-300">{state.speculators.length}</strong>
              </div>
              <div className="flex items-center gap-1">
                {[1, 2, 3].map(cnt => (
                  <button
                    key={cnt}
                    type="button"
                    onClick={() =>
                      onApplySandboxMutation({ type: 'SET_SPECULATORS_COUNT', count: cnt })
                    }
                    className={`flex-1 py-1 rounded text-[11px] font-bold ${
                      state.speculators.length === cnt
                        ? 'bg-rose-500 text-white'
                        : 'bg-slate-800 text-slate-300 hover:bg-slate-700'
                    }`}
                  >
                    {cnt}
                  </button>
                ))}
              </div>
            </div>
          </div>

          <div className="p-2 rounded-lg bg-slate-900 border border-slate-800 space-y-1.5">
            <div className="text-[10px] text-slate-400 flex justify-between">
              <span>
                {t.debug.activePlayerLbl} ({economySummary.activePlayerName})
              </span>
              <span className="text-slate-200 font-semibold">
                {state.players[state.activePlayerIndex]?.wellness ?? 0}B ·{' '}
                {state.players[state.activePlayerIndex]?.legitimacy ?? 0}L
              </span>
            </div>
            <div className="grid grid-cols-4 gap-1">
              <button
                type="button"
                onClick={() =>
                  onApplySandboxMutation({ type: 'ADJUST_ACTIVE_PLAYER', wellnessDelta: 3 })
                }
                className="py-1 rounded bg-emerald-950/60 hover:bg-emerald-900/70 border border-emerald-700/50 text-emerald-200 font-bold text-[11px]"
              >
                +3B
              </button>
              <button
                type="button"
                onClick={() =>
                  onApplySandboxMutation({ type: 'ADJUST_ACTIVE_PLAYER', wellnessDelta: -3 })
                }
                className="py-1 rounded bg-rose-950/60 hover:bg-rose-900/70 border border-rose-700/50 text-rose-200 font-bold text-[11px]"
              >
                -3B
              </button>
              <button
                type="button"
                onClick={() =>
                  onApplySandboxMutation({ type: 'ADJUST_ACTIVE_PLAYER', legitimacyDelta: 3 })
                }
                className="py-1 rounded bg-sky-950/60 hover:bg-sky-900/70 border border-sky-700/50 text-sky-200 font-bold text-[11px]"
              >
                +3L
              </button>
              <button
                type="button"
                onClick={() =>
                  onApplySandboxMutation({ type: 'ADJUST_ACTIVE_PLAYER', legitimacyDelta: -3 })
                }
                className="py-1 rounded bg-amber-950/60 hover:bg-amber-900/70 border border-amber-700/50 text-amber-200 font-bold text-[11px]"
              >
                -3L
              </button>
            </div>
          </div>

          <div className="grid grid-cols-3 gap-1">
            {(
              [
                { id: 'MAD_MAX', label: t.setup.diffMadMax },
                { id: 'EN_TRANSICION', label: t.setup.diffTransition },
                { id: 'COMUNLANDIA', label: t.setup.diffComunlandia }
              ] as Array<{ id: DifficultyLevel; label: string }>
            ).map(diff => (
              <button
                key={diff.id}
                type="button"
                onClick={() =>
                  onApplySandboxMutation({ type: 'SET_DIFFICULTY', difficulty: diff.id })
                }
                className={`py-1.5 rounded-lg text-[10px] font-bold border ${
                  speculation.difficulty === diff.id
                    ? 'bg-amber-500 text-slate-950 border-amber-400'
                    : 'bg-slate-900 text-slate-300 border-slate-800 hover:bg-slate-800'
                }`}
              >
                {diff.label}
              </button>
            ))}
          </div>

          <div className="grid grid-cols-2 gap-2 text-[11px]">
            <div className="flex gap-1">
              <button
                type="button"
                onClick={() =>
                  onApplySandboxMutation({
                    type: 'TRIGGER_CRISIS',
                    templateId: 'crisis_market_inflation'
                  })
                }
                className="flex-1 py-1.5 rounded-lg bg-rose-950/50 hover:bg-rose-900/60 border border-rose-800/60 text-rose-200 font-semibold"
              >
                {t.debug.injectCrisis}
              </button>
              {state.activeCrisis && (
                <button
                  type="button"
                  onClick={() => onApplySandboxMutation({ type: 'CLEAR_CRISIS' })}
                  className="px-2 py-1.5 rounded-lg bg-slate-800 hover:bg-slate-700 text-slate-200 font-bold"
                  title={t.common.reset}
                >
                  ×
                </button>
              )}
            </div>

            <div className="flex gap-1">
              <button
                type="button"
                onClick={() =>
                  onApplySandboxMutation({ type: 'TRIGGER_WEATHER', kind: 'DROUGHT' })
                }
                className="flex-1 py-1.5 rounded-lg bg-sky-950/50 hover:bg-sky-900/60 border border-sky-800/60 text-sky-200 font-semibold"
              >
                {t.debug.activeDrought}
              </button>
              {state.activeWeatherEvent && (
                <button
                  type="button"
                  onClick={() => onApplySandboxMutation({ type: 'CLEAR_WEATHER' })}
                  className="px-2 py-1.5 rounded-lg bg-slate-800 hover:bg-slate-700 text-slate-200 font-bold"
                  title={t.common.reset}
                >
                  ×
                </button>
              )}
            </div>
          </div>

          {(() => {
            const activeTileId = state.players[state.activePlayerIndex]?.position;
            const tile = state.tiles.find(tl => tl.id === activeTileId);
            const isMutable =
              tile && (tile.category === 'RESOURCE' || tile.category === 'AGORA_ENTRY');
            if (!isMutable || !tile) return null;
            return (
              <button
                type="button"
                onClick={() =>
                  onApplySandboxMutation({ type: 'CYCLE_TILE_STATE', tileId: tile.id })
                }
                className="w-full py-1.5 px-2.5 rounded-lg bg-slate-900 hover:bg-slate-800 border border-slate-700 text-[11px] font-semibold text-teal-200 flex items-center justify-between"
              >
                <span className="truncate">
                  {t.debug.rotateTile}: {tile.name}
                </span>
                <span className="font-mono font-bold shrink-0">{tile.state}</span>
              </button>
            );
          })()}
        </section>
      )}
    </>
  );
};
