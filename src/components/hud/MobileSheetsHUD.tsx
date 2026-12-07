/**
 * MobileSheetsHUD.tsx
 * Hojas deslizables inferiores (CHAT, LOG, PLAYERS, RESOURCES) y acceso rápido
 * al chat cooperativo sobre modales de votación en móvil y tablet vertical.
 */

import React from 'react';
import { MessageSquare, ScrollText, Trees, Users } from 'lucide-react';
import type {
  Character,
  CooperativeChatMessage,
  GameEngineState,
  TimeOfDayMode,
  WeatherMode
} from '../../types/game';
import type { AccessibilitySettings } from '../../utils/accessibility';
import type { TranslationDict } from '../../i18n/types';
import { BottomSheet } from '../ui/MotionPrimitives';
import { playSound } from '../../utils/audio';
import { CooperativeChatComponent } from './CooperativeChatComponent';
import { GameLogComponent } from './GameLogComponent';
import { BitacoraHUD } from './BitacoraHUD';
import { GameChatLog } from './GameChatLog';
import { PlayerTurnIndicator } from './PlayerTurnIndicator';
import { GlobalResourceTracker } from './GlobalResourceTracker';
import { WeatherControllerHUD } from './WeatherControllerHUD';
import { EventFeedHUD } from './EventFeedHUD';

export type MobileSheetId = 'CHAT' | 'LOG' | 'PLAYERS' | 'RESOURCES' | null;

interface MobileSheetsHUDProps {
  state: GameEngineState;
  t: TranslationDict;
  activeMobileSheet: MobileSheetId;
  onCloseMobileSheet: () => void;
  onOpenMobileSheet: (sheet: Exclude<MobileSheetId, null>) => void;
  mobileLogTab: 'COOP' | 'BITACORA' | 'FEED';
  onChangeMobileLogTab: (tab: 'COOP' | 'BITACORA' | 'FEED') => void;
  mobileChatUnread: number;
  isVotingModalActive: boolean;
  activePlayer: Character | undefined;
  totalLegitimacy: number;
  requiredLegitimacyForAgora: number;
  recentChatMessages: CooperativeChatMessage[];
  commonTilesCount: number;
  resourceTilesCount: number;
  commonPercent: number;
  activeWeatherLabel: string;
  isEvolutionOpen: boolean;
  onToggleEvolution: () => void;
  isCollectiveImpactOpen: boolean;
  onToggleCollectiveImpact: () => void;
  isMeteorologicalInsightOpen: boolean;
  onToggleMeteorologicalInsight: () => void;
  onOpenWeatherSettings?: () => void;
  onSetWeatherMode: (mode: WeatherMode) => void;
  onSetWeatherIntensity?: (intensity: number) => void;
  onSetTimeOfDayMode?: (mode: TimeOfDayMode) => void;
  onSendCooperativeChat: (text: string, votingContext?: string) => void;
  onToggleHistory: () => void;
  onSelectTileFromDebug?: (tileId: number) => void;
  accessibilitySettings: AccessibilitySettings;
}

export const MobileSheetsHUD: React.FC<MobileSheetsHUDProps> = ({
  state,
  t,
  activeMobileSheet,
  onCloseMobileSheet,
  onOpenMobileSheet,
  mobileLogTab,
  onChangeMobileLogTab,
  mobileChatUnread,
  isVotingModalActive,
  activePlayer,
  totalLegitimacy,
  requiredLegitimacyForAgora,
  recentChatMessages,
  commonTilesCount,
  resourceTilesCount,
  commonPercent,
  activeWeatherLabel,
  isEvolutionOpen,
  onToggleEvolution,
  isCollectiveImpactOpen,
  onToggleCollectiveImpact,
  isMeteorologicalInsightOpen,
  onToggleMeteorologicalInsight,
  onOpenWeatherSettings,
  onSetWeatherMode,
  onSetWeatherIntensity,
  onSetTimeOfDayMode,
  onSendCooperativeChat,
  onToggleHistory,
  onSelectTileFromDebug,
  accessibilitySettings
}) => {
  return (
    <>
      {isVotingModalActive && activeMobileSheet !== 'CHAT' && (
        <button
          type="button"
          onClick={() => onOpenMobileSheet('CHAT')}
          className="pointer-events-auto fixed bottom-4 end-4 z-[65] min-h-[44px] px-4 py-2 rounded-full bg-pink-600 hover:bg-pink-500 text-white border border-pink-300/60 shadow-2xl text-xs font-extrabold flex items-center gap-2 pb-safe"
          aria-label={t.hud.openCoopChatVoteAria}
        >
          <MessageSquare className="w-4 h-4 shrink-0" />
          <span>{t.historySidebar.badgeChat}</span>
          {mobileChatUnread > 0 && (
            <span className="px-1.5 py-0.5 rounded-full bg-slate-950 text-pink-200 text-[10px] tabular-nums">
              {mobileChatUnread}
            </span>
          )}
        </button>
      )}

      <BottomSheet
        isOpen={activeMobileSheet === 'CHAT'}
        onClose={onCloseMobileSheet}
        title={t.chatHud.title}
        subtitle={
          isVotingModalActive
            ? `${t.chatHud.votingBadge} · ${t.chatHud.consensusPrefix}`
            : `${t.common.round} ${state.round}/20 · ${state.chatMessages.length} ${t.chatHistoryPanel.messagesUnit}`
        }
        icon={<MessageSquare className="w-4 h-4 text-teal-400" />}
        zIndexClass="z-[75]"
        accentBorderClass={isVotingModalActive ? 'border-pink-500/80' : 'border-teal-700/80'}
      >
        <CooperativeChatComponent
          state={state}
          onSendMessage={onSendCooperativeChat}
          variant="sheet"
        />
      </BottomSheet>

      <BottomSheet
        isOpen={activeMobileSheet === 'LOG'}
        onClose={onCloseMobileSheet}
        title={t.hud.actionsAndLogTitle}
        subtitle={`${t.common.round} ${state.round}/20 · ${
          state.logs.length + state.chatMessages.length
        } ${t.hud.eventsCountSuffix}`}
        icon={<ScrollText className="w-4 h-4 text-teal-400" />}
        zIndexClass="z-[70]"
      >
        <div className="space-y-3">
          <div className="grid grid-cols-3 p-1 rounded-xl bg-slate-950 border border-slate-800 text-xs">
            {(
              [
                { id: 'COOP', label: t.hud.liveActionsTab },
                { id: 'BITACORA', label: t.bitacora.chipTitle },
                { id: 'FEED', label: t.hud.liveFeedAllTab }
              ] as const
            ).map(tab => (
              <button
                key={tab.id}
                type="button"
                onClick={() => {
                  playSound.uiClick();
                  onChangeMobileLogTab(tab.id);
                }}
                className={`min-h-[40px] rounded-lg font-bold transition-colors truncate px-1 ${
                  mobileLogTab === tab.id
                    ? 'bg-teal-600 text-white'
                    : 'text-slate-400 hover:text-slate-200'
                }`}
              >
                {tab.label}
              </button>
            ))}
          </div>

          {mobileLogTab === 'COOP' && <GameLogComponent state={state} variant="sheet" />}
          {mobileLogTab === 'BITACORA' && (
            <BitacoraHUD logs={state.logs} tiles={state.tiles} round={state.round} variant="embedded" />
          )}
          {mobileLogTab === 'FEED' && <GameChatLog state={state} variant="sheet" />}
        </div>
      </BottomSheet>

      <BottomSheet
        isOpen={activeMobileSheet === 'PLAYERS'}
        onClose={onCloseMobileSheet}
        title={t.hud.playersAndTurnTitle}
        subtitle={`${t.hud.playerTurn}: ${activePlayer?.name ?? ''} · ${t.common.legitimacy} ${totalLegitimacy}/${requiredLegitimacyForAgora}`}
        icon={<Users className="w-4 h-4 text-teal-400" />}
        zIndexClass="z-[70]"
      >
        <div className="space-y-3">
          <PlayerTurnIndicator
            players={state.players}
            activePlayerIndex={state.activePlayerIndex}
            phase={state.phase}
            currentDiceRoll={state.currentDiceRoll}
          />

          {recentChatMessages.length > 0 && (
            <div className="p-3 rounded-xl bg-slate-950/75 border border-slate-800 space-y-2">
              <div className="text-[11px] font-bold text-teal-300 uppercase tracking-wider">
                {t.hud.recentChatTitle}
              </div>
              <div className="space-y-1.5">
                {recentChatMessages.map(msg => (
                  <div key={msg.id} className="text-[11px] text-slate-200 flex items-baseline gap-1.5">
                    <span className="font-bold shrink-0" style={{ color: msg.senderColor }}>
                      {msg.senderName}:
                    </span>
                    <span className="text-slate-300 break-words">{msg.text}</span>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      </BottomSheet>

      <BottomSheet
        isOpen={activeMobileSheet === 'RESOURCES'}
        onClose={onCloseMobileSheet}
        title={t.hud.globalCommons}
        subtitle={`${commonTilesCount}/${resourceTilesCount} ${t.hud.commonPlural} (${commonPercent}%) · ${activeWeatherLabel}`}
        icon={<Trees className="w-4 h-4 text-emerald-400" />}
        zIndexClass="z-[70]"
      >
        <div className="space-y-3">
          <GlobalResourceTracker
            state={state}
            isEvolutionOpen={isEvolutionOpen}
            onToggleEvolution={() => {
              onCloseMobileSheet();
              onToggleEvolution();
            }}
            isCollectiveImpactOpen={isCollectiveImpactOpen}
            onToggleCollectiveImpact={() => {
              onCloseMobileSheet();
              onToggleCollectiveImpact();
            }}
            accessibilitySettings={accessibilitySettings}
          />
          <WeatherControllerHUD
            state={state}
            onSetWeatherMode={onSetWeatherMode}
            onSetWeatherIntensity={onSetWeatherIntensity}
            onSetTimeOfDayMode={onSetTimeOfDayMode}
            isMeteorologicalInsightOpen={isMeteorologicalInsightOpen}
            onToggleMeteorologicalInsight={() => {
              onCloseMobileSheet();
              onToggleMeteorologicalInsight();
            }}
            onOpenAdvancedWeatherSettings={() => {
              onCloseMobileSheet();
              onOpenWeatherSettings?.();
            }}
          />
          <EventFeedHUD
            state={state}
            onOpenHistory={() => {
              onCloseMobileSheet();
              onToggleHistory();
            }}
            onSelectTile={tileId => {
              onCloseMobileSheet();
              onSelectTileFromDebug?.(tileId);
            }}
          />
        </div>
      </BottomSheet>
    </>
  );
};
