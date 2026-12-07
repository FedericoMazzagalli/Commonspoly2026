/**
 * Board2DFallback.tsx
 * Tablero interactivo 2D accesible en rejilla CSS 11×11 para dispositivos sin WebGL,
 * pérdida de contexto WebGL o preferencia manual de bajo consumo.
 */

import React from 'react';
import {
  AlertTriangle,
  Box,
  HelpCircle,
  Landmark,
  Layers,
  Lock,
  ShieldAlert,
  Sparkles,
  Users
} from 'lucide-react';
import {
  BoardDangerZoneEntry,
  Character,
  GamePhase,
  Speculator,
  Tile,
  TutorialBoardFocus
} from '../../types/game';
import {
  AccessibilitySettings,
  DEFAULT_ACCESSIBILITY_SETTINGS,
  getAccessibilityPalette
} from '../../utils/accessibility';
import {
  BoardOverlaySettings,
  DEFAULT_BOARD_OVERLAY_SETTINGS
} from '../../utils/boardOverlay';
import { useI18n } from '../../i18n';
import { getLocalizedTileName } from '../../i18n/content';

export type BoardFallbackReason = 'NO_WEBGL' | 'CONTEXT_LOST' | 'ERROR' | 'MANUAL';

interface Board2DFallbackProps {
  tiles: Tile[];
  players: Character[];
  speculators: Speculator[];
  activePlayerIndex: number;
  phase?: GamePhase;
  round?: number;
  selectedTileId?: number | null;
  tutorialFocus?: TutorialBoardFocus;
  speculatorHeatmap?: Record<number, BoardDangerZoneEntry> | null;
  accessibilitySettings?: AccessibilitySettings;
  boardOverlaySettings?: BoardOverlaySettings;
  fallbackReason?: BoardFallbackReason;
  canSwitchTo3D?: boolean;
  onSwitchTo3D?: () => void;
  onTileClick?: (tile: Tile) => void;
}

const EXACT_GRID_MAP: Record<number, { gridColumn: number | string; gridRow: number | string }> = {
  // Ágora Central
  100: { gridColumn: '5 / 8', gridRow: '5 / 8' },

  // Perímetro inferior (Z = 8.67, Row 11, Cols 1..11)
  0: { gridColumn: 1, gridRow: 11 },   // SALIDA
  1: { gridColumn: 2, gridRow: 11 },   // Costa
  2: { gridColumn: 3, gridRow: 11 },   // Hospital
  3: { gridColumn: 4, gridRow: 11 },   // Situación
  4: { gridColumn: 5, gridRow: 11 },   // Cooperativa
  5: { gridColumn: 6, gridRow: 11 },   // Tranvía
  6: { gridColumn: 7, gridRow: 11 },   // Museo
  7: { gridColumn: 8, gridRow: 11 },   // Jardín
  8: { gridColumn: 9, gridRow: 11 },   // Edificio Abandonado
  9: { gridColumn: 10, gridRow: 11 },  // Sauna
  10: { gridColumn: 11, gridRow: 11 }, // Burocracia

  // Perímetro derecho (X = 8.67, Col 11, Rows 10..1)
  11: { gridColumn: 11, gridRow: 10 }, // Granja Eco
  12: { gridColumn: 11, gridRow: 9 },  // Biblioteca
  13: { gridColumn: 11, gridRow: 8 },  // Situación
  14: { gridColumn: 11, gridRow: 7 },  // Red P2P
  15: { gridColumn: 11, gridRow: 6 },  // Sala de Conciertos
  16: { gridColumn: 11, gridRow: 5 },  // Parque Infantil
  17: { gridColumn: 11, gridRow: 4 },  // Huerto Urbano
  18: { gridColumn: 11, gridRow: 3 },  // Centro de Detención
  19: { gridColumn: 11, gridRow: 2 },  // Residencia de Mayores
  20: { gridColumn: 11, gridRow: 1 },  // Tragedia de los Comunes

  // Perímetro superior (Z = -8.67, Row 1, Cols 10..1)
  21: { gridColumn: 10, gridRow: 1 },  // Parque
  22: { gridColumn: 9, gridRow: 1 },   // Colegio
  23: { gridColumn: 8, gridRow: 1 },   // Situación
  24: { gridColumn: 7, gridRow: 1 },   // Centro Social
  25: { gridColumn: 6, gridRow: 1 },   // Skate Park
  26: { gridColumn: 5, gridRow: 1 },   // Piscina Municipal
  27: { gridColumn: 4, gridRow: 1 },   // Estación de Carga
  28: { gridColumn: 3, gridRow: 1 },   // Banco Privado
  29: { gridColumn: 2, gridRow: 1 },   // Ruta Ciclista
  30: { gridColumn: 1, gridRow: 1 },   // Asamblea

  // Perímetro izquierdo (X = -8.67, Col 1, Rows 2..10)
  31: { gridColumn: 1, gridRow: 2 },   // Tienda Ecológica
  32: { gridColumn: 1, gridRow: 3 },   // Universidad
  33: { gridColumn: 1, gridRow: 4 },   // Situación
  34: { gridColumn: 1, gridRow: 5 },   // Hacklab
  35: { gridColumn: 1, gridRow: 6 },   // Centro de Salud Mental
  36: { gridColumn: 1, gridRow: 7 },   // Casino
  37: { gridColumn: 1, gridRow: 8 },   // Antigua Cantera
  38: { gridColumn: 1, gridRow: 9 },   // Crowdfunding
  39: { gridColumn: 1, gridRow: 10 },  // Infraestructura Eléctrica

  // Puentes radiales y anillo interior (ZEMOS98 v3.0)
  41: { gridColumn: 6, gridRow: 10 },  // Río
  42: { gridColumn: 6, gridRow: 9 },   // Centro de Citas
  43: { gridColumn: 6, gridRow: 8 },   // Estación de Tren
  44: { gridColumn: 5, gridRow: 8 },   // Primeras Citas
  45: { gridColumn: 10, gridRow: 6 },  // Teatro
  46: { gridColumn: 9, gridRow: 6 },   // Internet Libre
  47: { gridColumn: 8, gridRow: 6 },   // Calle Peatonal
  48: { gridColumn: 7, gridRow: 4 },   // Baños Públicos
  49: { gridColumn: 6, gridRow: 2 },   // Centro de Yoga
  50: { gridColumn: 6, gridRow: 3 },   // Reserva Natural
  51: { gridColumn: 4, gridRow: 6 },   // Polideportivo
  52: { gridColumn: 3, gridRow: 6 },   // Agua del Grifo
  53: { gridColumn: 2, gridRow: 6 },   // Mercado de Abastos
  54: { gridColumn: 4, gridRow: 4 },   // Agua Potable
  55: { gridColumn: 4, gridRow: 5 },   // Mercado
  56: { gridColumn: 4, gridRow: 7 }    // Casino Anillo
};

function getGridPlacement(tile: Tile): { gridColumn: string | number; gridRow: string | number } {
  if (EXACT_GRID_MAP[tile.id]) {
    return EXACT_GRID_MAP[tile.id];
  }
  if (tile.category === 'AGORA_CENTER' || tile.id === 100) {
    return { gridColumn: '5 / 8', gridRow: '5 / 8' };
  }

  // Mapeo geométrico estricto por coordenadas (x, z) normalizadas a la grilla 11x11
  const normX = (tile.x + 8.67) / 17.34;
  const normZ = (tile.z + 8.67) / 17.34;
  const col = Math.round(normX * 10) + 1;
  const row = Math.round(normZ * 10) + 1;
  return {
    gridColumn: Math.min(11, Math.max(1, col)),
    gridRow: Math.min(11, Math.max(1, row))
  };
}

function formatHexCss(hex: number): string {
  return `#${hex.toString(16).padStart(6, '0')}`;
}

export const Board2DFallback: React.FC<Board2DFallbackProps> = ({
  tiles,
  players,
  speculators,
  activePlayerIndex,
  phase = 'TITLE',
  round = 1,
  selectedTileId = null,
  tutorialFocus = 'NONE',
  speculatorHeatmap = null,
  accessibilitySettings,
  boardOverlaySettings = DEFAULT_BOARD_OVERLAY_SETTINGS,
  fallbackReason = 'NO_WEBGL',
  canSwitchTo3D = false,
  onSwitchTo3D,
  onTileClick
}) => {
  const { t, language } = useI18n();
  const resolvedA11y = accessibilitySettings ?? DEFAULT_ACCESSIBILITY_SETTINGS;
  const palette = getAccessibilityPalette(resolvedA11y.colorVisionMode);
  const activePlayer = players[activePlayerIndex];

  const stateLabelMap = {
    COMMON: t.common.common,
    PUBLIC: t.common.public,
    PRIVATE: t.common.private
  } as const;

  const isPlayablePhase = phase !== 'TITLE' && phase !== 'SETUP';

  const bannerMessage =
    fallbackReason === 'CONTEXT_LOST'
      ? t.boardFallback.bannerContextLost
      : fallbackReason === 'MANUAL'
      ? t.boardFallback.bannerManual
      : t.boardFallback.bannerNoWebgl;

  const isTutorialAgoraHighlight = tutorialFocus === 'AGORA_CENTRAL';

  return (
    <div
      data-testid="board-2d-fallback"
      className="fixed inset-0 bg-[#071513] flex flex-col items-center justify-center overflow-hidden select-none"
      role="region"
      aria-label={t.boardFallback.title2D}
    >
      {/* Fondo ambiental sutil sin animación continua */}
      <div
        aria-hidden="true"
        className="pointer-events-none absolute inset-0 bg-[radial-gradient(circle_at_center,rgba(20,184,166,0.14)_0%,rgba(7,21,19,0.92)_68%)]"
      />

      {/* Aviso de modo 2D y control para reintentar / volver a 3D */}
      {isPlayablePhase && (
        <div className="relative z-20 w-full max-w-4xl px-3 pt-16 sm:pt-20 pb-2 flex flex-wrap items-center justify-between gap-2">
          <div
            role="status"
            className="flex items-center gap-2 px-3 py-2 rounded-xl bg-slate-900/95 border border-teal-700/60 text-xs text-slate-200 shadow-lg"
          >
            {fallbackReason === 'CONTEXT_LOST' || fallbackReason === 'ERROR' ? (
              <AlertTriangle className="w-4 h-4 text-amber-400 shrink-0" />
            ) : (
              <Layers className="w-4 h-4 text-teal-400 shrink-0" />
            )}
            <span className="font-medium">{bannerMessage}</span>
          </div>

          {canSwitchTo3D && onSwitchTo3D && (
            <button
              type="button"
              onClick={onSwitchTo3D}
              className="min-h-[44px] px-3.5 py-2 rounded-xl bg-teal-500 hover:bg-teal-400 text-slate-950 font-bold text-xs flex items-center gap-1.5 shadow-lg transition-colors whitespace-nowrap shrink-0"
            >
              <Box className="w-4 h-4" />
              <span>
                {fallbackReason === 'MANUAL' ? t.boardFallback.switchTo3D : t.boardFallback.retry3D}
              </span>
            </button>
          )}
        </div>
      )}

      {/* Contenedor scrollable responsivo del tablero 11x11 */}
      <div
        className={`relative z-10 w-full flex-1 min-h-0 flex items-center justify-center px-2 sm:px-6 ${
          isPlayablePhase ? 'pb-28 sm:pb-32 pt-1' : 'py-6 opacity-55 pointer-events-none'
        }`}
      >
        <div
          dir="ltr"
          className="w-full max-w-[min(92vw,760px)] aspect-square bg-slate-950/90 border border-teal-800/70 rounded-2xl p-1.5 sm:p-2.5 shadow-2xl grid gap-1 sm:gap-1.5 relative overflow-hidden"
          style={{
            gridTemplateColumns: 'repeat(11, minmax(0, 1fr))',
            gridTemplateRows: 'repeat(11, minmax(0, 1fr))'
          }}
        >
          {/* Superposición gráfica de la lámina original (PDF / ZEMOS98) */}
          {boardOverlaySettings?.enabled && (
            <div
              aria-hidden="true"
              className="absolute inset-0 pointer-events-none rounded-2xl overflow-hidden transition-opacity duration-300 z-0 flex items-center justify-center"
              style={{
                opacity: (boardOverlaySettings.opacity ?? 0.8) * 0.72,
                transform: `scale(${boardOverlaySettings.scale || 1.0}) rotate(${boardOverlaySettings.rotationZ || 0}deg)`
              }}
            >
              <img
                src={boardOverlaySettings.imageUrl}
                alt=""
                referrerPolicy="no-referrer"
                className="w-full h-full object-cover select-none pointer-events-none"
              />
            </div>
          )}

          {/* Leyenda de accesibilidad integrada en cuadrante interior superior-izquierdo (cols 2-4, rows 2-4) */}
          <div
            className="relative z-10 rounded-xl bg-slate-900/75 backdrop-blur-[2px] border border-slate-800/80 p-2 hidden sm:flex flex-col justify-between text-[10px] text-slate-300"
            style={{ gridColumn: '2 / 5', gridRow: '2 / 5' }}
          >
            <div className="font-bold text-teal-300 uppercase tracking-wider truncate">
              {t.boardFallback.title2D}
            </div>
            <div className="space-y-1">
              {(['COMMON', 'PUBLIC', 'PRIVATE'] as const).map(st => (
                <div key={st} className="flex items-center gap-1.5">
                  <span
                    className="w-3 h-3 rounded-sm shrink-0 flex items-center justify-center text-[9px] font-black text-slate-950"
                    style={{ backgroundColor: palette.tileStateBadgeCss[st] }}
                    aria-hidden="true"
                  >
                    {palette.tileStateShapes[st]}
                  </span>
                  <span className="truncate font-semibold">{stateLabelMap[st]}</span>
                </div>
              ))}
            </div>
            <div className="text-[10px] text-slate-400 tabular-nums">
              {t.hud.roundLabel} {round}/20
            </div>
          </div>

          {/* Resumen rápido de equipo en cuadrante interior inferior-derecho (cols 8-10, rows 8-10) */}
          <div
            className="relative z-10 rounded-xl bg-slate-900/75 backdrop-blur-[2px] border border-slate-800/80 p-2 hidden sm:flex flex-col justify-between text-[10px] text-slate-300"
            style={{ gridColumn: '8 / 11', gridRow: '8 / 11' }}
          >
            <div className="font-bold text-slate-200 flex items-center gap-1 truncate">
              <Users className="w-3 h-3 text-teal-400 shrink-0" />
              <span>{players.length}</span>
              <span aria-hidden="true">·</span>
              <ShieldAlert className="w-3 h-3 text-rose-400 shrink-0" />
              <span>{speculators.length}</span>
            </div>
            {activePlayer && (
              <div className="space-y-0.5">
                <div className="text-[9px] uppercase tracking-wider text-slate-400">
                  {t.boardFallback.activeTurnHint}
                </div>
                <div className="flex items-center gap-1.5 font-bold text-white truncate">
                  <span
                    className="w-2.5 h-2.5 rounded-full shrink-0 border border-white/60"
                    style={{ backgroundColor: activePlayer.color }}
                  />
                  <span className="truncate">{activePlayer.name}</span>
                </div>
              </div>
            )}
          </div>

          {tiles.map(tile => {
            const placement = getGridPlacement(tile);
            const localizedName = getLocalizedTileName(tile.id, tile.name, language);
            const tilePlayers = players.filter(p => p.position === tile.id);
            const tileSpecs = speculators.filter(s => s.position === tile.id);
            const isSelected = selectedTileId === tile.id;
            const isActivePlayerHere = activePlayer?.position === tile.id;
            const dangerEntry = speculatorHeatmap?.[tile.id];

            const isAgoraCenter = tile.category === 'AGORA_CENTER' || tile.id === 100;
            const tileState = tile.state;

            let accentCss = '#334155';
            if (tileState) {
              accentCss = palette.tileStateBadgeCss[tileState];
            } else if (tile.category === 'SITUATION') {
              accentCss = formatHexCss(palette.tileGoodHex.SITUATION);
            } else if (tile.category === 'AGORA_CENTER') {
              accentCss = formatHexCss(palette.tileGoodHex.AGORA_CENTER);
            } else if (tile.specialType === 'CASINO') {
              accentCss = formatHexCss(palette.tileGoodHex.CASINO);
            } else if (tile.goodType) {
              accentCss = formatHexCss(palette.tileGoodHex[tile.goodType]);
            }

            const stateShape = tileState ? palette.tileStateShapes[tileState] : null;
            const stateText = tileState ? stateLabelMap[tileState] : null;
            const isHighlighted =
              isSelected ||
              (isTutorialAgoraHighlight && (isAgoraCenter || tile.category === 'AGORA_ENTRY'));

            const ariaParts = [localizedName];
            if (stateText) ariaParts.push(stateText);
            if (tilePlayers.length > 0) {
              ariaParts.push(
                `${t.boardFallback.playersHereLabel}: ${tilePlayers.map(p => p.name).join(', ')}`
              );
            }
            if (tileSpecs.length > 0) {
              ariaParts.push(`${t.boardFallback.speculatorsHereLabel}: ${tileSpecs.length}`);
            }

            return (
              <button
                key={tile.id}
                type="button"
                data-tile-id={tile.id}
                onClick={() => onTileClick?.(tile)}
                aria-label={ariaParts.join(' · ')}
                aria-pressed={isSelected}
                style={{
                  gridColumn: placement.gridColumn,
                  gridRow: placement.gridRow,
                  borderColor: isHighlighted
                    ? '#2dd4bf'
                    : isActivePlayerHere
                    ? '#f59e0b'
                    : dangerEntry && dangerEntry.tier !== 'NONE'
                    ? palette.heatmapTiers[dangerEntry.tier].cssHex
                    : 'rgba(51, 65, 85, 0.9)'
                }}
                className={`relative z-10 rounded-lg border text-start flex flex-col justify-between overflow-hidden transition-colors focus:outline-none focus-visible:ring-2 focus-visible:ring-teal-400 ${
                  isAgoraCenter
                    ? boardOverlaySettings?.enabled
                      ? 'bg-gradient-to-br from-fuchsia-950/65 via-slate-900/60 to-teal-950/65 p-2 sm:p-3 items-center justify-center text-center'
                      : 'bg-gradient-to-br from-fuchsia-950/90 via-slate-900 to-teal-950/90 p-2 sm:p-3 items-center justify-center text-center'
                    : boardOverlaySettings?.enabled
                    ? 'bg-slate-900/55 hover:bg-slate-800/75 p-0.5 sm:p-1'
                    : 'bg-slate-900/95 hover:bg-slate-800/95 p-0.5 sm:p-1'
                } ${isSelected ? 'ring-2 ring-teal-400 bg-slate-800' : ''}`}
              >
                {/* Franja superior cromática del estado o tipo */}
                <span
                  aria-hidden="true"
                  className="absolute inset-x-0 top-0 h-1 sm:h-1.5"
                  style={{ backgroundColor: accentCss }}
                />

                {isAgoraCenter ? (
                  <div className="flex flex-col items-center justify-center gap-1 pt-1">
                    <Sparkles className="w-4 h-4 sm:w-6 sm:h-6 text-fuchsia-300" />
                    <span className="text-[9px] sm:text-xs font-black uppercase tracking-wider text-white leading-tight">
                      {t.boardFallback.agoraCenterLabel}
                    </span>
                    <span className="text-[8px] sm:text-[10px] text-teal-200 font-semibold tabular-nums">
                      {players.filter(p => p.inAgora).length}/3
                    </span>
                  </div>
                ) : (
                  <>
                    <div className="flex items-start justify-between gap-0.5 pt-1 w-full">
                      <span className="text-[7px] sm:text-[9px] font-bold text-slate-100 leading-tight line-clamp-2 break-words">
                        {localizedName}
                      </span>
                      {tile.category === 'SITUATION' && (
                        <HelpCircle className="w-2.5 h-2.5 text-sky-400 shrink-0 hidden sm:block" />
                      )}
                      {tile.specialType === 'DETENTION_CENTER' && (
                        <Lock className="w-2.5 h-2.5 text-rose-400 shrink-0 hidden sm:block" />
                      )}
                      {tile.specialType === 'BUREAUCRACY' && (
                        <Landmark className="w-2.5 h-2.5 text-sky-300 shrink-0 hidden sm:block" />
                      )}
                    </div>

                    {/* Estado accesible por forma + abreviatura (nunca solo color) */}
                    {stateShape && stateText && (
                      <div className="flex items-center gap-0.5 text-[7px] sm:text-[9px] font-bold leading-none mt-0.5">
                        <span style={{ color: accentCss }} aria-hidden="true">
                          {stateShape}
                        </span>
                        <span className="hidden md:inline text-slate-300 truncate">
                          {stateText}
                        </span>
                      </div>
                    )}
                  </>
                )}

                {/* Fichas de jugadores y especuladores en la casilla */}
                {(tilePlayers.length > 0 || tileSpecs.length > 0) && (
                  <div className="flex items-center flex-wrap gap-0.5 mt-auto pt-0.5">
                    {tilePlayers.map(p => (
                      <span
                        key={p.id}
                        title={p.name}
                        className="w-2.5 h-2.5 sm:w-3.5 sm:h-3.5 rounded-full border border-white text-[7px] sm:text-[8px] font-black text-slate-950 flex items-center justify-center shadow"
                        style={{ backgroundColor: p.color }}
                      >
                        {p.name.charAt(0).toUpperCase()}
                      </span>
                    ))}
                    {tileSpecs.map(s => (
                      <span
                        key={s.id}
                        title={s.name || String(s.id)}
                        className="w-2.5 h-2.5 sm:w-3 sm:h-3 rounded-sm bg-rose-600 border border-rose-200 text-[7px] font-black text-white flex items-center justify-center"
                      >
                        !
                      </span>
                    ))}
                  </div>
                )}
              </button>
            );
          })}
        </div>
      </div>
    </div>
  );
};
