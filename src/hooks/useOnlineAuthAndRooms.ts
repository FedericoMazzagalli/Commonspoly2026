/**
 * useOnlineAuthAndRooms.ts
 * Hook modular para autenticación Google/Firebase, Clasificación Global, Reto Diario
 * y sincronización cooperativa online en salas de Firestore (arquitectura host-autoritativa).
 * Todos los módulos de Firebase se importan de forma dinámica para reducir el bundle inicial.
 */

import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { User } from '../firebase';
import { OFFICIAL_CHARACTERS } from '../data/characters';
import type {
  ControllerType,
  DifficultyLevel,
  GameEngineState,
  GoodType,
  RulesetMode,
  SetupInitialRolls
} from '../types/game';
import type { RemoteMultiplayerStatePayload } from '../store/gameEngine';
import type { CooperativeEfficiencyBreakdown } from '../utils/cooperativeEfficiency';
import {
  getDailyChallengeConfig,
  loadLocalDailyResult,
  saveLocalDailyResult,
  type DailyChallengeEntry
} from '../utils/dailyChallengeConfig';
import {
  buildLeaderboardSnapshotFromMatch,
  loadLocalBestRecord,
  saveLocalBestRecordIfBetter,
  type LeaderboardEntry,
  type LeaderboardSubmissionStatus,
  type LocalBestRecord
} from '../utils/leaderboardLocal';
import type { MultiplayerActionType, MultiplayerRoom } from '../utils/multiplayerRooms';

const ACTIVE_ROOM_STORAGE_KEY = 'commonspoly_active_room_id';
const HOST_HEARTBEAT_INTERVAL_MS = 10000;

function readSavedActiveRoomId(): string | null {
  try {
    const raw = localStorage.getItem(ACTIVE_ROOM_STORAGE_KEY);
    return raw && /^room_[A-Z0-9]{4,8}$/.test(raw) ? raw : null;
  } catch {
    return null;
  }
}

function writeSavedActiveRoomId(roomId: string | null): void {
  try {
    if (!roomId) {
      localStorage.removeItem(ACTIVE_ROOM_STORAGE_KEY);
    } else {
      localStorage.setItem(ACTIVE_ROOM_STORAGE_KEY, roomId);
    }
  } catch {
    // Ignorar en entornos sin localStorage disponible
  }
}

export interface UseOnlineAuthAndRoomsParams {
  state: GameEngineState;
  isOnline: boolean;
  cooperativeEfficiency: CooperativeEfficiencyBreakdown;
  finalizeSetup: (
    roster: Array<{ baseCharId: string; controller: ControllerType }>,
    rolls: SetupInitialRolls,
    options?: {
      seedNumber?: number;
      dailyChallengeDate?: string | null;
      multiplayerRoomId?: string | null;
      multiplayerRoomCode?: string | null;
    }
  ) => void;
  hydrateMultiplayerState: (remote: RemoteMultiplayerStatePayload) => void;
  setPlayerControllerById: (playerId: string, controller: ControllerType) => void;
  sendCooperativeChat: (text: string, votingContext?: string) => void;
  rollDiceForCurrentPlayer: () => void;
  unlockCurrentTile: () => void;
  passCurrentTile: () => void;
  tryEnterAgora: () => void;
  stayInAgora: () => void;
  resolveSituationCard: () => void;
  acknowledgeGlobalCard: () => void;
  executeInsurrectionForCategory: (category: GoodType) => void;
  openDetentionRescue: () => void;
  rescueDetainedPlayer: (rescuerId: string, victimId: string) => void;
  resolveTragedyOfCommons: (tileIds: number[]) => void;
  executeBureaucracy: (tileId: number) => void;
  executeCrowdfunding: (targetPlayerId: string, amount: number) => void;
  triggerNeighborhoodDecision: () => void;
  castNeighborhoodVote: () => void;
  closeModal: () => void;
  onRoomHydratedCloseLobby: () => void;
}

export function useOnlineAuthAndRooms({
  state,
  isOnline,
  cooperativeEfficiency,
  finalizeSetup,
  hydrateMultiplayerState,
  setPlayerControllerById,
  sendCooperativeChat,
  rollDiceForCurrentPlayer,
  unlockCurrentTile,
  passCurrentTile,
  tryEnterAgora,
  stayInAgora,
  resolveSituationCard,
  acknowledgeGlobalCard,
  executeInsurrectionForCategory,
  openDetentionRescue,
  rescueDetainedPlayer,
  resolveTragedyOfCommons,
  executeBureaucracy,
  executeCrowdfunding,
  triggerNeighborhoodDecision,
  castNeighborhoodVote,
  closeModal,
  onRoomHydratedCloseLobby
}: UseOnlineAuthAndRoomsParams) {
  const { t } = useTranslation();

  const [authUser, setAuthUser] = useState<User | null>(null);
  const [authReady, setAuthReady] = useState(false);
  const [isAuthBusy, setIsAuthBusy] = useState(false);
  const [leaderboardEntries, setLeaderboardEntries] = useState<LeaderboardEntry[]>([]);
  const [leaderboardLoading, setLeaderboardLoading] = useState(true);
  const [leaderboardError, setLeaderboardError] = useState<string | null>(null);
  const [localBest, setLocalBest] = useState<LocalBestRecord | null>(() => loadLocalBestRecord());
  const [submissionStatus, setSubmissionStatus] = useState<LeaderboardSubmissionStatus>({
    state: 'IDLE'
  });
  const hasRecordedGameOverRef = useRef(false);

  const dailyConfig = useMemo(() => getDailyChallengeConfig(), []);
  const [dailyEntries, setDailyEntries] = useState<DailyChallengeEntry[]>([]);
  const [isDailyLoading, setIsDailyLoading] = useState(false);
  const [localDailyBest, setLocalDailyBest] = useState<{ efficiencyPct: number; result: string } | null>(
    () => loadLocalDailyResult(dailyConfig.challengeDate)
  );

  const [activeRoomId, setActiveRoomId] = useState<string | null>(null);
  const [activeRoom, setActiveRoom] = useState<MultiplayerRoom | null>(null);
  const [hostMigrationNotice, setHostMigrationNotice] = useState<string | null>(null);
  const [isReclaimingSeat, setIsReclaimingSeat] = useState(false);

  const hostStateVersionRef = useRef<number>(1);
  const lastSyncedFingerprintRef = useRef<string>('');
  const lastHydratedVersionRef = useRef<number>(0);
  const processedActionIdsRef = useRef<Set<string>>(new Set());
  const hasAttemptedRoomRestoreRef = useRef(false);
  const claimingHostRef = useRef(false);
  const prevHostUidRef = useRef<string | null>(null);
  const disconnectedOverrideRef = useRef<string[] | null>(null);
  const reclaimSentForHostRef = useRef<string | null>(null);

  const refreshLeaderboard = useCallback(async () => {
    setLeaderboardLoading(true);
    setLeaderboardError(null);
    try {
      const { fetchGlobalLeaderboardOnce } = await import('../utils/leaderboard');
      const rows = await fetchGlobalLeaderboardOnce(25);
      setLeaderboardEntries(rows);
    } catch (err) {
      setLeaderboardError(
        err instanceof Error
          ? err.message
          : t('errors.appLoadLeaderboard', 'Error al consultar la clasificación.')
      );
    } finally {
      setLeaderboardLoading(false);
    }
  }, [t]);

  const refreshDailyLeaderboard = useCallback(async () => {
    setIsDailyLoading(true);
    try {
      const { fetchDailyLeaderboardOnce } = await import('../utils/dailyChallenge');
      const rows = await fetchDailyLeaderboardOnce(dailyConfig.challengeDate, 25);
      setDailyEntries(rows);
    } catch {
      // Silenciar si el usuario está offline
    } finally {
      setIsDailyLoading(false);
    }
  }, [dailyConfig.challengeDate]);

  // Autenticación Firebase + carga inicial diferida (sin arrastrar SDK en el entry bundle)
  useEffect(() => {
    let active = true;
    let unsubAuth: (() => void) | null = null;

    void refreshLeaderboard();
    void refreshDailyLeaderboard();

    void import('../firebase')
      .then(({ auth, onAuthStateChanged }) => {
        if (!active) return;
        unsubAuth = onAuthStateChanged(auth, user => {
          setAuthUser(user);
          setAuthReady(true);
        });
      })
      .catch(() => {
        if (active) setAuthReady(true);
      });

    return () => {
      active = false;
      unsubAuth?.();
    };
  }, [refreshLeaderboard, refreshDailyLeaderboard]);

  // Suscripción en tiempo real (onSnapshot) solo cuando Auth está listo y autenticado
  useEffect(() => {
    if (!authReady || !authUser) return;
    let active = true;
    let unsubSnapshot: (() => void) | null = null;
    let unsubDaily: (() => void) | null = null;

    setLeaderboardLoading(true);
    setLeaderboardError(null);

    void Promise.all([import('../utils/leaderboard'), import('../utils/dailyChallenge')]).then(
      ([{ subscribeGlobalLeaderboard }, { subscribeDailyLeaderboard }]) => {
        if (!active) return;
        unsubSnapshot = subscribeGlobalLeaderboard(
          entries => {
            setLeaderboardEntries(entries);
            setLeaderboardLoading(false);
            setLeaderboardError(null);
          },
          err => {
            setLeaderboardLoading(false);
            setLeaderboardError(err.message);
          },
          25
        );
        unsubDaily = subscribeDailyLeaderboard(
          dailyConfig.challengeDate,
          entries => setDailyEntries(entries),
          () => {},
          25
        );
      }
    );

    return () => {
      active = false;
      unsubSnapshot?.();
      unsubDaily?.();
    };
  }, [authReady, authUser, dailyConfig.challengeDate]);

  const syncPendingLocalRecord = useCallback(
    async (user: User, record: LocalBestRecord | null) => {
      if (!record || !record.pendingSync) return;
      setSubmissionStatus({ state: 'SUBMITTING' });
      try {
        const { submitPersonalBestToLeaderboard } = await import('../utils/leaderboard');
        const res = await submitPersonalBestToLeaderboard(user, record);
        const refreshed = loadLocalBestRecord();
        setLocalBest(refreshed);
        if (res.status === 'CREATED' && res.entry) {
          setSubmissionStatus({ state: 'CREATED', entry: res.entry });
        } else if (res.status === 'UPDATED_RECORD' && res.entry) {
          setSubmissionStatus({
            state: 'UPDATED_RECORD',
            entry: res.entry,
            prevEfficiencyPct: res.prevEfficiencyPct ?? 0
          });
        } else if (res.status === 'NOT_HIGHER') {
          setSubmissionStatus({
            state: 'NOT_HIGHER',
            existingBestPct: res.prevEfficiencyPct ?? 0,
            matchPct: record.efficiencyPct
          });
        }
        await refreshLeaderboard();
      } catch (err) {
        setSubmissionStatus({
          state: 'ERROR',
          message:
            err instanceof Error
              ? err.message
              : t('errors.publishRecord', 'No se pudo publicar el récord.')
        });
      }
    },
    [refreshLeaderboard, t]
  );

  // Al iniciar sesión con Google, sincronizar cualquier récord local pendiente
  useEffect(() => {
    if (authReady && authUser && authUser.emailVerified && localBest?.pendingSync) {
      void syncPendingLocalRecord(authUser, localBest);
    }
  }, [authReady, authUser, localBest, syncPendingLocalRecord]);

  const handleSignInGoogle = useCallback(async () => {
    setIsAuthBusy(true);
    setLeaderboardError(null);
    try {
      const { auth, googleProvider, signInWithPopup } = await import('../firebase');
      const cred = await signInWithPopup(auth, googleProvider);
      if (cred.user.emailVerified) {
        const currentPending = loadLocalBestRecord();
        if (currentPending?.pendingSync) {
          await syncPendingLocalRecord(cred.user, currentPending);
        }
      }
    } catch (err) {
      setLeaderboardError(
        err instanceof Error
          ? err.message
          : t('errors.googleSignIn', 'No se pudo iniciar sesión con Google.')
      );
    } finally {
      setIsAuthBusy(false);
    }
  }, [syncPendingLocalRecord, t]);

  const handleSignOutGoogle = useCallback(async () => {
    setIsAuthBusy(true);
    try {
      const { auth, signOut } = await import('../firebase');
      await signOut(auth);
      await refreshLeaderboard();
    } catch (err) {
      setLeaderboardError(
        err instanceof Error ? err.message : t('errors.googleSignOut', 'Error al cerrar sesión.')
      );
    } finally {
      setIsAuthBusy(false);
    }
  }, [refreshLeaderboard, t]);

  const isRoomHost = Boolean(activeRoom && authUser && activeRoom.hostUid === authUser.uid);
  const isInMultiplayerMatch = Boolean(
    activeRoom && state.multiplayerRoomId && state.multiplayerRoomId === activeRoom.roomId
  );
  const activePlayerForTurn = state.players[state.activePlayerIndex];
  const activePlayerOwnerMember =
    isInMultiplayerMatch && activeRoom
      ? activeRoom.members.find(m => m.characterId === activePlayerForTurn?.id)
      : undefined;
  const isRemoteMultiplayerTurn = Boolean(
    isInMultiplayerMatch &&
      activeRoom &&
      (activePlayerOwnerMember ? activePlayerOwnerMember.uid !== authUser?.uid : !isRoomHost)
  );
  const remoteTurnOwnerName = activePlayerOwnerMember
    ? activePlayerOwnerMember.displayAlias
    : isInMultiplayerMatch && !isRoomHost
    ? t('errors.botHostSuffix', 'Bot (Anfitrión)')
    : null;

  const myMember = activeRoom?.members.find(m => m.uid === authUser?.uid);
  const myCharacterPlayer = myMember
    ? state.players.find(p => p.id === myMember.characterId)
    : undefined;
  const needsSeatReclaim = Boolean(
    isInMultiplayerMatch &&
      activeRoom &&
      authUser &&
      !isRoomHost &&
      activeRoom.status === 'PLAYING' &&
      myMember &&
      (activeRoom.disconnectedUids.includes(authUser.uid) || myCharacterPlayer?.controller === 'BOT')
  );

  const emitGuestAction = useCallback(
    (actionType: MultiplayerActionType, payloadText = '') => {
      if (!activeRoom || !authUser) return;
      const member = activeRoom.members.find(m => m.uid === authUser.uid);
      const alias =
        member?.displayAlias || authUser.displayName || t('errors.activistDefault', 'Activista');
      void import('../utils/multiplayerRooms').then(({ submitRoomActionIntent }) =>
        submitRoomActionIntent(
          activeRoom.roomId,
          activeRoom.hostUid,
          authUser,
          alias,
          actionType,
          state.round,
          payloadText
        )
      );
    },
    [activeRoom, authUser, state.round, t]
  );

  const reclaimMySeat = useCallback(async () => {
    if (!activeRoom || !authUser || isRoomHost || activeRoom.status !== 'PLAYING') return;
    const member = activeRoom.members.find(m => m.uid === authUser.uid);
    if (!member) return;
    setIsReclaimingSeat(true);
    try {
      const { submitRoomActionIntent } = await import('../utils/multiplayerRooms');
      const alias =
        member.displayAlias || authUser.displayName || t('errors.activistDefault', 'Activista');
      await submitRoomActionIntent(
        activeRoom.roomId,
        activeRoom.hostUid,
        authUser,
        alias,
        'RECLAIM_SEAT',
        state.round,
        member.characterId
      );
      reclaimSentForHostRef.current = `${activeRoom.roomId}:${activeRoom.hostUid}`;
    } finally {
      setIsReclaimingSeat(false);
    }
  }, [activeRoom, authUser, isRoomHost, state.round, t]);

  // Restauración automática de sala multijugador activa tras recargar página
  useEffect(() => {
    if (!authReady || !authUser || activeRoomId || hasAttemptedRoomRestoreRef.current) return;
    hasAttemptedRoomRestoreRef.current = true;
    const savedRoomId = readSavedActiveRoomId();
    if (!savedRoomId) return;
    void import('../utils/multiplayerRooms').then(({ fetchMultiplayerRoomById }) =>
      fetchMultiplayerRoomById(savedRoomId).then(room => {
        if (room && room.status !== 'FINISHED' && room.memberUids.includes(authUser.uid)) {
          lastHydratedVersionRef.current = 0;
          hostStateVersionRef.current = room.stateVersion;
          setActiveRoomId(room.roomId);
          setActiveRoom(room);
        } else {
          writeSavedActiveRoomId(null);
        }
      })
    );
  }, [authReady, authUser, activeRoomId]);

  // Suscripción a Sala Multijugador activa en tiempo real
  useEffect(() => {
    if (!authUser || !activeRoomId) return;
    let active = true;
    let unsub: (() => void) | null = null;
    void import('../utils/multiplayerRooms').then(({ subscribeToRoom }) => {
      if (!active) return;
      unsub = subscribeToRoom(
        activeRoomId,
        room => {
          setActiveRoom(room);
          if (room.status === 'FINISHED') {
            writeSavedActiveRoomId(null);
          }
        },
        () => {}
      );
    });
    return () => {
      active = false;
      unsub?.();
    };
  }, [authUser, activeRoomId]);

  // Auto-lanzamiento y rehidratación para invitados (y anfitrión tras recarga)
  useEffect(() => {
    if (!activeRoom || !authUser) return;
    const amHost = activeRoom.hostUid === authUser.uid;
    if (activeRoom.status === 'WAITING') return;

    let cancelled = false;
    void import('../utils/multiplayerRooms').then(
      ({
        buildSetupRollsForDifficulty,
        parseRoomChatLines,
        rehydrateCharactersFromRoom,
        rehydrateNeighborhoodDecisionFromRoom,
        tileArrayToStateMap
      }) => {
        if (cancelled) return;
        const hydratedPlayers = rehydrateCharactersFromRoom(activeRoom.playersSummary);
        const hydratedModal =
          activeRoom.activeModal && activeRoom.activeModal !== 'NONE'
            ? (activeRoom.activeModal as GameEngineState['activeModal'])
            : null;
        const hydratedChats =
          activeRoom.recentChats.length > 0
            ? parseRoomChatLines(activeRoom.recentChats, hydratedPlayers, activeRoom.round)
            : undefined;

        if (state.phase === 'TITLE' || state.phase === 'SETUP') {
          const roster = activeRoom.playersSummary.map(ps => ({
            baseCharId: ps.id,
            controller: ps.controller
          }));
          const rolls = buildSetupRollsForDifficulty(activeRoom.difficulty, activeRoom.rulesetMode);
          lastHydratedVersionRef.current = activeRoom.stateVersion;
          if (amHost) {
            hostStateVersionRef.current = activeRoom.stateVersion;
          }
          finalizeSetup(roster, rolls, {
            multiplayerRoomId: activeRoom.roomId,
            multiplayerRoomCode: activeRoom.roomCode
          });
          hydrateMultiplayerState({
            phase: activeRoom.phase,
            round: activeRoom.round,
            activePlayerIndex: activeRoom.activePlayerIndex,
            currentDiceRoll: activeRoom.currentDiceRoll || null,
            players: hydratedPlayers,
            speculators: activeRoom.speculatorsSummary,
            tileStates: tileArrayToStateMap(activeRoom.tileStates),
            gameResult: activeRoom.gameResult === 'NONE' ? undefined : activeRoom.gameResult,
            gameResultDetails: activeRoom.gameResultDetails,
            multiplayerRoomId: activeRoom.roomId,
            multiplayerRoomCode: activeRoom.roomCode,
            difficulty: activeRoom.difficulty,
            rulesetMode: activeRoom.rulesetMode,
            activeModal: hydratedModal,
            currentGlobalCardId: activeRoom.currentGlobalCardId || null,
            currentSituationCardId: activeRoom.currentSituationCardId || null,
            weatherMode: activeRoom.weatherMode,
            weatherIntensity: activeRoom.weatherIntensityPct / 100,
            activeCrisisId: activeRoom.activeCrisisId,
            activeCrisisTurns: activeRoom.activeCrisisTurns,
            activeDecisionId: activeRoom.activeDecisionId,
            activeDecisionVotesCount: activeRoom.activeDecisionVotesCount,
            neighborhoodDecision: rehydrateNeighborhoodDecisionFromRoom(activeRoom),
            activeWeatherEvent: activeRoom.activeWeatherEvent ?? null,
            turnsSinceLastWeatherEvent: activeRoom.turnsSinceLastWeatherEvent ?? 0,
            lastWeatherKind: activeRoom.lastWeatherKind ?? null,
            turnsSinceLastCrisis: activeRoom.turnsSinceLastCrisis ?? 0,
            lastCrisisId: activeRoom.lastCrisisId ?? '',
            weatherEventFrequencyMultiplier: activeRoom.weatherEventFrequencyMultiplier ?? 1,
            weatherMinCooldownTurns: activeRoom.weatherMinCooldownTurns ?? 2,
            recentChats: hydratedChats
          });
          onRoomHydratedCloseLobby();
          return;
        }

        if (amHost) return;

        if (
          state.multiplayerRoomId === activeRoom.roomId &&
          activeRoom.stateVersion > lastHydratedVersionRef.current
        ) {
          lastHydratedVersionRef.current = activeRoom.stateVersion;
          hydrateMultiplayerState({
            phase: activeRoom.phase,
            round: activeRoom.round,
            activePlayerIndex: activeRoom.activePlayerIndex,
            currentDiceRoll: activeRoom.currentDiceRoll || null,
            players: hydratedPlayers,
            speculators: activeRoom.speculatorsSummary,
            tileStates: tileArrayToStateMap(activeRoom.tileStates),
            gameResult: activeRoom.gameResult === 'NONE' ? undefined : activeRoom.gameResult,
            gameResultDetails: activeRoom.gameResultDetails,
            multiplayerRoomId: activeRoom.roomId,
            multiplayerRoomCode: activeRoom.roomCode,
            difficulty: activeRoom.difficulty,
            rulesetMode: activeRoom.rulesetMode,
            activeModal: hydratedModal,
            currentGlobalCardId: activeRoom.currentGlobalCardId || null,
            currentSituationCardId: activeRoom.currentSituationCardId || null,
            weatherMode: activeRoom.weatherMode,
            weatherIntensity: activeRoom.weatherIntensityPct / 100,
            activeCrisisId: activeRoom.activeCrisisId,
            activeCrisisTurns: activeRoom.activeCrisisTurns,
            activeDecisionId: activeRoom.activeDecisionId,
            activeDecisionVotesCount: activeRoom.activeDecisionVotesCount,
            neighborhoodDecision: rehydrateNeighborhoodDecisionFromRoom(activeRoom),
            activeWeatherEvent: activeRoom.activeWeatherEvent ?? null,
            turnsSinceLastWeatherEvent: activeRoom.turnsSinceLastWeatherEvent ?? 0,
            lastWeatherKind: activeRoom.lastWeatherKind ?? null,
            turnsSinceLastCrisis: activeRoom.turnsSinceLastCrisis ?? 0,
            lastCrisisId: activeRoom.lastCrisisId ?? '',
            weatherEventFrequencyMultiplier: activeRoom.weatherEventFrequencyMultiplier ?? 1,
            weatherMinCooldownTurns: activeRoom.weatherMinCooldownTurns ?? 2,
            recentChats: hydratedChats
          });
        }
      }
    );

    return () => {
      cancelled = true;
    };
  }, [
    activeRoom,
    authUser,
    state.phase,
    state.multiplayerRoomId,
    finalizeSetup,
    hydrateMultiplayerState,
    onRoomHydratedCloseLobby
  ]);

  // Detección de cambio de anfitrión en vivo + aviso informativo
  useEffect(() => {
    if (!activeRoom) {
      prevHostUidRef.current = null;
      reclaimSentForHostRef.current = null;
      return;
    }
    if (prevHostUidRef.current && prevHostUidRef.current !== activeRoom.hostUid) {
      const nextHostMember = activeRoom.members.find(m => m.uid === activeRoom.hostUid);
      const nextLabel = nextHostMember?.displayAlias || 'Comunidad';
      setHostMigrationNotice(
        authUser && activeRoom.hostUid === authUser.uid
          ? t('multiplayer.hostMigratedSelf', {
              defaultValue: 'Asumiste la autoridad de anfitrión tras la desconexión del anterior.'
            })
          : t('multiplayer.hostMigratedBanner', {
              host: nextLabel,
              defaultValue: `Migración de anfitrión completada: ahora coordina ${nextLabel}.`
            })
      );
      reclaimSentForHostRef.current = null;
    }
    prevHostUidRef.current = activeRoom.hostUid;
  }, [activeRoom, authUser, t]);

  useEffect(() => {
    if (!hostMigrationNotice) return;
    const timer = window.setTimeout(() => setHostMigrationNotice(null), 5500);
    return () => window.clearTimeout(timer);
  }, [hostMigrationNotice]);

  // Latido (Heartbeat) periódico del Anfitrión cada 10s
  useEffect(() => {
    if (!isRoomHost || !activeRoom || activeRoom.status === 'FINISHED' || !isOnline) return;
    const timer = window.setInterval(() => {
      void import('../utils/multiplayerRooms').then(({ sendRoomHostHeartbeat }) =>
        sendRoomHostHeartbeat(activeRoom.roomId).catch(() => {})
      );
    }, HOST_HEARTBEAT_INTERVAL_MS);
    return () => window.clearInterval(timer);
  }, [isRoomHost, activeRoom?.roomId, activeRoom?.status, isOnline]);

  // Vigilante determinista de migración de anfitrión cuando el heartbeat supera 25s
  useEffect(() => {
    if (!activeRoom || !authUser || isRoomHost || activeRoom.status === 'FINISHED' || !isOnline) {
      return;
    }
    const checkAndClaim = () => {
      if (claimingHostRef.current) return;
      void import('../utils/multiplayerRooms').then(
        ({ claimRoomHostTakeover, electNextHostUid, isHostHeartbeatStale }) => {
          if (claimingHostRef.current) return;
          if (!isHostHeartbeatStale(activeRoom)) return;
          const elected = electNextHostUid(activeRoom);
          if (elected !== authUser.uid) return;
          claimingHostRef.current = true;
          void claimRoomHostTakeover(activeRoom, authUser.uid)
            .then(updated => {
              hostStateVersionRef.current = updated.stateVersion;
              lastSyncedFingerprintRef.current = '';
              disconnectedOverrideRef.current = updated.disconnectedUids;
              const prevHostMember = activeRoom.members.find(m => m.uid === activeRoom.hostUid);
              if (prevHostMember) {
                setPlayerControllerById(prevHostMember.characterId, 'BOT');
              }
              setActiveRoom(updated);
            })
            .catch(() => {})
            .finally(() => {
              claimingHostRef.current = false;
            });
        }
      );
    };

    checkAndClaim();
    const timer = window.setInterval(checkAndClaim, 4000);
    return () => window.clearInterval(timer);
  }, [activeRoom, authUser, isRoomHost, isOnline, setPlayerControllerById]);

  // Auto-reclamación de asiento humano si un participante vuelve tras caída temporal
  useEffect(() => {
    if (
      !activeRoom ||
      !authUser ||
      isRoomHost ||
      activeRoom.status !== 'PLAYING' ||
      !activeRoom.disconnectedUids.includes(authUser.uid)
    ) {
      return;
    }
    const hostKey = `${activeRoom.roomId}:${activeRoom.hostUid}`;
    if (reclaimSentForHostRef.current === hostKey) return;
    reclaimSentForHostRef.current = hostKey;
    const member = activeRoom.members.find(m => m.uid === authUser.uid);
    const alias = member?.displayAlias || authUser.displayName || 'Activista';
    void import('../utils/multiplayerRooms').then(({ submitRoomActionIntent }) =>
      submitRoomActionIntent(
        activeRoom.roomId,
        activeRoom.hostUid,
        authUser,
        alias,
        'RECLAIM_SEAT',
        state.round,
        member?.characterId || ''
      ).catch(() => {})
    );
  }, [activeRoom, authUser, isRoomHost, state.round]);

  // Conversión automática a BOT si un miembro abandona la sala en plena partida
  useEffect(() => {
    if (!isRoomHost || !activeRoom || activeRoom.status !== 'PLAYING') return;
    const activeMemberCharIds = new Set(activeRoom.members.map(m => m.characterId));
    const disconnectedCharIds = new Set(
      activeRoom.disconnectedUids
        .map(uid => activeRoom.members.find(m => m.uid === uid)?.characterId)
        .filter((id): id is string => Boolean(id))
    );
    state.players.forEach(p => {
      if (p.controller === 'HUMAN' && (!activeMemberCharIds.has(p.id) || disconnectedCharIds.has(p.id))) {
        setPlayerControllerById(p.id, 'BOT');
      }
    });
  }, [isRoomHost, activeRoom, state.players, setPlayerControllerById]);

  // Sincronización host-autoritativa hacia Firestore cuando cambia el estado relevante de partida
  useEffect(() => {
    if (
      !isRoomHost ||
      !activeRoom ||
      !state.multiplayerRoomId ||
      state.multiplayerRoomId !== activeRoom.roomId ||
      state.phase === 'TITLE' ||
      state.phase === 'SETUP'
    ) {
      return;
    }

    let cancelled = false;
    let timerId: number | undefined;

    void import('../utils/multiplayerRooms').then(
      ({
        serializePlayersSummary,
        serializeRoomChatLine,
        serializeSpeculatorsSummary,
        serializeTilesToArray,
        syncHostGameStateToRoom
      }) => {
        if (cancelled) return;
        const activeDisconnected =
          disconnectedOverrideRef.current ?? activeRoom.disconnectedUids ?? [];

        const fingerprint = JSON.stringify({
          p: state.phase,
          r: state.round,
          a: state.activePlayerIndex,
          d: state.currentDiceRoll ?? 0,
          m: state.activeModal ?? 'NONE',
          gc: state.currentGlobalCard?.id ?? '',
          sc: state.currentSituationCard?.id ?? '',
          wm: state.weatherMode,
          wi: Math.round((state.weatherIntensity ?? 0.85) * 100),
          cr: state.activeCrisis?.id ?? '',
          crt: state.activeCrisis?.turnsRemaining ?? 0,
          nd: state.neighborhoodDecision?.id ?? '',
          ndv: state.neighborhoodDecision?.votesCast.length ?? 0,
          disc: activeDisconnected,
          ch: (state.chatMessages ?? []).slice(-12).map(serializeRoomChatLine),
          pl: serializePlayersSummary(state.players),
          sp: serializeSpeculatorsSummary(state.speculators),
          t: serializeTilesToArray(state.tiles),
          g: state.gameResult ?? 'NONE'
        });

        if (fingerprint === lastSyncedFingerprintRef.current) return;
        lastSyncedFingerprintRef.current = fingerprint;

        timerId = window.setTimeout(() => {
          hostStateVersionRef.current += 1;
          disconnectedOverrideRef.current = null;
          void syncHostGameStateToRoom(
            activeRoom.roomId,
            state,
            hostStateVersionRef.current,
            activeDisconnected
          );
        }, 180);
      }
    );

    return () => {
      cancelled = true;
      if (timerId !== undefined) window.clearTimeout(timerId);
    };
  }, [isRoomHost, activeRoom, state]);

  // Cola de intenciones de jugada/chat que recibe el Anfitrión en tiempo real
  useEffect(() => {
    if (
      !isRoomHost ||
      !activeRoom ||
      activeRoom.status !== 'PLAYING' ||
      !state.multiplayerRoomId ||
      state.multiplayerRoomId !== activeRoom.roomId
    ) {
      return;
    }

    let active = true;
    let unsub: (() => void) | null = null;

    void import('../utils/multiplayerRooms').then(
      ({ markRoomActionProcessed, subscribeToPendingRoomActions }) => {
        if (!active) return;
        unsub = subscribeToPendingRoomActions(
          activeRoom.roomId,
          activeRoom.hostUid,
          actions => {
            actions.forEach(action => {
              if (processedActionIdsRef.current.has(action.actionId)) return;
              processedActionIdsRef.current.add(action.actionId);
              void markRoomActionProcessed(activeRoom.roomId, action.actionId);

              if (action.actionType === 'CHAT') {
                if (action.uid !== authUser?.uid && action.payloadText) {
                  sendCooperativeChat(`${action.displayAlias}: ${action.payloadText}`);
                }
                return;
              }

              if (action.actionType === 'RECLAIM_SEAT') {
                const member = activeRoom.members.find(m => m.uid === action.uid);
                if (member) {
                  disconnectedOverrideRef.current = (activeRoom.disconnectedUids ?? []).filter(
                    uid => uid !== action.uid
                  );
                  setPlayerControllerById(member.characterId, 'HUMAN');
                }
                return;
              }

              const currentOwner = activeRoom.members.find(
                m => m.characterId === state.players[state.activePlayerIndex]?.id
              );
              if (currentOwner && currentOwner.uid !== action.uid) {
                return;
              }

              switch (action.actionType) {
                case 'ROLL_DICE':
                  rollDiceForCurrentPlayer();
                  break;
                case 'UNLOCK_TILE':
                  unlockCurrentTile();
                  break;
                case 'PASS_TILE':
                  passCurrentTile();
                  break;
                case 'TRY_AGORA':
                  tryEnterAgora();
                  break;
                case 'STAY_AGORA':
                  stayInAgora();
                  break;
                case 'RESOLVE_CARD':
                  resolveSituationCard();
                  break;
                case 'ACK_GLOBAL_CARD':
                  acknowledgeGlobalCard();
                  break;
                case 'AGORA_INSURRECTION': {
                  if (
                    action.payloadText === 'HEALTH' ||
                    action.payloadText === 'URBAN' ||
                    action.payloadText === 'KNOWLEDGE' ||
                    action.payloadText === 'ENVIRONMENT'
                  ) {
                    executeInsurrectionForCategory(action.payloadText);
                  }
                  break;
                }
                case 'OPEN_DETENTION_RESCUE':
                  openDetentionRescue();
                  break;
                case 'DETENTION_RESCUE':
                case 'RESCUE_PLAYER': {
                  try {
                    const parsed = JSON.parse(action.payloadText) as {
                      rescuerId?: string;
                      victimId?: string;
                    };
                    if (typeof parsed.rescuerId === 'string' && typeof parsed.victimId === 'string') {
                      rescueDetainedPlayer(parsed.rescuerId, parsed.victimId);
                    }
                  } catch {
                    // Ignorar payload inválido
                  }
                  break;
                }
                case 'TRAGEDY_SELECT': {
                  try {
                    const parsed = JSON.parse(action.payloadText) as unknown;
                    if (Array.isArray(parsed)) {
                      const tileIds = parsed.filter(
                        (id): id is number =>
                          typeof id === 'number' && Number.isInteger(id) && id >= 0 && id < 40
                      );
                      resolveTragedyOfCommons(tileIds);
                    }
                  } catch {
                    // Ignorar payload inválido
                  }
                  break;
                }
                case 'BUREAUCRACY_TRANSFORM': {
                  const tileId = Number(action.payloadText);
                  if (Number.isInteger(tileId) && tileId >= 0 && tileId < 40) {
                    executeBureaucracy(tileId);
                  }
                  break;
                }
                case 'CROWDFUND_DONATE': {
                  try {
                    const parsed = JSON.parse(action.payloadText) as {
                      targetPlayerId?: string;
                      amount?: number;
                    };
                    if (
                      typeof parsed.targetPlayerId === 'string' &&
                      typeof parsed.amount === 'number' &&
                      Number.isInteger(parsed.amount) &&
                      parsed.amount >= 1 &&
                      parsed.amount <= 3
                    ) {
                      executeCrowdfunding(parsed.targetPlayerId, parsed.amount);
                    }
                  } catch {
                    // Ignorar payload inválido
                  }
                  break;
                }
                case 'OPEN_NEIGHBORHOOD_DECISION':
                  triggerNeighborhoodDecision();
                  break;
                case 'NEIGHBORHOOD_VOTE':
                  castNeighborhoodVote();
                  break;
                case 'CLOSE_MODAL':
                  closeModal();
                  break;
              }
            });
          },
          () => {}
        );
      }
    );

    return () => {
      active = false;
      unsub?.();
    };
  }, [
    isRoomHost,
    activeRoom,
    authUser?.uid,
    state.multiplayerRoomId,
    state.players,
    state.activePlayerIndex,
    sendCooperativeChat,
    rollDiceForCurrentPlayer,
    unlockCurrentTile,
    passCurrentTile,
    tryEnterAgora,
    stayInAgora,
    resolveSituationCard,
    acknowledgeGlobalCard,
    executeInsurrectionForCategory,
    openDetentionRescue,
    rescueDetainedPlayer,
    resolveTragedyOfCommons,
    executeBureaucracy,
    executeCrowdfunding,
    triggerNeighborhoodDecision,
    castNeighborhoodVote,
    closeModal,
    setPlayerControllerById
  ]);

  const handleCreateMultiplayerRoom = useCallback(
    async (
      alias: string,
      characterId: string,
      difficulty: DifficultyLevel,
      maxPlayers: number,
      isPublic: boolean,
      rulesetMode: RulesetMode = 'EXPANDED'
    ) => {
      if (!authUser) throw new Error(t('errors.signInFirst', 'Inicia sesión con Google primero.'));
      const { createMultiplayerRoom } = await import('../utils/multiplayerRooms');
      const room = await createMultiplayerRoom(
        authUser,
        alias,
        characterId,
        difficulty,
        maxPlayers,
        isPublic,
        rulesetMode
      );
      processedActionIdsRef.current.clear();
      hostStateVersionRef.current = 1;
      lastSyncedFingerprintRef.current = '';
      lastHydratedVersionRef.current = 1;
      writeSavedActiveRoomId(room.roomId);
      setActiveRoomId(room.roomId);
      setActiveRoom(room);
    },
    [authUser, t]
  );

  const handleJoinRoomByCode = useCallback(
    async (code: string, alias: string, characterId: string) => {
      if (!authUser) throw new Error(t('errors.signInFirst', 'Inicia sesión con Google primero.'));
      const { joinMultiplayerRoomByCode } = await import('../utils/multiplayerRooms');
      const room = await joinMultiplayerRoomByCode(authUser, code, alias, characterId);
      processedActionIdsRef.current.clear();
      lastHydratedVersionRef.current = 0;
      writeSavedActiveRoomId(room.roomId);
      setActiveRoomId(room.roomId);
      setActiveRoom(room);
    },
    [authUser, t]
  );

  const handleJoinRoomById = useCallback(
    async (roomId: string, alias: string, characterId: string) => {
      if (!authUser) throw new Error(t('errors.signInFirst', 'Inicia sesión con Google primero.'));
      const { joinMultiplayerRoomById } = await import('../utils/multiplayerRooms');
      const room = await joinMultiplayerRoomById(authUser, roomId, alias, characterId);
      processedActionIdsRef.current.clear();
      lastHydratedVersionRef.current = 0;
      writeSavedActiveRoomId(room.roomId);
      setActiveRoomId(room.roomId);
      setActiveRoom(room);
    },
    [authUser, t]
  );

  const handleUpdateRoomMember = useCallback(
    async (characterId: string, ready: boolean) => {
      if (!activeRoom || !authUser) return;
      const { updateRoomMemberSelection } = await import('../utils/multiplayerRooms');
      await updateRoomMemberSelection(activeRoom, authUser.uid, characterId, ready);
    },
    [activeRoom, authUser]
  );

  const handleLeaveMultiplayerRoom = useCallback(async () => {
    if (activeRoom && authUser) {
      const { leaveMultiplayerRoom } = await import('../utils/multiplayerRooms');
      await leaveMultiplayerRoom(activeRoom, authUser.uid);
    }
    writeSavedActiveRoomId(null);
    setActiveRoomId(null);
    setActiveRoom(null);
  }, [activeRoom, authUser]);

  const handleLaunchMultiplayerMatch = useCallback(async () => {
    if (!activeRoom) return;
    const { buildSetupRollsForDifficulty, launchRoomMatchByHost } = await import(
      '../utils/multiplayerRooms'
    );
    const usedIds = new Set(activeRoom.members.map(m => m.characterId));
    const humanRoster = activeRoom.members.map(m => ({
      baseCharId: m.characterId,
      controller: 'HUMAN' as const
    }));
    const botChars = OFFICIAL_CHARACTERS.filter(c => !usedIds.has(c.id)).slice(
      0,
      Math.max(0, 4 - humanRoster.length)
    );
    const fullRoster = [
      ...humanRoster,
      ...botChars.map(c => ({ baseCharId: c.id, controller: 'BOT' as const }))
    ];
    const rolls = buildSetupRollsForDifficulty(activeRoom.difficulty, activeRoom.rulesetMode);
    hostStateVersionRef.current = activeRoom.stateVersion + 1;
    await launchRoomMatchByHost(activeRoom, fullRoster, rolls);
    finalizeSetup(fullRoster, rolls, {
      multiplayerRoomId: activeRoom.roomId,
      multiplayerRoomCode: activeRoom.roomCode
    });
    onRoomHydratedCloseLobby();
  }, [activeRoom, finalizeSetup, onRoomHydratedCloseLobby]);

  const clearActiveRoom = useCallback(() => {
    writeSavedActiveRoomId(null);
    setActiveRoomId(null);
    setActiveRoom(null);
  }, []);

  // Registrar récord en Leaderboard Global y Reto Diario al finalizar la partida (aislando Sandbox)
  useEffect(() => {
    if (state.phase !== 'GAME_OVER' || !state.gameResult) {
      hasRecordedGameOverRef.current = false;
      setSubmissionStatus({ state: 'IDLE' });
      return;
    }

    if (hasRecordedGameOverRef.current) return;
    hasRecordedGameOverRef.current = true;

    if (state.isSandboxSession) {
      setSubmissionStatus({ state: 'IDLE' });
      return;
    }

    const snapshot = buildLeaderboardSnapshotFromMatch(
      cooperativeEfficiency,
      state.gameResult,
      state.round,
      state.players,
      authUser?.displayName || undefined
    );

    if (state.dailyChallengeDate) {
      saveLocalDailyResult(state.dailyChallengeDate, snapshot.efficiencyPct, state.gameResult);
      setLocalDailyBest(loadLocalDailyResult(state.dailyChallengeDate));
    }

    const canSyncNow = Boolean(authUser && authUser.emailVerified);
    const { record } = saveLocalBestRecordIfBetter(snapshot, !canSyncNow);
    setLocalBest(record);

    if (authUser && authUser.emailVerified) {
      setSubmissionStatus({ state: 'SUBMITTING' });
      void Promise.all([import('../utils/leaderboard'), import('../utils/dailyChallenge')])
        .then(([{ submitPersonalBestToLeaderboard }, { submitDailyChallengeScore }]) => {
          const dailyPromise =
            state.dailyChallengeDate && state.seedNumber
              ? submitDailyChallengeScore(
                  authUser,
                  snapshot,
                  state.dailyChallengeDate,
                  state.seedNumber
                ).then(() => refreshDailyLeaderboard())
              : Promise.resolve();

          return Promise.all([submitPersonalBestToLeaderboard(authUser, snapshot), dailyPromise]);
        })
        .then(([res]) => {
          setLocalBest(loadLocalBestRecord());
          if (res.status === 'CREATED' && res.entry) {
            setSubmissionStatus({ state: 'CREATED', entry: res.entry });
          } else if (res.status === 'UPDATED_RECORD' && res.entry) {
            setSubmissionStatus({
              state: 'UPDATED_RECORD',
              entry: res.entry,
              prevEfficiencyPct: res.prevEfficiencyPct ?? 0
            });
          } else if (res.status === 'NOT_HIGHER') {
            setSubmissionStatus({
              state: 'NOT_HIGHER',
              existingBestPct: res.prevEfficiencyPct ?? 0,
              matchPct: snapshot.efficiencyPct
            });
          }
          return refreshLeaderboard();
        })
        .catch(err => {
          setSubmissionStatus({
            state: 'ERROR',
            message:
              err instanceof Error ? err.message : t('errors.syncError', 'Error al sincronizar.')
          });
        });
    } else {
      setSubmissionStatus({ state: 'SAVED_LOCAL_PENDING', record });
    }
  }, [
    state.phase,
    state.gameResult,
    state.isSandboxSession,
    state.dailyChallengeDate,
    state.seedNumber,
    state.round,
    state.players,
    cooperativeEfficiency,
    authUser,
    refreshLeaderboard,
    refreshDailyLeaderboard,
    t
  ]);

  const globalTopEntry = leaderboardEntries[0] ?? null;
  const globalUserRank = useMemo(() => {
    if (!authUser) return null;
    const idx = leaderboardEntries.findIndex(e => e.uid === authUser.uid);
    return idx >= 0 ? idx + 1 : null;
  }, [leaderboardEntries, authUser]);

  return {
    authUser,
    isAuthBusy,
    leaderboardEntries,
    leaderboardLoading,
    leaderboardError,
    localBest,
    submissionStatus,
    globalTopEntry,
    globalUserRank,
    dailyConfig,
    dailyEntries,
    isDailyLoading,
    localDailyBest,
    activeRoom,
    hostMigrationNotice,
    isRoomHost,
    isInMultiplayerMatch,
    isRemoteMultiplayerTurn,
    remoteTurnOwnerName,
    needsSeatReclaim,
    isReclaimingSeat,
    reclaimMySeat,
    emitGuestAction,
    refreshLeaderboard,
    refreshDailyLeaderboard,
    syncPendingLocalRecord,
    handleSignInGoogle,
    handleSignOutGoogle,
    handleCreateMultiplayerRoom,
    handleJoinRoomByCode,
    handleJoinRoomById,
    handleUpdateRoomMember,
    handleLeaveMultiplayerRoom,
    handleLaunchMultiplayerMatch,
    clearActiveRoom
  };
}
