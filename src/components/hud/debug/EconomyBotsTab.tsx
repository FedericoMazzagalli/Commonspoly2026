/**
 * EconomyBotsTab.tsx
 * Pestaña de ajuste en vivo de agresividad, radio de influencia y umbral de decisión de los especuladores.
 */

import React from 'react';
import { RotateCcw, Sliders } from 'lucide-react';
import type { GameEngineState, SpeculatorBehaviorOverride } from '../../../types/game';
import { DEFAULT_PROBABILITY_SANDBOX_CONFIG } from '../../../utils/probabilitySandbox';
import type { SandboxMutation } from '../../../store/gameEngine';
import type { TranslationDict } from '../../../i18n/types';

interface EconomyBotsTabProps {
  state: GameEngineState;
  t: TranslationDict;
  onUpdateBotBehavior: (specId: number, patch: Partial<SpeculatorBehaviorOverride>) => void;
  onApplySandboxMutation?: (mutation: SandboxMutation) => void;
}

export const EconomyBotsTab: React.FC<EconomyBotsTabProps> = ({
  state,
  t,
  onUpdateBotBehavior,
  onApplySandboxMutation
}) => {
  return (
    <section className="space-y-3">
      <div className="flex items-center justify-between gap-2">
        <h3 className="text-xs font-bold text-slate-200 flex items-center gap-1.5">
          <Sliders className="w-3.5 h-3.5 text-rose-400" />
          <span>{t.debug.botControllerTitle ?? 'Controlador de Bots'}</span>
        </h3>
        <div className="text-[11px] text-slate-400 tabular-nums">
          {state.speculators.length} {t.debug.speculatorsLbl}
        </div>
      </div>

      <p className="text-[11px] text-slate-400 leading-snug">
        {t.debug.botControllerDesc ??
          'Ajusta en tiempo real la agresividad, radio de influencia y umbral de decisión para cada especulador.'}
      </p>

      <div className="space-y-1.5 text-[10px]">
        <div className="grid grid-cols-3 gap-1.5">
          <button
            type="button"
            onClick={() => {
              state.speculators.forEach(spec => {
                onUpdateBotBehavior(spec.id, {
                  aggressivenessPct: 15,
                  influenceRadius: 4,
                  decisionThreshold: 5
                });
              });
            }}
            className="py-1.5 rounded-lg bg-emerald-950/50 hover:bg-emerald-900/60 border border-emerald-800/60 text-emerald-200 font-bold"
          >
            {t.debug.presetPacifist ?? 'Pacifistas (15%)'}
          </button>
          <button
            type="button"
            onClick={() => {
              state.speculators.forEach(spec => {
                onUpdateBotBehavior(spec.id, {
                  aggressivenessPct: 50,
                  influenceRadius: 8,
                  decisionThreshold: 3
                });
              });
            }}
            className="py-1.5 rounded-lg bg-sky-950/50 hover:bg-sky-900/60 border border-sky-800/60 text-sky-200 font-bold"
          >
            {t.debug.presetBalanced ?? 'Equilibrados (50%)'}
          </button>
          <button
            type="button"
            onClick={() => {
              state.speculators.forEach(spec => {
                onUpdateBotBehavior(spec.id, {
                  aggressivenessPct: 100,
                  influenceRadius: 12,
                  decisionThreshold: 1
                });
              });
            }}
            className="py-1.5 rounded-lg bg-rose-950/50 hover:bg-rose-900/60 border border-rose-800/60 text-rose-200 font-bold"
          >
            {t.debug.presetPredator ?? 'Depredadores (100%)'}
          </button>
        </div>
        <button
          type="button"
          onClick={() => {
            if (!onApplySandboxMutation) return;
            onApplySandboxMutation({
              type: 'UPDATE_PROBABILITY_SANDBOX',
              patch: {
                playerDiceProfile: 'FAIR',
                forcedPlayerDice: 4,
                speculatorMovementLogic: 'STANDARD_1D6',
                forcedSpeculatorDice: null,
                detentionChanceOverridePct: null,
                speculatorBehaviors: {}
              }
            });
            onApplySandboxMutation({
              type: 'TOGGLE_PROBABILITY_SANDBOX',
              enabled: false
            });
          }}
          className="w-full py-1.5 px-2.5 rounded-lg bg-slate-800 hover:bg-slate-700 border border-teal-700/60 text-teal-200 font-bold flex items-center justify-center gap-1.5 transition-colors"
        >
          <RotateCcw className="w-3 h-3 shrink-0" />
          <span>{t.debug.restoreOfficialValues ?? 'Restaurar Valores Oficiales (ZEMOS98)'}</span>
        </button>
      </div>

      <div className="space-y-3 max-h-[380px] overflow-y-auto pr-1">
        {state.speculators.map(spec => {
          const sandboxConfig = state.probabilitySandbox ?? DEFAULT_PROBABILITY_SANDBOX_CONFIG;
          const behavior = sandboxConfig.speculatorBehaviors?.[spec.id] ?? {
            speculatorId: spec.id,
            aggressivenessPct: 50,
            influenceRadius: 12,
            decisionThreshold: 3
          };
          const tile = state.tiles.find(tl => tl.id === spec.position);

          return (
            <div
              key={spec.id}
              className="p-3 rounded-xl bg-slate-900 border border-slate-800 space-y-2.5"
            >
              <div className="flex items-center justify-between gap-2">
                <div className="flex items-center gap-2 min-w-0">
                  <span
                    className="w-3 h-3 rounded-full shrink-0 shadow"
                    style={{ backgroundColor: spec.color }}
                  />
                  <div className="min-w-0">
                    <h4 className="text-xs font-bold text-white truncate">
                      #{spec.id} · {spec.name}
                    </h4>
                    <p className="text-[10px] text-slate-400 truncate">
                      Casilla #{spec.position} ({tile?.name ?? 'Casilla'})
                    </p>
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() =>
                    onUpdateBotBehavior(spec.id, {
                      aggressivenessPct: 50,
                      influenceRadius: 12,
                      decisionThreshold: 3
                    })
                  }
                  className="px-2 py-1 rounded bg-slate-800 hover:bg-slate-700 text-[10px] text-slate-300 font-semibold"
                  title={t.common.reset}
                >
                  Reset
                </button>
              </div>

              <div className="space-y-1">
                <div className="flex justify-between text-[11px]">
                  <span className="text-slate-300 font-medium">
                    {t.debug.aggressiveness ?? 'Agresividad'}
                  </span>
                  <span className="font-bold text-rose-300 tabular-nums">
                    {behavior.aggressivenessPct}%
                  </span>
                </div>
                <input
                  type="range"
                  min="0"
                  max="100"
                  step="5"
                  value={behavior.aggressivenessPct}
                  onChange={e =>
                    onUpdateBotBehavior(spec.id, {
                      aggressivenessPct: Number(e.target.value)
                    })
                  }
                  className="w-full accent-rose-500 bg-slate-800 h-1.5 rounded-lg cursor-pointer"
                />
              </div>

              <div className="space-y-1">
                <div className="flex justify-between text-[11px]">
                  <span className="text-slate-300 font-medium">
                    {t.debug.influenceRadius ?? 'Radio de Influencia'}
                  </span>
                  <span className="font-bold text-amber-300 tabular-nums">
                    {behavior.influenceRadius} casillas
                  </span>
                </div>
                <input
                  type="range"
                  min="1"
                  max="12"
                  step="1"
                  value={behavior.influenceRadius}
                  onChange={e =>
                    onUpdateBotBehavior(spec.id, {
                      influenceRadius: Number(e.target.value)
                    })
                  }
                  className="w-full accent-amber-500 bg-slate-800 h-1.5 rounded-lg cursor-pointer"
                />
              </div>

              <div className="space-y-1">
                <div className="flex justify-between text-[11px]">
                  <span className="text-slate-300 font-medium">
                    {t.debug.decisionThreshold ?? 'Umbral de Decisión'}
                  </span>
                  <span className="font-bold text-sky-300 tabular-nums">
                    +{behavior.decisionThreshold} pasos
                  </span>
                </div>
                <input
                  type="range"
                  min="1"
                  max="6"
                  step="1"
                  value={behavior.decisionThreshold}
                  onChange={e =>
                    onUpdateBotBehavior(spec.id, {
                      decisionThreshold: Number(e.target.value)
                    })
                  }
                  className="w-full accent-sky-500 bg-slate-800 h-1.5 rounded-lg cursor-pointer"
                />
              </div>
            </div>
          );
        })}
      </div>
    </section>
  );
};
