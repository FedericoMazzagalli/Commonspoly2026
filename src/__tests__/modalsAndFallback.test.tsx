// @vitest-environment jsdom
import '@testing-library/jest-dom/vitest';
import React, { useState } from 'react';
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const mockBoard3DHooks = vi.hoisted(() => ({
  onContextLost: undefined as (() => void) | undefined,
  onContextRestored: undefined as (() => void) | undefined
}));

vi.mock('../components/board3d/CommonspolyBoard3D', () => ({
  CommonspolyBoard3D: (props: {
    onContextLost?: () => void;
    onContextRestored?: () => void;
  }) => {
    mockBoard3DHooks.onContextLost = props.onContextLost;
    mockBoard3DHooks.onContextRestored = props.onContextRestored;
    return <div data-testid="mock-board-3d">3D Board</div>;
  }
}));

import { LanguageProvider } from '../i18n';
import { ModalFrame } from '../components/ui/MotionPrimitives';
import { GlobalCardModal } from '../components/modals/GlobalCardModal';
import { MultiplayerLobbyModal } from '../components/modals/MultiplayerLobbyModal';
import { BoardOverlayModal } from '../components/modals/BoardOverlayModal';
import { BoardViewport } from '../components/board2d/BoardViewport';
import { DEFAULT_BOARD_OVERLAY_SETTINGS } from '../utils/boardOverlay';
import { GLOBAL_CARDS } from '../data/cards';
import { OFFICIAL_CHARACTERS, createInitialCharacter } from '../data/characters';
import { INITIAL_TILES } from '../data/tiles';
import type { MultiplayerRoom } from '../utils/multiplayerRooms';
import type { User } from '../firebase';

describe('Modal Focus Trap, Escape Handling, Multiplayer Reclaim & 2D Board Fallback', () => {
  beforeEach(() => {
    window.localStorage.clear();
    window.localStorage.setItem('commonspoly_language_v1', 'es');
    mockBoard3DHooks.onContextLost = undefined;
    mockBoard3DHooks.onContextRestored = undefined;
  });

  afterEach(() => {
    cleanup();
  });

  it('traps Tab/Shift+Tab focus inside ModalFrame, closes on Escape, and restores trigger focus', async () => {
    const user = userEvent.setup();

    const Harness: React.FC = () => {
      const [open, setOpen] = useState(false);
      return (
        <div>
          <button type="button" data-testid="open-trigger" onClick={() => setOpen(true)}>
            Abrir
          </button>
          {open && (
            <ModalFrame ariaLabel="Prueba modal" onEscape={() => setOpen(false)}>
              <button type="button" data-testid="first-btn">
                Primero
              </button>
              <button type="button" data-testid="last-btn" onClick={() => setOpen(false)}>
                Ultimo
              </button>
            </ModalFrame>
          )}
        </div>
      );
    };

    render(<Harness />);
    const trigger = screen.getByTestId('open-trigger');
    trigger.focus();
    await user.click(trigger);

    const firstBtn = screen.getByTestId('first-btn');
    const lastBtn = screen.getByTestId('last-btn');
    expect(firstBtn).toHaveFocus();

    await user.tab();
    expect(lastBtn).toHaveFocus();

    await user.tab();
    expect(firstBtn).toHaveFocus();

    await user.tab({ shift: true });
    expect(lastBtn).toHaveFocus();

    await user.keyboard('{Escape}');
    await waitFor(() => {
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });
    expect(trigger).toHaveFocus();
  });

  it('blocks Escape dismissal on mandatory GlobalCardModal and submits confirm action', async () => {
    const user = userEvent.setup();
    const onConfirm = vi.fn();

    render(
      <LanguageProvider>
        <GlobalCardModal card={GLOBAL_CARDS[0]} round={2} onConfirm={onConfirm} />
      </LanguageProvider>
    );

    const dialog = screen.getByRole('dialog');
    expect(dialog).toBeInTheDocument();

    fireEvent.keyDown(document, { key: 'Escape' });
    expect(onConfirm).not.toHaveBeenCalled();
    expect(screen.getByRole('dialog')).toBeInTheDocument();

    const confirmBtn = screen.getByRole('button');
    await user.click(confirmBtn);
    expect(onConfirm).toHaveBeenCalledTimes(1);
  });

  it('renders RECLAIM_SEAT callout inside MultiplayerLobbyModal active room and triggers reclaim', async () => {
    const user = userEvent.setup();
    const onReclaimSeat = vi.fn();
    const activeRoom: MultiplayerRoom = {
      roomId: 'room_1',
      roomCode: 'XYZ123',
      hostUid: 'host-1',
      hostHeartbeatAtMs: Date.now(),
      status: 'PLAYING',
      isPublic: true,
      difficulty: 'EN_TRANSICION',
      rulesetMode: 'EXPANDED',
      maxPlayers: 4,
      memberUids: ['host-1', 'guest-1'],
      members: [
        { uid: 'host-1', displayAlias: 'Host', characterId: 'carolina', ready: true, isHost: true },
        { uid: 'guest-1', displayAlias: 'Guest', characterId: 'alba', ready: true, isHost: false }
      ],
      disconnectedUids: ['guest-1'],
      stateVersion: 3,
      phase: 'PLAYER_TURN_READY',
      round: 2,
      activePlayerIndex: 0,
      currentDiceRoll: 0,
      activeModal: 'NONE',
      currentGlobalCardId: '',
      currentSituationCardId: '',
      weatherMode: 'AUTO',
      weatherIntensityPct: 80,
      activeCrisisId: '',
      activeCrisisTurns: 0,
      activeDecisionId: '',
      activeDecisionVotesCount: 0,
      recentChats: [],
      playersSummary: [],
      speculatorsSummary: [],
      tileStates: Array.from({ length: 40 }, () => 'NONE'),
      gameResult: 'NONE',
      gameResultDetails: ''
    };
    const mockAuthUser = { uid: 'guest-1', displayName: 'Guest' } as unknown as User;

    render(
      <LanguageProvider>
        <MultiplayerLobbyModal
          isOpen={true}
          authUser={mockAuthUser}
          isAuthBusy={false}
          isOnline={true}
          activeRoom={activeRoom}
          onClose={vi.fn()}
          onSignInGoogle={vi.fn()}
          onCreateRoom={vi.fn(async () => undefined)}
          onJoinByCode={vi.fn(async () => undefined)}
          onJoinById={vi.fn(async () => undefined)}
          onUpdateMember={vi.fn(async () => undefined)}
          onLeaveRoom={vi.fn(async () => undefined)}
          onLaunchMatch={vi.fn(async () => undefined)}
          needsSeatReclaim={true}
          isReclaimingSeat={false}
          onReclaimSeat={onReclaimSeat}
        />
      </LanguageProvider>
    );

    const reclaimBtn = screen.getByTestId('reclaim-seat-lobby-btn');
    await user.click(reclaimBtn);
    expect(onReclaimSeat).toHaveBeenCalledTimes(1);
  });

  it('renders interactive 2D fallback board when WebGL is unavailable and handles tile clicks + context loss', async () => {
    const user = userEvent.setup();
    const onTileClick = vi.fn();
    const players = OFFICIAL_CHARACTERS.slice(0, 2).map(c => createInitialCharacter(c, 'HUMAN'));

    const { rerender } = render(
      <LanguageProvider>
        <BoardViewport
          tiles={INITIAL_TILES}
          players={players}
          speculators={[{ id: 1, position: 3, name: 'Fondo Buitre Inmobiliario', color: '#FFFFFF' }]}
          activePlayerIndex={0}
          currentDiceRoll={null}
          cameraMode="ISOMETRIC"
          phase="PLAYER_TURN_READY"
          round={2}
          cooperativeEfficiency={0.5}
          weatherMode="AUTO"
          timeOfDayMode="AUTO"
          currentGlobalCard={null}
          currentSituationCard={null}
          activeModal={null}
          postProcessingEnabled={true}
          forceWebGLAvailable={false}
          onTileClick={onTileClick}
        />
      </LanguageProvider>
    );

    const fallback = screen.getByTestId('board-2d-fallback');
    expect(fallback).toBeInTheDocument();
    const tileButtons = fallback.querySelectorAll('button[data-tile-id]');
    expect(tileButtons.length).toBe(INITIAL_TILES.length);

    await user.click(tileButtons[1]);
    expect(onTileClick).toHaveBeenCalledTimes(1);
    expect(onTileClick).toHaveBeenCalledWith(INITIAL_TILES[1]);

    // When WebGL is available, mounts 3D board, supports manual 2D switch, and handles context loss/restore
    rerender(
      <LanguageProvider>
        <BoardViewport
          tiles={INITIAL_TILES}
          players={players}
          speculators={[]}
          activePlayerIndex={0}
          currentDiceRoll={null}
          cameraMode="ISOMETRIC"
          phase="PLAYER_TURN_READY"
          round={2}
          cooperativeEfficiency={0.5}
          weatherMode="AUTO"
          timeOfDayMode="AUTO"
          currentGlobalCard={null}
          currentSituationCard={null}
          activeModal={null}
          postProcessingEnabled={true}
          forceWebGLAvailable={true}
          onTileClick={onTileClick}
        />
      </LanguageProvider>
    );

    await waitFor(() => {
      expect(screen.getByTestId('mock-board-3d')).toBeInTheDocument();
    });
    const viewportContainer = screen.getByTestId('board-viewport-container');
    expect(viewportContainer).toHaveClass('aspect-video');
    expect(viewportContainer).not.toHaveClass('aspect-square');

    await user.click(screen.getByTestId('board-switch-2d-btn'));
    expect(screen.getByTestId('board-2d-fallback')).toBeInTheDocument();

    // Switch back to 3D and simulate WebGL context loss -> restore
    await user.click(screen.getByRole('button', { name: /3D/i }));
    await waitFor(() => {
      expect(screen.getByTestId('mock-board-3d')).toBeInTheDocument();
    });

    act(() => {
      mockBoard3DHooks.onContextLost?.();
    });
    expect(screen.getByTestId('board-2d-fallback')).toBeInTheDocument();

    act(() => {
      mockBoard3DHooks.onContextRestored?.();
    });
    await waitFor(() => {
      expect(screen.getByTestId('mock-board-3d')).toBeInTheDocument();
    });
  });

  it('renders original board PDF overlay in 2D fallback and updates settings via BoardOverlayModal', async () => {
    const user = userEvent.setup();
    const players = OFFICIAL_CHARACTERS.slice(0, 2).map(c => createInitialCharacter(c, 'HUMAN'));
    const onUpdate = vi.fn();
    const onClose = vi.fn();

    const { container } = render(
      <LanguageProvider>
        <BoardViewport
          tiles={INITIAL_TILES}
          players={players}
          speculators={[]}
          activePlayerIndex={0}
          currentDiceRoll={null}
          cameraMode="ISOMETRIC"
          phase="PLAYER_TURN_READY"
          round={1}
          forceWebGLAvailable={false}
          boardOverlaySettings={DEFAULT_BOARD_OVERLAY_SETTINGS}
        />
        <BoardOverlayModal
          isOpen={true}
          settings={DEFAULT_BOARD_OVERLAY_SETTINGS}
          onUpdateSettings={onUpdate}
          onClose={onClose}
        />
      </LanguageProvider>
    );

    const overlayImg = container.querySelector('img[src="/assets/commonspoly_original_v3_board.jpg"]');
    expect(overlayImg).toBeInTheDocument();

    const toggleSwitch = screen.getByRole('switch');
    expect(toggleSwitch).toHaveAttribute('aria-checked', 'true');
    await user.click(toggleSwitch);
    expect(onUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ enabled: false })
    );

    await user.click(screen.getByRole('button', { name: /Girar \(0°\)/i }));
    expect(onUpdate).toHaveBeenCalledWith(
      expect.objectContaining({ rotationZ: 90 })
    );
  });
});
