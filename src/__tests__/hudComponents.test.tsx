// @vitest-environment jsdom
import '@testing-library/jest-dom/vitest';
import React from 'react';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const pwaMocks = vi.hoisted(() => ({
  updateSW: vi.fn(async () => undefined),
  callbacks: null as {
    onNeedRefresh?: () => void;
    onOfflineReady?: () => void;
  } | null
}));

vi.mock('virtual:pwa-register', () => ({
  registerSW: vi.fn((opts?: { onNeedRefresh?: () => void; onOfflineReady?: () => void }) => {
    pwaMocks.callbacks = opts ?? null;
    return pwaMocks.updateSW;
  })
}));

import { LanguageProvider, useI18n } from '../i18n';
import { GameOverlayHUD } from '../components/hud/GameOverlayHUD';
import { QuickStartHUDGuide } from '../components/hud/QuickStartHUDGuide';
import { CooperativeChatHistoryPanel } from '../components/hud/CooperativeChatHistoryPanel';
import { PWAUpdateBanner } from '../components/hud/PWAUpdateBanner';
import { SetupWizard } from '../components/SetupWizard';
import { GameMasterConsoleModal } from '../components/modals/GameMasterConsoleModal';
import { OFFICIAL_CHARACTERS, createInitialCharacter } from '../data/characters';
import { INITIAL_TILES } from '../data/tiles';
import type { CooperativeChatMessage, GameEngineState } from '../types/game';

function ensureDomApis(): void {
  Object.defineProperty(window, 'innerWidth', { writable: true, configurable: true, value: 1280 });
  Object.defineProperty(window, 'innerHeight', { writable: true, configurable: true, value: 800 });
  Object.defineProperty(window, 'matchMedia', {
    writable: true,
    configurable: true,
    value: vi.fn().mockImplementation((query: string) => ({
      matches: false,
      media: query,
      onchange: null,
      addListener: vi.fn(),
      removeListener: vi.fn(),
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
      dispatchEvent: vi.fn()
    }))
  });
}

function makeTestGameState(overrides: Partial<GameEngineState> = {}): GameEngineState {
  const players = OFFICIAL_CHARACTERS.slice(0, 4).map((c, idx) =>
    createInitialCharacter(c, idx === 0 ? 'HUMAN' : 'BOT')
  );
  players[0] = {
    ...players[0],
    wellness: 12,
    legitimacy: 6,
    position: 0
  };

  return {
    phase: 'PLAYER_TURN_READY',
    round: 3,
    activePlayerIndex: 0,
    players,
    speculators: [{ id: 1, position: 4, name: 'Fondo Buitre Inmobiliario', color: '#FFFFFF' }],
    tiles: INITIAL_TILES.map(t => ({ ...t })),
    setupConfig: {
      health: 3,
      urban: 3,
      knowledge: 4,
      environment: 4,
      totalSum: 14,
      difficulty: 'EN_TRANSICION',
      speculatorsCount: 1,
      rulesetMode: 'EXPANDED'
    },
    currentDiceRoll: null,
    currentGlobalCard: null,
    currentSituationCard: null,
    neighborhoodDecision: null,
    activeModal: null,
    logs: [
      {
        id: 'log_1',
        round: 3,
        timestamp: '10:00',
        actor: 'Carolina',
        message: 'Turno listo en tablero cooperativo.',
        type: 'INFO'
      }
    ],
    speculatorActionLogs: [],
    chatMessages: [],
    cameraMode: 'ISOMETRIC',
    soundEnabled: false,
    hapticsEnabled: false,
    postProcessingEnabled: true,
    ambientMode: 'AUTO',
    weatherMode: 'AUTO',
    weatherIntensity: 0.75,
    timeOfDayMode: 'AUTO',
    activeCrisis: null,
    activeWeatherEvent: null,
    rulesetMode: 'EXPANDED',
    ...overrides
  };
}

describe('HUD Rendering, Spotlight Guide, Chat History & RTL (React Testing Library)', () => {
  beforeEach(() => {
    ensureDomApis();
    window.localStorage.clear();
    window.localStorage.setItem('commonspoly_language_v1', 'es');
    window.localStorage.setItem('commonspoly_tutorial_dont_show_v2', 'true');
    window.localStorage.setItem('commonspoly_tutorial_dismissed_v2', 'true');
    document.documentElement.lang = 'es-ES';
    document.documentElement.dir = 'ltr';
  });

  afterEach(() => {
    cleanup();
    document.querySelectorAll('[data-tour-target], [data-tutorial-target]').forEach(el => el.remove());
  });

  it('renders core GameOverlayHUD elements, dock action triggers, and remote turn waiting banner', async () => {
    const user = userEvent.setup();
    const onRollDice = vi.fn();
    const onUnlockTile = vi.fn();
    const onPassTile = vi.fn();

    const stateReady = makeTestGameState({ phase: 'PLAYER_TURN_READY' });
    const commonProps = {
      onRollDice,
      onUnlockTile,
      onPassTile,
      onTryEnterAgora: vi.fn(),
      onOpenRules: vi.fn(),
      onSetCameraMode: vi.fn(),
      onToggleSound: vi.fn(),
      onSetAmbientMode: vi.fn(),
      onSetWeatherMode: vi.fn(),
      onSendCooperativeChat: vi.fn()
    };

    const { rerender } = render(
      <LanguageProvider>
        <GameOverlayHUD state={stateReady} {...commonProps} />
      </LanguageProvider>
    );

    expect(screen.getAllByText(stateReady.players[0].name).length).toBeGreaterThan(0);

    const rollBtn = document.querySelector('[data-tour-target="roll-dice-btn"]') as HTMLButtonElement | null;
    expect(rollBtn).toBeInTheDocument();
    await user.click(rollBtn!);
    expect(onRollDice).toHaveBeenCalledTimes(1);

    // Transition HUD to TILE_ACTION_DECISION on a private resource tile
    const privateTile = INITIAL_TILES.find(t => t.category === 'RESOURCE')!;
    const decisionPlayers = stateReady.players.map((p, idx) =>
      idx === 0 ? { ...p, position: privateTile.id, wellness: 15 } : p
    );
    const stateDecision = makeTestGameState({
      phase: 'TILE_ACTION_DECISION',
      players: decisionPlayers,
      tiles: INITIAL_TILES.map(t => (t.id === privateTile.id ? { ...t, state: 'PRIVATE' } : { ...t }))
    });

    rerender(
      <LanguageProvider>
        <GameOverlayHUD state={stateDecision} {...commonProps} />
      </LanguageProvider>
    );

    const unlockBtn = document.querySelector('[data-tour-target="unlock-tile-btn"]') as HTMLButtonElement | null;
    const passBtn = document.querySelector('[data-tour-target="pass-turn-btn"]') as HTMLButtonElement | null;
    expect(unlockBtn).toBeInTheDocument();
    expect(passBtn).toBeInTheDocument();

    await user.click(unlockBtn!);
    await user.click(passBtn!);
    expect(onUnlockTile).toHaveBeenCalledTimes(1);
    expect(onPassTile).toHaveBeenCalledTimes(1);

    // Remote multiplayer turn hides action buttons and displays waiting banner
    rerender(
      <LanguageProvider>
        <GameOverlayHUD
          state={stateReady}
          {...commonProps}
          isRemoteMultiplayerTurn={true}
          remoteTurnOwnerName="Alba"
        />
      </LanguageProvider>
    );

    expect(document.querySelector('[data-tour-target="roll-dice-btn"]')).not.toBeInTheDocument();
    expect(screen.getByText(/Alba/)).toBeInTheDocument();
  });

  it('renders QuickStartHUDGuide with step progression, pause/play toggle, and touch-tap cue', async () => {
    const user = userEvent.setup();
    const targetBtn = document.createElement('button');
    targetBtn.setAttribute('data-tour-target', 'roll-dice-btn');
    targetBtn.getBoundingClientRect = () =>
      ({
        top: 520,
        left: 200,
        width: 140,
        height: 48,
        right: 340,
        bottom: 568,
        x: 200,
        y: 520,
        toJSON: () => ({})
      }) as DOMRect;
    document.body.appendChild(targetBtn);

    render(
      <LanguageProvider>
        <QuickStartHUDGuide isOpen={true} onClose={vi.fn()} stepDurationSeconds={6} />
      </LanguageProvider>
    );

    expect(screen.getByRole('dialog')).toBeInTheDocument();
    expect(screen.getByText('Paso 1 de 8')).toBeInTheDocument();
    expect(screen.getByText('Toca este botón')).toBeInTheDocument();

    const pauseBtn = screen.getByRole('button', { name: 'Pausar foco automático' });
    await user.click(pauseBtn);
    expect(screen.getByRole('button', { name: 'Reanudar foco automático' })).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Siguiente/i }));
    expect(screen.getByText('Paso 2 de 8')).toBeInTheDocument();
  });

  it('filters, searches, sorts, and submits quick replies in CooperativeChatHistoryPanel', async () => {
    const user = userEvent.setup();
    const players = [
      createInitialCharacter(OFFICIAL_CHARACTERS[0], 'HUMAN'),
      createInitialCharacter(OFFICIAL_CHARACTERS[1], 'BOT')
    ];
    const messages: CooperativeChatMessage[] = [
      {
        id: 'm1',
        senderName: players[0].name,
        senderColor: players[0].color,
        controller: 'HUMAN',
        text: 'Voy hacia Agua Comunal',
        round: 2,
        timestamp: '10:01',
        votingContext: 'Coordinación'
      },
      {
        id: 'm2',
        senderName: players[1].name,
        senderColor: players[1].color,
        controller: 'BOT',
        text: 'Voto a favor en Cooperativa [4]',
        round: 3,
        timestamp: '10:02',
        votingContext: 'Referéndum Urna'
      }
    ];

    const onSendMessage = vi.fn();

    render(
      <LanguageProvider>
        <CooperativeChatHistoryPanel
          messages={messages}
          players={players}
          currentRound={3}
          variant="sheet"
          onSendMessage={onSendMessage}
        />
      </LanguageProvider>
    );

    expect(screen.getByText('Voy hacia Agua Comunal')).toBeInTheDocument();
    expect(screen.getByText('Voto a favor en Cooperativa [4]')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Votaciones \(1\)/i }));
    expect(screen.getByText('Voto a favor en Cooperativa [4]')).toBeInTheDocument();
    expect(screen.queryByText('Voy hacia Agua Comunal')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Todos \(2\)/i }));

    const searchInput = screen.getByPlaceholderText(/Buscar/i);
    await user.type(searchInput, 'Agua Comunal');
    expect(screen.getByText('Voy hacia Agua Comunal')).toBeInTheDocument();
    expect(screen.queryByText('Voto a favor en Cooperativa [4]')).not.toBeInTheDocument();

    const replyInput = screen.getByPlaceholderText(/Responder/i);
    await user.type(replyInput, 'Apoyo en camino');
    fireEvent.submit(replyInput.closest('form')!);

    expect(onSendMessage).toHaveBeenCalledWith('Apoyo en camino', 'Coordinación');
  });

  it('switches document direction to RTL when Arabic is selected and restores LTR on English', async () => {
    const user = userEvent.setup();
    const SwitchProbe: React.FC = () => {
      const { language, setLanguage, t } = useI18n();
      return (
        <div>
          <span data-testid="lang-probe">{language}</span>
          <span data-testid="header-probe">{t.quickTour.guideHeader}</span>
          <button type="button" onClick={() => setLanguage('ar')}>
            to-ar
          </button>
          <button type="button" onClick={() => setLanguage('en')}>
            to-en
          </button>
        </div>
      );
    };

    render(
      <LanguageProvider>
        <SwitchProbe />
      </LanguageProvider>
    );

    await user.click(screen.getByRole('button', { name: 'to-ar' }));
    await waitFor(() => {
      expect(document.documentElement.dir).toBe('rtl');
      expect(document.documentElement.lang).toBe('ar-SA');
      expect(screen.getByTestId('lang-probe')).toHaveTextContent('ar');
    });

    await user.click(screen.getByRole('button', { name: 'to-en' }));
    await waitFor(() => {
      expect(document.documentElement.dir).toBe('ltr');
      expect(document.documentElement.lang).toBe('en-US');
      expect(screen.getByTestId('lang-probe')).toHaveTextContent('en');
    });
  });

  it('renders RECLAIM_SEAT banner in GameOverlayHUD and invokes onReclaimSeat', async () => {
    const user = userEvent.setup();
    const onReclaimSeat = vi.fn();
    const stateReady = makeTestGameState({ phase: 'PLAYER_TURN_READY' });
    const baseProps = {
      onRollDice: vi.fn(),
      onUnlockTile: vi.fn(),
      onPassTile: vi.fn(),
      onTryEnterAgora: vi.fn(),
      onOpenRules: vi.fn(),
      onSetCameraMode: vi.fn(),
      onToggleSound: vi.fn(),
      onSetAmbientMode: vi.fn(),
      onSetWeatherMode: vi.fn(),
      onSendCooperativeChat: vi.fn()
    };

    const { rerender } = render(
      <LanguageProvider>
        <GameOverlayHUD
          state={stateReady}
          {...baseProps}
          needsSeatReclaim={true}
          isReclaimingSeat={false}
          onReclaimSeat={onReclaimSeat}
        />
      </LanguageProvider>
    );

    const reclaimBtn = screen.getByTestId('reclaim-seat-hud-btn');
    expect(reclaimBtn).toBeEnabled();
    await user.click(reclaimBtn);
    expect(onReclaimSeat).toHaveBeenCalledTimes(1);

    rerender(
      <LanguageProvider>
        <GameOverlayHUD
          state={stateReady}
          {...baseProps}
          needsSeatReclaim={true}
          isReclaimingSeat={true}
          onReclaimSeat={onReclaimSeat}
        />
      </LanguageProvider>
    );
    expect(screen.getByTestId('reclaim-seat-hud-btn')).toBeDisabled();
  });

  it('shows PWAUpdateBanner when onNeedRefresh fires and triggers updateSW on click', async () => {
    const user = userEvent.setup();
    pwaMocks.updateSW.mockClear();
    pwaMocks.callbacks = null;

    render(
      <LanguageProvider>
        <PWAUpdateBanner />
      </LanguageProvider>
    );

    expect(screen.queryByTestId('pwa-update-banner')).not.toBeInTheDocument();

    const swCallbacks = pwaMocks.callbacks as { onNeedRefresh?: () => void; onOfflineReady?: () => void } | null;
    swCallbacks?.onNeedRefresh?.();
    await waitFor(() => {
      expect(screen.getByTestId('pwa-update-banner')).toBeInTheDocument();
    });

    await user.click(screen.getByTestId('pwa-update-now-btn'));
    expect(pwaMocks.updateSW).toHaveBeenCalledWith(true);

    await user.click(screen.getByTestId('pwa-dismiss-btn'));
    await waitFor(() => {
      expect(screen.queryByTestId('pwa-update-banner')).not.toBeInTheDocument();
    });
  });

  it('renders Game Master facilitator bar, toggles assembly pause, and disables turn actions when paused', async () => {
    const user = userEvent.setup();
    const onToggleAssemblyPause = vi.fn();
    const onRollDice = vi.fn();
    const gmProps = {
      onRollDice,
      onUnlockTile: vi.fn(),
      onPassTile: vi.fn(),
      onTryEnterAgora: vi.fn(),
      onOpenRules: vi.fn(),
      onSetCameraMode: vi.fn(),
      onToggleSound: vi.fn(),
      onSetAmbientMode: vi.fn(),
      onSetWeatherMode: vi.fn(),
      onSendCooperativeChat: vi.fn(),
      onToggleAssemblyPause
    };

    const activeGmState = makeTestGameState({
      rulesetMode: 'OFFICIAL',
      hasGameMaster: true,
      isAssemblyPaused: false
    });

    const { rerender } = render(
      <LanguageProvider>
        <GameOverlayHUD state={activeGmState} {...gmProps} />
      </LanguageProvider>
    );

    expect(screen.getByTestId('gm-facilitator-bar')).toBeInTheDocument();
    const pauseBtn = screen.getByTestId('gm-assembly-pause-btn');
    await user.click(pauseBtn);
    expect(onToggleAssemblyPause).toHaveBeenCalledTimes(1);

    const pausedGmState = makeTestGameState({
      rulesetMode: 'OFFICIAL',
      hasGameMaster: true,
      isAssemblyPaused: true
    });

    rerender(
      <LanguageProvider>
        <GameOverlayHUD state={pausedGmState} {...gmProps} />
      </LanguageProvider>
    );

    expect(screen.getByTestId('gm-paused-notice')).toBeInTheDocument();
    const rollBtn = document.querySelector('[data-tour-target="roll-dice-btn"]') as HTMLButtonElement | null;
    expect(rollBtn).toBeDisabled();
  });

  it('allows configuring designated Game Master user and turn timer in SetupWizard before starting', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();

    render(
      <LanguageProvider>
        <SetupWizard onComplete={onComplete} onCancel={vi.fn()} />
      </LanguageProvider>
    );

    // Step 1 -> Step 2
    await user.click(screen.getByRole('button', { name: /Continuar a Dificultad/i }));

    expect(screen.queryByTestId('setup-gm-config')).not.toBeInTheDocument();
    await user.click(screen.getByTestId('setup-gm-facilitator-btn'));
    expect(screen.getByTestId('setup-gm-config')).toBeInTheDocument();

    const gmInput = screen.getByTestId('setup-gm-name-input');
    await user.clear(gmInput);
    await user.type(gmInput, 'Marta GM');
    await user.click(screen.getByTestId('setup-timer-90-btn'));

    await user.click(screen.getByRole('button', { name: /Comenzar Partida/i }));
    expect(onComplete).toHaveBeenCalledTimes(1);
    const [, rollsArg] = onComplete.mock.calls[0];
    expect(rollsArg).toMatchObject({
      hasGameMaster: true,
      gameMasterName: 'Marta GM',
      turnTimerEnabled: true,
      turnTimerSeconds: 90
    });
  });

  it('renders GameMasterConsoleModal tabs for global events, tile states, and turn timer management', async () => {
    const user = userEvent.setup();
    const onTriggerGlobalEvent = vi.fn();
    const onSetTileState = vi.fn();
    const onManageTurnTimer = vi.fn();
    const onClose = vi.fn();

    const gmState = makeTestGameState({
      rulesetMode: 'OFFICIAL',
      hasGameMaster: true,
      gameMasterName: 'Marta GM',
      turnTimerEnabled: true,
      turnTimerSeconds: 60
    });

    render(
      <LanguageProvider>
        <GameMasterConsoleModal
          isOpen={true}
          state={gmState}
          onClose={onClose}
          onToggleAssemblyPause={vi.fn()}
          onTriggerGlobalEvent={onTriggerGlobalEvent}
          onTriggerCrisis={vi.fn()}
          onClearCrisis={vi.fn()}
          onTriggerWeather={vi.fn()}
          onClearWeather={vi.fn()}
          onSetTileState={onSetTileState}
          onManageTurnTimer={onManageTurnTimer}
        />
      </LanguageProvider>
    );

    expect(screen.getByText('Marta GM')).toBeInTheDocument();

    // Global Events tab
    await user.click(screen.getByTestId('gm-trigger-selected-card-btn'));
    expect(onTriggerGlobalEvent).toHaveBeenCalledTimes(1);

    // Tiles tab
    await user.click(screen.getByTestId('gm-tab-tiles'));
    const firstResource = INITIAL_TILES.find(t => t.category === 'RESOURCE')!;
    await user.click(screen.getByTestId(`gm-tile-${firstResource.id}-common-btn`));
    expect(onSetTileState).toHaveBeenCalledWith(firstResource.id, 'COMMON');

    // Turn Timer tab
    await user.click(screen.getByTestId('gm-tab-timer'));
    await user.click(screen.getByTestId('gm-timer-add15-btn'));
    expect(onManageTurnTimer).toHaveBeenCalledWith({ type: 'ADD_SECONDS', seconds: 15 });

    await user.click(screen.getByTestId('gm-timer-duration-90-btn'));
    expect(onManageTurnTimer).toHaveBeenCalledWith({ type: 'SET_DURATION', seconds: 90 });
  });
});
