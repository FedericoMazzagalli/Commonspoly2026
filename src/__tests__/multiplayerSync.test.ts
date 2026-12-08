// @vitest-environment node
import { beforeEach, describe, expect, it, vi } from 'vitest';

const firestoreMocks = vi.hoisted(() => ({
  doc: vi.fn((_db: unknown, ...segments: string[]) => ({ path: segments.join('/') })),
  updateDoc: vi.fn(async () => undefined),
  setDoc: vi.fn(async () => undefined),
  getDoc: vi.fn(),
  getDocs: vi.fn(),
  collection: vi.fn(),
  query: vi.fn(),
  where: vi.fn(),
  limit: vi.fn(),
  onSnapshot: vi.fn(),
  serverTimestamp: vi.fn(() => 'SERVER_TIMESTAMP'),
  Timestamp: class MockTimestamp {
    private ms: number;
    constructor(ms = Date.now()) {
      this.ms = ms;
    }
    toMillis() {
      return this.ms;
    }
    static now() {
      return new MockTimestamp(Date.now());
    }
  }
}));

vi.mock('firebase/firestore', () => firestoreMocks);
vi.mock('../firebase', () => ({
  db: { __mockDb: true },
  OperationType: {
    CREATE: 'create',
    UPDATE: 'update',
    DELETE: 'delete',
    LIST: 'list',
    GET: 'get',
    WRITE: 'write'
  },
  handleFirestoreError: (err: unknown) => {
    throw err;
  }
}));

import {
  HOST_HEARTBEAT_STALE_MS,
  claimRoomHostTakeover,
  docToRoom,
  electNextHostUid,
  isHostHeartbeatStale,
  parseRoomChatLines,
  rehydrateCharactersFromRoom,
  rehydrateNeighborhoodDecisionFromRoom,
  serializePlayersSummary,
  serializeRoomChatLine,
  serializeTilesToArray,
  submitRoomActionIntent,
  syncHostGameStateToRoom,
  tileArrayToStateMap,
  type MultiplayerRoom
} from '../utils/multiplayerRooms';
import {
  createNeighborhoodReferendumDecision,
  mergeCooperativeChatMessages,
  resolveCrisisFromRemoteRoom
} from '../store/gameEngineHelpers';
import { OFFICIAL_CHARACTERS, createInitialCharacter } from '../data/characters';
import { INITIAL_TILES } from '../data/tiles';
import type { GameEngineState } from '../types/game';
import type { User } from '../firebase';

function makeRoom(overrides: Partial<MultiplayerRoom> = {}): MultiplayerRoom {
  return {
    roomId: 'room_ABC123',
    roomCode: 'ABC123',
    hostUid: 'host-uid',
    hostHeartbeatAtMs: 1_000_000,
    status: 'PLAYING',
    isPublic: true,
    difficulty: 'EN_TRANSICION',
    rulesetMode: 'EXPANDED',
    maxPlayers: 4,
    memberUids: ['host-uid', 'guest-1', 'guest-2'],
    members: [
      { uid: 'host-uid', displayAlias: 'Host', characterId: 'carolina', ready: true, isHost: true },
      { uid: 'guest-1', displayAlias: 'Guest1', characterId: 'alba', ready: true, isHost: false },
      { uid: 'guest-2', displayAlias: 'Guest2', characterId: 'carlos', ready: true, isHost: false }
    ],
    disconnectedUids: [],
    stateVersion: 4,
    phase: 'PLAYER_TURN_READY',
    round: 3,
    activePlayerIndex: 1,
    currentDiceRoll: 4,
    activeModal: 'NONE',
    currentGlobalCardId: '',
    currentSituationCardId: '',
    weatherMode: 'AUTO',
    weatherIntensityPct: 85,
    activeCrisisId: '',
    activeCrisisTurns: 0,
    activeDecisionId: '',
    activeDecisionVotesCount: 0,
    recentChats: [],
    playersSummary: serializePlayersSummary([
      createInitialCharacter(OFFICIAL_CHARACTERS[0], 'HUMAN'),
      createInitialCharacter(OFFICIAL_CHARACTERS[1], 'HUMAN'),
      createInitialCharacter(OFFICIAL_CHARACTERS[2], 'HUMAN')
    ]),
    speculatorsSummary: [],
    tileStates: Array.from({ length: 40 }, () => 'NONE'),
    gameResult: 'NONE',
    gameResultDetails: '',
    ...overrides
  };
}

describe('Multiplayer Host Migration & Snapshot Sync', () => {
  beforeEach(() => {
    firestoreMocks.updateDoc.mockClear();
    firestoreMocks.setDoc.mockClear();
    firestoreMocks.doc.mockClear();
  });

  it('detects stale host heartbeats accurately across thresholds', () => {
    const room = makeRoom({ hostHeartbeatAtMs: 100_000 });
    expect(isHostHeartbeatStale(room, 100_000 + HOST_HEARTBEAT_STALE_MS - 500)).toBe(false);
    expect(isHostHeartbeatStale(room, 100_000 + HOST_HEARTBEAT_STALE_MS + 1)).toBe(true);

    const hostLeftRoom = makeRoom({ memberUids: ['guest-1', 'guest-2'], hostHeartbeatAtMs: 100_000 });
    expect(isHostHeartbeatStale(hostLeftRoom, 100_100)).toBe(true);
  });

  it('elects the first connected non-host member and avoids disconnected members when possible', () => {
    const room = makeRoom({ disconnectedUids: ['guest-1'] });
    expect(electNextHostUid(room)).toBe('guest-2');

    const fallbackRoom = makeRoom({ disconnectedUids: ['guest-1', 'guest-2'] });
    expect(electNextHostUid(fallbackRoom)).toBe('guest-1');

    const soloRoom = makeRoom({ memberUids: ['host-uid'] });
    expect(electNextHostUid(soloRoom)).toBeNull();
  });

  it('serializes and parses room chat lines preserving metadata and player colors', () => {
    const players = OFFICIAL_CHARACTERS.slice(0, 2).map(c => createInitialCharacter(c, 'HUMAN'));
    const serialized = serializeRoomChatLine({
      id: 'chat_42',
      senderName: players[0].name,
      senderColor: players[0].color,
      controller: 'HUMAN',
      text: 'Vamos hacia la casilla de Urna.',
      round: 5,
      timestamp: '12:04'
    });
    expect(serialized).toContain('[chat_42|12:04]');

    const parsed = parseRoomChatLines([serialized], players, 5);
    expect(parsed).toHaveLength(1);
    expect(parsed[0].id).toBe('chat_42');
    expect(parsed[0].senderName).toBe(players[0].name);
    expect(parsed[0].senderColor).toBe(players[0].color);
    expect(parsed[0].timestamp).toBe('12:04');
    expect(parsed[0].text).toBe('Vamos hacia la casilla de Urna.');
  });

  it('roundtrips tile states and player summaries cleanly between compact Firestore arrays and GameEngine structures', () => {
    const modifiedTiles = INITIAL_TILES.map(t =>
      t.id === 2 ? { ...t, state: 'COMMON' as const } : t.id === 4 ? { ...t, state: 'PUBLIC' as const } : t
    );
    const serializedTiles = serializeTilesToArray(modifiedTiles);
    expect(serializedTiles).toHaveLength(40);
    const tileMap = tileArrayToStateMap(serializedTiles);
    expect(tileMap['2']).toBe('COMMON');
    expect(tileMap['4']).toBe('PUBLIC');

    const players = [
      { ...createInitialCharacter(OFFICIAL_CHARACTERS[0], 'HUMAN'), wellness: 9, legitimacy: 7, position: 12 },
      { ...createInitialCharacter(OFFICIAL_CHARACTERS[1], 'BOT'), wellness: 4, legitimacy: 3, isDetained: true, detentionRoundsLeft: 2 }
    ];
    const summary = serializePlayersSummary(players);
    const rehydrated = rehydrateCharactersFromRoom(summary);
    expect(rehydrated[0].wellness).toBe(9);
    expect(rehydrated[0].legitimacy).toBe(7);
    expect(rehydrated[0].position).toBe(12);
    expect(rehydrated[1].controller).toBe('BOT');
    expect(rehydrated[1].isDetained).toBe(true);
    expect(rehydrated[1].detentionRoundsLeft).toBe(2);
  });

  it('hydrates extended snapshot fields from Firestore room data via docToRoom', () => {
    const room = docToRoom('room_XYZ789', {
      roomCode: 'XYZ789',
      hostUid: 'u1',
      status: 'PLAYING',
      weatherMode: 'SNOW',
      weatherIntensityPct: 72,
      activeCrisisId: 'crisis_energy_shock',
      activeCrisisTurns: 2,
      activeDecisionId: 'nd_round_4',
      activeDecisionVotesCount: 2,
      hasActiveDecisionVoteDetails: true,
      activeDecisionVoterIds: ['alba', 'carlos'],
      activeDecisionTrustAccumulated: 1.75,
      activeDecisionRequiredTrust: 2.5,
      hasActiveWeatherEventDetails: true,
      activeWeatherEvent: {
        id: 'weather_heatwave_3_41',
        kind: 'HEATWAVE',
        weatherType: 'DROUGHT',
        title: 'Ola de Calor Urbano',
        description: 'Impacto térmico',
        alertMessage: 'Alerta de calor',
        affectedTileIds: [2, 3, 4],
        affectedTileNames: ['Hospital', 'Centro', 'Cooperativa'],
        affectedGoodTypes: ['URBAN', 'HEALTH'],
        unlockCostDelta: 2,
        resourceYieldDelta: -1,
        turnsRemaining: 2,
        totalTurns: 3,
        severity: 'HAZARD',
        triggeredAtRound: 2
      },
      turnsSinceLastWeatherEvent: 3,
      lastWeatherKind: 'SOLAR_BLOOM',
      turnsSinceLastCrisis: 2,
      lastCrisisId: 'crisis_water_stress',
      weatherEventFrequencyMultiplier: 1.4,
      weatherMinCooldownTurns: 4,
      disconnectedUids: ['u3'],
      memberUids: ['u1', 'u2', 'u3'],
      members: [],
      tileStates: []
    });

    expect(room.weatherMode).toBe('SNOW');
    expect(room.weatherIntensityPct).toBe(72);
    expect(room.activeCrisisId).toBe('crisis_energy_shock');
    expect(room.activeCrisisTurns).toBe(2);
    expect(room.activeDecisionId).toBe('nd_round_4');
    expect(room.activeDecisionVotesCount).toBe(2);
    expect(room.activeDecisionVoterIds).toEqual(['alba', 'carlos']);
    expect(room.activeDecisionTrustAccumulated).toBe(1.75);
    expect(room.activeDecisionRequiredTrust).toBe(2.5);
    expect(room.activeWeatherEvent?.id).toBe('weather_heatwave_3_41');
    expect(room.activeWeatherEvent?.affectedTileIds).toEqual([2, 3, 4]);
    expect(room.turnsSinceLastWeatherEvent).toBe(3);
    expect(room.lastWeatherKind).toBe('SOLAR_BLOOM');
    expect(room.turnsSinceLastCrisis).toBe(2);
    expect(room.lastCrisisId).toBe('crisis_water_stress');
    expect(room.weatherEventFrequencyMultiplier).toBe(1.4);
    expect(room.weatherMinCooldownTurns).toBe(4);
    const decision = rehydrateNeighborhoodDecisionFromRoom(room);
    expect(decision?.votesCast).toEqual(['alba', 'carlos']);
    expect(decision?.trustAccumulated).toBe(1.75);
    expect(decision?.requiredTrust).toBe(2.5);
    expect(room.disconnectedUids).toEqual(['u3']);
  });

  it('performs host takeover, state snapshot sync, and action intent submission against Firestore', async () => {
    const room = makeRoom({ stateVersion: 7 });
    const migrated = await claimRoomHostTakeover(room, 'guest-1');

    expect(migrated.hostUid).toBe('guest-1');
    expect(migrated.stateVersion).toBe(8);
    expect(migrated.disconnectedUids).toContain('host-uid');
    expect(migrated.playersSummary.find(p => p.id === 'carolina')?.controller).toBe('BOT');
    expect(firestoreMocks.updateDoc).toHaveBeenCalledTimes(1);

    const engineState: GameEngineState = {
      phase: 'PLAYER_TURN_READY',
      round: 5,
      activePlayerIndex: 1,
      players: rehydrateCharactersFromRoom(migrated.playersSummary),
      speculators: [{ id: 1, position: 6, name: 'Fondo Buitre', color: '#FFFFFF' }],
      tiles: INITIAL_TILES,
      setupConfig: undefined,
      currentDiceRoll: 5,
      currentGlobalCard: null,
      currentSituationCard: null,
      neighborhoodDecision: null,
      activeModal: null,
      logs: [],
      speculatorActionLogs: [],
      chatMessages: [
        {
          id: 'c1',
          senderName: 'Alba',
          senderColor: '#38bdf8',
          controller: 'HUMAN',
          text: 'Sincronizado',
          round: 5,
          timestamp: '14:00'
        }
      ],
      cameraMode: 'ISOMETRIC',
      soundEnabled: true,
      hapticsEnabled: false,
      postProcessingEnabled: true,
      ambientMode: 'AUTO',
      weatherMode: 'RAIN',
      weatherIntensity: 0.9,
      timeOfDayMode: 'AUTO',
      activeCrisis: null,
      activeWeatherEvent: {
        id: 'weather_solar_bloom_5_20',
        kind: 'SOLAR_BLOOM',
        weatherType: 'SUNNY',
        title: 'Solsticio Regenerativo',
        description: 'Luz abundante',
        alertMessage: 'Clima benévolo',
        affectedTileIds: [2, 3, 4],
        affectedTileNames: ['Hospital', 'Centro', 'Cooperativa'],
        affectedGoodTypes: ['HEALTH', 'URBAN'],
        unlockCostDelta: -2,
        resourceYieldDelta: 1,
        turnsRemaining: 2,
        totalTurns: 4,
        severity: 'BENEFICIAL',
        triggeredAtRound: 5
      },
      turnsSinceLastWeatherEvent: 0,
      lastWeatherKind: 'FROST_WAVE',
      turnsSinceLastCrisis: 3,
      lastCrisisId: 'crisis_market_inflation',
      weatherAdvancedConfig: {
        eventFrequencyMultiplier: 1.5,
        minCooldownTurns: 4,
        particleDensityScale: 1,
        atmosphereImpactScale: 1,
        hudOverlayOpacity: 0.85
      },
      neighborhoodDecision: {
        id: 'nd_round_5',
        i18nKey: 'nd_referendum',
        title: 'Referéndum',
        description: 'Voto en urna',
        targetTileIds: [4, 14, 24, 31],
        votesCast: ['carolina', 'alba'],
        trustAccumulated: 1.5,
        requiredTrust: 2.5,
        rewardSummary: '+2'
      },
      rulesetMode: 'EXPANDED'
    };

    await syncHostGameStateToRoom('room_ABC123', engineState, 9, ['host-uid']);
    expect(firestoreMocks.updateDoc).toHaveBeenCalledTimes(2);
    const lastSyncPayload = (firestoreMocks.updateDoc.mock.calls[1] as unknown[])[1] as Record<string, unknown>;
    expect(lastSyncPayload.stateVersion).toBe(9);
    expect(lastSyncPayload.weatherMode).toBe('RAIN');
    expect(lastSyncPayload.weatherIntensityPct).toBe(90);
    expect(lastSyncPayload.hasActiveDecisionVoteDetails).toBe(true);
    expect(lastSyncPayload.activeDecisionVoterIds).toEqual(['carolina', 'alba']);
    expect(lastSyncPayload.activeDecisionTrustAccumulated).toBe(1.5);
    expect(lastSyncPayload.activeDecisionRequiredTrust).toBe(2.5);
    expect(lastSyncPayload.hasActiveWeatherEventDetails).toBe(true);
    expect((lastSyncPayload.activeWeatherEvent as { id: string }).id).toBe('weather_solar_bloom_5_20');
    expect(lastSyncPayload.lastWeatherKind).toBe('FROST_WAVE');
    expect(lastSyncPayload.turnsSinceLastCrisis).toBe(3);
    expect(lastSyncPayload.weatherEventFrequencyMultiplier).toBe(1.5);
    expect(lastSyncPayload.weatherMinCooldownTurns).toBe(4);
    expect(lastSyncPayload.disconnectedUids).toEqual(['host-uid']);

    const mockUser = { uid: 'guest-2', emailVerified: true, displayName: 'Guest2' } as unknown as User;
    await submitRoomActionIntent('room_ABC123', 'guest-1', mockUser, 'Guest2', 'ROLL_DICE', 5, '');
    expect(firestoreMocks.setDoc).toHaveBeenCalledTimes(1);
    const intentPayload = (firestoreMocks.setDoc.mock.calls[0] as unknown[])[1] as Record<string, unknown>;
    expect(intentPayload.actionType).toBe('ROLL_DICE');
    expect(intentPayload.hostUid).toBe('guest-1');
    expect(intentPayload.processed).toBe(false);
  });

  it('merges chat messages without duplicates and resolves remote crisis/decision helpers', () => {
    const merged = mergeCooperativeChatMessages(
      [
        {
          id: 'm1',
          senderName: 'Carolina',
          senderColor: '#10b981',
          controller: 'HUMAN',
          text: 'Hola equipo',
          round: 1,
          timestamp: '10:00'
        }
      ],
      [
        {
          id: 'm1',
          senderName: 'Carolina',
          senderColor: '#10b981',
          controller: 'HUMAN',
          text: 'Hola equipo',
          round: 1,
          timestamp: '10:00'
        },
        {
          id: 'm2',
          senderName: 'Alba',
          senderColor: '#38bdf8',
          controller: 'BOT',
          text: 'Protejo el agua común',
          round: 1,
          timestamp: '10:01'
        }
      ]
    );
    expect(merged).toHaveLength(2);

    const decision = createNeighborhoodReferendumDecision('nd_test', ['carolina']);
    expect(decision.id).toBe('nd_test');
    expect(decision.votesCast).toEqual(['carolina']);
    expect(resolveCrisisFromRemoteRoom('', 0, 2)).toBeNull();
  });
});
