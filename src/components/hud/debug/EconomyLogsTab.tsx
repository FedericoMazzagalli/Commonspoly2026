/**
 * EconomyLogsTab.tsx
 * Pestaña de auditoría en tiempo real de acciones de especuladores y log general de partida.
 */

import React from 'react';
import { Crosshair, History, Search, Zap } from 'lucide-react';
import type {
  GameEngineState,
  GameLogEntry,
  SpeculatorActionLogEntry
} from '../../../types/game';
import type { EconomyDebugSnapshot } from '../../../utils/economyDebugMetrics';
import type { TranslationDict } from '../../../i18n/types';
import {
  getIntendedTargetLabel,
  getSpecActionBadgeMeta,
  type EventLogFilter,
  type SpecActionFilter
} from './debugHelpers';

interface EconomyLogsTabProps {
  state: GameEngineState;
  snapshot: EconomyDebugSnapshot;
  t: TranslationDict;
  logSubMode: 'SPECULATORS' | 'GENERAL';
  onChangeLogSubMode: (mode: 'SPECULATORS' | 'GENERAL') => void;
  specActionFilter: SpecActionFilter;
  onChangeSpecActionFilter: (filter: SpecActionFilter) => void;
  specBotFilter: 'ALL' | number;
  onChangeSpecBotFilter: (botId: 'ALL' | number) => void;
  eventLogFilter: EventLogFilter;
  onChangeEventLogFilter: (filter: EventLogFilter) => void;
  eventLogSearch: string;
  onChangeEventLogSearch: (search: string) => void;
  speculatorActionLogs: SpeculatorActionLogEntry[];
  filteredSpecActionLogs: SpeculatorActionLogEntry[];
  filteredLogs: GameLogEntry[];
  speculatorActionCounts: Record<
    number,
    { buys: number; vandals: number; attacks: number; blocked: number }
  >;
  onSelectTile?: (tileId: number) => void;
}

export const EconomyLogsTab: React.FC<EconomyLogsTabProps> = ({
  state,
  snapshot,
  t,
  logSubMode,
  onChangeLogSubMode,
  specActionFilter,
  onChangeSpecActionFilter,
  specBotFilter,
  onChangeSpecBotFilter,
  eventLogFilter,
  onChangeEventLogFilter,
  eventLogSearch,
  onChangeEventLogSearch,
  speculatorActionLogs,
  filteredSpecActionLogs,
  filteredLogs,
  speculatorActionCounts,
  onSelectTile
}) => {
  const { speculation } = snapshot;

  return (
    <section className="space-y-3">
      <div className="grid grid-cols-2 gap-1 p-1 rounded-xl bg-slate-900 border border-slate-800 text-[11px] font-bold">
        <button
          type="button"
          onClick={() => onChangeLogSubMode('SPECULATORS')}
          className={`py-1.5 px-2 rounded-lg transition-colors flex items-center justify-center gap-1.5 ${
            logSubMode === 'SPECULATORS'
              ? 'bg-rose-500 text-white'
              : 'text-slate-300 hover:text-white hover:bg-slate-800'
          }`}
        >
          <Zap className="w-3.5 h-3.5 shrink-0" />
          <span>
            {t.debug.specLogTabSpeculators ?? 'Especuladores'} ({speculatorActionLogs.length})
          </span>
        </button>
        <button
          type="button"
          onClick={() => onChangeLogSubMode('GENERAL')}
          className={`py-1.5 px-2 rounded-lg transition-colors flex items-center justify-center gap-1.5 ${
            logSubMode === 'GENERAL'
              ? 'bg-amber-500 text-slate-950'
              : 'text-slate-300 hover:text-white hover:bg-slate-800'
          }`}
        >
          <History className="w-3.5 h-3.5 shrink-0" />
          <span>
            {t.debug.specLogTabGeneral ?? 'Log General'} ({state.logs.length})
          </span>
        </button>
      </div>

      {logSubMode === 'SPECULATORS' ? (
        <div className="space-y-3">
          <div>
            <h3 className="text-xs font-bold text-slate-100 flex items-center gap-1.5">
              <Zap className="w-3.5 h-3.5 text-rose-400 shrink-0" />
              <span>{t.debug.specLogTitle ?? 'Log en Tiempo Real · Especuladores'}</span>
            </h3>
            <p className="text-[11px] text-slate-400 mt-0.5 leading-snug">
              {t.debug.specLogSubtitle ??
                'Registra compras, vandalismo y ataques de cada bot para anticipar sus próximos objetivos en rango 1d6.'}
            </p>
          </div>

          <div className="p-2.5 rounded-xl bg-slate-900/90 border border-slate-800 space-y-2">
            <div className="text-[10px] font-bold uppercase tracking-wider text-amber-300 flex items-center gap-1.5">
              <Crosshair className="w-3 h-3 shrink-0" />
              <span>
                {t.debug.specLogPredictTitle ??
                  'Predicción de Próximos Ataques y Casillas en Riesgo'}
              </span>
            </div>

            <div className="space-y-1.5">
              {speculation.speculatorThreats.map(threat => {
                const counts = speculatorActionCounts[threat.speculatorId] ?? {
                  buys: 0,
                  vandals: 0,
                  attacks: 0,
                  blocked: 0
                };
                const targetMeta = getIntendedTargetLabel(threat.intendedTarget);
                const topTileRisk = threat.predictedTileRisks[0];
                return (
                  <div
                    key={threat.speculatorId}
                    className="p-2 rounded-lg bg-slate-950 border border-slate-800/90 text-[10px] space-y-1"
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-bold text-slate-100 truncate">
                        #{threat.orderIndex} · {threat.speculatorName}
                      </span>
                      <span className="text-slate-400 tabular-nums shrink-0">
                        {counts.buys} {t.debug.specLogStatsBuys ?? 'compras'} · {counts.vandals}{' '}
                        {t.debug.specLogStatsVandals ?? 'vandal.'} · {counts.attacks}{' '}
                        {t.debug.specLogStatsAttacks ?? 'ataques'}
                      </span>
                    </div>
                    <div className="flex items-center justify-between gap-2 flex-wrap">
                      <button
                        type="button"
                        onClick={() => onSelectTile?.(threat.intendedTarget.tileId)}
                        className={`font-semibold hover:underline text-left truncate ${targetMeta.toneClass}`}
                      >
                        → #{threat.intendedTarget.tileId} {threat.intendedTarget.tileName}:{' '}
                        {targetMeta.tag}
                      </button>
                      {topTileRisk && (
                        <button
                          type="button"
                          onClick={() => onSelectTile?.(topTileRisk.tileId)}
                          className={`px-1.5 py-0.5 rounded border font-bold shrink-0 ${
                            topTileRisk.riskAction === 'BUY'
                              ? 'bg-rose-950/60 border-rose-700/60 text-rose-200'
                              : 'bg-amber-950/60 border-amber-700/60 text-amber-200'
                          }`}
                        >
                          +{topTileRisk.distance} #{topTileRisk.tileId}{' '}
                          {topTileRisk.riskAction === 'BUY'
                            ? t.debug.specLogKindBuy ?? 'COMPRA'
                            : t.debug.specLogKindVandal ?? 'VANDALISMO'}{' '}
                          {topTileRisk.actionChancePct}%
                        </button>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          </div>

          <div className="space-y-1.5">
            <div className="grid grid-cols-5 gap-1 text-[10px] font-semibold">
              {(
                [
                  { id: 'ALL', label: t.debug.specLogFilterAll ?? 'Todo' },
                  { id: 'BUY', label: t.debug.specLogFilterBuy ?? 'Compras' },
                  { id: 'VANDALIZE', label: t.debug.specLogFilterVandal ?? 'Vandalismo' },
                  { id: 'ATTACK', label: t.debug.specLogFilterAttack ?? 'Ataques' },
                  { id: 'MOVE', label: t.debug.specLogFilterMove ?? 'Mov./Bloq.' }
                ] as Array<{ id: SpecActionFilter; label: string }>
              ).map(f => (
                <button
                  key={f.id}
                  type="button"
                  onClick={() => onChangeSpecActionFilter(f.id)}
                  className={`py-1.5 px-1 rounded-lg border text-center transition-colors truncate ${
                    specActionFilter === f.id
                      ? 'bg-rose-500 text-white border-rose-400 font-bold'
                      : 'bg-slate-900 text-slate-300 border-slate-800 hover:bg-slate-800'
                  }`}
                >
                  {f.label}
                </button>
              ))}
            </div>

            {state.speculators.length > 1 && (
              <div className="flex items-center gap-1 flex-wrap text-[10px]">
                <button
                  type="button"
                  onClick={() => onChangeSpecBotFilter('ALL')}
                  className={`px-2 py-1 rounded-md border font-bold ${
                    specBotFilter === 'ALL'
                      ? 'bg-amber-500 text-slate-950 border-amber-400'
                      : 'bg-slate-900 text-slate-300 border-slate-800 hover:bg-slate-800'
                  }`}
                >
                  {t.debug.allFilter} ({speculatorActionLogs.length})
                </button>
                {state.speculators.map((spec, idx) => (
                  <button
                    key={spec.id}
                    type="button"
                    onClick={() => onChangeSpecBotFilter(spec.id)}
                    className={`px-2 py-1 rounded-md border font-bold flex items-center gap-1 ${
                      specBotFilter === spec.id
                        ? 'bg-slate-100 text-slate-950 border-white'
                        : 'bg-slate-900 text-slate-300 border-slate-800 hover:bg-slate-800'
                    }`}
                  >
                    <span
                      className="w-2 h-2 rounded-full shrink-0"
                      style={{ backgroundColor: spec.color }}
                    />
                    <span>Bot #{idx + 1}</span>
                  </button>
                ))}
              </div>
            )}
          </div>

          <div className="relative">
            <Search className="absolute left-2.5 top-2.5 w-3.5 h-3.5 text-slate-500" />
            <input
              type="text"
              value={eventLogSearch}
              onChange={e => onChangeEventLogSearch(e.target.value)}
              placeholder={t.common.searchPlaceholder ?? 'Buscar casilla, bot o acción...'}
              className="w-full bg-slate-900 border border-slate-800 rounded-lg pl-8 pr-7 py-1.5 text-xs text-slate-100 placeholder-slate-500 focus:outline-none focus:border-rose-500"
            />
            {eventLogSearch && (
              <button
                type="button"
                onClick={() => onChangeEventLogSearch('')}
                className="absolute right-2.5 top-2 text-slate-400 hover:text-white"
              >
                ×
              </button>
            )}
          </div>

          <div className="space-y-2 max-h-[340px] overflow-y-auto pr-1">
            {filteredSpecActionLogs.length === 0 ? (
              <div className="py-8 text-center text-slate-500 text-xs">
                {t.debug.specLogEmpty ??
                  'Aún no hay movimientos registrados de especuladores en esta partida.'}
              </div>
            ) : (
              filteredSpecActionLogs.map((entry: SpeculatorActionLogEntry) => {
                const badge = getSpecActionBadgeMeta(entry.kind, t.debug);
                return (
                  <button
                    key={entry.id}
                    type="button"
                    onClick={() => onSelectTile?.(entry.toTileId)}
                    className={`w-full text-left p-2.5 rounded-xl border text-[11px] space-y-1 transition-colors hover:brightness-110 ${badge.cardClass}`}
                    title={`Inspeccionar casilla #${entry.toTileId} (${entry.tileName}) en el tablero 3D`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <div className="flex items-center gap-1.5 min-w-0 font-bold">
                        <span className="px-1.5 py-0.5 rounded bg-slate-950/75 text-[10px] text-amber-300 shrink-0">
                          R{entry.round}
                        </span>
                        <span
                          className="w-2 h-2 rounded-full shrink-0"
                          style={{ backgroundColor: entry.speculatorColor }}
                        />
                        <span className="truncate text-white">{entry.speculatorName}</span>
                        <span
                          className={`px-1.5 py-0.5 rounded border text-[9px] font-black shrink-0 ${badge.badgeClass}`}
                        >
                          {badge.label}
                        </span>
                      </div>
                      <span className="text-[10px] text-slate-400 shrink-0 tabular-nums">
                        +{entry.diceRoll} · {entry.timestamp}
                      </span>
                    </div>

                    <div className="flex items-center justify-between gap-2 text-[10px] text-slate-300">
                      <span className="font-mono">
                        #{entry.fromTileId} → #{entry.toTileId} · {entry.tileName}
                      </span>
                      {entry.previousTileState && entry.nextTileState && (
                        <span className="px-1.5 py-0.5 rounded bg-slate-950/80 border border-slate-700 text-[9px] font-bold text-slate-200 shrink-0">
                          {entry.previousTileState} → {entry.nextTileState}
                        </span>
                      )}
                    </div>

                    <p className="leading-snug text-slate-200 font-normal">{entry.details}</p>
                  </button>
                );
              })
            )}
          </div>
        </div>
      ) : (
        <div className="space-y-3">
          <div className="flex items-center justify-between gap-2">
            <h3 className="text-xs font-bold text-slate-200 flex items-center gap-1.5">
              <History className="w-3.5 h-3.5 text-amber-400" />
              <span>
                {t.debug.tabLog ?? 'Event Log'} ({filteredLogs.length})
              </span>
            </h3>
            <div className="text-[11px] text-slate-400 tabular-nums">
              {state.logs.length} total
            </div>
          </div>

          <div className="grid grid-cols-5 gap-1 text-[10px] font-semibold">
            {(
              [
                { id: 'ALL', label: t.debug.filterAll ?? 'Todos' },
                { id: 'SPECULATOR', label: t.debug.filterSpeculator ?? 'Especuladores' },
                { id: 'TILES', label: t.debug.filterTiles ?? 'Casillas' },
                { id: 'GLOBAL', label: t.debug.filterGlobal ?? 'Globales' },
                { id: 'ACTION', label: t.debug.filterAction ?? 'Acciones' }
              ] as Array<{ id: EventLogFilter; label: string }>
            ).map(f => (
              <button
                key={f.id}
                type="button"
                onClick={() => onChangeEventLogFilter(f.id)}
                className={`py-1.5 px-1 rounded-lg border text-center transition-colors truncate ${
                  eventLogFilter === f.id
                    ? 'bg-amber-500 text-slate-950 border-amber-400 font-bold'
                    : 'bg-slate-900 text-slate-300 border-slate-800 hover:bg-slate-800'
                }`}
                title={f.label}
              >
                {f.label}
              </button>
            ))}
          </div>

          <div className="relative">
            <Search className="absolute left-2.5 top-2.5 w-3.5 h-3.5 text-slate-500" />
            <input
              type="text"
              value={eventLogSearch}
              onChange={e => onChangeEventLogSearch(e.target.value)}
              placeholder={t.common.searchPlaceholder ?? 'Buscar evento...'}
              className="w-full bg-slate-900 border border-slate-800 rounded-lg pl-8 pr-3 py-1.5 text-xs text-slate-100 placeholder-slate-500 focus:outline-none focus:border-amber-500"
            />
            {eventLogSearch && (
              <button
                type="button"
                onClick={() => onChangeEventLogSearch('')}
                className="absolute right-2.5 top-2 text-slate-400 hover:text-white"
              >
                ×
              </button>
            )}
          </div>

          <div className="space-y-2 max-h-[380px] overflow-y-auto pr-1">
            {filteredLogs.length === 0 ? (
              <div className="py-8 text-center text-slate-500 text-xs">
                {t.common.error ?? 'No hay eventos coincidentes.'}
              </div>
            ) : (
              filteredLogs.map(log => {
                const typeColor =
                  log.type === 'HAZARD'
                    ? 'bg-rose-950/60 border-rose-800/60 text-rose-200'
                    : log.type === 'SUCCESS'
                    ? 'bg-emerald-950/60 border-emerald-800/60 text-emerald-200'
                    : log.type === 'CARD'
                    ? 'bg-purple-950/60 border-purple-800/60 text-purple-200'
                    : log.type === 'ACTION'
                    ? 'bg-sky-950/60 border-sky-800/60 text-sky-200'
                    : 'bg-slate-900 border-slate-800 text-slate-300';

                return (
                  <div
                    key={log.id}
                    className={`p-2.5 rounded-xl border text-[11px] space-y-1 ${typeColor}`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <div className="flex items-center gap-1.5 font-bold">
                        <span className="px-1.5 py-0.5 rounded bg-slate-950/70 text-[10px] text-amber-300">
                          R{log.round}
                        </span>
                        <span className="truncate">{log.actor}</span>
                      </div>
                      <span className="text-[10px] opacity-75 shrink-0 tabular-nums">
                        {log.timestamp}
                      </span>
                    </div>
                    <p className="leading-snug text-slate-200 font-normal">{log.message}</p>
                  </div>
                );
              })
            )}
          </div>
        </div>
      )}
    </section>
  );
};
