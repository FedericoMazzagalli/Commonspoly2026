/**
 * EconomyRiskTab.tsx
 * Pestaña de riesgo de especulación, mapa de calor 3D, trayectorias y probabilidad de eventos.
 */

import React from 'react';
import {
  ChevronDown,
  ChevronUp,
  Crosshair,
  Flame,
  History,
  Route
} from 'lucide-react';
import type { GameEngineState, SpeculatorActionLogEntry } from '../../../types/game';
import type {
  DangerZoneHotspot,
  EconomyDebugSnapshot
} from '../../../utils/economyDebugMetrics';
import { formatSignedScore } from '../../../utils/reputation';
import type { AccessibilityPalette, AccessibilitySettings } from '../../../utils/accessibility';
import type { TranslationDict } from '../../../i18n/types';
import {
  getDangerTierStyle,
  getIntendedTargetLabel,
  getRiskSeverityStyle,
  getSpecActionBadgeMeta,
  getStepOutcomeText
} from './debugHelpers';

interface EconomyRiskTabProps {
  state: GameEngineState;
  snapshot: EconomyDebugSnapshot;
  t: TranslationDict;
  accessibilitySettings: AccessibilitySettings;
  a11yPalette: AccessibilityPalette;
  isHeatmapEnabled: boolean;
  onToggleHeatmap?: () => void;
  isTrajectoriesEnabled: boolean;
  onToggleTrajectories?: () => void;
  onSelectTile?: (tileId: number) => void;
  collapsedSpeculatorIds: Record<number, boolean>;
  onToggleSpeculatorRoute: (id: number) => void;
  speculatorActionLogs: SpeculatorActionLogEntry[];
  onOpenSpeculatorLogs: () => void;
}

export const EconomyRiskTab: React.FC<EconomyRiskTabProps> = ({
  state,
  snapshot,
  t,
  accessibilitySettings,
  a11yPalette,
  isHeatmapEnabled,
  onToggleHeatmap,
  isTrajectoriesEnabled,
  onToggleTrajectories,
  onSelectTile,
  collapsedSpeculatorIds,
  onToggleSpeculatorRoute,
  speculatorActionLogs,
  onOpenSpeculatorLogs
}) => {
  const { speculation, economySummary } = snapshot;
  const attackSeverity = getRiskSeverityStyle(speculation.roundAttackHitChancePct, t.debug);
  const crisisSeverity = getRiskSeverityStyle(speculation.crisisTriggerChancePct, t.debug);
  const weatherSeverity = getRiskSeverityStyle(speculation.weatherTriggerChancePct, t.debug);

  return (
    <>
      {/* 1. Probabilidad de ataque especulador en cierre de ronda */}
      <section className="space-y-2.5">
        <div className="flex items-center justify-between">
          <h3 className="text-xs font-bold text-slate-200">{t.debug.speculatorRiskTitle}</h3>
          <span className={`font-bold ${attackSeverity.textClass}`}>
            {speculation.roundAttackHitChancePct}% · {attackSeverity.label}
          </span>
        </div>

        <div className="h-2 w-full rounded-full bg-slate-800 overflow-hidden">
          <div
            className={`h-full transition-all duration-200 ${attackSeverity.barClass}`}
            style={{ width: `${Math.min(100, speculation.roundAttackHitChancePct)}%` }}
          />
        </div>

        <div className="grid grid-cols-3 gap-2 pt-1 text-[11px]">
          <div className="py-1.5 border-t border-slate-800">
            <div className="text-slate-400">{t.debug.netDetention}</div>
            <div className="font-bold text-rose-300">{speculation.roundDetentionRiskPct}%</div>
            <div className="text-[10px] text-slate-400">({speculation.detentionOnHitPct}%)</div>
          </div>
          <div className="py-1.5 border-t border-slate-800">
            <div className="text-slate-400">{t.debug.stealPts}</div>
            <div className="font-bold text-amber-300">{speculation.roundStealRiskPct}%</div>
            <div className="text-[10px] text-slate-400">
              {t.common.wellness} / {t.common.legitimacy}
            </div>
          </div>
          <div className="py-1.5 border-t border-slate-800">
            <div className="text-slate-400">{t.debug.mutualProtection}</div>
            <div className="font-bold text-emerald-300">{speculation.mutualProtectionZones}</div>
            <div className="text-[10px] text-slate-400">2+</div>
          </div>
        </div>

        {/* Mapa de calor 3D y Top zonas de peligro (Hotspots) */}
        <div className="border-t border-slate-800 pt-3 space-y-2.5">
          <div className="flex items-center justify-between gap-2">
            <h4 className="text-[11px] font-bold text-slate-200 flex items-center gap-1.5">
              <Flame className="w-3.5 h-3.5 text-rose-400 shrink-0" />
              <span>{t.debug.heatmapTitle}</span>
            </h4>
            {onToggleHeatmap && (
              <button
                type="button"
                onClick={onToggleHeatmap}
                aria-pressed={isHeatmapEnabled}
                className={`min-h-[40px] sm:min-h-[34px] px-2.5 rounded-lg border text-[11px] font-bold transition-colors shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                  isHeatmapEnabled
                    ? 'bg-rose-500/20 border-rose-500/60 text-rose-200 hover:bg-rose-500/30'
                    : 'bg-slate-900 border-slate-700 text-slate-400 hover:text-slate-200 hover:bg-slate-800'
                }`}
                title={t.debug.heatmapTitle}
              >
                {isHeatmapEnabled ? t.debug.board3dOn : t.debug.board3dOff}
              </button>
            )}
          </div>

          <div className="flex items-center flex-wrap gap-x-3 gap-y-1 text-[10px] text-slate-300">
            <span className="inline-flex items-center gap-1">
              <span
                className="w-2.5 h-2.5 rounded-sm inline-block"
                style={{ backgroundColor: a11yPalette.heatmapTiers.CRITICAL.cssHex }}
                aria-hidden="true"
              />
              {accessibilitySettings.showSymbolicShapes
                ? `${a11yPalette.heatmapTiers.CRITICAL.shape} `
                : ''}
              {t.debug.critical}
            </span>
            <span className="inline-flex items-center gap-1">
              <span
                className="w-2.5 h-2.5 rounded-sm inline-block"
                style={{ backgroundColor: a11yPalette.heatmapTiers.HIGH.cssHex }}
                aria-hidden="true"
              />
              {accessibilitySettings.showSymbolicShapes
                ? `${a11yPalette.heatmapTiers.HIGH.shape} `
                : ''}
              {t.debug.high}
            </span>
            <span className="inline-flex items-center gap-1">
              <span
                className="w-2.5 h-2.5 rounded-sm inline-block"
                style={{ backgroundColor: a11yPalette.heatmapTiers.MODERATE.cssHex }}
                aria-hidden="true"
              />
              {accessibilitySettings.showSymbolicShapes
                ? `${a11yPalette.heatmapTiers.MODERATE.shape} `
                : ''}
              {t.debug.moderate}
            </span>
            <span className="inline-flex items-center gap-1">
              <span
                className="w-2.5 h-2.5 rounded-sm inline-block"
                style={{ backgroundColor: a11yPalette.heatmapTiers.PROTECTED.cssHex }}
                aria-hidden="true"
              />
              {accessibilitySettings.showSymbolicShapes
                ? `${a11yPalette.heatmapTiers.PROTECTED.shape} `
                : ''}
              {t.debug.protectedLbl}
            </span>
            <span className="inline-flex items-center gap-1 text-slate-400">
              <Crosshair className="w-3 h-3 text-rose-300" aria-hidden="true" />
              {t.debug.ringTarget}
            </span>
          </div>

          {speculation.dangerHotspots.length === 0 ? (
            <div className="text-[11px] text-slate-400 py-1">{t.debug.noHotspots}</div>
          ) : (
            <div className="space-y-1">
              {speculation.dangerHotspots.map((hotspot: DangerZoneHotspot) => {
                const tierMeta = getDangerTierStyle(hotspot.tier, t.debug);
                const a11yTier =
                  hotspot.tier !== 'NONE' ? a11yPalette.heatmapTiers[hotspot.tier] : null;
                return (
                  <button
                    key={hotspot.tileId}
                    type="button"
                    onClick={() => onSelectTile?.(hotspot.tileId)}
                    className="w-full min-h-[42px] text-left px-2.5 py-1.5 rounded-lg bg-slate-900/90 hover:bg-slate-800 border border-slate-800 transition-colors flex items-center justify-between gap-2 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
                    title={`Inspeccionar casilla #${hotspot.tileId} ${hotspot.tileName} en el tablero 3D`}
                  >
                    <div className="min-w-0 flex-1 flex items-center gap-2">
                      <span
                        className="w-2.5 h-2.5 rounded-sm shrink-0"
                        style={{ backgroundColor: a11yTier?.cssHex }}
                        aria-hidden="true"
                      />
                      <div className="min-w-0">
                        <div className="text-[11px] font-semibold text-slate-100 truncate">
                          {accessibilitySettings.showSymbolicShapes && a11yTier
                            ? `${a11yTier.shape} `
                            : ''}
                          #{hotspot.tileId} {hotspot.tileName}
                          <span className="text-slate-400 font-normal">
                            {' '}
                            · {hotspot.boardSideLabel}
                          </span>
                        </div>
                        <div className="text-[10px] text-slate-400 truncate">
                          {hotspot.summaryLabel}
                        </div>
                      </div>
                    </div>
                    <div className="text-right shrink-0 tabular-nums">
                      <div
                        className={`text-[11px] font-bold ${
                          a11yTier?.textClass ?? tierMeta.textClass
                        }`}
                      >
                        {tierMeta.label} · {Math.round(hotspot.intensity * 100)}%
                      </div>
                      <div className="text-[10px] text-slate-400">
                        {hotspot.hitChancePct}% 1d6
                        {hotspot.intendedByCount > 0 ? ` · ${hotspot.intendedByCount} obj.` : ''}
                      </div>
                    </div>
                  </button>
                );
              })}
            </div>
          )}
        </div>

        {/* Patrones de movimiento, lógica de ruta y casilla objetivo por Especulador */}
        <div className="border-t border-slate-800 pt-3 space-y-3">
          <div className="flex items-center justify-between gap-2">
            <div className="min-w-0">
              <h4 className="text-[11px] font-bold text-slate-200 flex items-center gap-1.5">
                <Route className="w-3.5 h-3.5 text-amber-400 shrink-0" />
                <span>{t.debug.trajectoriesTitle}</span>
              </h4>
            </div>
            {onToggleTrajectories && (
              <button
                type="button"
                onClick={onToggleTrajectories}
                aria-pressed={isTrajectoriesEnabled}
                className={`min-h-[40px] sm:min-h-[34px] px-2.5 rounded-lg border text-[11px] font-bold transition-colors shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                  isTrajectoriesEnabled
                    ? 'bg-amber-500/20 border-amber-500/60 text-amber-200 hover:bg-amber-500/30'
                    : 'bg-slate-900 border-slate-700 text-slate-400 hover:text-slate-200 hover:bg-slate-800'
                }`}
                title={t.debug.trajectoriesTitle}
              >
                3D: {isTrajectoriesEnabled ? t.common.on : t.common.off}
              </button>
            )}
          </div>

          {speculation.speculatorThreats.map(spec => {
            const targetMeta = getIntendedTargetLabel(spec.intendedTarget);
            const isRouteExpanded = !collapsedSpeculatorIds[spec.speculatorId];
            const traj = (speculation.speculatorTrajectories ?? []).find(
              tr => tr.speculatorId === spec.speculatorId
            );
            const trajPal =
              a11yPalette.trajectoryColors[
                Math.max(0, spec.orderIndex - 1) % a11yPalette.trajectoryColors.length
              ];

            return (
              <div
                key={spec.speculatorId}
                className="pt-2.5 border-t border-slate-800/80 space-y-2"
              >
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0">
                    <div className="flex items-center gap-1.5">
                      {traj && (
                        <span
                          className="w-2.5 h-2.5 rounded-full shrink-0"
                          style={{ backgroundColor: trajPal?.css || traj.color }}
                          aria-hidden="true"
                        />
                      )}
                      <div className="font-bold text-slate-100 truncate">
                        {accessibilitySettings.showSymbolicShapes && trajPal
                          ? `${trajPal.shape} `
                          : ''}
                        Bot #{spec.orderIndex} · {spec.speculatorName}
                      </div>
                    </div>
                    <div className="text-[11px] text-slate-400 truncate">
                      Posición actual: #{spec.position} {spec.currentTileName} ({spec.boardSideLabel})
                      {spec.causesReboundBlockNow ? ' · Bloquea casilla (2+ fichas)' : ''}
                    </div>
                  </div>
                  <span
                    className={`font-bold shrink-0 ${
                      spec.hitChancePct > 0 ? 'text-rose-300' : 'text-emerald-300'
                    }`}
                  >
                    {spec.hitChancePct}% impacto
                  </span>
                </div>

                {traj && (
                  <div className="flex items-center gap-1.5 text-[10px] text-slate-300 flex-wrap">
                    <span className="text-slate-400 font-medium">Trayectoria 3D:</span>
                    <span className="font-mono text-slate-100 font-bold">
                      #{traj.fromTileId} → #{traj.toTileId}
                    </span>
                    <span className="text-slate-400">
                      ({traj.distance} {traj.distance === 1 ? 'casilla' : 'casillas'})
                    </span>
                    {traj.inCurrentRollRange ? (
                      <span className="px-1.5 py-0.5 rounded text-[9px] font-bold bg-rose-500/20 text-rose-300 border border-rose-500/40">
                        En rango 1d6
                      </span>
                    ) : (
                      <span className="px-1.5 py-0.5 rounded text-[9px] font-bold bg-slate-800 text-slate-300 border border-slate-700">
                        Persecución
                      </span>
                    )}
                  </div>
                )}

                <div className="text-[11px] text-slate-300 space-y-0.5 leading-snug">
                  <div>
                    <span className="text-slate-400">Lógica de ruta:</span> {spec.pathingLogicLabel}
                  </div>
                  <div>
                    <span className="text-slate-400">Prioridad de turno:</span>{' '}
                    {spec.attackPriorityNote}
                  </div>
                </div>

                <div className="flex items-center justify-between gap-2">
                  <button
                    type="button"
                    onClick={() => onSelectTile?.(spec.intendedTarget.tileId)}
                    className="flex-1 min-w-0 min-h-[38px] px-2.5 py-1.5 rounded-lg bg-slate-900 hover:bg-slate-800 border border-slate-800 text-left transition-colors flex items-center justify-between gap-2 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
                    title="Inspeccionar casilla objetivo en el tablero 3D"
                  >
                    <span className="flex items-center gap-1.5 min-w-0">
                      <Crosshair className="w-3.5 h-3.5 text-amber-400 shrink-0" />
                      <span className="truncate text-[11px] text-slate-200 font-semibold">
                        Objetivo: #{spec.intendedTarget.tileId} {spec.intendedTarget.tileName} (+
                        {spec.intendedTarget.distance})
                      </span>
                    </span>
                    <span className={`text-[11px] font-bold shrink-0 ${targetMeta.toneClass}`}>
                      {targetMeta.tag}
                    </span>
                  </button>

                  <button
                    type="button"
                    onClick={() => onToggleSpeculatorRoute(spec.speculatorId)}
                    className="min-h-[38px] px-2.5 rounded-lg bg-slate-900 hover:bg-slate-800 border border-slate-800 text-[11px] font-semibold text-slate-300 flex items-center gap-1 shrink-0 transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
                    aria-expanded={isRouteExpanded}
                    title={isRouteExpanded ? 'Ocultar pasos +1..+6' : 'Ver pasos +1..+6'}
                  >
                    <span>+1..+6</span>
                    {isRouteExpanded ? (
                      <ChevronUp className="w-3.5 h-3.5" />
                    ) : (
                      <ChevronDown className="w-3.5 h-3.5" />
                    )}
                  </button>
                </div>

                {isRouteExpanded && (
                  <div className="grid grid-cols-2 gap-1.5 pt-0.5">
                    {spec.candidateSteps.map(step => {
                      const outcomeMeta = getStepOutcomeText(step);
                      return (
                        <button
                          key={step.step}
                          type="button"
                          onClick={() => onSelectTile?.(step.tileId)}
                          className="text-left px-2 py-1.5 rounded-lg bg-slate-900/80 hover:bg-slate-800 border border-slate-800/90 transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
                          title={`Casilla #${step.tileId} ${step.tileName} — ${step.hitProbabilityPct}% probabilidad`}
                        >
                          <div className="flex items-center justify-between gap-1 text-[10px]">
                            <span className="font-bold text-slate-200 truncate">
                              +{step.step} · #{step.tileId} {step.tileName}
                            </span>
                            <span className="text-slate-400 shrink-0">
                              {step.hitProbabilityPct}%
                            </span>
                          </div>
                          <div className={`text-[10px] font-semibold truncate ${outcomeMeta.toneClass}`}>
                            {outcomeMeta.label}
                          </div>
                        </button>
                      );
                    })}
                  </div>
                )}

                <div className="pt-0.5 space-y-1">
                  <div className="text-[10px] text-slate-400 font-semibold">
                    {t.debug.specLogPredictTileRisk ?? 'Casillas en rango +1..+6:'}
                  </div>
                  {spec.predictedTileRisks.length > 0 ? (
                    <div className="flex flex-wrap gap-1">
                      {spec.predictedTileRisks.slice(0, 3).map(risk => (
                        <button
                          key={risk.tileId}
                          type="button"
                          onClick={() => onSelectTile?.(risk.tileId)}
                          className={`px-2 py-0.5 rounded-md border text-[10px] font-semibold transition-colors ${
                            risk.riskAction === 'BUY'
                              ? 'bg-rose-950/50 hover:bg-rose-900/60 border-rose-700/60 text-rose-200'
                              : 'bg-amber-950/50 hover:bg-amber-900/60 border-amber-700/60 text-amber-200'
                          }`}
                          title={`#${risk.tileId} ${risk.tileName}`}
                        >
                          +{risk.distance} #{risk.tileId} ·{' '}
                          {risk.riskAction === 'BUY'
                            ? t.debug.specLogKindBuy ?? 'COMPRA'
                            : t.debug.specLogKindVandal ?? 'VANDALISMO'}{' '}
                          ({risk.actionChancePct}%)
                        </button>
                      ))}
                    </div>
                  ) : (
                    <div className="text-[10px] text-slate-500">
                      {t.debug.specLogNoTileRisk ?? 'Sin casillas vulnerables en +1..+6'}
                    </div>
                  )}
                </div>
              </div>
            );
          })}

          <div className="pt-2.5 border-t border-slate-800 space-y-2">
            <div className="flex items-center justify-between gap-2">
              <h4 className="text-[11px] font-bold text-slate-200 flex items-center gap-1.5">
                <History className="w-3.5 h-3.5 text-rose-400 shrink-0" />
                <span>{t.debug.specLogTitle ?? 'Log en Tiempo Real · Especuladores'}</span>
              </h4>
              <button
                type="button"
                onClick={onOpenSpeculatorLogs}
                className="text-[10px] font-bold text-amber-300 hover:text-amber-200 underline underline-offset-2 shrink-0"
              >
                {t.debug.specLogViewAllBtn ?? 'Ver log completo'} ({speculatorActionLogs.length})
              </button>
            </div>

            {speculatorActionLogs.length === 0 ? (
              <div className="text-[10px] text-slate-400 py-1">
                {t.debug.specLogEmpty ??
                  'Aún no hay movimientos registrados de especuladores en esta partida.'}
              </div>
            ) : (
              <div className="space-y-1">
                {speculatorActionLogs.slice(0, 4).map((entry: SpeculatorActionLogEntry) => {
                  const badge = getSpecActionBadgeMeta(entry.kind, t.debug);
                  return (
                    <button
                      key={entry.id}
                      type="button"
                      onClick={() => onSelectTile?.(entry.toTileId)}
                      className={`w-full text-left px-2.5 py-1.5 rounded-lg border text-[10px] transition-colors hover:brightness-110 ${badge.cardClass}`}
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className="flex items-center gap-1.5 min-w-0 font-bold text-slate-100">
                          <span
                            className="w-2 h-2 rounded-full shrink-0"
                            style={{ backgroundColor: entry.speculatorColor }}
                          />
                          <span className="truncate">{entry.speculatorName}</span>
                          <span
                            className={`px-1.5 py-0.5 rounded border text-[9px] font-black shrink-0 ${badge.badgeClass}`}
                          >
                            {badge.label}
                          </span>
                        </span>
                        <span className="text-slate-400 shrink-0 tabular-nums">
                          R{entry.round} · +{entry.diceRoll}
                        </span>
                      </div>
                      <div className="text-slate-300 truncate mt-0.5">{entry.details}</div>
                    </button>
                  );
                })}
              </div>
            )}
          </div>
        </div>
      </section>

      {/* 2. Probabilidades dinámicas de Crisis y Clima */}
      <section className="border-t border-slate-800 pt-3 space-y-3">
        <h3 className="text-xs font-bold text-slate-200">
          Eventos Probabilísticos (próximo turno)
        </h3>

        <div className="space-y-1">
          <div className="flex items-center justify-between text-[11px]">
            <span className="text-slate-300 font-semibold">Crisis Inesperada</span>
            <span className={`font-bold ${crisisSeverity.textClass}`}>
              {state.activeCrisis
                ? `Activa (${speculation.activeCrisisTurnsLeft} turnos)`
                : `${speculation.crisisTriggerChancePct}% · ${crisisSeverity.label}`}
            </span>
          </div>
          <div className="h-1.5 w-full rounded-full bg-slate-800 overflow-hidden">
            <div
              className={`h-full transition-all duration-200 ${crisisSeverity.barClass}`}
              style={{
                width: `${
                  state.activeCrisis ? 100 : Math.min(100, speculation.crisisTriggerChancePct)
                }%`
              }}
            />
          </div>
          <div className="text-[11px] text-slate-400 flex items-center justify-between gap-2">
            <span>
              {state.activeCrisis
                ? `${state.activeCrisis.title} (${formatSignedScore(state.activeCrisis.unlockCostDelta)} coste)`
                : `Cooldown ${speculation.crisisCooldownCurrent}/${speculation.crisisCooldownRequired} turnos (máx. 28%)`}
            </span>
            <span className="shrink-0">{speculation.crisisNegativeSharePct}% negativa</span>
          </div>
        </div>

        <div className="space-y-1">
          <div className="flex items-center justify-between text-[11px]">
            <span className="text-slate-300 font-semibold">Evento Climático Dinámico</span>
            <span className={`font-bold ${weatherSeverity.textClass}`}>
              {state.activeWeatherEvent
                ? `Activo (${speculation.activeWeatherTurnsLeft} turnos)`
                : `${speculation.weatherTriggerChancePct}% · ${weatherSeverity.label}`}
            </span>
          </div>
          <div className="h-1.5 w-full rounded-full bg-slate-800 overflow-hidden">
            <div
              className={`h-full transition-all duration-200 ${weatherSeverity.barClass}`}
              style={{
                width: `${
                  state.activeWeatherEvent
                    ? 100
                    : Math.min(100, speculation.weatherTriggerChancePct)
                }%`
              }}
            />
          </div>
          <div className="text-[11px] text-slate-400 flex items-center justify-between gap-2">
            <span>
              {state.activeWeatherEvent
                ? `${state.activeWeatherEvent.title} (${state.activeWeatherEvent.affectedTileIds.length} casillas)`
                : `Cooldown ${speculation.weatherCooldownCurrent}/${speculation.weatherCooldownRequired} · Frec. ${Math.round(speculation.weatherFrequencyMultiplier * 100)}%`}
            </span>
          </div>
        </div>
      </section>

      {/* 3. Riesgo inmediato de Trampas en próximo 1d6 */}
      <section className="border-t border-slate-800 pt-3 space-y-1.5">
        <div className="flex items-center justify-between">
          <h3 className="text-xs font-bold text-slate-200">
            Riesgo Próximo Dado ({economySummary.activePlayerName})
          </h3>
          <span className="text-[11px] text-slate-400">Tirada 1d6</span>
        </div>
        <div className="grid grid-cols-2 gap-3 text-[11px]">
          <div className="flex items-center justify-between py-1 border-b border-slate-900">
            <span className="text-slate-400">Tragedia Comunes</span>
            <strong
              className={
                speculation.nextRollTragedyRiskPct > 0 ? 'text-rose-300' : 'text-emerald-300'
              }
            >
              {speculation.nextRollTragedyRiskPct}%
            </strong>
          </div>
          <div className="flex items-center justify-between py-1 border-b border-slate-900">
            <span className="text-slate-400">Banco / Detención</span>
            <strong
              className={
                speculation.nextRollBankOrDetentionRiskPct > 0
                  ? 'text-amber-300'
                  : 'text-emerald-300'
              }
            >
              {speculation.nextRollBankOrDetentionRiskPct}%
            </strong>
          </div>
        </div>
      </section>
    </>
  );
};
