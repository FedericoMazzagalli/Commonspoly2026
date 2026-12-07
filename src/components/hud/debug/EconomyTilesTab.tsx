/**
 * EconomyTilesTab.tsx
 * Pestaña de análisis económico por familia de bienes y listado filtrable de casillas.
 */

import React from 'react';
import { Search } from 'lucide-react';
import type {
  CooperativeTileEconomyRow,
  FamilyEconomySummary
} from '../../../utils/economyDebugMetrics';
import { formatSignedScore } from '../../../utils/reputation';
import type { TranslationDict } from '../../../i18n/types';
import {
  getStateLabel,
  getStateTextClass,
  type TileFilter,
  type TileSort
} from './debugHelpers';

interface EconomyTilesTabProps {
  t: TranslationDict;
  familySummaries: FamilyEconomySummary[];
  filteredTileRows: CooperativeTileEconomyRow[];
  searchQuery: string;
  onChangeSearchQuery: (value: string) => void;
  tileFilter: TileFilter;
  onChangeTileFilter: (filter: TileFilter) => void;
  tileSort: TileSort;
  onCycleTileSort: () => void;
  onSelectTile?: (tileId: number) => void;
}

export const EconomyTilesTab: React.FC<EconomyTilesTabProps> = ({
  t,
  familySummaries,
  filteredTileRows,
  searchQuery,
  onChangeSearchQuery,
  tileFilter,
  onChangeTileFilter,
  tileSort,
  onCycleTileSort,
  onSelectTile
}) => {
  return (
    <>
      <section className="space-y-2">
        <div className="flex items-center justify-between">
          <h3 className="text-xs font-bold text-slate-200">Impacto Económico por Familia</h3>
          <span className="text-[11px] text-slate-400">Coste / Retorno Común</span>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse text-[11px]">
            <thead>
              <tr className="border-b border-slate-800 text-slate-400">
                <th className="py-1 pr-2 font-semibold">Familia</th>
                <th className="py-1 px-1.5 font-semibold text-right">C/P/Pr</th>
                <th className="py-1 px-1.5 font-semibold text-right">Coste</th>
                <th className="py-1 px-1.5 font-semibold text-right">Retorno</th>
                <th className="py-1 pl-1.5 font-semibold text-right">Amort.</th>
              </tr>
            </thead>
            <tbody>
              {familySummaries.map(fam => (
                <tr key={fam.goodType} className="border-b border-slate-900">
                  <td className="py-1.5 pr-2 font-semibold text-slate-200">{fam.label}</td>
                  <td className="py-1.5 px-1.5 text-right text-slate-300">
                    {fam.commonCount}/{fam.publicCount}/{fam.privateCount}
                  </td>
                  <td className="py-1.5 px-1.5 text-right font-bold text-amber-300">
                    {fam.avgUnlockCost}B
                  </td>
                  <td className="py-1.5 px-1.5 text-right font-bold text-emerald-300">
                    +{fam.avgCommonWellnessYield}B/+{fam.avgCommonLegitimacyYield}L
                  </td>
                  <td className="py-1.5 pl-1.5 text-right text-slate-300">
                    {fam.avgPaybackVisits} vis.
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section className="border-t border-slate-800 pt-3 space-y-2">
        <div className="flex items-center gap-2">
          <div className="relative flex-1">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-1/2 -translate-y-1/2 pointer-events-none" />
            <input
              type="text"
              value={searchQuery}
              onChange={e => onChangeSearchQuery(e.target.value)}
              placeholder={t.debug.searchTile}
              aria-label={t.debug.searchTile}
              className="w-full min-h-[38px] pl-8 pr-3 rounded-lg bg-slate-900 border border-slate-800 text-xs text-slate-100 placeholder:text-slate-500 focus:outline-none focus:ring-2 focus:ring-amber-400"
            />
          </div>
          <button
            type="button"
            onClick={onCycleTileSort}
            className="min-h-[38px] px-2.5 rounded-lg bg-slate-900 border border-slate-800 text-[11px] font-semibold text-slate-200 hover:bg-slate-800 whitespace-nowrap shrink-0"
          >
            {tileSort}
          </button>
        </div>

        <div className="flex items-center gap-1 flex-wrap">
          {(
            [
              { id: 'ALL', label: t.debug.allFilter },
              { id: 'COMMON', label: t.hud.commonPlural },
              { id: 'PUBLIC', label: t.hud.publicPlural },
              { id: 'PRIVATE', label: t.hud.privatePlural },
              { id: 'THREATENED', label: t.debug.threatenedFilter }
            ] as const
          ).map(item => (
            <button
              key={item.id}
              type="button"
              onClick={() => onChangeTileFilter(item.id)}
              className={`min-h-[32px] px-2.5 rounded-lg text-[11px] font-semibold transition-colors whitespace-nowrap ${
                tileFilter === item.id
                  ? 'bg-slate-200 text-slate-950'
                  : 'bg-slate-900 text-slate-300 hover:bg-slate-800'
              }`}
            >
              {item.label}
            </button>
          ))}
        </div>
      </section>

      <section className="space-y-1">
        {filteredTileRows.length === 0 ? (
          <div className="py-6 text-center text-slate-400">—</div>
        ) : (
          filteredTileRows.map((row: CooperativeTileEconomyRow) => {
            const isInalienable = row.category === 'INALIENABLE_COMMON';
            return (
              <button
                key={row.tileId}
                type="button"
                onClick={() => onSelectTile?.(row.tileId)}
                className="w-full text-left py-2 px-2 rounded-lg border-b border-slate-900 hover:bg-slate-900 transition-colors flex items-center justify-between gap-2 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-400"
              >
                <div className="min-w-0 flex-1">
                  <div className="flex items-center gap-1.5 text-xs">
                    <span className="font-semibold text-slate-100 truncate">{row.name}</span>
                    <span className="text-slate-600" aria-hidden="true">
                      ·
                    </span>
                    <span className={`font-semibold ${getStateTextClass(row.state, isInalienable)}`}>
                      {getStateLabel(row.state, isInalienable, t.common)}
                    </span>
                  </div>
                  <div className="text-[11px] text-slate-400 truncate">
                    {isInalienable
                      ? `${t.common.inalienable} · +2B/+2L`
                      : `${t.setup.costLabel}: ${row.effectiveUnlockCost}B (${row.baseUnlockCost}${row.crisisCostDelta ? `, ${formatSignedScore(row.crisisCostDelta)}` : ''}${row.weatherCostDelta ? `, ${formatSignedScore(row.weatherCostDelta)}` : ''}${row.reputationCostDelta ? `, ${formatSignedScore(row.reputationCostDelta)}` : ''})`}
                  </div>
                </div>

                <div className="text-right shrink-0">
                  <div className="text-[11px] font-bold text-emerald-300">
                    {row.currentWellnessYield > 0 || row.currentLegitimacyYield > 0
                      ? `+${row.currentWellnessYield}B/+${row.currentLegitimacyYield}L`
                      : `→ +${row.projectedCommonWellness}B/+${row.projectedCommonLegitimacy}L`}
                  </div>
                  <div className="text-[10px] text-slate-400">
                    {row.netEconomicImpact}
                    {row.speculatorThreatPct > 0
                      ? ` · ${row.speculatorThreatPct}%`
                      : !isInalienable
                      ? ` · ${row.paybackVisits}v`
                      : ''}
                  </div>
                </div>
              </button>
            );
          })
        )}
      </section>
    </>
  );
};
