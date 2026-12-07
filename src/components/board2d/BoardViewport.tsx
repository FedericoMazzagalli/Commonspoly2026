/**
 * BoardViewport.tsx
 * Orquestador inteligente del tablero: renderiza CommonspolyBoard3D con Three.js cuando
 * WebGL está disponible y cambia automáticamente a Board2DFallback si falta WebGL,
 * se pierde el contexto WebGL o ocurre un error de inicialización.
 */

import React, { Component, Suspense, lazy, useCallback, useEffect, useMemo, useState } from 'react';
import { Layers, Box } from 'lucide-react';
import type { Board3DProps } from '../board3d/CommonspolyBoard3D';
import { Board2DFallback, BoardFallbackReason } from './Board2DFallback';
import { isWebGLAvailable } from '../../utils/webglSupport';
import { useI18n } from '../../i18n';

const CommonspolyBoard3D = lazy(() =>
  import('../board3d/CommonspolyBoard3D').then(m => ({
    default: m.CommonspolyBoard3D
  }))
);

interface BoardErrorBoundaryProps {
  children: React.ReactNode;
  onErrorFallback: () => void;
}

interface BoardErrorBoundaryState {
  hasError: boolean;
}

class BoardWebGLErrorBoundary extends Component<BoardErrorBoundaryProps, BoardErrorBoundaryState> {
  state: BoardErrorBoundaryState = { hasError: false };

  static getDerivedStateFromError(): BoardErrorBoundaryState {
    return { hasError: true };
  }

  componentDidCatch(): void {
    this.props.onErrorFallback();
  }

  render(): React.ReactNode {
    if (this.state.hasError) {
      return null;
    }
    return this.props.children;
  }
}

export interface BoardViewportProps extends Board3DProps {
  /** Hook opcional para pruebas deterministas de disponibilidad WebGL */
  forceWebGLAvailable?: boolean;
}

export const BoardViewport: React.FC<BoardViewportProps> = ({
  forceWebGLAvailable,
  onContextLost,
  onContextRestored,
  ...boardProps
}) => {
  const { t } = useI18n();
  const webglSupported = useMemo(
    () => (typeof forceWebGLAvailable === 'boolean' ? forceWebGLAvailable : isWebGLAvailable()),
    [forceWebGLAvailable]
  );

  const [fallbackReason, setFallbackReason] = useState<BoardFallbackReason | null>(() =>
    webglSupported ? null : 'NO_WEBGL'
  );
  const [retryNonce, setRetryNonce] = useState(0);

  useEffect(() => {
    if (!webglSupported) {
      setFallbackReason('NO_WEBGL');
    } else {
      setFallbackReason(prev => (prev === 'NO_WEBGL' ? null : prev));
    }
  }, [webglSupported]);

  const effectiveFallbackReason: BoardFallbackReason | null = webglSupported
    ? fallbackReason
    : 'NO_WEBGL';

  const handleContextLost = useCallback(() => {
    setFallbackReason('CONTEXT_LOST');
    onContextLost?.();
  }, [onContextLost]);

  const handleContextRestored = useCallback(() => {
    setFallbackReason(prev => (prev === 'CONTEXT_LOST' ? null : prev));
    onContextRestored?.();
  }, [onContextRestored]);

  const handleErrorFallback = useCallback(() => {
    setFallbackReason('ERROR');
  }, []);

  const handleSwitchTo2D = useCallback(() => {
    setFallbackReason('MANUAL');
  }, []);

  const handleSwitchOrRetry3D = useCallback(() => {
    if (!webglSupported) return;
    setRetryNonce(n => n + 1);
    setFallbackReason(null);
  }, [webglSupported]);

  const isPlayablePhase =
    boardProps.phase !== 'TITLE' && boardProps.phase !== 'SETUP';

  const boardImageUrl =
    boardProps.boardOverlaySettings?.imageUrl || '/assets/commonspoly_original_v3_board.jpg';

  if (effectiveFallbackReason !== null) {
    return (
      <Board2DFallback
        tiles={boardProps.tiles}
        players={boardProps.players}
        speculators={boardProps.speculators}
        activePlayerIndex={boardProps.activePlayerIndex}
        phase={boardProps.phase}
        round={boardProps.round}
        selectedTileId={boardProps.selectedTileId}
        tutorialFocus={boardProps.tutorialFocus}
        speculatorHeatmap={boardProps.speculatorHeatmap}
        accessibilitySettings={boardProps.accessibilitySettings}
        boardOverlaySettings={boardProps.boardOverlaySettings}
        fallbackReason={effectiveFallbackReason}
        canSwitchTo3D={webglSupported}
        onSwitchTo3D={handleSwitchOrRetry3D}
        onTileClick={boardProps.onTileClick}
      />
    );
  }

  return (
    <div
      data-testid="board-viewport"
      className="fixed inset-0 flex items-center justify-center overflow-hidden bg-[#071513] select-none"
    >
      {/* Contenedor del tablero: relación de aspecto 16:9 panorámica adaptada al viewport */}
      <div
        data-testid="board-viewport-container"
        className="relative w-full max-w-[min(100vw,calc(100dvh*16/9))] max-h-[min(100dvh,calc(100vw*9/16))] aspect-video flex items-center justify-center overflow-hidden"
        style={{
          backgroundImage: `url(${boardImageUrl})`,
          backgroundSize: 'cover',
          backgroundPosition: 'center',
          backgroundRepeat: 'no-repeat'
        }}
      >
        <BoardWebGLErrorBoundary key={retryNonce} onErrorFallback={handleErrorFallback}>
          <Suspense fallback={<div className="w-full h-full bg-[#0a1917]/70" aria-hidden="true" />}>
            <CommonspolyBoard3D
              {...boardProps}
              onContextLost={handleContextLost}
              onContextRestored={handleContextRestored}
            />
          </Suspense>
        </BoardWebGLErrorBoundary>
      </div>

      {isPlayablePhase && (
        <button
          type="button"
          data-testid="board-switch-2d-btn"
          onClick={handleSwitchTo2D}
          aria-label={t.boardFallback.switchTo2D}
          title={t.boardFallback.switchTo2D}
          className="fixed bottom-24 start-3 sm:start-6 z-20 pointer-events-auto min-h-[44px] px-3 py-2 rounded-xl bg-slate-900/85 hover:bg-slate-800 border border-slate-700/80 text-slate-200 text-xs font-semibold flex items-center gap-1.5 shadow-lg backdrop-blur-md transition-colors"
        >
          <Layers className="w-3.5 h-3.5 text-teal-300" />
          <span className="hidden sm:inline">{t.boardFallback.switchTo2D}</span>
        </button>
      )}
    </div>
  );
};

export { Box };
