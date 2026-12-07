/**
 * RulesModal.tsx
 * Manual interactivo de reglas, glosario e historia de Commonspoly (Edición Original)
 */

import React, { useState } from 'react';
import { BookOpen, X, Award, Gavel } from 'lucide-react';
import { useI18n } from '../../i18n';
import { getLocalizedCharacter } from '../../i18n/content';
import { OFFICIAL_CHARACTERS } from '../../data/characters';
import { ModalFrame } from '../ui/MotionPrimitives';

interface RulesModalProps {
  onClose: () => void;
}

export const RulesModal: React.FC<RulesModalProps> = ({ onClose }) => {
  const { t, language } = useI18n();
  const [tab, setTab] = useState<'RULES' | 'COMMONS' | 'SPECIAL' | 'SPECULATORS' | 'HISTORY'>('RULES');

  return (
    <ModalFrame
      ariaLabel={t.rules.title}
      onBackdropClick={onClose}
      onEscape={onClose}
      className="w-full max-w-3xl bg-slate-900 border border-teal-800 rounded-2xl shadow-2xl p-6 text-slate-100 my-auto flex flex-col max-h-[90vh]"
    >
        {/* Header */}
        <div className="flex items-center justify-between pb-4 border-b border-slate-800 shrink-0">
          <div className="flex items-center gap-2">
            <BookOpen className="w-5 h-5 text-teal-400" />
            <h3 className="hud-heading font-extrabold text-xl text-white">{t.rules.title}</h3>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label={t.common.close}
            className="min-w-[44px] min-h-[44px] flex items-center justify-center rounded-lg text-slate-400 hover:text-white hover:bg-slate-800 transition-colors"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Tabs */}
        <div className="flex gap-2 py-3 border-b border-slate-800 text-xs font-semibold overflow-x-auto shrink-0">
          <button
            type="button"
            onClick={() => setTab('RULES')}
            className={`min-h-[44px] px-3 py-1.5 rounded-lg whitespace-nowrap transition-colors ${
              tab === 'RULES' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            {t.rules.tabRules}
          </button>
          <button
            type="button"
            onClick={() => setTab('COMMONS')}
            className={`min-h-[44px] px-3 py-1.5 rounded-lg whitespace-nowrap transition-colors ${
              tab === 'COMMONS' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            {t.rules.tabCommons}
          </button>
          <button
            type="button"
            onClick={() => setTab('SPECIAL')}
            className={`min-h-[44px] px-3 py-1.5 rounded-lg whitespace-nowrap transition-colors ${
              tab === 'SPECIAL' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            {t.rules.tabSpecialTiles ?? 'Casillas Especiales'}
          </button>
          <button
            type="button"
            onClick={() => setTab('SPECULATORS')}
            className={`min-h-[44px] px-3 py-1.5 rounded-lg whitespace-nowrap transition-colors ${
              tab === 'SPECULATORS' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            {t.rules.tabSpeculators}
          </button>
          <button
            type="button"
            onClick={() => setTab('HISTORY')}
            className={`min-h-[44px] px-3 py-1.5 rounded-lg whitespace-nowrap transition-colors ${
              tab === 'HISTORY' ? 'bg-teal-600 text-white' : 'text-slate-400 hover:text-white'
            }`}
          >
            {t.rules.tabHistory}
          </button>
        </div>

        {/* Tab Content */}
        <div className="py-4 overflow-y-auto space-y-4 text-sm text-slate-300 leading-relaxed pr-1 flex-1">
          {tab === 'RULES' && (
            <div className="space-y-4">
              <div className="p-4 bg-slate-800/60 rounded-xl border border-slate-700/60">
                <h4 className="font-bold text-white mb-1 flex items-center gap-2">
                  <Award className="w-4 h-4 text-teal-400" />
                  {t.rules.endConditionsTitle}
                </h4>
                <ul className="list-disc list-inside space-y-1 text-xs">
                  <li><strong className="text-emerald-400">{t.common.victory}:</strong> {t.rules.victoryRule}</li>
                  <li><strong className="text-sky-400">{t.common.draw}:</strong> {t.rules.drawRule}</li>
                  <li><strong className="text-rose-400">{t.common.defeat}:</strong> {t.rules.defeatRule}</li>
                </ul>
              </div>

              <div className="space-y-2 text-xs">
                <p>{t.rules.maxTokensRule}</p>
                <p>{t.rules.mutualProtRule}</p>
                <p>{t.rules.globalCardsRule}</p>
              </div>

              <div className="p-3 bg-emerald-950/35 rounded-xl border border-emerald-800/50 text-xs space-y-1">
                <h5 className="font-bold text-emerald-300">
                  {t.rules.rulesetModesTitle ?? 'Modo Oficial ZEMOS98 vs. Digital Expandido'}
                </h5>
                <p className="text-slate-300">
                  {t.rules.rulesetModesBody ?? 'El modo Oficial ZEMOS98 aplica las reglas estrictas del manual físico; el modo Expandido añade bonificadores únicos, crisis, clima dinámico y reputación.'}
                </p>
              </div>

              <div className="p-3 bg-amber-950/35 rounded-xl border border-amber-700/50 text-xs space-y-1.5">
                <h5 className="font-bold text-amber-300 flex items-center gap-1.5">
                  <Gavel className="w-4 h-4 shrink-0" />
                  <span>{t.rules.gameMasterTitle}</span>
                </h5>
                <p className="text-slate-300 leading-relaxed">
                  {t.rules.gameMasterBody}
                </p>
              </div>
            </div>
          )}

          {tab === 'COMMONS' && (
            <div className="space-y-4 text-xs">
              <p>{t.rules.skillsIntro}</p>
              <div className="grid grid-cols-2 md:grid-cols-4 gap-2">
                <div className="p-2.5 rounded bg-purple-950/40 border border-purple-800/40">
                  <div className="font-bold text-purple-300">{t.common.care}</div>
                  <div>{t.common.health}</div>
                </div>
                <div className="p-2.5 rounded bg-orange-950/40 border border-orange-800/40">
                  <div className="font-bold text-orange-300">{t.common.occupy}</div>
                  <div>{t.common.urban}</div>
                </div>
                <div className="p-2.5 rounded bg-yellow-950/40 border border-yellow-800/40">
                  <div className="font-bold text-yellow-300">{t.common.share}</div>
                  <div>{t.common.knowledge}</div>
                </div>
                <div className="p-2.5 rounded bg-emerald-950/40 border border-emerald-800/40">
                  <div className="font-bold text-emerald-300">{t.common.regenerate}</div>
                  <div>{t.common.environment}</div>
                </div>
              </div>

              <div className="p-3 bg-slate-800/60 rounded-xl border border-slate-700/60 space-y-1">
                <h5 className="font-bold text-white">{t.rules.unlock10Title}</h5>
                <p>{t.rules.unlock10Body}</p>
              </div>

              <div className="p-3 bg-slate-800/60 rounded-xl border border-slate-700/60 space-y-1">
                <h5 className="font-bold text-white">{t.rules.agoraTitle}</h5>
                <p>{t.rules.agoraBody}</p>
              </div>
            </div>
          )}

          {tab === 'SPECIAL' && (
            <div className="space-y-4 text-xs">
              <p>{t.rules.specialTilesIntro}</p>
              <ul className="list-disc list-inside space-y-1.5 bg-slate-800/50 rounded-xl border border-slate-700/60 p-3.5">
                <li>{t.rules.tileStart}</li>
                <li>{t.rules.tileBureaucracy}</li>
                <li>{t.rules.tileDetention}</li>
                <li>{t.rules.tileTragedy}</li>
                <li>{t.rules.tileBank}</li>
                <li>{t.rules.tileAssembly}</li>
                <li>{t.rules.tileCasino}</li>
                <li>{t.rules.tileCrowdfunding}</li>
                <li>{t.rules.tileColumns}</li>
              </ul>

              <div className="space-y-2">
                <h5 className="font-bold text-white text-xs uppercase tracking-wider">
                  {t.rules.charactersOverviewTitle ?? 'Los 8 Personajes Oficiales'}
                </h5>
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                  {OFFICIAL_CHARACTERS.map(rawChar => {
                    const c = getLocalizedCharacter(rawChar, language);
                    return (
                      <div
                        key={c.id}
                        className="p-2.5 rounded-xl bg-slate-950/70 border border-slate-800 space-y-1"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <div className="flex items-center gap-2 font-bold text-white">
                            <span
                              className="w-2.5 h-2.5 rounded-full shrink-0"
                              style={{ backgroundColor: c.color }}
                            />
                            <span>{c.name}</span>
                          </div>
                          <span className="text-[10px] text-slate-400 tabular-nums">
                            {c.skills.care}/{c.skills.occupy}/{c.skills.share}/{c.skills.regenerate}
                          </span>
                        </div>
                        {c.uniqueBonus && (
                          <div className="text-[11px] text-amber-300/90 leading-snug">
                            {c.uniqueBonus.title}: {c.uniqueBonus.shortLabel}
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              </div>
            </div>
          )}

          {tab === 'SPECULATORS' && (
            <div className="space-y-3 text-xs">
              <p>{t.rules.specIntro}</p>
              <ul className="list-disc list-inside space-y-1.5">
                <li>{t.rules.specSteal}</li>
                <li>{t.rules.specDetention}</li>
                <li>{t.rules.specTragedy}</li>
              </ul>
            </div>
          )}

          {tab === 'HISTORY' && (
            <div className="space-y-3 text-xs">
              <p><strong>1904</strong> — {t.rules.history1904}</p>
              <p><strong>2015</strong> — {t.rules.history2015}</p>
              <p><strong>2020</strong> — {t.rules.history2020}</p>
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="pt-4 border-t border-slate-800 flex justify-end shrink-0">
          <button
            type="button"
            onClick={onClose}
            className="min-h-[44px] px-6 py-2 rounded-xl bg-teal-600 hover:bg-teal-500 text-white font-bold text-xs transition-colors"
          >
            {t.common.understood}
          </button>
        </div>
    </ModalFrame>
  );
};
