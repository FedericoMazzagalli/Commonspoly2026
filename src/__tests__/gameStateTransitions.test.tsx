// @vitest-environment jsdom
import '@testing-library/jest-dom/vitest';
import { act, cleanup, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { useCommonspolyGame } from '../store/gameEngine';
import { INITIAL_TILES } from '../data/tiles';
import { OFFICIAL_CHARACTERS, createInitialCharacter } from '../data/characters';

describe('Game State Transitions (useCommonspolyGame + React Testing Library)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    vi.useRealTimers();
    cleanup();
  });

  it('transitions cleanly from TITLE -> SETUP -> PLAYER_TURN_READY via startSetup and finalizeSetup', () => {
    const { result } = renderHook(() => useCommonspolyGame());

    expect(result.current.state.phase).toBe('TITLE');

    act(() => {
      result.current.startSetup();
    });
    expect(result.current.state.phase).toBe('SETUP');

    act(() => {
      result.current.finalizeSetup(
        [
          { baseCharId: 'carolina', controller: 'HUMAN' },
          { baseCharId: 'alba', controller: 'BOT' },
          { baseCharId: 'carlos', controller: 'BOT' },
          { baseCharId: 'matsuko', controller: 'BOT' }
        ],
        {
          health: 3,
          urban: 3,
          knowledge: 4,
          environment: 4,
          totalSum: 14,
          difficulty: 'EN_TRANSICION',
          speculatorsCount: 2,
          rulesetMode: 'EXPANDED'
        },
        { seedNumber: 12345, rulesetMode: 'EXPANDED' }
      );
    });

    expect(result.current.state.phase).toBe('PLAYER_TURN_READY');
    expect(result.current.state.round).toBe(1);
    expect(result.current.state.activePlayerIndex).toBe(0);
    expect(result.current.state.players).toHaveLength(4);
    expect(result.current.state.speculators).toHaveLength(2);
    expect(result.current.state.tiles.length).toBeGreaterThanOrEqual(40);
  });

  it('executes dice roll, player movement, and turn advancement transitions deterministically', () => {
    vi.useFakeTimers();
    const { result } = renderHook(() => useCommonspolyGame());

    act(() => {
      result.current.finalizeSetup(
        [
          { baseCharId: 'carolina', controller: 'HUMAN' },
          { baseCharId: 'alba', controller: 'HUMAN' }
        ],
        {
          health: 3,
          urban: 3,
          knowledge: 4,
          environment: 4,
          totalSum: 14,
          difficulty: 'EN_TRANSICION',
          speculatorsCount: 1,
          rulesetMode: 'OFFICIAL'
        },
        { seedNumber: 777, rulesetMode: 'OFFICIAL' }
      );
    });

    expect(result.current.state.phase).toBe('PLAYER_TURN_READY');
    expect(result.current.state.players[0].position).toBe(0);

    act(() => {
      result.current.rollDiceForCurrentPlayer();
    });

    expect(result.current.state.phase).toBe('DICE_ROLLING');
    const rolled = result.current.state.currentDiceRoll;
    expect(rolled).toBeGreaterThanOrEqual(1);
    expect(rolled).toBeLessThanOrEqual(6);

    act(() => {
      vi.advanceTimersByTime(700);
    });

    expect(result.current.state.players[0].position).toBeGreaterThan(0);
    expect(result.current.state.phase).not.toBe('DICE_ROLLING');

    if (result.current.state.phase === 'TILE_ACTION_DECISION') {
      act(() => {
        result.current.passCurrentTile();
      });
      act(() => {
        vi.advanceTimersByTime(1000);
      });
      expect(result.current.state.activePlayerIndex).toBe(1);
    }
  });

  it('updates cooperative chat, toggles pause/reset to TITLE, and hydrates remote multiplayer state', () => {
    const { result } = renderHook(() => useCommonspolyGame());

    act(() => {
      result.current.finalizeSetup(
        [
          { baseCharId: 'carolina', controller: 'HUMAN' },
          { baseCharId: 'alba', controller: 'HUMAN' }
        ],
        {
          health: 3,
          urban: 3,
          knowledge: 4,
          environment: 4,
          totalSum: 14,
          difficulty: 'EN_TRANSICION',
          speculatorsCount: 1
        }
      );
    });

    act(() => {
      result.current.sendCooperativeChat('Vamos a proteger el parque fluvial', 'Coordinación');
    });
    expect(result.current.state.chatMessages.some(m => m.text.includes('parque fluvial'))).toBe(true);

    const resourceTiles = INITIAL_TILES.filter(t => t.category === 'RESOURCE');
    const tileAId = resourceTiles[0].id;
    const tileBId = resourceTiles[1].id;

    const remotePlayers = [
      { ...createInitialCharacter(OFFICIAL_CHARACTERS[0], 'HUMAN'), position: 6, wellness: 8 },
      { ...createInitialCharacter(OFFICIAL_CHARACTERS[1], 'BOT'), position: 11, legitimacy: 7 }
    ];
    act(() => {
      result.current.hydrateMultiplayerState({
        phase: 'TILE_ACTION_DECISION',
        round: 4,
        activePlayerIndex: 0,
        currentDiceRoll: 5,
        players: remotePlayers,
        speculators: [{ id: 1, position: 9, name: 'Fondo Buitre Inmobiliario', color: '#FFFFFF' }],
        tileStates: { [String(tileAId)]: 'COMMON', [String(tileBId)]: 'PUBLIC' },
        gameResult: undefined,
        gameResultDetails: '',
        multiplayerRoomId: 'room_SYNC99',
        multiplayerRoomCode: 'SYNC99',
        weatherMode: 'RAIN',
        weatherIntensity: 0.9,
        activeCrisisId: '',
        activeCrisisTurns: 0,
        activeDecisionId: 'nd_4',
        activeDecisionVotesCount: 1,
        recentChats: [
          {
            id: 'rc_1',
            senderName: remotePlayers[1].name,
            senderColor: remotePlayers[1].color,
            controller: 'BOT',
            text: 'Estado sincronizado desde anfitrión',
            round: 4,
            timestamp: '11:20'
          }
        ]
      });
    });

    expect(result.current.state.phase).toBe('TILE_ACTION_DECISION');
    expect(result.current.state.round).toBe(4);
    expect(result.current.state.weatherMode).toBe('RAIN');
    expect(result.current.state.multiplayerRoomCode).toBe('SYNC99');
    expect(result.current.state.tiles.find(t => t.id === tileAId)?.state).toBe('COMMON');
    expect(result.current.state.tiles.find(t => t.id === tileBId)?.state).toBe('PUBLIC');
    expect(result.current.state.neighborhoodDecision?.id).toBe('nd_4');
    expect(
      result.current.state.chatMessages.some(m => m.text === 'Estado sincronizado desde anfitrión')
    ).toBe(true);
    expect(INITIAL_TILES.length).toBeGreaterThanOrEqual(40);

    act(() => {
      result.current.pauseToTitle();
    });
    expect(result.current.state.phase).toBe('TITLE');

    act(() => {
      result.current.resetToTitle();
    });
    expect(result.current.state.phase).toBe('TITLE');
    expect(result.current.state.multiplayerRoomId).toBeNull();
  });

  it('defaults to OFFICIAL ruleset and blocks dice rolls while Game Master assembly pause is active', () => {
    const { result } = renderHook(() => useCommonspolyGame());

    expect(result.current.state.rulesetMode).toBe('OFFICIAL');
    expect(result.current.state.hasGameMaster).toBe(false);

    act(() => {
      result.current.finalizeSetup(
        [
          { baseCharId: 'carolina', controller: 'HUMAN' },
          { baseCharId: 'alba', controller: 'HUMAN' }
        ],
        {
          health: 3,
          urban: 3,
          knowledge: 4,
          environment: 4,
          totalSum: 14,
          difficulty: 'EN_TRANSICION',
          speculatorsCount: 1,
          hasGameMaster: true
        }
      );
    });

    expect(result.current.state.rulesetMode).toBe('OFFICIAL');
    expect(result.current.state.hasGameMaster).toBe(true);
    expect(result.current.state.isAssemblyPaused).toBe(false);

    act(() => {
      result.current.toggleAssemblyPause();
    });
    expect(result.current.state.isAssemblyPaused).toBe(true);

    // Dice roll must be ignored while assembly pause is active
    act(() => {
      result.current.rollDiceForCurrentPlayer();
    });
    expect(result.current.state.phase).toBe('PLAYER_TURN_READY');
    expect(result.current.state.currentDiceRoll).toBeNull();

    // Resuming allows rolling normally
    act(() => {
      result.current.toggleAssemblyPause();
    });
    expect(result.current.state.isAssemblyPaused).toBe(false);

    act(() => {
      result.current.rollDiceForCurrentPlayer();
    });
    expect(result.current.state.phase).toBe('DICE_ROLLING');
  });

  it('supports designated Game Master global events, tile state adjustment, and turn timer management', () => {
    const { result } = renderHook(() => useCommonspolyGame());

    act(() => {
      result.current.finalizeSetup(
        [
          { baseCharId: 'carolina', controller: 'HUMAN' },
          { baseCharId: 'alba', controller: 'HUMAN' }
        ],
        {
          health: 3,
          urban: 3,
          knowledge: 4,
          environment: 4,
          totalSum: 14,
          difficulty: 'EN_TRANSICION',
          speculatorsCount: 1,
          rulesetMode: 'OFFICIAL',
          hasGameMaster: true,
          gameMasterName: 'Lucia GM',
          turnTimerEnabled: true,
          turnTimerSeconds: 90
        }
      );
    });

    expect(result.current.state.gameMasterName).toBe('Lucia GM');
    expect(result.current.state.turnTimerEnabled).toBe(true);
    expect(result.current.state.turnTimerSeconds).toBe(90);

    // Trigger specific Global Card manually by GM and acknowledge it
    act(() => {
      result.current.gmTriggerGlobalEvent('g_huelga_cuidados');
    });
    expect(result.current.state.activeModal).toBe('GLOBAL_CARD');
    expect(result.current.state.currentGlobalCard?.id).toBe('g_huelga_cuidados');
    expect(result.current.state.phase).toBe('PLAYER_TURN_READY');

    act(() => {
      result.current.acknowledgeGlobalCard();
    });
    expect(result.current.state.activeModal).toBeNull();
    expect(result.current.state.phase).toBe('PLAYER_TURN_READY');

    // Adjust a resource tile directly without flipping into Sandbox mode
    const resourceTile = INITIAL_TILES.find(t => t.category === 'RESOURCE')!;
    act(() => {
      result.current.gmSetTileState(resourceTile.id, 'COMMON');
    });
    expect(result.current.state.tiles.find(t => t.id === resourceTile.id)?.state).toBe('COMMON');
    expect(result.current.state.isSandboxSession).toBe(false);

    // Manage turn timer: pause, add seconds, change duration, reset
    act(() => {
      result.current.gmManageTurnTimer({ type: 'TOGGLE_PAUSE' });
    });
    expect(result.current.state.turnTimerPaused).toBe(true);

    act(() => {
      result.current.gmManageTurnTimer({ type: 'ADD_SECONDS', seconds: 15 });
    });
    expect(result.current.state.turnTimerBonusSeconds).toBe(15);

    act(() => {
      result.current.gmManageTurnTimer({ type: 'SET_DURATION', seconds: 45 });
    });
    expect(result.current.state.turnTimerSeconds).toBe(45);
    expect(result.current.state.turnTimerPaused).toBe(false);
    expect(result.current.state.turnTimerBonusSeconds).toBe(0);
  });
});
