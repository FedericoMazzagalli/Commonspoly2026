/**
 * BitacoraHUD.tsx
 * Componente de 'Bitácora de Juego' superpuesto sutilmente en el HUD de Commonspoly.
 * Registra y resalta los eventos cooperativos clave (rescates, comunalizaciones,
 * insurrecciones del Ágora, apoyo mutuo) para enriquecer la narrativa colaborativa.
 */

import React, { useState } from 'react';
import { AnimatePresence } from 'motion/react';
import {
  HeartHandshake,
  Sparkles,
  ShieldCheck,
  ChevronRight,
  X,
  Flame,
  ScrollText,
  Layers,
  Trees
} from 'lucide-react';
import { GameLogEntry, CooperativeActionType, Tile } from '../../types/game';
import { playSound } from '../../utils/audio';
import { useI18n } from '../../i18n';
import {
  getLocalizedActorName,
  getLocalizedLogMessage,
  getLocalizedTileName
} from '../../i18n/content';
import { HudPanelMotion } from '../ui/MotionPrimitives';

interface BitacoraHUDProps {
  logs: GameLogEntry[];
  round: number;
  tiles?: Tile[];
  variant?: 'floating' | 'embedded';
}

export const BitacoraHUD: React.FC<BitacoraHUDProps> = ({
  logs,
  tiles = [],
  variant = 'floating'
}) => {
  const { t, language } = useI18n();
  const bt = t.bitacora;
  const goodLabels = {
    HEALTH: t.common.health,
    URBAN: t.common.urban,
    KNOWLEDGE: t.common.knowledge,
    ENVIRONMENT: t.common.environment
  };
  const [isOpen, setIsOpen] = useState(false);
  const [filter, setFilter] = useState<'COOP' | 'ALL' | 'HAZARD'>('COOP');

  // Contadores de logros colaborativos
  const cooperativeLogs = logs.filter(l => l.category === 'COOPERATIVE' || l.cooperativeAction);
  const rescuesCount = logs.filter(l => l.cooperativeAction === 'RESCUE').length;
  const commonsUnlockedCount = logs.filter(l => l.cooperativeAction === 'COMMON_UNLOCK').length;
  const agoraInsurrectionsCount = logs.filter(l => l.cooperativeAction === 'AGORA_INSURRECTION').length;

  const filteredLogs = logs.filter(log => {
    if (filter === 'COOP') return log.category === 'COOPERATIVE' || log.cooperativeAction;
    if (filter === 'HAZARD') return log.type === 'HAZARD';
    return true;
  });

  const getActionBadge = (action?: CooperativeActionType) => {
    switch (action) {
      case 'RESCUE':
        return {
          label: bt.badgeRescue,
          icon: <HeartHandshake className="w-3 h-3 text-rose-300" />,
          color: 'text-rose-300 bg-rose-950/60 border-rose-800/60'
        };
      case 'COMMON_UNLOCK':
        return {
          label: bt.badgeCommon,
          icon: <Trees className="w-3 h-3 text-emerald-300" />,
          color: 'text-emerald-300 bg-emerald-950/60 border-emerald-800/60'
        };
      case 'PUBLIC_UNLOCK':
        return {
          label: bt.badgePublic,
          icon: <Layers className="w-3 h-3 text-sky-300" />,
          color: 'text-sky-300 bg-sky-950/60 border-sky-800/60'
        };
      case 'AGORA_INSURRECTION':
        return {
          label: bt.badgeAgora,
          icon: <Flame className="w-3 h-3 text-pink-300" />,
          color: 'text-pink-300 bg-pink-950/60 border-pink-800/60'
        };
      case 'CROWDFUND':
        return {
          label: bt.badgeCrowdfund,
          icon: <Sparkles className="w-3 h-3 text-amber-300" />,
          color: 'text-amber-300 bg-amber-950/60 border-amber-800/60'
        };
      case 'SOLIDARITY':
        return {
          label: bt.badgeSolidarity,
          icon: <ShieldCheck className="w-3 h-3 text-teal-300" />,
          color: 'text-teal-300 bg-teal-950/60 border-teal-800/60'
        };
      default:
        return {
          label: bt.badgeDefault,
          icon: <Sparkles className="w-3 h-3 text-teal-300" />,
          color: 'text-teal-300 bg-teal-950/60 border-teal-800/60'
        };
    }
  };

  const renderBitacoraBody = () => (
    <>
      {/* Resumen de Hitos Colectivos */}
      <div className="grid grid-cols-3 gap-2 pb-3 border-b border-slate-800/80 text-center shrink-0">
        <div className="p-2 rounded-xl bg-slate-950/70 border border-slate-800">
          <div className="text-[10px] text-slate-400 leading-tight">{bt.rescuesStat}</div>
          <div className="text-base font-extrabold text-rose-400 tabular-nums">{rescuesCount}</div>
        </div>
        <div className="p-2 rounded-xl bg-slate-950/70 border border-slate-800">
          <div className="text-[10px] text-slate-400 leading-tight">{bt.commonsStat}</div>
          <div className="text-base font-extrabold text-emerald-400 tabular-nums">{commonsUnlockedCount}</div>
        </div>
        <div className="p-2 rounded-xl bg-slate-950/70 border border-slate-800">
          <div className="text-[10px] text-slate-400 leading-tight">{bt.insurrectionStat}</div>
          <div className="text-base font-extrabold text-pink-400 tabular-nums">{agoraInsurrectionsCount}</div>
        </div>
      </div>

      {/* Filtros */}
      <div className="flex items-center gap-1.5 py-2.5 border-b border-slate-800 text-[11px] font-medium shrink-0 overflow-x-auto">
        <button
          type="button"
          onClick={() => {
            playSound.uiClick();
            setFilter('COOP');
          }}
          className={`min-h-[44px] sm:min-h-[30px] px-3 py-1 rounded-lg transition-colors whitespace-nowrap ${
            filter === 'COOP' ? 'bg-teal-600 text-white font-bold' : 'text-slate-400 hover:text-white'
          }`}
        >
          {bt.filterCoop} ({cooperativeLogs.length})
        </button>
        <button
          type="button"
          onClick={() => {
            playSound.uiClick();
            setFilter('HAZARD');
          }}
          className={`min-h-[44px] sm:min-h-[30px] px-3 py-1 rounded-lg transition-colors whitespace-nowrap ${
            filter === 'HAZARD' ? 'bg-rose-950 text-rose-300 font-bold border border-rose-800/50' : 'text-slate-400 hover:text-white'
          }`}
        >
          {bt.filterHazards}
        </button>
        <button
          type="button"
          onClick={() => {
            playSound.uiClick();
            setFilter('ALL');
          }}
          className={`min-h-[44px] sm:min-h-[30px] px-3 py-1 rounded-lg transition-colors whitespace-nowrap ${
            filter === 'ALL' ? 'bg-slate-800 text-white font-bold' : 'text-slate-400 hover:text-white'
          }`}
        >
          {bt.filterAll} ({logs.length})
        </button>
      </div>

      {/* Timeline Scrollable Feed */}
      <div className="py-2.5 overflow-y-auto space-y-2.5 flex-1 pe-1">
        {filteredLogs.length > 0 ? (
          filteredLogs.map(log => {
            const badge = getActionBadge(log.cooperativeAction);
            const isCoop = log.category === 'COOPERATIVE' || log.cooperativeAction;

            return (
              <div
                key={log.id}
                className={`p-3 rounded-2xl border transition-all text-xs ${
                  isCoop
                    ? 'bg-slate-950/80 border-teal-900/60 hover:border-teal-700/80'
                    : log.type === 'HAZARD'
                    ? 'bg-rose-950/20 border-rose-900/40'
                    : 'bg-slate-950/40 border-slate-800/60'
                }`}
              >
                <div className="flex items-center justify-between gap-2 mb-1.5">
                  <div className="flex items-center gap-1.5 min-w-0">
                    {log.actorColor && (
                      <span
                        className="w-2.5 h-2.5 rounded-full shrink-0"
                        style={{ backgroundColor: log.actorColor }}
                      />
                    )}
                    <span className="font-bold text-white truncate text-[11px]">
                      {getLocalizedActorName(log.actor, language)}
                    </span>
                  </div>

                  {log.cooperativeAction ? (
                    <span className={`inline-flex items-center gap-1 px-2 py-0.5 rounded-md text-[10px] font-semibold border ${badge.color}`}>
                      {badge.icon}
                      <span>{badge.label}</span>
                    </span>
                  ) : (
                    <span className="text-[10px] text-slate-400 tabular-nums">
                      {t.common.round} {log.round}
                    </span>
                  )}
                </div>

                <p className="text-slate-200 text-xs leading-relaxed text-start">
                  {getLocalizedLogMessage(log, tiles, language, goodLabels)}
                </p>

                <div className="flex items-center justify-between pt-1.5 text-[10px] text-slate-400">
                  <span>{log.timestamp}</span>
                  {log.target && (
                    <span className="text-teal-400/90 font-medium">
                      {bt.targetPrefix}{' '}
                      {log.targetTileId !== undefined
                        ? getLocalizedTileName(log.targetTileId, log.target, language)
                        : getLocalizedActorName(log.target, language)}
                    </span>
                  )}
                </div>
              </div>
            );
          })
        ) : (
          <div className="p-8 text-center text-xs text-slate-400">
            {bt.empty}
          </div>
        )}
      </div>

      {/* Footer Quote */}
      <div className="pt-2 border-t border-slate-800 text-[10px] text-slate-400 italic text-center shrink-0">
        &quot;{bt.footerQuote}&quot;
      </div>
    </>
  );

  if (variant === 'embedded') {
    return <div className="flex flex-col flex-1 min-h-0 text-slate-100">{renderBitacoraBody()}</div>;
  }

  return (
    <>
      {/* 1. CHIP DE ACCESO RÁPIDO A LA BITÁCORA */}
      <div className="pointer-events-auto fixed end-4 bottom-28 md:bottom-24 z-20">
        <button
          type="button"
          onClick={() => {
            playSound.uiToggle(!isOpen);
            setIsOpen(!isOpen);
          }}
          className="group min-h-[44px] flex items-center gap-2.5 px-3 py-2 rounded-2xl bg-slate-900/90 hover:bg-slate-800/95 border border-teal-800/70 shadow-lg text-xs font-semibold text-slate-200 transition-all hover:scale-105 active:scale-95"
          title={bt.chipTooltip.replace('{count}', String(cooperativeLogs.length))}
        >
          <div className="p-1 rounded-lg bg-teal-500/20 text-teal-300">
            <ScrollText className="w-4 h-4" />
          </div>
          <div className="flex flex-col text-start">
            <span className="text-[11px] font-bold text-white leading-tight">{bt.chipTitle}</span>
            <span className="text-[10px] text-teal-400 tabular-nums">
              {bt.solidarityMilestones.replace('{count}', String(cooperativeLogs.length))}
            </span>
          </div>
          <ChevronRight className={`w-3.5 h-3.5 text-slate-400 transition-transform rtl:rotate-180 ${isOpen ? 'rotate-90 rtl:rotate-90' : ''}`} />
        </button>
      </div>

      {/* 3. PANEL COMPLETO DE BITÁCORA COLABORATIVA (Drawer lateral) */}
      <AnimatePresence>
      {isOpen && (
        <HudPanelMotion
          direction="right"
          onSwipeDismiss={() => {
            playSound.uiToggle(false);
            setIsOpen(false);
          }}
          ariaLabel={bt.drawerTitle}
          className="pointer-events-auto fixed top-16 end-4 bottom-24 w-84 md:w-96 max-w-[94vw] bg-slate-900/95 border border-teal-700/60 rounded-3xl shadow-2xl p-4 flex flex-col z-30"
        >
          {/* Header */}
          <div className="flex items-center justify-between pb-3 mb-3 border-b border-slate-800 shrink-0">
            <div className="flex items-center gap-2">
              <ScrollText className="w-4 h-4 text-teal-400" />
              <div className="text-start">
                <h3 className="hud-heading font-extrabold text-sm text-white leading-none">
                  {bt.drawerTitle}
                </h3>
                <span className="text-[10px] text-slate-400">
                  {bt.drawerSubtitle}
                </span>
              </div>
            </div>
            <button
              type="button"
              onClick={() => {
                playSound.uiToggle(false);
                setIsOpen(false);
              }}
              aria-label={t.common.close}
              className="min-w-[44px] min-h-[44px] sm:min-w-[32px] sm:min-h-[32px] flex items-center justify-center rounded-lg text-slate-400 hover:text-white hover:bg-slate-800 transition-colors"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          {renderBitacoraBody()}
        </HudPanelMotion>
      )}
      </AnimatePresence>
    </>
  );
};
