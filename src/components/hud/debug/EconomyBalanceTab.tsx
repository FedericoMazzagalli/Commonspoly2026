/**
 * EconomyBalanceTab.tsx
 * Pestaña de macro-balance económico de la partida actual.
 */

import React from 'react';
import { TrendingUp } from 'lucide-react';
import type { EconomyDebugSnapshot } from '../../../utils/economyDebugMetrics';
import { formatSignedScore } from '../../../utils/reputation';
import type { TranslationDict } from '../../../i18n/types';

interface EconomyBalanceTabProps {
  t: TranslationDict;
  economySummary: EconomyDebugSnapshot['economySummary'];
}

export const EconomyBalanceTab: React.FC<EconomyBalanceTabProps> = ({ t, economySummary }) => {
  return (
    <>
      <section className="space-y-2.5">
        <div className="flex items-center justify-between">
          <h3 className="text-xs font-bold text-slate-200 flex items-center gap-1.5">
            <TrendingUp className="w-3.5 h-3.5 text-teal-400" />
            <span>{t.debug.macroBalanceTitle}</span>
          </h3>
          <span className="text-teal-300 font-bold">
            {economySummary.efficiencyPct}% · {economySummary.tierLabel}
          </span>
        </div>

        <div className="grid grid-cols-2 gap-3 text-[11px] border-t border-slate-800 pt-2.5">
          <div>
            <div className="text-slate-400">{t.debug.boardRecovery}</div>
            <div className="text-sm font-black text-emerald-300">
              {economySummary.boardRecoveryPct}%
            </div>
            <div className="text-slate-400">
              {economySummary.commonCount} · {economySummary.publicCount} ·{' '}
              {economySummary.privateCount}
            </div>
          </div>
          <div>
            <div className="text-slate-400">{t.debug.agoraGoal}</div>
            <div className="text-sm font-black text-amber-300">
              {economySummary.totalLegitimacy} / {economySummary.requiredLegitimacy} (
              {economySummary.legitimacyProgressPct}%)
            </div>
            <div className="text-slate-400">
              {t.debug.teamSynergy}: {economySummary.teamSynergyPct}%
            </div>
          </div>
        </div>
      </section>

      <section className="border-t border-slate-800 pt-3 space-y-2 text-[11px]">
        <div className="space-y-1.5">
          <div className="flex items-center justify-between py-1 border-b border-slate-900">
            <span className="text-slate-400">{t.debug.avgUnlockCost}</span>
            <strong className="text-amber-300">
              {economySummary.avgTransformUnlockCost} {t.common.wellness}
            </strong>
          </div>
          <div className="flex items-center justify-between py-1 border-b border-slate-900">
            <span className="text-slate-400">{t.debug.expectedCommonReturn}</span>
            <strong className="text-emerald-300">+{economySummary.expectedRoundCommonYield}</strong>
          </div>
          <div className="flex items-center justify-between py-1 border-b border-slate-900">
            <span className="text-slate-400">{t.debug.expectedPublicReturn}</span>
            <strong className="text-sky-300">+{economySummary.expectedRoundPublicYield}</strong>
          </div>
          <div className="flex items-center justify-between py-1 border-b border-slate-900">
            <span className="text-slate-400">{t.debug.avgTeamWellness}</span>
            <strong className="text-slate-100">
              {economySummary.avgPlayerWellness} {t.common.points}
            </strong>
          </div>
          <div className="flex items-center justify-between py-1 border-b border-slate-900">
            <span className="text-slate-400">
              {t.debug.repModifier} ({economySummary.activePlayerName})
            </span>
            <strong className="text-slate-100">
              {formatSignedScore(economySummary.activePlayerRepDelta)} ·{' '}
              {economySummary.activePlayerVoteWeight}x
            </strong>
          </div>
          <div className="flex items-center justify-between py-1">
            <span className="text-slate-400">{t.debug.alteredTiles}</span>
            <strong className="text-slate-100">
              {economySummary.crisisAffectedTilesCount} / {economySummary.weatherAffectedTilesCount}
            </strong>
          </div>
        </div>
      </section>
    </>
  );
};
