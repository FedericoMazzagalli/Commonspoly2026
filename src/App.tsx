/**
 * @license
 * SPDX-License-Identifier: Apache-2.0
 */

import React, { Suspense, lazy, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { AnimatePresence, MotionConfig } from 'motion/react';
import { useCommonspolyGame } from './store/gameEngine';
import { TitleScreen } from './components/TitleScreen';
import { BoardViewport } from './components/board2d/BoardViewport';
import type { CinemaCameraMode } from './components/hud/CinemaReplayHUD';
import { useKeyboardShortcuts } from './hooks/useKeyboardShortcuts';
import { useOnlineAuthAndRooms } from './hooks/useOnlineAuthAndRooms';
import {
  GoodType,
  SetupInitialRolls,
  Tile,
  TutorialBoardFocus
} from './types/game';
import { playSound } from './utils/audio';
import { resolveWeather } from './utils/weather';
import { computeCooperativeEfficiency } from './utils/cooperativeEfficiency';
import { hydrateBoardFromReplayFrame } from './utils/replay';
import { DEFAULT_WEATHER_ADVANCED_CONFIG } from './utils/weatherSettings';
import {
  computeSpeculatorDangerHeatmap,
  computeSpeculatorTrajectories
} from './utils/economyDebugMetrics';
import {
  CareerMatchStats,
  loadCareerStats,
  recordCompletedMatchStats,
  resetCareerStats
} from './utils/matchHistoryStats';
import {
  BoardPerformanceTelemetry,
  createInitialBoardTelemetry
} from './utils/performanceTelemetry';
import {
  AccessibilitySettings,
  applyAccessibilityDocumentAttributes,
  getAccessibilityPalette,
  loadAccessibilitySettings,
  saveAccessibilitySettings
} from './utils/accessibility';
import {
  BoardOverlaySettings,
  BOARD_OVERLAY_EVENT_KEY,
  getStoredBoardOverlaySettings
} from './utils/boardOverlay';
import { useOnlineStatus } from './hooks/usePWAInstall';
import { PWAUpdateBanner } from './components/hud/PWAUpdateBanner';

const SetupWizard = lazy(() =>
  import('./components/SetupWizard').then(m => ({ default: m.SetupWizard }))
);
const GameOverlayHUD = lazy(() =>
  import('./components/hud/GameOverlayHUD').then(m => ({ default: m.GameOverlayHUD }))
);
const TileInspectorHUD = lazy(() =>
  import('./components/hud/TileInspectorHUD').then(m => ({ default: m.TileInspectorHUD }))
);
const GameOverCinematicOverlay = lazy(() =>
  import('./components/hud/GameOverCinematicOverlay').then(m => ({
    default: m.GameOverCinematicOverlay
  }))
);
const GlobalCardModal = lazy(() =>
  import('./components/modals/GlobalCardModal').then(m => ({ default: m.GlobalCardModal }))
);
const SituationCardModal = lazy(() =>
  import('./components/modals/SituationCardModal').then(m => ({ default: m.SituationCardModal }))
);
const AgoraInsurrectionModal = lazy(() =>
  import('./components/modals/AgoraInsurrectionModal').then(m => ({
    default: m.AgoraInsurrectionModal
  }))
);
const DetentionRescueModal = lazy(() =>
  import('./components/modals/DetentionRescueModal').then(m => ({ default: m.DetentionRescueModal }))
);
const TragedyVoteModal = lazy(() =>
  import('./components/modals/TragedyVoteModal').then(m => ({ default: m.TragedyVoteModal }))
);
const BureaucracyModal = lazy(() =>
  import('./components/modals/BureaucracyModal').then(m => ({ default: m.BureaucracyModal }))
);
const CrowdfundingModal = lazy(() =>
  import('./components/modals/CrowdfundingModal').then(m => ({ default: m.CrowdfundingModal }))
);
const GameOverModal = lazy(() =>
  import('./components/modals/GameOverModal').then(m => ({ default: m.GameOverModal }))
);
const RulesModal = lazy(() =>
  import('./components/modals/RulesModal').then(m => ({ default: m.RulesModal }))
);
const KeyboardShortcutsModal = lazy(() =>
  import('./components/modals/KeyboardShortcutsModal').then(m => ({
    default: m.KeyboardShortcutsModal
  }))
);
const AchievementsModal = lazy(() =>
  import('./components/modals/AchievementsModal').then(m => ({ default: m.AchievementsModal }))
);
const NeighborhoodDecisionModal = lazy(() =>
  import('./components/modals/NeighborhoodDecisionModal').then(m => ({
    default: m.NeighborhoodDecisionModal
  }))
);
const LeaderboardModal = lazy(() =>
  import('./components/modals/LeaderboardModal').then(m => ({ default: m.LeaderboardModal }))
);
const WeatherSettingsModal = lazy(() =>
  import('./components/modals/WeatherSettingsModal').then(m => ({ default: m.WeatherSettingsModal }))
);
const CareerStatsModal = lazy(() =>
  import('./components/modals/CareerStatsModal').then(m => ({ default: m.CareerStatsModal }))
);
const AccessibilityModal = lazy(() =>
  import('./components/modals/AccessibilityModal').then(m => ({ default: m.AccessibilityModal }))
);
const MultiplayerLobbyModal = lazy(() =>
  import('./components/modals/MultiplayerLobbyModal').then(m => ({
    default: m.MultiplayerLobbyModal
  }))
);
const CinemaReplayHUD = lazy(() =>
  import('./components/hud/CinemaReplayHUD').then(m => ({ default: m.CinemaReplayHUD }))
);
const BoardOverlayModal = lazy(() =>
  import('./components/modals/BoardOverlayModal').then(m => ({ default: m.BoardOverlayModal }))
);
const GameMasterConsoleModal = lazy(() =>
  import('./components/modals/GameMasterConsoleModal').then(m => ({
    default: m.GameMasterConsoleModal
  }))
);

// Multiplayer chat serialization/parsing lives in ./utils/multiplayerRooms

export default function App() {
  const {
    state,
    savedGameMeta,
    startSetup,
    finalizeSetup,
    rollDiceForCurrentPlayer,
    unlockCurrentTile,
    passCurrentTile,
    passTurnOnTimeout,
    tryEnterAgora,
    stayInAgora,
    executeInsurrectionForCategory,
    acknowledgeGlobalCard,
    resolveSituationCard,
    rescueDetainedPlayer,
    openDetentionRescue,
    resolveTragedyOfCommons,
    executeBureaucracy,
    executeCrowdfunding,
    sendCooperativeChat,
    setCameraMode,
    toggleSound,
    toggleHaptics,
    togglePostProcessing,
    setAmbientMode,
    setWeatherMode,
    setWeatherIntensity,
    setWeatherAdvancedConfig,
    setTimeOfDayMode,
    dismissRecentAchievement,
    resetAchievements,
    closeModal,
    saveGameNow,
    resumeSavedGame,
    pauseToTitle,
    clearSavedGame,
    resetToTitle,
    triggerNeighborhoodDecision,
    castNeighborhoodVote,
    applySandboxMutation,
    simulateDiceRollInSandbox,
    simulateSpeculatorsWaveInSandbox,
    restorePreSandboxState,
    hydrateMultiplayerState,
    setPlayerControllerById,
    toggleAssemblyPause,
    gmTriggerGlobalEvent,
    gmTriggerCrisis,
    gmClearCrisis,
    gmTriggerWeather,
    gmClearWeather,
    gmSetTileState,
    gmManageTurnTimer,
    canRestoreSandbox
  } = useCommonspolyGame();

  const isOnline = useOnlineStatus();
  const [accessibilitySettings, setAccessibilitySettings] = useState<AccessibilitySettings>(() =>
    loadAccessibilitySettings()
  );
  const [showAccessibility, setShowAccessibility] = useState(false);
  const [showMultiplayerLobby, setShowMultiplayerLobby] = useState(false);
  const [boardOverlaySettings, setBoardOverlaySettings] = useState<BoardOverlaySettings>(() =>
    getStoredBoardOverlaySettings()
  );
  const [showBoardOverlayModal, setShowBoardOverlayModal] = useState(false);

  useEffect(() => {
    const handleOverlayChange = (e: Event) => {
      const customEv = e as CustomEvent<BoardOverlaySettings>;
      if (customEv.detail) {
        setBoardOverlaySettings(customEv.detail);
      }
    };
    window.addEventListener(BOARD_OVERLAY_EVENT_KEY, handleOverlayChange);
    return () => window.removeEventListener(BOARD_OVERLAY_EVENT_KEY, handleOverlayChange);
  }, []);

  const [showRules, setShowRules] = useState(false);
  const [showShortcuts, setShowShortcuts] = useState(false);
  const [showAchievements, setShowAchievements] = useState(false);
  const [showLeaderboard, setShowLeaderboard] = useState(false);
  const [showWeatherSettings, setShowWeatherSettings] = useState(false);
  const [showCareerStats, setShowCareerStats] = useState(false);
  const [showGameMasterConsole, setShowGameMasterConsole] = useState(false);
  const [careerStats, setCareerStats] = useState<CareerMatchStats>(() => loadCareerStats());
  const [isGameHistoryOpen, setIsGameHistoryOpen] = useState(false);
  const [isEvolutionOpen, setIsEvolutionOpen] = useState(false);
  const [showPerformanceMonitor, setShowPerformanceMonitor] = useState(false);
  const [showEconomyDebug, setShowEconomyDebug] = useState(false);
  const [isSpeculatorHeatmapEnabled, setIsSpeculatorHeatmapEnabled] = useState(true);
  const [isSpeculatorTrajectoriesEnabled, setIsSpeculatorTrajectoriesEnabled] = useState(true);
  const boardTelemetryRef = useRef<BoardPerformanceTelemetry>(createInitialBoardTelemetry());
  const [isDockCollapsed, setIsDockCollapsed] = useState(false);
  const [tutorialOpenOverride, setTutorialOpenOverride] = useState<boolean | undefined>(undefined);
  const [isTutorialOverlayVisible, setIsTutorialOverlayVisible] = useState(false);
  const [tutorialBoardFocus, setTutorialBoardFocus] = useState<TutorialBoardFocus>('NONE');
  const [showGameOverSummary, setShowGameOverSummary] = useState(false);
  const [inspectedTileId, setInspectedTileId] = useState<number | null>(null);
  const [isCinemaMode, setIsCinemaMode] = useState(false);
  const [cinemaFrameIndex, setCinemaFrameIndex] = useState(0);
  const [isCinemaPlaying, setIsCinemaPlaying] = useState(false);
  const [cinemaSpeed, setCinemaSpeed] = useState(1);
  const [cinemaCameraMode, setCinemaCameraMode] = useState<CinemaCameraMode>('FOLLOW');
  const hasRecordedCareerStatsRef = useRef(false);

  const cooperativeEfficiency = useMemo(
    () =>
      computeCooperativeEfficiency(
        state.tiles,
        state.playerStats,
        state.round,
        state.gameResult
      ),
    [state.tiles, state.playerStats, state.round, state.gameResult]
  );

  const handleRoomHydratedCloseLobby = useCallback(() => {
    setShowMultiplayerLobby(false);
  }, []);

  const {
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
  } = useOnlineAuthAndRooms({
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
    onRoomHydratedCloseLobby: handleRoomHydratedCloseLobby
  });

  useEffect(() => {
    applyAccessibilityDocumentAttributes(accessibilitySettings);
    saveAccessibilitySettings(accessibilitySettings);
  }, [accessibilitySettings]);

  const inspectedTile: Tile | null =
    inspectedTileId !== null
      ? (state.tiles.find(t => t.id === inspectedTileId) ?? null)
      : null;

  const closeAllAppPanels = (except?: 'history' | 'evolution' | 'perf' | 'debug') => {
    if (except !== 'history') setIsGameHistoryOpen(false);
    if (except !== 'evolution') setIsEvolutionOpen(false);
    if (except !== 'perf') setShowPerformanceMonitor(false);
    if (except !== 'debug') setShowEconomyDebug(false);
  };

  const handleToggleGameHistory = () => {
    setIsGameHistoryOpen(prev => {
      const next = !prev;
      if (next) closeAllAppPanels('history');
      return next;
    });
  };

  const handleToggleEvolution = () => {
    setIsEvolutionOpen(prev => {
      const next = !prev;
      if (next) closeAllAppPanels('evolution');
      return next;
    });
  };

  const handleTogglePerformanceMonitor = () => {
    setShowPerformanceMonitor(prev => {
      const next = !prev;
      if (next) closeAllAppPanels('perf');
      return next;
    });
  };

  const handleToggleEconomyDebug = () => {
    setShowEconomyDebug(prev => {
      const next = !prev;
      if (next) closeAllAppPanels('debug');
      return next;
    });
  };

  const replayFrames = state.replayFrames ?? [];
  const activeReplayFrame =
    isCinemaMode && replayFrames.length > 0
      ? (replayFrames[Math.min(cinemaFrameIndex, replayFrames.length - 1)] ?? null)
      : null;

  const cinemaBoardData = useMemo(() => {
    if (!activeReplayFrame) return null;
    return hydrateBoardFromReplayFrame(state, activeReplayFrame);
  }, [activeReplayFrame, state]);

  const speculatorHeatmap = useMemo(() => {
    if (
      !showEconomyDebug ||
      !isSpeculatorHeatmapEnabled ||
      isCinemaMode ||
      state.phase === 'TITLE' ||
      state.phase === 'SETUP' ||
      state.phase === 'GAME_OVER'
    ) {
      return null;
    }
    return computeSpeculatorDangerHeatmap(state);
  }, [
    showEconomyDebug,
    isSpeculatorHeatmapEnabled,
    isCinemaMode,
    state.phase,
    state.tiles,
    state.speculators,
    state.players,
    state.probabilitySandbox
  ]);

  const speculatorTrajectories = useMemo(() => {
    if (
      !showEconomyDebug ||
      !isSpeculatorTrajectoriesEnabled ||
      isCinemaMode ||
      state.phase === 'TITLE' ||
      state.phase === 'SETUP' ||
      state.phase === 'GAME_OVER'
    ) {
      return null;
    }
    return computeSpeculatorTrajectories(state);
  }, [
    showEconomyDebug,
    isSpeculatorTrajectoriesEnabled,
    isCinemaMode,
    state.phase,
    state.tiles,
    state.speculators,
    state.players,
    state.probabilitySandbox
  ]);

  const openCinemaMode = useCallback(() => {
    if (replayFrames.length === 0) return;
    const startIdx = replayFrames.length > 8 ? replayFrames.length - 8 : 0;
    setCinemaFrameIndex(startIdx);
    setIsCinemaPlaying(replayFrames.length > 1);
    setCinemaCameraMode('FOLLOW');
    setInspectedTileId(null);
    setIsGameHistoryOpen(false);
    setIsEvolutionOpen(false);
    setIsCinemaMode(true);
  }, [replayFrames.length]);

  const closeCinemaMode = useCallback(() => {
    setIsCinemaPlaying(false);
    setIsCinemaMode(false);
  }, []);

  const toggleCinemaMode = useCallback(() => {
    if (isCinemaMode) {
      closeCinemaMode();
    } else {
      openCinemaMode();
    }
  }, [isCinemaMode, closeCinemaMode, openCinemaMode]);

  const handleActionRollDice = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('ROLL_DICE');
      return;
    }
    rollDiceForCurrentPlayer();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, rollDiceForCurrentPlayer]);

  const handleActionUnlockTile = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('UNLOCK_TILE');
      return;
    }
    unlockCurrentTile();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, unlockCurrentTile]);

  const handleActionPassTile = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('PASS_TILE');
      return;
    }
    passCurrentTile();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, passCurrentTile]);

  const handleActionTryEnterAgora = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('TRY_AGORA');
      return;
    }
    tryEnterAgora();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, tryEnterAgora]);

  const handleActionStayInAgora = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('STAY_AGORA');
      return;
    }
    stayInAgora();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, stayInAgora]);

  const handleActionResolveSituationCard = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('RESOLVE_CARD');
      return;
    }
    resolveSituationCard();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, resolveSituationCard]);

  const handleActionSendChat = useCallback(
    (text: string, votingContext?: string) => {
      if (isInMultiplayerMatch && !isRoomHost) {
        emitGuestAction('CHAT', text);
      }
      sendCooperativeChat(text, votingContext);
    },
    [isInMultiplayerMatch, isRoomHost, emitGuestAction, sendCooperativeChat]
  );

  const handleActionAcknowledgeGlobalCard = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('ACK_GLOBAL_CARD');
      return;
    }
    acknowledgeGlobalCard();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, acknowledgeGlobalCard]);

  const handleActionAgoraInsurrection = useCallback(
    (category: GoodType) => {
      if (isRemoteMultiplayerTurn) return;
      if (isInMultiplayerMatch && !isRoomHost) {
        emitGuestAction('AGORA_INSURRECTION', category);
        return;
      }
      executeInsurrectionForCategory(category);
    },
    [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, executeInsurrectionForCategory]
  );

  const handleActionOpenDetentionRescue = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('OPEN_DETENTION_RESCUE');
      return;
    }
    openDetentionRescue();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, openDetentionRescue]);

  const handleActionDetentionRescue = useCallback(
    (rescuerId: string, victimId: string) => {
      if (isRemoteMultiplayerTurn) return;
      if (isInMultiplayerMatch && !isRoomHost) {
        emitGuestAction('DETENTION_RESCUE', JSON.stringify({ rescuerId, victimId }));
        return;
      }
      rescueDetainedPlayer(rescuerId, victimId);
    },
    [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, rescueDetainedPlayer]
  );

  const handleActionTragedySelect = useCallback(
    (tileIds: number[]) => {
      if (isRemoteMultiplayerTurn) return;
      if (isInMultiplayerMatch && !isRoomHost) {
        emitGuestAction('TRAGEDY_SELECT', JSON.stringify(tileIds));
        return;
      }
      resolveTragedyOfCommons(tileIds);
    },
    [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, resolveTragedyOfCommons]
  );

  const handleActionBureaucracy = useCallback(
    (tileId: number) => {
      if (isRemoteMultiplayerTurn) return;
      if (isInMultiplayerMatch && !isRoomHost) {
        emitGuestAction('BUREAUCRACY_TRANSFORM', String(tileId));
        return;
      }
      executeBureaucracy(tileId);
    },
    [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, executeBureaucracy]
  );

  const handleActionCrowdfunding = useCallback(
    (targetPlayerId: string, amount: number) => {
      if (isRemoteMultiplayerTurn) return;
      if (isInMultiplayerMatch && !isRoomHost) {
        emitGuestAction('CROWDFUND_DONATE', JSON.stringify({ targetPlayerId, amount }));
        return;
      }
      executeCrowdfunding(targetPlayerId, amount);
    },
    [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, executeCrowdfunding]
  );

  const handleActionTriggerNeighborhoodDecision = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('OPEN_NEIGHBORHOOD_DECISION');
      return;
    }
    triggerNeighborhoodDecision();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, triggerNeighborhoodDecision]);

  const handleActionCastNeighborhoodVote = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('NEIGHBORHOOD_VOTE');
      return;
    }
    castNeighborhoodVote();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, castNeighborhoodVote]);

  const handleActionCloseModal = useCallback(() => {
    if (isRemoteMultiplayerTurn) return;
    if (isInMultiplayerMatch && !isRoomHost) {
      emitGuestAction('CLOSE_MODAL');
      return;
    }
    closeModal();
  }, [isRemoteMultiplayerTurn, isInMultiplayerMatch, isRoomHost, emitGuestAction, closeModal]);

  // Gestor global de atajos de teclado ('R', 'D', 'P', 'A', '1-3', 'M', 'H', 'G', 'V', 'C', 'L', 'B', '?', 'Esc')
  useKeyboardShortcuts({
    state,
    isShortcutsOpen: showShortcuts,
    isRulesOpen: showRules,
    isAchievementsOpen: showAchievements,
    isLeaderboardOpen: showLeaderboard,
    isWeatherSettingsOpen: showWeatherSettings,
    isCareerStatsOpen: showCareerStats,
    isAccessibilityOpen: showAccessibility,
    isMultiplayerOpen: showMultiplayerLobby,
    isRemoteMultiplayerTurn,
    isTutorialOpen: isTutorialOverlayVisible,
    isGameHistoryOpen,
    isEvolutionOpen,
    isPerformanceMonitorOpen: showPerformanceMonitor,
    isEconomyDebugOpen: showEconomyDebug,
    isCinemaMode,
    isTileInspectorOpen: inspectedTile !== null,
    showGameOverSummary,
    onRollDice: handleActionRollDice,
    onUnlockTile: handleActionUnlockTile,
    onPassTile: handleActionPassTile,
    onTryEnterAgora: handleActionTryEnterAgora,
    onAcknowledgeGlobalCard: handleActionAcknowledgeGlobalCard,
    onResolveSituationCard: handleActionResolveSituationCard,
    onCloseActiveModal: handleActionCloseModal,
    onSetCameraMode: setCameraMode,
    onToggleSound: toggleSound,
    onToggleDock: () => setIsDockCollapsed(prev => !prev),
    onToggleGameHistory: handleToggleGameHistory,
    onCloseGameHistory: () => setIsGameHistoryOpen(false),
    onToggleEvolution: handleToggleEvolution,
    onCloseEvolution: () => setIsEvolutionOpen(false),
    onTogglePerformanceMonitor: handleTogglePerformanceMonitor,
    onClosePerformanceMonitor: () => setShowPerformanceMonitor(false),
    onToggleEconomyDebug: handleToggleEconomyDebug,
    onCloseEconomyDebug: () => setShowEconomyDebug(false),
    onCloseTileInspector: () => setInspectedTileId(null),
    onToggleRules: () => setShowRules(prev => !prev),
    onCloseRules: () => setShowRules(false),
    onToggleAchievements: () => setShowAchievements(prev => !prev),
    onCloseAchievements: () => setShowAchievements(false),
    onCloseLeaderboard: () => setShowLeaderboard(false),
    onCloseWeatherSettings: () => setShowWeatherSettings(false),
    onCloseCareerStats: () => setShowCareerStats(false),
    onCloseAccessibility: () => setShowAccessibility(false),
    onCloseMultiplayer: () => setShowMultiplayerLobby(false),
    onToggleShortcuts: () => setShowShortcuts(prev => !prev),
    onCloseShortcuts: () => setShowShortcuts(false),
    onCloseGameOverSummary: () => setShowGameOverSummary(false),
    onToggleTutorial: () => setTutorialOpenOverride(isTutorialOverlayVisible ? false : true),
    onToggleCinemaMode: toggleCinemaMode,
    onCloseCinemaMode: closeCinemaMode
  });

  // Limpiar inspector, tutorial y Modo Cine al volver al título o configuración
  useEffect(() => {
    if (state.phase === 'TITLE' || state.phase === 'SETUP') {
      setInspectedTileId(null);
      setIsEvolutionOpen(false);
      setIsCinemaMode(false);
      setIsCinemaPlaying(false);
      setTutorialOpenOverride(undefined);
      setIsTutorialOverlayVisible(false);
      setTutorialBoardFocus('NONE');
      setShowEconomyDebug(false);
      setShowGameMasterConsole(false);
    }
  }, [state.phase]);

  // Al entrar en GAME_OVER, mostrar primero 4.2s de vuelo cinematográfico y partículas antes del modal resumen
  useEffect(() => {
    if (state.phase === 'GAME_OVER') {
      setShowGameOverSummary(false);
      setInspectedTileId(null);
      const timer = window.setTimeout(() => {
        setShowGameOverSummary(true);
      }, 4200);
      return () => window.clearTimeout(timer);
    } else {
      setShowGameOverSummary(false);
    }
  }, [state.phase]);

  // Acción de partida rápida
  const handleQuickStart = () => {
    try {
      localStorage.removeItem('commonspoly_tutorial_dismissed_v2');
    } catch {
      // Ignorar en navegadores con almacenamiento restringido
    }
    setTutorialOpenOverride(undefined);

    const quickRolls: SetupInitialRolls = {
      health: 3,
      urban: 3,
      knowledge: 4,
      environment: 4,
      totalSum: 14,
      difficulty: 'EN_TRANSICION',
      speculatorsCount: 2,
      rulesetMode: 'OFFICIAL',
      hasGameMaster: false
    };

    finalizeSetup(
      [
        { baseCharId: 'carolina', controller: 'HUMAN' },
        { baseCharId: 'chelsea', controller: 'BOT' },
        { baseCharId: 'moha', controller: 'BOT' },
        { baseCharId: 'yayo', controller: 'BOT' }
      ],
      quickRolls
    );
  };

  // Lanzar Reto Diario Determinista por Semilla UTC
  const handleStartDailyChallenge = useCallback(() => {
    try {
      localStorage.removeItem('commonspoly_tutorial_dismissed_v2');
    } catch {
      // Ignorar
    }
    setTutorialOpenOverride(undefined);
    setShowLeaderboard(false);
    finalizeSetup(dailyConfig.roster, dailyConfig.rolls, {
      seedNumber: dailyConfig.seedNumber,
      dailyChallengeDate: dailyConfig.challengeDate
    });
    setWeatherMode(dailyConfig.weatherMode);
  }, [dailyConfig, finalizeSetup, setWeatherMode]);

  const handleExitToTitle = useCallback(() => {
    clearActiveRoom();
    resetToTitle();
  }, [clearActiveRoom, resetToTitle]);

  const activePlayer = state.players[state.activePlayerIndex];
  const detainedPlayer = state.players.find(p => p.isDetained);

  // Actualizar estadísticas acumuladas locales de carrera al finalizar partida (aislando Sandbox)
  useEffect(() => {
    if (state.phase !== 'GAME_OVER' || !state.gameResult) {
      hasRecordedCareerStatsRef.current = false;
      return;
    }
    if (hasRecordedCareerStatsRef.current) return;
    hasRecordedCareerStatsRef.current = true;
    if (state.isSandboxSession) return;

    const updatedCareer = recordCompletedMatchStats({
      result: state.gameResult,
      round: state.round,
      efficiency: cooperativeEfficiency,
      players: state.players,
      playerStats: state.playerStats,
      setupConfig: state.setupConfig
    });
    setCareerStats(updatedCareer);
  }, [
    state.phase,
    state.gameResult,
    state.isSandboxSession,
    state.round,
    state.players,
    state.playerStats,
    state.setupConfig,
    cooperativeEfficiency
  ]);

  return (
    <MotionConfig reducedMotion={accessibilitySettings.reducedMotionOverride ? 'always' : 'user'}>
    <div className="relative w-full h-[100dvh] overflow-hidden bg-slate-950 font-sans">
      
      {/* 1. BOARD VIEWPORT (3D Three.js con respaldo automático 2D accesible sin WebGL) */}
      <BoardViewport
        tiles={cinemaBoardData ? cinemaBoardData.tiles : state.tiles}
        players={cinemaBoardData ? cinemaBoardData.players : state.players}
        speculators={cinemaBoardData ? cinemaBoardData.speculators : state.speculators}
        activePlayerIndex={
          cinemaBoardData ? cinemaBoardData.activePlayerIndex : state.activePlayerIndex
        }
        currentDiceRoll={
          cinemaBoardData ? cinemaBoardData.currentDiceRoll : state.currentDiceRoll
        }
        cameraMode={isCinemaMode ? cinemaCameraMode : state.cameraMode}
        phase={isCinemaMode ? 'PLAYER_TURN_READY' : state.phase}
        round={cinemaBoardData ? cinemaBoardData.round : state.round}
        gameResult={isCinemaMode ? undefined : state.gameResult}
        cooperativeEfficiency={cooperativeEfficiency.efficiency}
        weatherMode={state.weatherMode}
        weatherIntensity={state.weatherIntensity}
        weatherAdvancedConfig={state.weatherAdvancedConfig}
        activeWeatherEvent={state.activeWeatherEvent}
        timeOfDayMode={state.timeOfDayMode}
        currentGlobalCard={isCinemaMode ? null : state.currentGlobalCard}
        currentSituationCard={isCinemaMode ? null : state.currentSituationCard}
        activeModal={isCinemaMode ? null : state.activeModal}
        neighborhoodDecision={isCinemaMode ? null : state.neighborhoodDecision}
        postProcessingEnabled={state.postProcessingEnabled}
        tutorialFocus={isCinemaMode || state.activeModal ? 'NONE' : tutorialBoardFocus}
        selectedTileId={isCinemaMode ? null : inspectedTileId}
        speculatorHeatmap={speculatorHeatmap}
        speculatorTrajectories={speculatorTrajectories}
        accessibilitySettings={accessibilitySettings}
        boardOverlaySettings={boardOverlaySettings}
        telemetryRef={boardTelemetryRef}
        onTileClick={(tile) => {
          if (isCinemaMode) return;
          playSound.uiClick();
          setInspectedTileId(prev => (prev === tile.id ? null : tile.id));
        }}
      />

      {hostMigrationNotice && (
        <div
          role="status"
          aria-live="polite"
          className="pointer-events-none fixed top-16 inset-x-0 z-[75] flex justify-center px-3"
        >
          <div className="px-4 py-2 rounded-xl bg-teal-950/95 border border-teal-500/60 text-teal-100 text-xs font-bold shadow-xl backdrop-blur-md">
            {hostMigrationNotice}
          </div>
        </div>
      )}

      {/* 2. TITLE SCREEN VIEW */}
      {state.phase === 'TITLE' && (
        <TitleScreen
          onStartSetup={startSetup}
          onQuickStart={handleQuickStart}
          onOpenRules={() => setShowRules(true)}
          onOpenAchievements={() => setShowAchievements(true)}
          onOpenLeaderboard={() => {
            setShowLeaderboard(true);
            void refreshLeaderboard();
            void refreshDailyLeaderboard();
          }}
          onOpenWeatherSettings={() => setShowWeatherSettings(true)}
          onOpenCareerStats={() => setShowCareerStats(true)}
          careerMatchesCount={careerStats.totalMatches}
          careerBestPct={careerStats.totalMatches > 0 ? careerStats.bestEfficiencyPct : null}
          leaderboardTopPct={globalTopEntry?.efficiencyPct ?? null}
          leaderboardCount={leaderboardEntries.length}
          localBestPct={
            authUser && globalUserRank
              ? leaderboardEntries[globalUserRank - 1]?.efficiencyPct ?? localBest?.efficiencyPct ?? null
              : localBest?.efficiencyPct ?? null
          }
          achievementsUnlockedCount={(state.achievements ?? []).filter(a => a.isUnlocked).length}
          achievementsTotalCount={(state.achievements ?? []).length}
          isModalOpen={
            showRules ||
            showShortcuts ||
            showAchievements ||
            showLeaderboard ||
            showWeatherSettings ||
            showCareerStats ||
            showAccessibility ||
            showBoardOverlayModal ||
            showMultiplayerLobby
          }
          soundEnabled={state.soundEnabled}
          onToggleSound={toggleSound}
          savedGameMeta={savedGameMeta}
          onResumeSavedGame={resumeSavedGame}
          onDeleteSavedGame={clearSavedGame}
          dailyConfig={dailyConfig}
          localDailyBest={localDailyBest}
          onStartDailyChallenge={handleStartDailyChallenge}
          onOpenMultiplayer={() => setShowMultiplayerLobby(true)}
          isOnline={isOnline}
          onOpenAccessibility={() => setShowAccessibility(true)}
          onOpenBoardOverlay={() => setShowBoardOverlayModal(true)}
          accessibilityModeLabel={getAccessibilityPalette(accessibilitySettings.colorVisionMode).label}
        />
      )}

      <Suspense fallback={null}>
        {/* 3. SETUP WIZARD VIEW */}
        {state.phase === 'SETUP' && (
          <SetupWizard
            onComplete={finalizeSetup}
            onCancel={pauseToTitle}
          />
        )}

      {/* 4. ACTIVE GAMEPLAY HUD OVERLAY */}
      {state.phase !== 'TITLE' && state.phase !== 'SETUP' && state.phase !== 'GAME_OVER' && !isCinemaMode && (
        <>
          <GameOverlayHUD
            state={state}
            isRulesOpen={showRules}
            isShortcutsOpen={showShortcuts}
            isAchievementsOpen={showAchievements}
            isWeatherSettingsOpen={showWeatherSettings}
            isGameHistoryOpen={isGameHistoryOpen}
            isEvolutionOpen={isEvolutionOpen}
            isDockCollapsed={isDockCollapsed}
            onRollDice={handleActionRollDice}
            onUnlockTile={handleActionUnlockTile}
            onPassTile={handleActionPassTile}
            onTurnTimeout={passTurnOnTimeout}
            onTryEnterAgora={handleActionTryEnterAgora}
            onStayInAgora={handleActionStayInAgora}
            onOpenDetentionRescue={handleActionOpenDetentionRescue}
            onTriggerNeighborhoodDecision={handleActionTriggerNeighborhoodDecision}
            onOpenRules={() => setShowRules(true)}
            onOpenShortcuts={() => setShowShortcuts(true)}
            onOpenAchievements={() => setShowAchievements(true)}
            onDismissRecentAchievement={dismissRecentAchievement}
            onToggleGameHistory={handleToggleGameHistory}
            onCloseGameHistory={() => setIsGameHistoryOpen(false)}
            onToggleEvolution={handleToggleEvolution}
            onCloseEvolution={() => setIsEvolutionOpen(false)}
            onToggleDock={() => setIsDockCollapsed(prev => !prev)}
            isTutorialOpen={tutorialOpenOverride}
            onToggleTutorial={() =>
              setTutorialOpenOverride(isTutorialOverlayVisible ? false : true)
            }
            onCloseTutorial={() => setTutorialOpenOverride(undefined)}
            onTutorialVisibilityChange={(visible) => {
              setIsTutorialOverlayVisible(visible);
              if (visible) {
                closeAllAppPanels();
              }
            }}
            onTutorialBoardFocusChange={setTutorialBoardFocus}
            onSetCameraMode={setCameraMode}
            onToggleSound={toggleSound}
            onToggleHaptics={toggleHaptics}
            onTogglePostProcessing={togglePostProcessing}
            onSetAmbientMode={setAmbientMode}
            onSetWeatherMode={setWeatherMode}
            onSetWeatherIntensity={setWeatherIntensity}
            onSetTimeOfDayMode={setTimeOfDayMode}
            onSendCooperativeChat={handleActionSendChat}
            savedGameMeta={savedGameMeta}
            onSaveGame={saveGameNow}
            onPauseToTitle={pauseToTitle}
            onOpenCinemaMode={openCinemaMode}
            replayFramesCount={replayFrames.length}
            onOpenWeatherSettings={() => setShowWeatherSettings(true)}
            boardTelemetryRef={boardTelemetryRef}
            isPerformanceMonitorOpen={showPerformanceMonitor}
            onTogglePerformanceMonitor={handleTogglePerformanceMonitor}
            onClosePerformanceMonitor={() => setShowPerformanceMonitor(false)}
            isEconomyDebugOpen={showEconomyDebug}
            onToggleEconomyDebug={handleToggleEconomyDebug}
            onCloseEconomyDebug={() => setShowEconomyDebug(false)}
            isSpeculatorHeatmapEnabled={isSpeculatorHeatmapEnabled}
            onToggleSpeculatorHeatmap={() => setIsSpeculatorHeatmapEnabled(prev => !prev)}
            isSpeculatorTrajectoriesEnabled={isSpeculatorTrajectoriesEnabled}
            onToggleSpeculatorTrajectories={() =>
              setIsSpeculatorTrajectoriesEnabled(prev => !prev)
            }
            onSelectTileFromDebug={(tileId) => {
              playSound.uiClick();
              setInspectedTileId(prev => (prev === tileId ? null : tileId));
            }}
            accessibilitySettings={accessibilitySettings}
            onOpenAccessibility={() => setShowAccessibility(true)}
            onOpenBoardOverlay={() => setShowBoardOverlayModal(true)}
            boardOverlayEnabled={boardOverlaySettings.enabled}
            onApplySandboxMutation={applySandboxMutation}
            onSimulateDiceRoll={simulateDiceRollInSandbox}
            onSimulateSpeculatorsTurn={simulateSpeculatorsWaveInSandbox}
            onRestorePreSandbox={restorePreSandboxState}
            canRestoreSandbox={canRestoreSandbox}
            isRemoteMultiplayerTurn={isRemoteMultiplayerTurn}
            remoteTurnOwnerName={remoteTurnOwnerName}
            needsSeatReclaim={needsSeatReclaim}
            isReclaimingSeat={isReclaimingSeat}
            onReclaimSeat={() => void reclaimMySeat()}
            onToggleAssemblyPause={toggleAssemblyPause}
            isGameMasterConsoleOpen={showGameMasterConsole}
            onOpenGameMasterConsole={() => {
              playSound.modalOpen();
              setShowGameMasterConsole(true);
            }}
          />
          <TileInspectorHUD
            tile={state.activeModal ? null : inspectedTile}
            players={state.players}
            speculators={state.speculators}
            activeCrisis={state.activeCrisis}
            activeWeatherEvent={state.activeWeatherEvent}
            accessibilitySettings={accessibilitySettings}
            onClose={() => setInspectedTileId(null)}
          />
        </>
      )}

      {/* 5. MODALES INTERACTIVOS */}
      <AnimatePresence mode="wait">
        {/* Carta Global de la Ronda */}
        {state.activeModal === 'GLOBAL_CARD' && (
          <GlobalCardModal
            key="modal-global-card"
            card={state.currentGlobalCard}
            round={state.round}
            hasGameMaster={state.hasGameMaster}
            onConfirm={handleActionAcknowledgeGlobalCard}
          />
        )}

        {/* Carta de Situación individual */}
        {state.activeModal === 'SITUATION_CARD' && activePlayer && (
          <SituationCardModal
            key="modal-situation-card"
            card={state.currentSituationCard}
            player={activePlayer}
            hasGameMaster={state.hasGameMaster}
            weather={resolveWeather(
              state.tiles,
              state.weatherMode,
              state.weatherIntensity ?? 0.85,
              state.round,
              state.activePlayerIndex,
              state.activeWeatherEvent
            )}
            onConfirm={handleActionResolveSituationCard}
          />
        )}

        {/* Insurrección Colectiva en el Ágora */}
        {state.activeModal === 'AGORA_INSURRECTION' && (
          <AgoraInsurrectionModal
            key="modal-agora-insurrection"
            tiles={state.tiles}
            onSelectCategory={handleActionAgoraInsurrection}
          />
        )}

        {/* Rescate solidario de Detención */}
        {state.activeModal === 'DETENTION_RESCUE' && detainedPlayer && (
          <DetentionRescueModal
            key="modal-detention-rescue"
            detainedPlayer={detainedPlayer}
            allPlayers={state.players}
            onRescue={handleActionDetentionRescue}
            onDismiss={handleActionCloseModal}
          />
        )}

        {/* Tragedia de los Comunes (Privatización obligatoria de 3) */}
        {state.activeModal === 'TRAGEDY_VOTE' && (
          <TragedyVoteModal
            key="modal-tragedy-vote"
            tiles={state.tiles}
            onConfirmPrivatization={handleActionTragedySelect}
          />
        )}

        {/* Gestión Pública en Burocracia (ID 10) */}
        {state.activeModal === 'BUREAUCRACY' && activePlayer && (
          <BureaucracyModal
            key="modal-bureaucracy"
            player={activePlayer}
            tiles={state.tiles}
            onConfirm={handleActionBureaucracy}
            onPass={handleActionCloseModal}
          />
        )}

        {/* Caja Solidaria / Crowdfunding Barrial (ID 38) */}
        {state.activeModal === 'CROWDFUNDING' && activePlayer && (
          <CrowdfundingModal
            key="modal-crowdfunding"
            donor={activePlayer}
            players={state.players}
            onDonate={handleActionCrowdfunding}
            onPass={handleActionCloseModal}
          />
        )}

        {/* Votación In-Situ para Decisión Barrial */}
        {state.activeModal === 'NEIGHBORHOOD_DECISION' && activePlayer && (
          <NeighborhoodDecisionModal
            key="modal-neighborhood-decision"
            decision={state.neighborhoodDecision}
            activePlayer={activePlayer}
            players={state.players}
            tiles={state.tiles}
            onCastVote={handleActionCastNeighborhoodVote}
            onClose={handleActionCloseModal}
          />
        )}
      </AnimatePresence>

      {/* Fin de Juego: Superposición cinematográfica de partículas + Modal Resumen */}
      {state.phase === 'GAME_OVER' && state.gameResult && !isCinemaMode && (
        <>
          <GameOverCinematicOverlay
            result={state.gameResult}
            tiles={state.tiles}
            round={state.round}
            cooperativeEfficiency={cooperativeEfficiency}
            showSummaryModal={showGameOverSummary}
            onToggleSummary={() => setShowGameOverSummary(prev => !prev)}
          />
          <AnimatePresence>
            {showGameOverSummary && (
              <GameOverModal
                key="modal-game-over"
              result={state.gameResult}
              details={state.gameResultDetails}
              round={state.round}
              tiles={state.tiles}
              players={state.players}
              performanceHistory={state.performanceHistory}
              turnHistory={state.turnHistory}
              playerStats={state.playerStats}
              logs={state.logs}
              cooperativeEfficiency={cooperativeEfficiency}
              leaderboardStatus={submissionStatus}
              globalTopEntry={globalTopEntry}
              globalUserRank={globalUserRank}
              authUser={authUser}
              isAuthBusy={isAuthBusy}
              onOpenLeaderboard={() => {
                playSound.modalOpen();
                setShowLeaderboard(true);
              }}
              onSignInAndPublish={() => void handleSignInGoogle()}
              onInspectBoard={() => {
                playSound.uiClick();
                setShowGameOverSummary(false);
              }}
              onOpenCinemaMode={() => {
                playSound.modalOpen();
                openCinemaMode();
              }}
              replayFramesCount={replayFrames.length}
              careerStats={careerStats}
              onOpenCareerStats={() => {
                playSound.modalOpen();
                setShowCareerStats(true);
              }}
              isSandboxSession={state.isSandboxSession}
              dailyChallengeDate={state.dailyChallengeDate}
              onRestart={handleExitToTitle}
              />
            )}
          </AnimatePresence>
        </>
      )}

      {/* 5B. MODO CINE / REPETICIÓN AUTOMÁTICA DE PARTIDA */}
      {isCinemaMode && replayFrames.length > 0 && (
        <CinemaReplayHUD
          frames={replayFrames}
          currentIndex={cinemaFrameIndex}
          onSelectFrame={setCinemaFrameIndex}
          isPlaying={isCinemaPlaying}
          onSetPlaying={setIsCinemaPlaying}
          playbackSpeed={cinemaSpeed}
          onChangeSpeed={setCinemaSpeed}
          cameraMode={cinemaCameraMode}
          onChangeCameraMode={setCinemaCameraMode}
          tiles={state.tiles}
          onExit={closeCinemaMode}
        />
      )}

      {/* Manual de Reglas */}
      <AnimatePresence>
        {showRules && (
          <RulesModal
            key="modal-rules"
            onClose={() => {
              playSound.modalClose();
              setShowRules(false);
            }}
          />
        )}
      </AnimatePresence>

      {/* Guía de Atajos de Teclado Globales */}
      <KeyboardShortcutsModal
        isOpen={showShortcuts}
        onClose={() => {
          playSound.modalClose();
          setShowShortcuts(false);
        }}
      />

      {/* Galería de Logros Locales ('Achievements') */}
      <AchievementsModal
        isOpen={showAchievements}
        achievements={state.achievements ?? []}
        onClose={() => {
          playSound.modalClose();
          setShowAchievements(false);
        }}
        onResetAchievements={resetAchievements}
      />

      {/* Clasificación Global y Reto Diario ('Leaderboard') */}
      <LeaderboardModal
        isOpen={showLeaderboard}
        entries={leaderboardEntries}
        isLoading={leaderboardLoading}
        errorMessage={leaderboardError}
        authUser={authUser}
        isAuthBusy={isAuthBusy}
        localBest={localBest}
        latestMatchEfficiencyPct={
          state.phase === 'GAME_OVER' ? cooperativeEfficiency.efficiencyPct : null
        }
        dailyConfig={dailyConfig}
        dailyEntries={dailyEntries}
        isDailyLoading={isDailyLoading}
        localDailyBestPct={localDailyBest?.efficiencyPct ?? null}
        onStartDailyChallenge={handleStartDailyChallenge}
        onRefreshDaily={() => void refreshDailyLeaderboard()}
        onClose={() => {
          playSound.modalClose();
          setShowLeaderboard(false);
        }}
        onRefresh={() => void refreshLeaderboard()}
        onSignInGoogle={() => void handleSignInGoogle()}
        onSignOut={() => void handleSignOutGoogle()}
        onSyncPendingRecord={
          authUser && localBest?.pendingSync
            ? () => void syncPendingLocalRecord(authUser, localBest)
            : undefined
        }
      />

      {/* Panel de Configuración Avanzada de Clima */}
      <WeatherSettingsModal
        isOpen={showWeatherSettings}
        config={state.weatherAdvancedConfig ?? DEFAULT_WEATHER_ADVANCED_CONFIG}
        weatherMode={state.weatherMode}
        weatherIntensity={state.weatherIntensity ?? 0.85}
        timeOfDayMode={state.timeOfDayMode}
        onUpdateConfig={setWeatherAdvancedConfig}
        onSetWeatherMode={setWeatherMode}
        onSetWeatherIntensity={setWeatherIntensity}
        onSetTimeOfDayMode={setTimeOfDayMode}
        onClose={() => setShowWeatherSettings(false)}
      />

      {/* Estadísticas Acumuladas de Partidas Jugadas */}
      <CareerStatsModal
        isOpen={showCareerStats}
        stats={careerStats}
        onClose={() => setShowCareerStats(false)}
        onResetStats={() => setCareerStats(resetCareerStats())}
      />

      {/* Modal de Accesibilidad y Modos Daltónicos */}
      <AccessibilityModal
        isOpen={showAccessibility}
        settings={accessibilitySettings}
        onUpdateSettings={setAccessibilitySettings}
        onClose={() => setShowAccessibility(false)}
      />

      {/* Modal de Superposición de Lámina del Tablero Original (PDF) */}
      <BoardOverlayModal
        isOpen={showBoardOverlayModal}
        settings={boardOverlaySettings}
        onUpdateSettings={setBoardOverlaySettings}
        onClose={() => setShowBoardOverlayModal(false)}
      />

      {/* Lobby de Salas Multijugador Cooperativas Online */}
      <MultiplayerLobbyModal
        isOpen={showMultiplayerLobby}
        authUser={authUser}
        isAuthBusy={isAuthBusy}
        isOnline={isOnline}
        activeRoom={activeRoom}
        onClose={() => setShowMultiplayerLobby(false)}
        onSignInGoogle={() => void handleSignInGoogle()}
        onCreateRoom={handleCreateMultiplayerRoom}
        onJoinByCode={handleJoinRoomByCode}
        onJoinById={handleJoinRoomById}
        onUpdateMember={handleUpdateRoomMember}
        onLeaveRoom={handleLeaveMultiplayerRoom}
        onLaunchMatch={handleLaunchMultiplayerMatch}
        needsSeatReclaim={needsSeatReclaim}
        isReclaimingSeat={isReclaimingSeat}
        onReclaimSeat={() => void reclaimMySeat()}
      />

      {/* Consola de Game Master / Facilitación */}
      {state.hasGameMaster && (
        <GameMasterConsoleModal
          isOpen={showGameMasterConsole}
          state={state}
          onClose={() => {
            playSound.modalClose();
            setShowGameMasterConsole(false);
          }}
          onToggleAssemblyPause={toggleAssemblyPause}
          onTriggerGlobalEvent={gmTriggerGlobalEvent}
          onTriggerCrisis={gmTriggerCrisis}
          onClearCrisis={gmClearCrisis}
          onTriggerWeather={gmTriggerWeather}
          onClearWeather={gmClearWeather}
          onSetTileState={gmSetTileState}
          onManageTurnTimer={gmManageTurnTimer}
        />
      )}
      </Suspense>

      <PWAUpdateBanner />

    </div>
    </MotionConfig>
  );
}
