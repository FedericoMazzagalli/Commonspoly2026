/**
 * CooperativeChatHistoryPanel.tsx
 * Panel desplegable de historial de chat cooperativo integrado en el HUD de Commonspoly.
 * Permite revisar todas las comunicaciones cooperativas previas de la partida con
 * búsqueda textual, filtros por emisor/votación, orden cronológico y respuesta rápida.
 */

import React, { useEffect, useMemo, useRef, useState } from 'react';
import { AnimatePresence, motion } from 'motion/react';
import {
  MessageSquare,
  ChevronDown,
  ChevronUp,
  Search,
  X,
  Bot,
  User,
  Vote,
  ArrowUpDown,
  Send,
  Clock
} from 'lucide-react';
import { Character, CooperativeChatMessage } from '../../types/game';
import { playSound } from '../../utils/audio';
import { useI18n } from '../../i18n';
import { HUD_EASE, isReducedMotionActive } from '../ui/MotionPrimitives';

export type ChatHistoryFilter = 'ALL' | 'HUMAN' | 'BOT' | 'VOTING';

export interface CooperativeChatHistoryPanelProps {
  messages: CooperativeChatMessage[];
  players: Character[];
  currentRound: number;
  isExpanded?: boolean;
  onToggleExpand?: (nextExpanded: boolean) => void;
  onSendMessage?: (text: string, votingContext?: string) => void;
  variant?: 'dropdown' | 'sheet' | 'embedded';
  className?: string;
}

export const CooperativeChatHistoryPanel: React.FC<CooperativeChatHistoryPanelProps> = ({
  messages,
  players,
  currentRound,
  isExpanded: controlledExpanded,
  onToggleExpand,
  onSendMessage,
  variant = 'dropdown',
  className = ''
}) => {
  const { t } = useI18n();
  const labels = t.chatHistoryPanel;
  const reducedMotion = isReducedMotionActive();
  const isSheet = variant === 'sheet' || variant === 'embedded';
  const isEmbedded = variant === 'embedded';

  const [internalExpanded, setInternalExpanded] = useState(false);
  const isExpanded = isSheet ? true : (controlledExpanded ?? internalExpanded);

  const [filter, setFilter] = useState<ChatHistoryFilter>('ALL');
  const [searchQuery, setSearchQuery] = useState('');
  const [newestFirst, setNewestFirst] = useState(true);
  const [unreadCount, setUnreadCount] = useState(0);
  const [replyText, setReplyText] = useState('');

  const prevCountRef = useRef(messages.length);
  const listRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (messages.length > prevCountRef.current && !isExpanded) {
      setUnreadCount(prev => prev + (messages.length - prevCountRef.current));
    }
    if (isExpanded && unreadCount > 0) {
      setUnreadCount(0);
    }
    prevCountRef.current = messages.length;
  }, [messages.length, isExpanded, unreadCount]);

  const botNameSet = useMemo(
    () => new Set(players.filter(p => p.controller === 'BOT').map(p => p.name)),
    [players]
  );

  const isVotingMessage = useMemo(
    () => (votingContext?: string) =>
      Boolean(votingContext && votingContext !== t.chatHud.ctxCoord && votingContext !== 'Coordinación'),
    [t.chatHud.ctxCoord]
  );

  const counts = useMemo(() => {
    let humans = 0;
    let bots = 0;
    let voting = 0;
    for (const msg of messages) {
      const isBot = msg.controller === 'BOT' || botNameSet.has(msg.senderName);
      if (isBot) bots++;
      else humans++;
      if (isVotingMessage(msg.votingContext)) {
        voting++;
      }
    }
    return { humans, bots, voting };
  }, [messages, botNameSet, isVotingMessage]);

  const filteredMessages = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    const list = messages.filter(msg => {
      const isBot = msg.controller === 'BOT' || botNameSet.has(msg.senderName);
      if (filter === 'HUMAN' && isBot) return false;
      if (filter === 'BOT' && !isBot) return false;
      if (filter === 'VOTING' && !isVotingMessage(msg.votingContext)) {
        return false;
      }
      if (q) {
        const matchSender = msg.senderName.toLowerCase().includes(q);
        const matchText = msg.text.toLowerCase().includes(q);
        const matchContext = (msg.votingContext || '').toLowerCase().includes(q);
        return matchSender || matchText || matchContext;
      }
      return true;
    });

    return newestFirst ? [...list].reverse() : list;
  }, [messages, botNameSet, filter, searchQuery, newestFirst, isVotingMessage]);

  const handleToggle = () => {
    const next = !isExpanded;
    playSound.uiToggle(next);
    if (next) {
      setUnreadCount(0);
    }
    if (onToggleExpand) {
      onToggleExpand(next);
    } else {
      setInternalExpanded(next);
    }
  };

  const handleSendReply = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = replyText.trim();
    if (!trimmed || !onSendMessage) return;
    onSendMessage(trimmed, t.chatHud.ctxCoord);
    setReplyText('');
  };

  const latestMessage = messages.length > 0 ? messages[messages.length - 1] : null;

  const panelBody = (
    <div className="flex flex-col">
      {/* Toolbar: Buscador, Filtros y Orden */}
      <div className="px-2.5 py-2 bg-slate-950/65 border-b border-slate-800/80 space-y-2">
        <div className="flex items-center gap-1.5">
          <div className="relative flex-1 min-w-0">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute start-2.5 top-1/2 -translate-y-1/2 pointer-events-none" />
            <input
              type="text"
              value={searchQuery}
              onChange={e => setSearchQuery(e.target.value)}
              placeholder={labels.searchPlaceholder}
              className={`w-full bg-slate-900 border border-slate-700/80 focus:border-teal-500 rounded-lg ps-8 pe-7 text-xs text-white placeholder:text-slate-400 outline-none ${
                isSheet ? 'min-h-[44px] sm:min-h-[36px] py-1.5' : 'py-1'
              }`}
            />
            {searchQuery && (
              <button
                type="button"
                onClick={() => setSearchQuery('')}
                className="absolute end-1.5 top-1/2 -translate-y-1/2 min-w-[32px] min-h-[32px] flex items-center justify-center text-slate-400 hover:text-white"
                aria-label={labels.clearSearchAria}
              >
                <X className="w-3 h-3" />
              </button>
            )}
          </div>

          <button
            type="button"
            onClick={() => {
              playSound.uiClick();
              setNewestFirst(prev => !prev);
            }}
            className={`shrink-0 rounded-lg border border-slate-700/80 bg-slate-900 hover:bg-slate-800 text-slate-300 hover:text-white text-[11px] font-semibold flex items-center gap-1 transition-colors ${
              isSheet ? 'min-h-[44px] sm:min-h-[36px] px-2.5' : 'px-2 py-1'
            }`}
            title={newestFirst ? labels.newestFirst : labels.oldestFirst}
          >
            <ArrowUpDown className="w-3 h-3 text-teal-400 shrink-0" />
            <span className="hidden sm:inline">
              {newestFirst ? labels.newestFirst : labels.oldestFirst}
            </span>
          </button>
        </div>

        {/* Filtros por rol o votación */}
        <div className="flex items-center gap-1 overflow-x-auto no-scrollbar text-[11px]">
          {(
            [
              { id: 'ALL', label: `${labels.all} (${messages.length})`, icon: null },
              {
                id: 'HUMAN',
                label: `${labels.humans} (${counts.humans})`,
                icon: <User className="w-3 h-3 text-emerald-400 shrink-0" />
              },
              {
                id: 'BOT',
                label: `${labels.bots} (${counts.bots})`,
                icon: <Bot className="w-3 h-3 text-indigo-400 shrink-0" />
              },
              {
                id: 'VOTING',
                label: `${labels.voting} (${counts.voting})`,
                icon: <Vote className="w-3 h-3 text-pink-400 shrink-0" />
              }
            ] as const
          ).map(tab => (
            <button
              key={tab.id}
              type="button"
              onClick={() => {
                playSound.uiClick();
                setFilter(tab.id);
              }}
              className={`rounded-lg font-semibold flex items-center gap-1 whitespace-nowrap shrink-0 transition-colors ${
                isSheet ? 'min-h-[44px] sm:min-h-[34px] px-2.5' : 'px-2 py-1'
              } ${
                filter === tab.id
                  ? 'bg-teal-600 text-white shadow-sm'
                  : 'bg-slate-900/70 text-slate-300 hover:text-white hover:bg-slate-800 border border-slate-800'
              }`}
            >
              {tab.icon}
              <span>{tab.label}</span>
            </button>
          ))}
        </div>
      </div>

      {/* Lista scrollable de comunicaciones previas */}
      <div
        ref={listRef}
        className={`p-2.5 space-y-1.5 overflow-y-auto overscroll-contain-y bg-slate-950/45 ${
          isEmbedded ? 'max-h-52 min-h-[120px]' : isSheet ? 'max-h-[42dvh] min-h-[160px]' : 'max-h-56'
        }`}
      >
        {filteredMessages.length > 0 ? (
          filteredMessages.map(msg => {
            const isBot = msg.controller === 'BOT' || botNameSet.has(msg.senderName);
            return (
              <div
                key={msg.id}
                className="px-2.5 py-2 rounded-xl bg-slate-900/85 border border-slate-800/80 hover:border-teal-800/70 transition-colors text-xs leading-snug"
              >
                <div className="flex items-center justify-between gap-2 text-[10px] mb-0.5">
                  <span className="flex items-center gap-1.5 font-bold min-w-0 truncate">
                    <span
                      className="w-2 h-2 rounded-full shrink-0"
                      style={{ backgroundColor: msg.senderColor }}
                    />
                    <span className="truncate" style={{ color: msg.senderColor }}>
                      {msg.senderName}
                    </span>
                    {isBot && <Bot className="w-3 h-3 text-indigo-400 shrink-0" />}
                    {msg.votingContext && (
                      <span className="px-1.5 py-0.2 rounded bg-pink-950/75 border border-pink-700/50 text-pink-200 text-[9px] font-semibold truncate">
                        {msg.votingContext}
                      </span>
                    )}
                  </span>
                  <span className="text-[10px] text-slate-400 font-mono tabular-nums shrink-0 flex items-center gap-1">
                    <span>
                      {labels.roundShort}
                      {msg.round}
                    </span>
                    <span aria-hidden="true">·</span>
                    <span>{msg.timestamp}</span>
                  </span>
                </div>
                <p className="text-slate-200 text-[11px] ps-3.5 break-words text-start">{msg.text}</p>
              </div>
            );
          })
        ) : (
          <div className="py-6 px-3 text-center text-xs text-slate-400 italic flex flex-col items-center gap-1.5">
            <Clock className="w-4 h-4 text-slate-500" />
            <span>{messages.length === 0 ? labels.emptyAll : labels.emptyFiltered}</span>
          </div>
        )}
      </div>

      {/* Pie informativo + respuesta rápida */}
      <div className="px-2.5 py-2 bg-slate-950/75 border-t border-slate-800/80 flex flex-col gap-2">
        {onSendMessage && (
          <form onSubmit={handleSendReply} className="flex items-center gap-1.5">
            <input
              type="text"
              value={replyText}
              onChange={e => setReplyText(e.target.value)}
              maxLength={90}
              placeholder={labels.replyPlaceholder}
              className={`flex-1 min-w-0 px-2.5 rounded-lg bg-slate-900 border border-slate-700/80 focus:border-teal-500 outline-none text-xs text-white placeholder:text-slate-400 ${
                isSheet ? 'min-h-[44px] sm:min-h-[36px]' : 'min-h-[32px]'
              }`}
            />
            <button
              type="submit"
              disabled={!replyText.trim()}
              className={`flex items-center justify-center rounded-lg bg-teal-600 hover:bg-teal-500 disabled:opacity-40 disabled:cursor-not-allowed text-white transition-colors shrink-0 ${
                isSheet ? 'min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px]' : 'min-w-[34px] min-h-[32px]'
              }`}
              title={labels.sendAria}
              aria-label={labels.sendAria}
            >
              <Send className="w-3.5 h-3.5" />
            </button>
          </form>
        )}

        <div className="flex items-center justify-between text-[10px] text-slate-400 tabular-nums">
          <span>
            {labels.showingCount
              .replace('{shown}', String(filteredMessages.length))
              .replace('{total}', String(messages.length))}
          </span>
          <span className="text-emerald-300/90 font-semibold">
            {t.hud.recentChatPersisted} · {labels.roundShort}
            {currentRound}
          </span>
        </div>
      </div>
    </div>
  );

  if (isEmbedded) {
    return <div className={`text-slate-100 ${className}`}>{panelBody}</div>;
  }

  if (variant === 'sheet') {
    return (
      <div
        className={`rounded-2xl border border-teal-800/60 bg-slate-900/90 overflow-hidden text-slate-100 ${className}`}
      >
        {panelBody}
      </div>
    );
  }

  return (
    <section
      data-tour-target="chat-history-dropdown"
      aria-label={labels.title}
      className={`hud-surface pointer-events-auto w-full max-w-md rounded-2xl border border-teal-800/70 bg-slate-900/92 shadow-xl text-slate-100 overflow-hidden transition-colors ${className}`}
    >
      {/* Cabecera desplegable */}
      <button
        type="button"
        onClick={handleToggle}
        aria-expanded={isExpanded}
        aria-label={isExpanded ? labels.collapseAria : labels.expandAria}
        className="w-full min-h-[44px] sm:min-h-[36px] flex items-center justify-between gap-2 px-3 py-1.5 bg-slate-950/80 border-b border-slate-800/80 text-[11px] font-bold hover:bg-slate-900/90 transition-colors cursor-pointer"
      >
        <span className="flex items-center gap-1.5 min-w-0">
          <MessageSquare className="w-3.5 h-3.5 text-teal-400 shrink-0" />
          <span className="truncate text-teal-200">{labels.title}</span>
          <span className="px-1.5 py-0.5 rounded bg-teal-950/90 border border-teal-700/60 text-teal-300 text-[9px] tabular-nums shrink-0">
            {messages.length}
          </span>
        </span>

        <span className="flex items-center gap-1.5 shrink-0">
          {!isExpanded && unreadCount > 0 && (
            <span className="px-1.5 py-0.5 rounded-full bg-teal-400 text-slate-950 text-[9px] font-black tabular-nums">
              +{unreadCount}
            </span>
          )}
          <span className="hidden sm:inline px-1.5 py-0.5 rounded bg-slate-900 border border-slate-700/80 text-[9px] font-semibold text-emerald-300">
            {t.hud.recentChatPersisted}
          </span>
          <span className="text-slate-400">
            {isExpanded ? <ChevronUp className="w-3.5 h-3.5" /> : <ChevronDown className="w-3.5 h-3.5" />}
          </span>
        </span>
      </button>

      {/* Vista previa de la última comunicación cuando está contraído */}
      {!isExpanded && latestMessage && (
        <div
          onClick={handleToggle}
          className="px-3 py-1.5 bg-slate-950/50 text-[10px] text-slate-300 flex items-center gap-1.5 truncate cursor-pointer hover:bg-slate-950/75 transition-colors"
        >
          <span
            className="w-1.5 h-1.5 rounded-full shrink-0"
            style={{ backgroundColor: latestMessage.senderColor }}
          />
          <span className="font-bold shrink-0" style={{ color: latestMessage.senderColor }}>
            {latestMessage.senderName}:
          </span>
          <span className="truncate text-slate-300">{latestMessage.text}</span>
          <span className="ms-auto text-[9px] text-slate-500 font-mono tabular-nums shrink-0">
            {labels.roundShort}
            {latestMessage.round}
          </span>
        </div>
      )}

      {/* Panel desplegable animado */}
      <AnimatePresence initial={false}>
        {isExpanded && (
          <motion.div
            key="chat-history-body"
            initial={reducedMotion ? false : { opacity: 0, y: -6 }}
            animate={{ opacity: 1, y: 0 }}
            exit={reducedMotion ? undefined : { opacity: 0, y: -6 }}
            transition={{ duration: reducedMotion ? 0 : 0.18, ease: HUD_EASE }}
          >
            {panelBody}
          </motion.div>
        )}
      </AnimatePresence>
    </section>
  );
};
