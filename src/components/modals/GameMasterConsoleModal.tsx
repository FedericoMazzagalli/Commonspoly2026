/**
 * GameMasterConsoleModal.tsx
 * Consola interactiva del usuario designado como Game Master / Facilitador:
 * - Controlar eventos globales (Cartas Globales, Crisis y Eventos Climáticos)
 * - Ajustar el estado de las casillas (Privado / Público / Común)
 * - Gestionar el temporizador de turno y la pausa de asamblea
 */

import React, { useMemo, useState } from 'react';
import {
  Gavel,
  X,
  Sparkles,
  Grid3X3,
  Clock,
  Play,
  Pause,
  RotateCcw,
  Plus,
  SkipForward,
  Flame,
  CloudRain,
  Shuffle,
  CheckCircle2,
  Search
} from 'lucide-react';
import type {
  DynamicWeatherEventKind,
  GameEngineState,
  GoodState,
  GoodType
} from '../../types/game';
import type { GameMasterTimerCommand } from '../../store/gameEngine';
import { GLOBAL_CARDS } from '../../data/cards';
import { UNEXPECTED_CRISIS_TEMPLATES } from '../../utils/crisisEngine';
import { DYNAMIC_WEATHER_TEMPLATES } from '../../utils/weatherEvents';
import { useI18n } from '../../i18n';
import {
  getLocalizedCrisis,
  getLocalizedGlobalCard,
  getLocalizedTileName,
  getLocalizedWeatherEvent
} from '../../i18n/content';
import { ModalFrame } from '../ui/MotionPrimitives';
import { playSound } from '../../utils/audio';

interface GameMasterConsoleModalProps {
  isOpen: boolean;
  state: GameEngineState;
  onClose: () => void;
  onToggleAssemblyPause?: () => void;
  onTriggerGlobalEvent: (cardId?: string) => void;
  onTriggerCrisis: (templateId?: string) => void;
  onClearCrisis: () => void;
  onTriggerWeather: (kind?: DynamicWeatherEventKind) => void;
  onClearWeather: () => void;
  onSetTileState: (tileId: number, nextState: GoodState) => void;
  onManageTurnTimer: (command: GameMasterTimerCommand) => void;
}

type ConsoleTab = 'GLOBAL_EVENTS' | 'TILES' | 'TIMER';
type TileFilter = 'ALL' | GoodType | 'AGORA_ENTRY';

export const GameMasterConsoleModal: React.FC<GameMasterConsoleModalProps> = ({
  isOpen,
  state,
  onClose,
  onToggleAssemblyPause,
  onTriggerGlobalEvent,
  onTriggerCrisis,
  onClearCrisis,
  onTriggerWeather,
  onClearWeather,
  onSetTileState,
  onManageTurnTimer
}) => {
  const { t, language } = useI18n();
  const [activeTab, setActiveTab] = useState<ConsoleTab>('GLOBAL_EVENTS');
  const [selectedCardId, setSelectedCardId] = useState<string>(GLOBAL_CARDS[0]?.id ?? '');
  const [selectedCrisisId, setSelectedCrisisId] = useState<string>(
    UNEXPECTED_CRISIS_TEMPLATES[0]?.id ?? ''
  );
  const [selectedWeatherKind, setSelectedWeatherKind] = useState<DynamicWeatherEventKind>(
    DYNAMIC_WEATHER_TEMPLATES[0]?.kind ?? 'DROUGHT'
  );
  const [tileFilter, setTileFilter] = useState<TileFilter>('ALL');
  const [tileSearch, setTileSearch] = useState<string>('');

  const localizedGlobalCards = useMemo(
    () => GLOBAL_CARDS.map(card => getLocalizedGlobalCard(card, language)),
    [language]
  );

  const selectedCard = useMemo(
    () =>
      localizedGlobalCards.find(c => c.id === selectedCardId) ?? localizedGlobalCards[0],
    [localizedGlobalCards, selectedCardId]
  );

  const controllableTiles = useMemo(() => {
    const query = tileSearch.trim().toLowerCase();
    return state.tiles
      .filter(tile => tile.category === 'RESOURCE' || tile.category === 'AGORA_ENTRY')
      .filter(tile => {
        if (tileFilter === 'ALL') return true;
        if (tileFilter === 'AGORA_ENTRY') return tile.category === 'AGORA_ENTRY';
        return tile.goodType === tileFilter;
      })
      .filter(tile => {
        if (!query) return true;
        const locName = getLocalizedTileName(tile.id, tile.name, language).toLowerCase();
        return locName.includes(query) || String(tile.id).includes(query);
      });
  }, [state.tiles, tileFilter, tileSearch, language]);

  if (!isOpen) return null;

  const gmUserLabel = state.gameMasterName?.trim() || t.setup.gmDefaultUser;
  const activePlayer = state.players[state.activePlayerIndex];
  const timerDuration = state.turnTimerSeconds ?? 60;
  const isTurnPlayable =
    !state.activeModal &&
    (state.phase === 'PLAYER_TURN_READY' || state.phase === 'TILE_ACTION_DECISION');

  const activeCrisisLocalized = state.activeCrisis
    ? getLocalizedCrisis(state.activeCrisis, language)
    : null;
  const activeWeatherLocalized = state.activeWeatherEvent
    ? getLocalizedWeatherEvent(state.activeWeatherEvent, language)
    : null;

  return (
    <ModalFrame
      onEscape={onClose}
      onBackdropClick={onClose}
      ariaLabel={t.gmConsole.title}
      backdropClassName="fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-5 pt-safe pb-safe bg-slate-950/85 backdrop-blur-sm overflow-y-auto"
      className="w-full max-w-3xl bg-slate-900 border border-amber-500/60 rounded-2xl shadow-2xl p-5 sm:p-6 text-slate-100 my-auto flex flex-col max-h-[90vh]"
    >
      <div data-testid="gm-console-modal" className="flex flex-col min-h-0 flex-1 gap-4">
        {/* Header */}
        <div className="flex flex-wrap items-start justify-between gap-3 pb-3 border-b border-slate-800">
          <div className="space-y-1 min-w-0">
            <div className="flex items-center gap-2 flex-wrap">
              <div className="p-2 rounded-xl bg-amber-500/15 border border-amber-500/40 text-amber-300 shrink-0">
                <Gavel className="w-5 h-5" />
              </div>
              <div>
                <h2 className="text-lg sm:text-xl font-extrabold text-white leading-tight">
                  {t.gmConsole.title}
                </h2>
                <p className="text-xs text-amber-200/90 font-semibold">
                  {t.gmConsole.designatedUserPrefix}:{' '}
                  <span className="text-white font-bold">{gmUserLabel}</span>
                </p>
              </div>
            </div>
          </div>

          <div className="flex items-center gap-2 shrink-0">
            {onToggleAssemblyPause && (
              <button
                type="button"
                data-testid="gm-console-assembly-btn"
                onClick={onToggleAssemblyPause}
                className={`min-h-[40px] px-3 py-1.5 rounded-xl text-xs font-bold flex items-center gap-1.5 transition-colors ${
                  state.isAssemblyPaused
                    ? 'bg-emerald-500 hover:bg-emerald-400 text-slate-950'
                    : 'bg-amber-500/20 hover:bg-amber-500/30 border border-amber-500/50 text-amber-200'
                }`}
              >
                {state.isAssemblyPaused ? (
                  <>
                    <Play className="w-3.5 h-3.5" />
                    <span>{t.hud.gmResumeAssembly}</span>
                  </>
                ) : (
                  <>
                    <Pause className="w-3.5 h-3.5" />
                    <span>{t.hud.gmPauseAssembly}</span>
                  </>
                )}
              </button>
            )}
            <button
              type="button"
              onClick={onClose}
              aria-label={t.common.close}
              className="min-w-[40px] min-h-[40px] flex items-center justify-center rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-300 hover:text-white transition-colors"
            >
              <X className="w-4 h-4" />
            </button>
          </div>
        </div>

        {/* Navigation Tabs */}
        <div
          role="tablist"
          aria-label={t.gmConsole.title}
          className="grid grid-cols-3 gap-2 bg-slate-950/90 p-1.5 rounded-xl border border-slate-800 shrink-0"
        >
          <button
            type="button"
            role="tab"
            data-testid="gm-tab-events"
            aria-selected={activeTab === 'GLOBAL_EVENTS'}
            onClick={() => {
              playSound.uiClick();
              setActiveTab('GLOBAL_EVENTS');
            }}
            className={`min-h-[40px] px-3 py-2 rounded-lg text-xs font-bold flex items-center justify-center gap-1.5 transition-colors ${
              activeTab === 'GLOBAL_EVENTS'
                ? 'bg-amber-500 text-slate-950 shadow-sm'
                : 'text-slate-300 hover:text-white hover:bg-slate-800/70'
            }`}
          >
            <Sparkles className="w-3.5 h-3.5 shrink-0" />
            <span className="truncate">{t.gmConsole.tabEvents}</span>
          </button>

          <button
            type="button"
            role="tab"
            data-testid="gm-tab-tiles"
            aria-selected={activeTab === 'TILES'}
            onClick={() => {
              playSound.uiClick();
              setActiveTab('TILES');
            }}
            className={`min-h-[40px] px-3 py-2 rounded-lg text-xs font-bold flex items-center justify-center gap-1.5 transition-colors ${
              activeTab === 'TILES'
                ? 'bg-amber-500 text-slate-950 shadow-sm'
                : 'text-slate-300 hover:text-white hover:bg-slate-800/70'
            }`}
          >
            <Grid3X3 className="w-3.5 h-3.5 shrink-0" />
            <span className="truncate">{t.gmConsole.tabTiles}</span>
          </button>

          <button
            type="button"
            role="tab"
            data-testid="gm-tab-timer"
            aria-selected={activeTab === 'TIMER'}
            onClick={() => {
              playSound.uiClick();
              setActiveTab('TIMER');
            }}
            className={`min-h-[40px] px-3 py-2 rounded-lg text-xs font-bold flex items-center justify-center gap-1.5 transition-colors ${
              activeTab === 'TIMER'
                ? 'bg-amber-500 text-slate-950 shadow-sm'
                : 'text-slate-300 hover:text-white hover:bg-slate-800/70'
            }`}
          >
            <Clock className="w-3.5 h-3.5 shrink-0" />
            <span className="truncate">{t.gmConsole.tabTimer}</span>
          </button>
        </div>

        {/* Tab Content */}
        <div className="flex-1 min-h-0 overflow-y-auto pr-1 space-y-4">
          {activeTab === 'GLOBAL_EVENTS' && (
            <div className="space-y-4">
              {/* Cartas Globales */}
              <div className="rounded-xl bg-slate-950/80 border border-slate-800 p-4 space-y-3">
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2 text-xs font-extrabold uppercase tracking-wider text-amber-300">
                    <Sparkles className="w-4 h-4 shrink-0" />
                    <span>{t.gmConsole.globalCardsTitle}</span>
                  </div>
                  <span className="text-[11px] text-slate-400">
                    {GLOBAL_CARDS.length}
                  </span>
                </div>

                <select
                  data-testid="gm-global-card-select"
                  value={selectedCardId}
                  onChange={e => setSelectedCardId(e.target.value)}
                  className="w-full min-h-[42px] px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-xs sm:text-sm text-white focus:border-amber-400 focus:outline-none"
                >
                  {localizedGlobalCards.map(card => (
                    <option key={card.id} value={card.id}>
                      {card.title}
                    </option>
                  ))}
                </select>

                {selectedCard && (
                  <p className="text-xs text-slate-300 bg-slate-900/75 border border-slate-800 rounded-xl p-3 leading-relaxed">
                    {selectedCard.description}
                  </p>
                )}

                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    data-testid="gm-trigger-selected-card-btn"
                    disabled={Boolean(state.activeModal)}
                    onClick={() => {
                      onTriggerGlobalEvent(selectedCardId);
                      onClose();
                    }}
                    className="min-h-[42px] px-4 py-2 rounded-xl bg-amber-500 hover:bg-amber-400 disabled:opacity-50 text-slate-950 font-extrabold text-xs flex items-center gap-1.5 transition-colors"
                  >
                    <Sparkles className="w-3.5 h-3.5" />
                    <span>{t.gmConsole.triggerSelectedCard}</span>
                  </button>

                  <button
                    type="button"
                    data-testid="gm-trigger-random-card-btn"
                    disabled={Boolean(state.activeModal)}
                    onClick={() => {
                      onTriggerGlobalEvent();
                      onClose();
                    }}
                    className="min-h-[42px] px-4 py-2 rounded-xl bg-slate-800 hover:bg-slate-700 disabled:opacity-50 border border-slate-700 text-slate-100 font-bold text-xs flex items-center gap-1.5 transition-colors"
                  >
                    <Shuffle className="w-3.5 h-3.5 text-teal-300" />
                    <span>{t.gmConsole.drawNextCard}</span>
                  </button>
                </div>
              </div>

              {/* Crisis y Eventos Climáticos */}
              <div className="grid grid-cols-1 md:grid-cols-2 gap-3.5">
                {/* Crisis */}
                <div className="rounded-xl bg-slate-950/80 border border-slate-800 p-4 space-y-3">
                  <div className="flex items-center gap-2 text-xs font-extrabold uppercase tracking-wider text-rose-300">
                    <Flame className="w-4 h-4 shrink-0" />
                    <span>{t.gmConsole.crisisSectionTitle}</span>
                  </div>

                  {activeCrisisLocalized ? (
                    <div className="p-2.5 rounded-xl bg-rose-950/60 border border-rose-500/40 text-xs text-rose-100 space-y-1">
                      <div className="font-bold">{activeCrisisLocalized.title}</div>
                      <div className="text-[11px] text-rose-200/80">
                        {state.activeCrisis?.turnsRemaining} {t.gmConsole.turnsRemaining}
                      </div>
                    </div>
                  ) : (
                    <p className="text-[11px] text-slate-400">{t.gmConsole.noActiveCrisis}</p>
                  )}

                  <select
                    data-testid="gm-crisis-select"
                    value={selectedCrisisId}
                    onChange={e => setSelectedCrisisId(e.target.value)}
                    className="w-full min-h-[40px] px-2.5 py-1.5 rounded-xl bg-slate-900 border border-slate-700 text-xs text-white focus:border-rose-400 focus:outline-none"
                  >
                    {UNEXPECTED_CRISIS_TEMPLATES.map(tpl => (
                      <option key={tpl.id} value={tpl.id}>
                        {tpl.title}
                      </option>
                    ))}
                  </select>

                  <div className="flex flex-wrap gap-2">
                    <button
                      type="button"
                      data-testid="gm-trigger-crisis-btn"
                      onClick={() => onTriggerCrisis(selectedCrisisId)}
                      className="min-h-[38px] px-3 py-1.5 rounded-xl bg-rose-600 hover:bg-rose-500 text-white font-bold text-xs transition-colors"
                    >
                      {t.gmConsole.activateCrisis}
                    </button>
                    {state.activeCrisis && (
                      <button
                        type="button"
                        data-testid="gm-clear-crisis-btn"
                        onClick={onClearCrisis}
                        className="min-h-[38px] px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 border border-slate-700 text-slate-200 font-semibold text-xs transition-colors"
                      >
                        {t.gmConsole.clearEvent}
                      </button>
                    )}
                  </div>
                </div>

                {/* Clima Global */}
                <div className="rounded-xl bg-slate-950/80 border border-slate-800 p-4 space-y-3">
                  <div className="flex items-center gap-2 text-xs font-extrabold uppercase tracking-wider text-sky-300">
                    <CloudRain className="w-4 h-4 shrink-0" />
                    <span>{t.gmConsole.weatherSectionTitle}</span>
                  </div>

                  {activeWeatherLocalized ? (
                    <div className="p-2.5 rounded-xl bg-sky-950/60 border border-sky-500/40 text-xs text-sky-100 space-y-1">
                      <div className="font-bold">{activeWeatherLocalized.title}</div>
                      <div className="text-[11px] text-sky-200/80">
                        {state.activeWeatherEvent?.turnsRemaining} {t.gmConsole.turnsRemaining}
                      </div>
                    </div>
                  ) : (
                    <p className="text-[11px] text-slate-400">{t.gmConsole.noActiveWeather}</p>
                  )}

                  <select
                    data-testid="gm-weather-select"
                    value={selectedWeatherKind}
                    onChange={e =>
                      setSelectedWeatherKind(e.target.value as DynamicWeatherEventKind)
                    }
                    className="w-full min-h-[40px] px-2.5 py-1.5 rounded-xl bg-slate-900 border border-slate-700 text-xs text-white focus:border-sky-400 focus:outline-none"
                  >
                    {DYNAMIC_WEATHER_TEMPLATES.map(tpl => (
                      <option key={tpl.kind} value={tpl.kind}>
                        {tpl.title}
                      </option>
                    ))}
                  </select>

                  <div className="flex flex-wrap gap-2">
                    <button
                      type="button"
                      data-testid="gm-trigger-weather-btn"
                      onClick={() => onTriggerWeather(selectedWeatherKind)}
                      className="min-h-[38px] px-3 py-1.5 rounded-xl bg-sky-600 hover:bg-sky-500 text-white font-bold text-xs transition-colors"
                    >
                      {t.gmConsole.activateWeather}
                    </button>
                    {state.activeWeatherEvent && (
                      <button
                        type="button"
                        data-testid="gm-clear-weather-btn"
                        onClick={onClearWeather}
                        className="min-h-[38px] px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 border border-slate-700 text-slate-200 font-semibold text-xs transition-colors"
                      >
                        {t.gmConsole.clearEvent}
                      </button>
                    )}
                  </div>
                </div>
              </div>
            </div>
          )}

          {activeTab === 'TILES' && (
            <div className="space-y-3">
              {/* Filtros y búsqueda */}
              <div className="flex flex-col sm:flex-row gap-2 sm:items-center justify-between">
                <div className="flex flex-wrap gap-1.5">
                  {(
                    [
                      { id: 'ALL', label: t.gmConsole.filterAll },
                      { id: 'HEALTH', label: t.common.health },
                      { id: 'URBAN', label: t.common.urban },
                      { id: 'KNOWLEDGE', label: t.common.knowledge },
                      { id: 'ENVIRONMENT', label: t.common.environment },
                      { id: 'AGORA_ENTRY', label: t.gmConsole.filterAgora }
                    ] as { id: TileFilter; label: string }[]
                  ).map(tab => (
                    <button
                      key={tab.id}
                      type="button"
                      onClick={() => setTileFilter(tab.id)}
                      className={`px-2.5 py-1.5 rounded-lg border text-[11px] font-bold transition-colors ${
                        tileFilter === tab.id
                          ? 'bg-amber-500 border-amber-300 text-slate-950'
                          : 'bg-slate-950 border-slate-800 text-slate-300 hover:border-slate-600'
                      }`}
                    >
                      {tab.label}
                    </button>
                  ))}
                </div>

                <div className="relative sm:w-52">
                  <Search className="w-3.5 h-3.5 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
                  <input
                    type="text"
                    value={tileSearch}
                    onChange={e => setTileSearch(e.target.value)}
                    placeholder={t.gmConsole.searchTilePlaceholder}
                    className="w-full min-h-[38px] pl-8 pr-3 py-1.5 rounded-xl bg-slate-950 border border-slate-800 text-xs text-white placeholder-slate-500 focus:border-amber-400 focus:outline-none"
                  />
                </div>
              </div>

              {/* Lista de casillas */}
              <div className="space-y-2">
                {controllableTiles.map(tile => {
                  const localizedName = getLocalizedTileName(tile.id, tile.name, language);
                  return (
                    <div
                      key={tile.id}
                      data-testid={`gm-tile-row-${tile.id}`}
                      className="rounded-xl bg-slate-950/85 border border-slate-800 px-3 py-2.5 flex flex-col sm:flex-row sm:items-center justify-between gap-2"
                    >
                      <div className="min-w-0">
                        <div className="text-xs font-bold text-white truncate">
                          <span className="text-slate-400 font-mono mr-1.5">#{tile.id}</span>
                          {localizedName}
                        </div>
                        <div className="text-[10px] text-slate-400">
                          {tile.goodType === 'HEALTH'
                            ? t.common.health
                            : tile.goodType === 'URBAN'
                            ? t.common.urban
                            : tile.goodType === 'KNOWLEDGE'
                            ? t.common.knowledge
                            : tile.goodType === 'ENVIRONMENT'
                            ? t.common.environment
                            : t.gmConsole.filterAgora}
                        </div>
                      </div>

                      <div className="flex items-center gap-1.5 shrink-0">
                        {(
                          [
                            {
                              value: 'PRIVATE' as GoodState,
                              label: t.common.private,
                              activeCls: 'bg-rose-600 border-rose-400 text-white'
                            },
                            {
                              value: 'PUBLIC' as GoodState,
                              label: t.common.public,
                              activeCls: 'bg-sky-600 border-sky-400 text-white'
                            },
                            {
                              value: 'COMMON' as GoodState,
                              label: t.common.common,
                              activeCls: 'bg-emerald-600 border-emerald-400 text-white'
                            }
                          ] as const
                        ).map(opt => {
                          const isCurrent = tile.state === opt.value;
                          return (
                            <button
                              key={opt.value}
                              type="button"
                              data-testid={`gm-tile-${tile.id}-${opt.value.toLowerCase()}-btn`}
                              onClick={() => onSetTileState(tile.id, opt.value)}
                              aria-pressed={isCurrent}
                              className={`min-h-[34px] px-2.5 py-1 rounded-lg border text-[11px] font-bold transition-colors ${
                                isCurrent
                                  ? opt.activeCls
                                  : 'bg-slate-900 border-slate-700 text-slate-300 hover:border-slate-500'
                              }`}
                            >
                              {opt.label}
                            </button>
                          );
                        })}
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          {activeTab === 'TIMER' && (
            <div className="space-y-4">
              {/* Estado actual del temporizador */}
              <div className="rounded-xl bg-slate-950/85 border border-slate-800 p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                <div className="space-y-1">
                  <div className="text-xs font-extrabold uppercase tracking-wider text-amber-300 flex items-center gap-1.5">
                    <Clock className="w-4 h-4 shrink-0" />
                    <span>{t.gmConsole.timerStatusTitle}</span>
                  </div>
                  <div className="text-xs text-slate-300">
                    {state.turnTimerEnabled
                      ? state.turnTimerPaused || state.isAssemblyPaused
                        ? `${t.gmConsole.timerPausedStatus} (${timerDuration}s)`
                        : `${t.gmConsole.timerRunningStatus} (${timerDuration}s)`
                      : t.gmConsole.timerDisabledStatus}
                    {activePlayer ? ` · ${activePlayer.name}` : ''}
                  </div>
                </div>

                <button
                  type="button"
                  data-testid="gm-timer-toggle-enabled-btn"
                  onClick={() => onManageTurnTimer({ type: 'TOGGLE_ENABLED' })}
                  className={`min-h-[40px] px-4 py-2 rounded-xl font-bold text-xs flex items-center gap-1.5 transition-colors shrink-0 ${
                    state.turnTimerEnabled
                      ? 'bg-emerald-500/20 border border-emerald-500/60 text-emerald-200 hover:bg-emerald-500/30'
                      : 'bg-slate-800 border border-slate-700 text-slate-200 hover:bg-slate-700'
                  }`}
                >
                  <CheckCircle2 className="w-3.5 h-3.5" />
                  <span>
                    {state.turnTimerEnabled
                      ? t.gmConsole.disableTimerBtn
                      : t.gmConsole.enableTimerBtn}
                  </span>
                </button>
              </div>

              {/* Acciones inmediatas sobre el turno actual */}
              <div className="rounded-xl bg-slate-950/85 border border-slate-800 p-4 space-y-3">
                <div className="text-xs font-bold uppercase tracking-wider text-slate-300">
                  {t.gmConsole.timerLiveControlsTitle}
                </div>

                <div className="flex flex-wrap gap-2">
                  <button
                    type="button"
                    data-testid="gm-timer-toggle-pause-btn"
                    disabled={!state.turnTimerEnabled}
                    onClick={() => onManageTurnTimer({ type: 'TOGGLE_PAUSE' })}
                    className="min-h-[40px] px-3.5 py-2 rounded-xl bg-amber-500 hover:bg-amber-400 disabled:opacity-45 text-slate-950 font-bold text-xs flex items-center gap-1.5 transition-colors"
                  >
                    {state.turnTimerPaused ? (
                      <>
                        <Play className="w-3.5 h-3.5" />
                        <span>{t.gmConsole.resumeTimerBtn}</span>
                      </>
                    ) : (
                      <>
                        <Pause className="w-3.5 h-3.5" />
                        <span>{t.gmConsole.pauseTimerBtn}</span>
                      </>
                    )}
                  </button>

                  <button
                    type="button"
                    data-testid="gm-timer-reset-btn"
                    disabled={!state.turnTimerEnabled}
                    onClick={() => onManageTurnTimer({ type: 'RESET' })}
                    className="min-h-[40px] px-3.5 py-2 rounded-xl bg-slate-800 hover:bg-slate-700 disabled:opacity-45 border border-slate-700 text-white font-bold text-xs flex items-center gap-1.5 transition-colors"
                  >
                    <RotateCcw className="w-3.5 h-3.5 text-teal-300" />
                    <span>{t.gmConsole.resetTimerBtn}</span>
                  </button>

                  <button
                    type="button"
                    data-testid="gm-timer-add15-btn"
                    onClick={() => onManageTurnTimer({ type: 'ADD_SECONDS', seconds: 15 })}
                    className="min-h-[40px] px-3.5 py-2 rounded-xl bg-slate-800 hover:bg-slate-700 border border-slate-700 text-teal-200 font-bold text-xs flex items-center gap-1 transition-colors"
                  >
                    <Plus className="w-3.5 h-3.5" />
                    <span>15s</span>
                  </button>

                  <button
                    type="button"
                    data-testid="gm-timer-add30-btn"
                    onClick={() => onManageTurnTimer({ type: 'ADD_SECONDS', seconds: 30 })}
                    className="min-h-[40px] px-3.5 py-2 rounded-xl bg-slate-800 hover:bg-slate-700 border border-slate-700 text-teal-200 font-bold text-xs flex items-center gap-1 transition-colors"
                  >
                    <Plus className="w-3.5 h-3.5" />
                    <span>30s</span>
                  </button>

                  <button
                    type="button"
                    data-testid="gm-timer-force-timeout-btn"
                    disabled={!isTurnPlayable || Boolean(state.isAssemblyPaused)}
                    onClick={() => {
                      onManageTurnTimer({ type: 'FORCE_TIMEOUT' });
                      onClose();
                    }}
                    className="min-h-[40px] px-3.5 py-2 rounded-xl bg-rose-900/80 hover:bg-rose-800 disabled:opacity-45 border border-rose-500/50 text-rose-100 font-bold text-xs flex items-center gap-1.5 transition-colors"
                  >
                    <SkipForward className="w-3.5 h-3.5" />
                    <span>{t.gmConsole.forceSkipTurnBtn}</span>
                  </button>
                </div>
              </div>

              {/* Duración base del turno */}
              <div className="rounded-xl bg-slate-950/85 border border-slate-800 p-4 space-y-3">
                <div className="text-xs font-bold uppercase tracking-wider text-slate-300">
                  {t.gmConsole.timerDurationTitle}
                </div>
                <div className="flex flex-wrap gap-2">
                  {[30, 45, 60, 90, 120].map(sec => {
                    const isSelected = state.turnTimerEnabled && timerDuration === sec;
                    return (
                      <button
                        key={sec}
                        type="button"
                        data-testid={`gm-timer-duration-${sec}-btn`}
                        onClick={() => onManageTurnTimer({ type: 'SET_DURATION', seconds: sec })}
                        aria-pressed={isSelected}
                        className={`min-h-[40px] px-4 py-2 rounded-xl border text-xs font-extrabold tabular-nums transition-colors ${
                          isSelected
                            ? 'bg-amber-500 border-amber-300 text-slate-950'
                            : 'bg-slate-900 border-slate-700 text-slate-200 hover:border-amber-500/50'
                        }`}
                      >
                        {sec}s
                      </button>
                    );
                  })}
                </div>
              </div>
            </div>
          )}
        </div>
      </div>
    </ModalFrame>
  );
};
