/**
 * EconomyDebugHUD.tsx
 * Panel Debug en tiempo real para auditar y balancear la economía de Commonspoly.
 * Orquesta las 6 pestañas modulares alojadas en ./debug/ sin backdrop-blur ni puntos pulsantes decorativos.
 */

import React, { useMemo, useState } from 'react';
import { AnimatePresence } from 'motion/react';
import { HudPanelMotion } from '../ui/MotionPrimitives';
import {
  Bug,
  Coins,
  Download,
  FlaskConical,
  History,
  Maximize2,
  Minimize2,
  Scale,
  ShieldAlert,
  Sliders,
  X
} from 'lucide-react';
import type {
  GameEngineState,
  ProbabilitySandboxConfig,
  SpeculatorBehaviorOverride
} from '../../types/game';
import { computeEconomyDebugSnapshot } from '../../utils/economyDebugMetrics';
import {
  AccessibilitySettings,
  DEFAULT_ACCESSIBILITY_SETTINGS,
  getAccessibilityPalette
} from '../../utils/accessibility';
import {
  MonteCarloSimulationResult,
  runEconomyMonteCarlo
} from '../../utils/economySimulator';
import {
  DEFAULT_PROBABILITY_SANDBOX_CONFIG,
  getPlayerDiceDistribution
} from '../../utils/probabilitySandbox';
import type { SandboxMutation } from '../../store/gameEngine';
import { useI18n } from '../../i18n';
import {
  getDifficultyLabel,
  getRiskSeverityStyle,
  type DebugTab,
  type EventLogFilter,
  type SpecActionFilter,
  type TileFilter,
  type TileSort
} from './debug/debugHelpers';
import { EconomyRiskTab } from './debug/EconomyRiskTab';
import { EconomyTilesTab } from './debug/EconomyTilesTab';
import { EconomyBalanceTab } from './debug/EconomyBalanceTab';
import { EconomySandboxTab } from './debug/EconomySandboxTab';
import { EconomyLogsTab } from './debug/EconomyLogsTab';
import { EconomyBotsTab } from './debug/EconomyBotsTab';

interface EconomyDebugHUDProps {
  isOpen: boolean;
  state: GameEngineState;
  onClose: () => void;
  onSelectTile?: (tileId: number) => void;
  isHeatmapEnabled?: boolean;
  onToggleHeatmap?: () => void;
  isTrajectoriesEnabled?: boolean;
  onToggleTrajectories?: () => void;
  accessibilitySettings?: AccessibilitySettings;
  onApplySandboxMutation?: (mutation: SandboxMutation) => void;
  onSimulateDiceRoll?: (forcedRoll?: number) => void;
  onSimulateSpeculatorsTurn?: () => void;
  onRestorePreSandbox?: () => void;
  canRestoreSandbox?: boolean;
}

export const EconomyDebugHUD: React.FC<EconomyDebugHUDProps> = ({
  isOpen,
  state,
  onClose,
  onSelectTile,
  isHeatmapEnabled = true,
  onToggleHeatmap,
  isTrajectoriesEnabled = true,
  onToggleTrajectories,
  accessibilitySettings = DEFAULT_ACCESSIBILITY_SETTINGS,
  onApplySandboxMutation,
  onSimulateDiceRoll,
  onSimulateSpeculatorsTurn,
  onRestorePreSandbox,
  canRestoreSandbox = false
}) => {
  const { t } = useI18n();
  const [activeTab, setActiveTab] = useState<DebugTab>('SPECULATION');
  const [tileFilter, setTileFilter] = useState<TileFilter>('ALL');
  const [tileSort, setTileSort] = useState<TileSort>('IMPACT');
  const [searchQuery, setSearchQuery] = useState('');
  const [isCompact, setIsCompact] = useState(false);
  const [collapsedSpeculatorIds, setCollapsedSpeculatorIds] = useState<Record<number, boolean>>({});
  const [simIterations, setSimIterations] = useState<number>(200);
  const [simHorizonRounds, setSimHorizonRounds] = useState<number>(20);
  const [simResult, setSimResult] = useState<MonteCarloSimulationResult | null>(null);
  const [eventLogFilter, setEventLogFilter] = useState<EventLogFilter>('ALL');
  const [eventLogSearch, setEventLogSearch] = useState('');
  const [logSubMode, setLogSubMode] = useState<'SPECULATORS' | 'GENERAL'>('SPECULATORS');
  const [specActionFilter, setSpecActionFilter] = useState<SpecActionFilter>('ALL');
  const [specBotFilter, setSpecBotFilter] = useState<'ALL' | number>('ALL');
  const [loadedReplayFrameIndex, setLoadedReplayFrameIndex] = useState<number | null>(null);

  const replayFramesMeta = useMemo(() => {
    const frames = state.replayFrames ?? [];
    const items = frames.map((frame, idx) => {
      const prevFrame = idx > 0 ? frames[idx - 1] : null;
      const privateDelta = prevFrame ? frame.privateCount - prevFrame.privateCount : 0;
      const hasHazardLog = frame.turnLogs.some(l => l.type === 'HAZARD');
      const summaryLower = frame.eventSummary.toLowerCase();
      const mentionsSpeculator =
        summaryLower.includes('especulador') ||
        summaryLower.includes('speculator') ||
        summaryLower.includes('deten') ||
        summaryLower.includes('tragedia') ||
        summaryLower.includes('privatiz') ||
        frame.actorId === 'speculators';
      const criticalScore =
        (hasHazardLog ? 3 : 0) +
        (mentionsSpeculator ? 3 : 0) +
        (privateDelta > 0 ? privateDelta * 2 : 0) +
        (frame.activeCrisisTitle ? 2 : 0);

      return { frame, privateDelta, isCritical: criticalScore >= 3, criticalScore };
    });

    const mostCritical =
      [...items].sort(
        (a, b) => b.criticalScore - a.criticalScore || b.frame.frameIndex - a.frame.frameIndex
      )[0] ?? null;
    const latest = items[items.length - 1] ?? null;

    return {
      orderedNewestFirst: [...items].reverse(),
      mostCritical: mostCritical && mostCritical.criticalScore > 0 ? mostCritical : latest,
      latest
    };
  }, [state.replayFrames]);

  const filteredLogs = useMemo(() => {
    const q = eventLogSearch.trim().toLowerCase();
    return (state.logs || []).filter(log => {
      if (q && !log.message.toLowerCase().includes(q) && !log.actor.toLowerCase().includes(q)) {
        return false;
      }
      const msg = log.message.toLowerCase();
      const type = log.type;
      if (eventLogFilter === 'SPECULATOR') {
        return (
          type === 'HAZARD' ||
          msg.includes('especulador') ||
          msg.includes('speculator') ||
          msg.includes('ataque') ||
          msg.includes('detención') ||
          msg.includes('detencion')
        );
      }
      if (eventLogFilter === 'TILES') {
        return (
          msg.includes('casilla') ||
          msg.includes('tile') ||
          msg.includes('común') ||
          msg.includes('comun') ||
          msg.includes('público') ||
          msg.includes('public') ||
          msg.includes('privado') ||
          msg.includes('privatelock') ||
          msg.includes('desbloqueo')
        );
      }
      if (eventLogFilter === 'GLOBAL') {
        return (
          type === 'CARD' ||
          msg.includes('crisis') ||
          msg.includes('clima') ||
          msg.includes('meteorología') ||
          msg.includes('sequía') ||
          msg.includes('weather') ||
          msg.includes('bureaucracy')
        );
      }
      if (eventLogFilter === 'ACTION') {
        return type === 'ACTION' || type === 'SUCCESS' || type === 'INFO';
      }
      return true;
    });
  }, [state.logs, eventLogFilter, eventLogSearch]);

  const speculatorActionLogs = state.speculatorActionLogs ?? [];

  const speculatorActionCounts = useMemo(() => {
    const counts: Record<number, { buys: number; vandals: number; attacks: number; blocked: number }> =
      {};
    state.speculators.forEach(s => {
      counts[s.id] = { buys: 0, vandals: 0, attacks: 0, blocked: 0 };
    });
    speculatorActionLogs.forEach(entry => {
      if (!counts[entry.speculatorId]) {
        counts[entry.speculatorId] = { buys: 0, vandals: 0, attacks: 0, blocked: 0 };
      }
      if (entry.kind === 'BUY_TILE') counts[entry.speculatorId].buys += 1;
      else if (entry.kind === 'VANDALIZE_TILE') counts[entry.speculatorId].vandals += 1;
      else if (entry.kind === 'ATTACK_PLAYER' || entry.kind === 'DETAIN_PLAYER') {
        counts[entry.speculatorId].attacks += 1;
      } else if (entry.kind === 'BLOCKED') {
        counts[entry.speculatorId].blocked += 1;
      }
    });
    return counts;
  }, [speculatorActionLogs, state.speculators]);

  const filteredSpecActionLogs = useMemo(() => {
    const q = eventLogSearch.trim().toLowerCase();
    return speculatorActionLogs.filter(entry => {
      if (specBotFilter !== 'ALL' && entry.speculatorId !== specBotFilter) return false;
      if (specActionFilter === 'BUY' && entry.kind !== 'BUY_TILE') return false;
      if (specActionFilter === 'VANDALIZE' && entry.kind !== 'VANDALIZE_TILE') return false;
      if (
        specActionFilter === 'ATTACK' &&
        entry.kind !== 'ATTACK_PLAYER' &&
        entry.kind !== 'DETAIN_PLAYER'
      ) {
        return false;
      }
      if (specActionFilter === 'MOVE' && entry.kind !== 'MOVE' && entry.kind !== 'BLOCKED') {
        return false;
      }
      if (q) {
        const hay = `${entry.speculatorName} ${entry.tileName} ${entry.details} ${
          entry.targetPlayerName ?? ''
        }`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });
  }, [speculatorActionLogs, specActionFilter, specBotFilter, eventLogSearch]);

  const a11yPalette = useMemo(
    () => getAccessibilityPalette(accessibilitySettings.colorVisionMode),
    [accessibilitySettings.colorVisionMode]
  );

  const snapshot = useMemo(() => computeEconomyDebugSnapshot(state), [state]);

  const filteredTileRows = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    const list = snapshot.tileRows.filter(row => {
      if (tileFilter === 'COMMON' && row.state !== 'COMMON') return false;
      if (tileFilter === 'PUBLIC' && row.state !== 'PUBLIC') return false;
      if (tileFilter === 'PRIVATE' && row.state !== 'PRIVATE') return false;
      if (tileFilter === 'THREATENED' && row.speculatorThreatPct <= 0) return false;
      if (q && !row.name.toLowerCase().includes(q)) return false;
      return true;
    });

    return [...list].sort((a, b) => {
      if (tileSort === 'COST_ASC') {
        return a.effectiveUnlockCost - b.effectiveUnlockCost || b.netEconomicImpact - a.netEconomicImpact;
      }
      if (tileSort === 'THREAT') {
        return b.speculatorThreatPct - a.speculatorThreatPct || b.netEconomicImpact - a.netEconomicImpact;
      }
      return b.netEconomicImpact - a.netEconomicImpact || a.effectiveUnlockCost - b.effectiveUnlockCost;
    });
  }, [snapshot.tileRows, tileFilter, tileSort, searchQuery]);

  const { speculation, economySummary, familySummaries } = snapshot;
  const attackSeverity = getRiskSeverityStyle(speculation.roundAttackHitChancePct, t.debug);

  const sandboxConfig: ProbabilitySandboxConfig =
    state.probabilitySandbox ?? DEFAULT_PROBABILITY_SANDBOX_CONFIG;
  const isProbabilitySandboxEnabled = Boolean(sandboxConfig.enabled);
  const playerDiceDistribution = useMemo(
    () => getPlayerDiceDistribution(sandboxConfig),
    [sandboxConfig]
  );

  const handleRunSimulation = () => {
    const res = runEconomyMonteCarlo(state, {
      iterations: simIterations,
      horizonRounds: simHorizonRounds
    });
    setSimResult(res);
  };

  const handleExportJson = () => {
    const exportData = {
      version: '1.0',
      timestamp: new Date().toISOString(),
      round: state.round,
      difficulty: snapshot.speculation.difficulty,
      speculators: state.speculators,
      players: state.players.map(p => ({
        id: p.id,
        name: p.name,
        position: p.position,
        wellness: p.wellness,
        legitimacy: p.legitimacy,
        reputation: p.neighborhoodReputation ?? 0,
        controller: p.controller
      })),
      tiles: state.tiles.map(tl => ({
        id: tl.id,
        name: tl.name,
        category: tl.category,
        state: tl.state,
        goodType: tl.goodType,
        transformedByName: tl.transformedByName
      })),
      snapshot: {
        speculation: snapshot.speculation,
        economySummary: snapshot.economySummary,
        familySummaries: snapshot.familySummaries,
        dangerHotspots: snapshot.speculation.dangerHotspots,
        tileRows: snapshot.tileRows
      },
      probabilitySandbox: state.probabilitySandbox ?? null,
      speculatorActionLogs: state.speculatorActionLogs ?? [],
      activeCrisis: state.activeCrisis ?? null,
      activeWeatherEvent: state.activeWeatherEvent ?? null
    };

    const blob = new Blob([JSON.stringify(exportData, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `commonspoly_economy_debug_round_${state.round}_${Date.now()}.json`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  };

  const handleUpdateBotBehavior = (specId: number, patch: Partial<SpeculatorBehaviorOverride>) => {
    if (!onApplySandboxMutation) return;
    const currentBehaviors = state.probabilitySandbox?.speculatorBehaviors ?? {};
    const existing = currentBehaviors[specId] ?? {
      speculatorId: specId,
      aggressivenessPct: 50,
      influenceRadius: 12,
      decisionThreshold: 3
    };
    onApplySandboxMutation({
      type: 'UPDATE_PROBABILITY_SANDBOX',
      patch: {
        speculatorBehaviors: {
          ...currentBehaviors,
          [specId]: { ...existing, ...patch }
        }
      }
    });
  };

  const handleToggleProbabilitySandbox = () => {
    if (!onApplySandboxMutation) return;
    const nextEnabled = !isProbabilitySandboxEnabled;
    onApplySandboxMutation({ type: 'TOGGLE_PROBABILITY_SANDBOX', enabled: nextEnabled });
    if (nextEnabled) setActiveTab('SIMULATOR');
  };

  return (
    <AnimatePresence>
      {isOpen && (
        <HudPanelMotion
          as="aside"
          direction="left"
          onSwipeDismiss={onClose}
          role="region"
          ariaLabel={t.debug.title}
          className={`pointer-events-auto fixed inset-x-0 bottom-0 top-auto md:inset-x-auto md:left-6 md:right-auto md:top-20 md:bottom-auto z-40 w-full flex flex-col bg-slate-950 border border-amber-600/70 rounded-t-3xl md:rounded-2xl shadow-2xl text-slate-100 overflow-hidden pb-safe ${
            isCompact ? 'max-h-[65dvh] md:w-96' : 'max-h-[84dvh] md:w-[440px] md:max-h-[calc(100dvh-11rem)]'
          }`}
        >
          {/* Header */}
          <div className="flex items-center justify-between gap-2 px-4 py-2.5 border-b border-slate-800 bg-slate-900 shrink-0">
            <div className="flex items-center gap-2 min-w-0">
              <Bug className="w-4 h-4 text-amber-400 shrink-0" />
              <div className="min-w-0">
                <h2 className="hud-heading text-xs font-extrabold tracking-wide text-white truncate">
                  {t.debug.title} · {t.hud.roundLabel} {state.round}/20
                </h2>
                <p className="text-[11px] text-slate-400 truncate tabular-nums">
                  {getDifficultyLabel(speculation.difficulty, t.setup)} ·{' '}
                  {speculation.speculatorsCount} {t.debug.speculatorsLbl} ·{' '}
                  {economySummary.activePlayerName}
                </p>
              </div>
            </div>

            <div className="flex items-center gap-1 shrink-0">
              <button
                type="button"
                onClick={handleExportJson}
                className="px-2.5 py-1 min-h-[44px] sm:min-h-[32px] flex items-center gap-1 rounded-lg bg-amber-600/30 hover:bg-amber-600/50 border border-amber-500/50 text-amber-200 text-[11px] font-bold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
                title={t.debug.exportJson ?? 'Exportar JSON'}
                aria-label={t.debug.exportJson ?? 'Exportar JSON'}
              >
                <Download className="w-3.5 h-3.5" />
                <span className="hidden sm:inline">JSON</span>
              </button>
              <button
                type="button"
                onClick={() => setIsCompact(prev => !prev)}
                className="min-w-[44px] min-h-[44px] sm:min-w-[32px] sm:min-h-[32px] flex items-center justify-center rounded-lg text-slate-300 hover:text-white hover:bg-slate-800 transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
                title={isCompact ? t.hud.dockExpand : t.hud.dockCollapse}
                aria-label={isCompact ? t.hud.dockExpand : t.hud.dockCollapse}
              >
                {isCompact ? <Maximize2 className="w-4 h-4" /> : <Minimize2 className="w-4 h-4" />}
              </button>
              <button
                type="button"
                onClick={onClose}
                className="min-w-[44px] min-h-[44px] sm:min-w-[32px] sm:min-h-[32px] flex items-center justify-center rounded-lg text-slate-300 hover:text-white hover:bg-slate-800 transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
                title={t.common.close}
                aria-label={t.common.close}
              >
                <X className="w-4 h-4" />
              </button>
            </div>
          </div>

          {isCompact ? (
            <div className="px-4 py-3 grid grid-cols-3 gap-3 text-xs tabular-nums">
              <div>
                <div className="text-[10px] text-slate-400">Ataque Espec.</div>
                <div className={`text-sm font-black ${attackSeverity.textClass}`}>
                  {speculation.roundAttackHitChancePct}%
                </div>
                <div className="text-[10px] text-slate-400">
                  Det. {speculation.roundDetentionRiskPct}%
                </div>
              </div>
              <div>
                <div className="text-[10px] text-slate-400">Crisis / Clima</div>
                <div className="text-sm font-black text-amber-300">
                  {speculation.crisisTriggerChancePct}% / {speculation.weatherTriggerChancePct}%
                </div>
                <div className="text-[10px] text-slate-400">próximo turno</div>
              </div>
              <div className="text-right">
                <div className="text-[10px] text-slate-400">Coste / Retorno</div>
                <div className="text-sm font-black text-emerald-300">
                  {economySummary.avgTransformUnlockCost}B · +{economySummary.expectedRoundCommonYield}
                </div>
                <div className="text-[10px] text-slate-400">
                  Eficiencia {economySummary.efficiencyPct}%
                </div>
              </div>
            </div>
          ) : (
            <>
              <div className="px-4 pt-2.5 pb-2 border-b border-slate-800 bg-slate-950 shrink-0">
                <div className="grid grid-cols-6 gap-1 p-1 bg-slate-900 rounded-xl border border-slate-800">
                  <button
                    type="button"
                    onClick={() => setActiveTab('SPECULATION')}
                    className={`min-h-[40px] sm:min-h-[34px] px-1.5 rounded-lg text-[11px] font-bold flex items-center justify-center gap-1 transition-colors whitespace-nowrap focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                      activeTab === 'SPECULATION'
                        ? 'bg-amber-500 text-slate-950'
                        : 'text-slate-300 hover:text-white hover:bg-slate-800'
                    }`}
                  >
                    <ShieldAlert className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.debug.tabRisk}</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setActiveTab('TILES')}
                    className={`min-h-[40px] sm:min-h-[34px] px-1.5 rounded-lg text-[11px] font-bold flex items-center justify-center gap-1 transition-colors whitespace-nowrap focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                      activeTab === 'TILES'
                        ? 'bg-emerald-500 text-slate-950'
                        : 'text-slate-300 hover:text-white hover:bg-slate-800'
                    }`}
                  >
                    <Coins className="w-3.5 h-3.5 shrink-0" />
                    <span>
                      {t.debug.tabTiles} ({snapshot.tileRows.length})
                    </span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setActiveTab('BALANCE')}
                    className={`min-h-[40px] sm:min-h-[34px] px-1.5 rounded-lg text-[11px] font-bold flex items-center justify-center gap-1 transition-colors whitespace-nowrap focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                      activeTab === 'BALANCE'
                        ? 'bg-teal-500 text-slate-950'
                        : 'text-slate-300 hover:text-white hover:bg-slate-800'
                    }`}
                  >
                    <Scale className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.debug.tabBalance}</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setActiveTab('SIMULATOR')}
                    className={`min-h-[40px] sm:min-h-[34px] px-1.5 rounded-lg text-[11px] font-bold flex items-center justify-center gap-1 transition-colors whitespace-nowrap focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                      activeTab === 'SIMULATOR'
                        ? 'bg-sky-400 text-slate-950'
                        : 'text-slate-300 hover:text-white hover:bg-slate-800'
                    }`}
                  >
                    <FlaskConical className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.debug.tabSandbox}</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setActiveTab('LOG')}
                    className={`min-h-[40px] sm:min-h-[34px] px-1.5 rounded-lg text-[11px] font-bold flex items-center justify-center gap-1 transition-colors whitespace-nowrap focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                      activeTab === 'LOG'
                        ? 'bg-amber-400 text-slate-950'
                        : 'text-slate-300 hover:text-white hover:bg-slate-800'
                    }`}
                  >
                    <History className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.debug.tabLog ?? 'Event Log'}</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => setActiveTab('BOTS')}
                    className={`min-h-[40px] sm:min-h-[34px] px-1.5 rounded-lg text-[11px] font-bold flex items-center justify-center gap-1 transition-colors whitespace-nowrap focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400 ${
                      activeTab === 'BOTS'
                        ? 'bg-rose-400 text-slate-950'
                        : 'text-slate-300 hover:text-white hover:bg-slate-800'
                    }`}
                  >
                    <Sliders className="w-3.5 h-3.5 shrink-0" />
                    <span>{t.debug.tabBots ?? 'Bots'}</span>
                  </button>
                </div>
              </div>

              {onApplySandboxMutation && (
                <div className="px-4 py-2 border-b border-slate-800 bg-slate-900/75 flex items-center justify-between gap-2 shrink-0">
                  <div className="flex items-center gap-2 min-w-0">
                    <Sliders className="w-3.5 h-3.5 text-sky-400 shrink-0" />
                    <div className="min-w-0">
                      <div className="text-[11px] font-bold text-slate-100 truncate">
                        {t.debug.probSandboxTitle}
                      </div>
                      <div className="text-[10px] text-slate-400 truncate">
                        {isProbabilitySandboxEnabled
                          ? t.debug.probSandboxDescOn
                          : t.debug.probSandboxDescOff}
                      </div>
                    </div>
                  </div>
                  <div className="flex items-center gap-1.5 shrink-0">
                    {isProbabilitySandboxEnabled && activeTab !== 'SIMULATOR' && (
                      <button
                        type="button"
                        onClick={() => setActiveTab('SIMULATOR')}
                        className="px-2 py-1 rounded-md bg-slate-800 hover:bg-slate-700 border border-slate-700 text-[10px] font-bold text-sky-300"
                      >
                        {t.debug.probSandboxControls}
                      </button>
                    )}
                    <button
                      type="button"
                      role="switch"
                      aria-checked={isProbabilitySandboxEnabled}
                      aria-label={t.debug.probSandboxTitle}
                      onClick={handleToggleProbabilitySandbox}
                      className={`min-h-[30px] px-2.5 rounded-lg border text-[11px] font-black transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-sky-400 ${
                        isProbabilitySandboxEnabled
                          ? 'bg-sky-400 text-slate-950 border-sky-300'
                          : 'bg-slate-800 text-slate-300 border-slate-700 hover:text-white hover:bg-slate-700'
                      }`}
                    >
                      {isProbabilitySandboxEnabled ? t.common.on : t.common.off}
                    </button>
                  </div>
                </div>
              )}

              <div className="p-4 overflow-y-auto space-y-4 text-xs tabular-nums flex-1">
                {activeTab === 'SPECULATION' && (
                  <EconomyRiskTab
                    state={state}
                    snapshot={snapshot}
                    t={t}
                    accessibilitySettings={accessibilitySettings}
                    a11yPalette={a11yPalette}
                    isHeatmapEnabled={isHeatmapEnabled}
                    onToggleHeatmap={onToggleHeatmap}
                    isTrajectoriesEnabled={isTrajectoriesEnabled}
                    onToggleTrajectories={onToggleTrajectories}
                    onSelectTile={onSelectTile}
                    collapsedSpeculatorIds={collapsedSpeculatorIds}
                    onToggleSpeculatorRoute={id =>
                      setCollapsedSpeculatorIds(prev => ({ ...prev, [id]: !prev[id] }))
                    }
                    speculatorActionLogs={speculatorActionLogs}
                    onOpenSpeculatorLogs={() => {
                      setActiveTab('LOG');
                      setLogSubMode('SPECULATORS');
                    }}
                  />
                )}

                {activeTab === 'TILES' && (
                  <EconomyTilesTab
                    t={t}
                    familySummaries={familySummaries}
                    filteredTileRows={filteredTileRows}
                    searchQuery={searchQuery}
                    onChangeSearchQuery={setSearchQuery}
                    tileFilter={tileFilter}
                    onChangeTileFilter={setTileFilter}
                    tileSort={tileSort}
                    onCycleTileSort={() =>
                      setTileSort(prev =>
                        prev === 'IMPACT' ? 'COST_ASC' : prev === 'COST_ASC' ? 'THREAT' : 'IMPACT'
                      )
                    }
                    onSelectTile={onSelectTile}
                  />
                )}

                {activeTab === 'BALANCE' && (
                  <EconomyBalanceTab t={t} economySummary={economySummary} />
                )}

                {activeTab === 'SIMULATOR' && (
                  <EconomySandboxTab
                    state={state}
                    snapshot={snapshot}
                    t={t}
                    sandboxConfig={sandboxConfig}
                    isProbabilitySandboxEnabled={isProbabilitySandboxEnabled}
                    playerDiceDistribution={playerDiceDistribution}
                    replayFramesMeta={replayFramesMeta}
                    loadedReplayFrameIndex={loadedReplayFrameIndex}
                    onSelectReplayFrameIndex={setLoadedReplayFrameIndex}
                    simIterations={simIterations}
                    onChangeSimIterations={setSimIterations}
                    simHorizonRounds={simHorizonRounds}
                    onChangeSimHorizonRounds={setSimHorizonRounds}
                    simResult={simResult}
                    onRunSimulation={handleRunSimulation}
                    onApplySandboxMutation={onApplySandboxMutation}
                    onSimulateDiceRoll={onSimulateDiceRoll}
                    onSimulateSpeculatorsTurn={onSimulateSpeculatorsTurn}
                    onRestorePreSandbox={onRestorePreSandbox}
                    canRestoreSandbox={canRestoreSandbox}
                  />
                )}

                {activeTab === 'LOG' && (
                  <EconomyLogsTab
                    state={state}
                    snapshot={snapshot}
                    t={t}
                    logSubMode={logSubMode}
                    onChangeLogSubMode={setLogSubMode}
                    specActionFilter={specActionFilter}
                    onChangeSpecActionFilter={setSpecActionFilter}
                    specBotFilter={specBotFilter}
                    onChangeSpecBotFilter={setSpecBotFilter}
                    eventLogFilter={eventLogFilter}
                    onChangeEventLogFilter={setEventLogFilter}
                    eventLogSearch={eventLogSearch}
                    onChangeEventLogSearch={setEventLogSearch}
                    speculatorActionLogs={speculatorActionLogs}
                    filteredSpecActionLogs={filteredSpecActionLogs}
                    filteredLogs={filteredLogs}
                    speculatorActionCounts={speculatorActionCounts}
                    onSelectTile={onSelectTile}
                  />
                )}

                {activeTab === 'BOTS' && (
                  <EconomyBotsTab
                    state={state}
                    t={t}
                    onUpdateBotBehavior={handleUpdateBotBehavior}
                    onApplySandboxMutation={onApplySandboxMutation}
                  />
                )}
              </div>
            </>
          )}
        </HudPanelMotion>
      )}
    </AnimatePresence>
  );
};
