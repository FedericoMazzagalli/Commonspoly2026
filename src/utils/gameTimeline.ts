/**
 * gameTimeline.ts
 * Utilidad para extraer, clasificar y ordenar cronológicamente los hitos clave
 * de la partida de Commonspoly a partir de los logs, logros desbloqueados,
 * crisis inesperadas, eventos de asamblea y desenlaces del juego.
 */

import {
  CooperativeAchievement,
  GameEngineState,
  GameLogEntry,
  Tile
} from '../types/game';
import { getCurrentDict, getCurrentLanguage } from '../i18n';
import {
  getLocalizedAchievement,
  getLocalizedActorName,
  getLocalizedLogMessage
} from '../i18n/content';

export type MilestoneCategory =
  | 'ALL'
  | 'TRAGEDY'
  | 'ACHIEVEMENT'
  | 'CRISIS'
  | 'COMMON'
  | 'AGORA'
  | 'DECISION'
  | 'RESCUE'
  | 'CARD'
  | 'GAME_OVER';

export interface GameMilestone {
  id: string;
  category: MilestoneCategory;
  title: string;
  description: string;
  round: number;
  timestamp: string;
  timestampMs: number;
  actor: string;
  actorColor?: string;
  badgeLabel: string;
  badgeClass: string;
  iconType:
    | 'TRAGEDY'
    | 'ACHIEVEMENT'
    | 'CRISIS'
    | 'COMMON'
    | 'AGORA'
    | 'DECISION'
    | 'RESCUE'
    | 'DETENTION'
    | 'CARD'
    | 'VICTORY'
    | 'DRAW'
    | 'DEFEAT';
  impact?: string;
  highlight?: boolean;
}

/**
 * Extrae el timestamp en milisegundos a partir de un identificador de log o fallback.
 */
function extractTimestampMs(id: string, fallbackOffsetMs: number): number {
  const match = id.match(/_(\d{10,14})/);
  if (match && match[1]) {
    const val = parseInt(match[1], 10);
    if (!Number.isNaN(val) && val > 1600000000000) {
      return val;
    }
  }
  return Date.now() - fallbackOffsetMs;
}

/**
 * Analiza un registro de log y determina si representa un hito clave de la partida.
 */
export function extractMilestonesFromGame(
  logs: GameLogEntry[],
  achievements?: CooperativeAchievement[],
  gameResult?: GameEngineState['gameResult'],
  gameResultDetails?: string,
  tiles: Tile[] = []
): GameMilestone[] {
  const milestones: GameMilestone[] = [];
  const processedKeys = new Set<string>();

  const lang = getCurrentLanguage();
  const dict = getCurrentDict();
  const td = dict.timelineData;
  const cd = dict.common;
  const md = dict.modals;
  const hd = dict.hud;
  const tid = dict.toastHud;
  const goodCategoryLabels = {
    HEALTH: cd.health,
    URBAN: cd.urban,
    KNOWLEDGE: cd.knowledge,
    ENVIRONMENT: cd.environment
  };

  // 1. Procesar registros de logs en busca de hitos clave
  logs.forEach((log, idx) => {
    const msgLower = log.message.toLowerCase();
    const localizedMessage = getLocalizedLogMessage(log, tiles, lang, goodCategoryLabels);
    const localizedActor = log.actor ? getLocalizedActorName(log.actor, lang) : '';
    const fallbackMs = (logs.length - idx) * 1500;
    const tsMs = extractTimestampMs(log.id, fallbackMs);

    // A. Tragedia de los Comunes (Inicio o Votación de Sacrificio)
    if (
      log.i18nKey === 'tragedyTriggered' ||
      log.i18nKey === 'tragedySacrificeDone' ||
      msgLower.includes('tragedia de los comunes') ||
      (msgLower.includes('tragedia') && (log.type === 'HAZARD' || log.category === 'HAZARD' || log.cooperativeAction === 'COLLECTIVE_VOTE'))
    ) {
      const isVote =
        log.i18nKey === 'tragedySacrificeDone' ||
        msgLower.includes('sacrificar') ||
        msgLower.includes('consensuó');

      milestones.push({
        id: `m_tragedy_${log.id}`,
        category: 'TRAGEDY',
        title: td.milestoneTragedyTitle,
        description: localizedMessage,
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: localizedActor || td.speculatorsActor,
        actorColor: log.actorColor || '#f43f5e',
        badgeLabel: td.milestoneTragedyBadge.replace('{round}', String(log.round)),
        badgeClass: 'bg-rose-950/80 text-rose-300 border-rose-800/70',
        iconType: 'TRAGEDY',
        impact: isVote ? tid.catHazard : md.tragedyVoteTitle,
        highlight: true
      });
      return;
    }

    // B. Crisis Inesperada
    if (
      log.i18nKey === 'crisisStarted' ||
      log.i18nKey === 'crisisExpired' ||
      msgLower.includes('crisis inesperada') ||
      msgLower.includes('burbuja especulativa') ||
      msgLower.includes('escasez de suministros') ||
      msgLower.includes('patentes digitales') ||
      msgLower.includes('estrés hídrico') ||
      msgLower.includes('inflación general') ||
      msgLower.includes('fondo vecinal de emergencia')
    ) {
      const isOpportunity =
        log.i18nParams?.crisisId === 'CRISIS_SOLIDARITY_SURGE' ||
        msgLower.includes('fondo vecinal') ||
        msgLower.includes('solidaridad imprevista');

      milestones.push({
        id: `m_crisis_${log.id}`,
        category: 'CRISIS',
        title: td.milestoneGlobalCardTitle,
        description: localizedMessage,
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: localizedActor || td.neighborhoodActor,
        actorColor: log.actorColor || (isOpportunity ? '#10b981' : '#f97316'),
        badgeLabel: td.milestoneGlobalCardBadge.replace('{round}', String(log.round)),
        badgeClass: isOpportunity
          ? 'bg-emerald-950/80 text-emerald-300 border-emerald-800/70'
          : 'bg-amber-950/80 text-amber-300 border-amber-800/70',
        iconType: 'CRISIS',
        impact: `${cd.round} ${log.round}`,
        highlight: true
      });
      return;
    }

    // C. Desbloqueo de Logro (desde el log)
    if (
      log.i18nKey === 'achievementUnlocked' ||
      msgLower.includes('logro desbloqueado') ||
      (log.type === 'SUCCESS' && log.category === 'COOPERATIVE' && msgLower.includes('logro'))
    ) {
      milestones.push({
        id: `m_ach_${log.id}`,
        category: 'ACHIEVEMENT',
        title: `${td.milestoneAchievementPrefix} ${md.unlocked}`,
        description: localizedMessage.replace(/^🏆\s*¡?Logro desbloqueado!?\s*/i, ''),
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: localizedActor || td.communityActor,
        actorColor: log.actorColor || '#facc15',
        badgeLabel: md.unlocked,
        badgeClass: 'bg-amber-950/80 text-amber-300 border-amber-700/80',
        iconType: 'ACHIEVEMENT',
        impact: `${cd.round} ${log.round}`,
        highlight: true
      });
      return;
    }

    // D. Ágora Central e Insurrección Colectiva
    if (
      log.cooperativeAction === 'AGORA_INSURRECTION' ||
      log.i18nKey === 'agoraInsurrectionCompleted' ||
      log.i18nKey === 'agoraEntered' ||
      msgLower.includes('insurrección') ||
      msgLower.includes('entró al ágora') ||
      msgLower.includes('asamblea del ágora')
    ) {
      milestones.push({
        id: `m_agora_${log.id}`,
        category: 'AGORA',
        title: td.milestoneAgoraTitle,
        description: localizedMessage,
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: localizedActor || td.communityActor,
        actorColor: log.actorColor || '#c084fc',
        badgeLabel: td.milestoneAgoraBadge.replace('{round}', String(log.round)),
        badgeClass: 'bg-purple-950/80 text-purple-300 border-purple-800/70',
        iconType: 'AGORA',
        impact: tid.catAgora,
        highlight: true
      });
      return;
    }

    // E. Decisiones Barriales y Asambleas
    if (
      log.cooperativeAction === 'COLLECTIVE_VOTE' ||
      log.i18nKey === 'neighborhoodReferendumCalled' ||
      log.i18nKey === 'neighborhoodVoteCast' ||
      log.i18nKey === 'neighborhoodReferendumPassed' ||
      msgLower.includes('decisión barrial') ||
      msgLower.includes('asamblea barrial') ||
      msgLower.includes('votación comunitaria')
    ) {
      milestones.push({
        id: `m_decision_${log.id}`,
        category: 'DECISION',
        title: td.milestoneReferendumTitle,
        description: localizedMessage,
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: localizedActor || td.neighborhoodActor,
        actorColor: log.actorColor || '#38bdf8',
        badgeLabel: td.milestoneReferendumBadge.replace('{round}', String(log.round)),
        badgeClass: 'bg-sky-950/80 text-sky-300 border-sky-800/70',
        iconType: 'DECISION',
        impact: hd.neighborhoodVote,
        highlight: false
      });
      return;
    }

    // F. Comunalizaciones de Gran Impacto (Común o Público)
    if (
      log.cooperativeAction === 'COMMON_UNLOCK' ||
      log.cooperativeAction === 'PUBLIC_UNLOCK' ||
      log.i18nKey === 'commonUnlocked' ||
      log.i18nKey === 'publicUnlocked' ||
      (msgLower.includes('comunaliz') && (log.type === 'SUCCESS' || log.highlight))
    ) {
      const isFullCommon =
        log.cooperativeAction === 'COMMON_UNLOCK' ||
        log.i18nKey === 'commonUnlocked' ||
        msgLower.includes('bien común');
      milestones.push({
        id: `m_common_${log.id}`,
        category: 'COMMON',
        title: isFullCommon ? tid.catCommon : tid.catPublic,
        description: localizedMessage,
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: localizedActor,
        actorColor: log.actorColor || '#10b981',
        badgeLabel: (isFullCommon ? td.milestoneCommonBadge : td.milestonePublicBadge).replace('{round}', String(log.round)),
        badgeClass: isFullCommon
          ? 'bg-emerald-950/80 text-emerald-300 border-emerald-800/70'
          : 'bg-teal-950/80 text-teal-300 border-teal-800/70',
        iconType: 'COMMON',
        impact: isFullCommon ? cd.common : cd.public,
        highlight: isFullCommon
      });
      return;
    }

    // G. Detenciones y Rescates Solidarios
    if (
      log.cooperativeAction === 'RESCUE' ||
      log.i18nKey === 'detentionSent' ||
      log.i18nKey === 'detentionAutoReleased' ||
      log.i18nKey === 'detentionRescued' ||
      log.i18nKey === 'speculatorDetainedPlayer' ||
      msgLower.includes('centro de detención') ||
      msgLower.includes('retenido') ||
      msgLower.includes('rescatado') ||
      msgLower.includes('fianza')
    ) {
      const isRescue =
        log.cooperativeAction === 'RESCUE' ||
        log.i18nKey === 'detentionAutoReleased' ||
        log.i18nKey === 'detentionRescued' ||
        msgLower.includes('rescat') ||
        msgLower.includes('libera');
      milestones.push({
        id: `m_rescue_${log.id}`,
        category: 'RESCUE',
        title: isRescue ? td.milestoneRescueTitle : hd.detainedLabel,
        description: localizedMessage,
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: localizedActor,
        actorColor: log.actorColor || (isRescue ? '#2dd4bf' : '#fb7185'),
        badgeLabel: (isRescue ? td.milestoneRescueBadge : td.milestoneSpecHitBadge).replace('{round}', String(log.round)),
        badgeClass: isRescue
          ? 'bg-teal-950/80 text-teal-300 border-teal-800/70'
          : 'bg-rose-950/80 text-rose-300 border-rose-800/70',
        iconType: isRescue ? 'RESCUE' : 'DETENTION',
        impact: isRescue ? hd.passReward : md.bailOut,
        highlight: isRescue
      });
      return;
    }

    // H. Cartas Globales de Ronda
    if (
      log.category === 'CARD' ||
      log.i18nKey === 'globalCardApplied' ||
      msgLower.includes('carta global')
    ) {
      milestones.push({
        id: `m_card_${log.id}`,
        category: 'CARD',
        title: td.milestoneGlobalCardTitle,
        description: localizedMessage,
        round: log.round,
        timestamp: log.timestamp,
        timestampMs: tsMs,
        actor: td.socialCouncilActor,
        actorColor: '#60a5fa',
        badgeLabel: td.milestoneGlobalCardBadge.replace('{round}', String(log.round)),
        badgeClass: 'bg-blue-950/80 text-blue-300 border-blue-800/70',
        iconType: 'CARD',
        impact: `${cd.round} ${log.round}`
      });
    }
  });

  // 2. Incorporar logros de `achievements` que no hayan sido registrados en logs
  if (achievements && achievements.length > 0) {
    achievements.forEach(ach => {
      if (!ach.isUnlocked) return;
      const localizedAch = getLocalizedAchievement(ach, lang);
      const key = `ach_title_${ach.id}`;
      // Evitar duplicados si ya fue extraído de un log con el mismo título o id
      const alreadyLogged = milestones.some(
        m =>
          m.category === 'ACHIEVEMENT' &&
          (m.description.includes(localizedAch.title) || m.description.includes(ach.title))
      );
      if (alreadyLogged || processedKeys.has(key)) return;
      processedKeys.add(key);

      const tierLabel =
        ach.tier === 'GOLD'
          ? md.tierGold
          : ach.tier === 'SILVER'
          ? md.tierSilver
          : ach.tier === 'BRONZE'
          ? md.tierBronze
          : undefined;
      const achRound = ach.unlockedAtRound ?? 1;
      milestones.push({
        id: `m_ach_state_${ach.id}`,
        category: 'ACHIEVEMENT',
        title: `${td.milestoneAchievementPrefix} ${localizedAch.title}`,
        description: localizedAch.description,
        round: achRound,
        timestamp: `R${achRound}`,
        timestampMs: Date.now() - (20 - achRound) * 60000,
        actor: ach.unlockedByPlayerName || td.communityActor,
        actorColor: ach.unlockedByPlayerColor || '#facc15',
        badgeLabel: tierLabel
          ? `${td.milestoneAchievementTierPrefix} ${tierLabel}`
          : md.unlocked,
        badgeClass: 'bg-amber-950/80 text-amber-300 border-amber-700/80',
        iconType: 'ACHIEVEMENT',
        impact: `${td.milestoneAchievementTierPrefix} ${tierLabel || md.tierBronze}`,
        highlight: true
      });
    });
  }

  // 3. Incorporar Desenlace si la partida ha finalizado
  if (gameResult) {
    const isVictory = gameResult === 'VICTORY';
    const isDraw = gameResult === 'DRAW';
    const now = Date.now();

    milestones.push({
      id: 'm_game_result',
      category: 'GAME_OVER',
      title: isVictory
        ? td.milestoneVictoryTitle
        : isDraw
        ? td.milestoneDrawTitle
        : td.milestoneDefeatTitle,
      description: gameResultDetails || '',
      round: 20,
      timestamp: td.finalTimestamp,
      timestampMs: now + 1000,
      actor: td.outcomeActor,
      actorColor: isVictory ? '#10b981' : isDraw ? '#38bdf8' : '#f43f5e',
      badgeLabel: isVictory ? cd.victory : isDraw ? cd.draw : cd.defeat,
      badgeClass: isVictory
        ? 'bg-emerald-950 text-emerald-300 border-emerald-700'
        : isDraw
        ? 'bg-sky-950 text-sky-300 border-sky-700'
        : 'bg-rose-950 text-rose-300 border-rose-700',
      iconType: isVictory ? 'VICTORY' : isDraw ? 'DRAW' : 'DEFEAT',
      impact: isVictory ? dict.efficiency.tierFull : td.outcomeActor,
      highlight: true
    });
  }

  // Ordenar cronológicamente (de más antiguo a más reciente por defecto)
  milestones.sort((a, b) => a.timestampMs - b.timestampMs);

  return milestones;
}
