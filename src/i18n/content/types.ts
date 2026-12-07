/**
 * src/i18n/content/types.ts
 * Tipos fuertes para la localización dinámica en los 17 idiomas de todo el contenido del tablero:
 * 53 casillas, 20 cartas globales, 24 cartas de situación, 8 personajes oficiales,
 * 6 crisis inesperadas, 5 eventos meteorológicos, 10 logros, especuladores, referéndums y bitácora del motor.
 */

export type TileContentId =
  | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9
  | 10 | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 | 19
  | 20 | 21 | 22 | 23 | 24 | 25 | 26 | 27 | 28 | 29
  | 30 | 31 | 32 | 33 | 34 | 35 | 36 | 37 | 38 | 39
  | 41 | 42 | 43 | 45 | 46 | 47 | 48 | 49 | 50 | 51 | 52 | 53
  | 100;

export type GlobalCardId =
  | 'g_clima'
  | 'g_huelga_cuidados'
  | 'g_fondos_buitre'
  | 'g_ciencia_abierta'
  | 'g_asamblea_barrial'
  | 'g_inflacion'
  | 'g_red_solidaridad'
  | 'g_auditoria_deuda'
  | 'g_agua_comun'
  | 'g_soberania_tecnologica'
  | 'g_derecho_ciudad'
  | 'g_semillas_libres'
  | 'g_turismo_depredador'
  | 'g_transicion_energetica'
  | 'g_renta_basica'
  | 'g_banco_tiempo'
  | 'g_patentes_salud'
  | 'g_educacion_popular'
  | 'g_movilidad_sostenible'
  | 'g_fondo_resiliencia';

export type SituationCardId =
  | 'sit_taller_reparacion'
  | 'sit_redada'
  | 'sit_caja_resistencia'
  | 'sit_desalojo_frenado'
  | 'sit_agotamiento'
  | 'sit_server_comunitario'
  | 'sit_asamblea_inquilinas'
  | 'sit_huerta_escolar'
  | 'sit_multa_protesta'
  | 'sit_radio_libre'
  | 'sit_cuidados_compartidos'
  | 'sit_especulacion_alquiler'
  | 'sit_comedor_popular'
  | 'sit_bici_taller'
  | 'sit_brecha_digital'
  | 'sit_apoyo_mutuo'
  | 'sit_reconversion_solar'
  | 'sit_guarderia_comunitaria'
  | 'sit_corte_suministro'
  | 'sit_archivo_memoria'
  | 'sit_banco_herramientas'
  | 'sit_defensa_costa'
  | 'sit_medicina_integrativa'
  | 'sit_consulta_ciudadana';

export type CharacterId =
  | 'carolina'
  | 'chelsea'
  | 'matsuko'
  | 'moha'
  | 'prafulla'
  | 'temple'
  | 'whina'
  | 'yayo';

export type CrisisId =
  | 'crisis_urban_bubble'
  | 'crisis_health_supply'
  | 'crisis_knowledge_paywall'
  | 'crisis_water_stress'
  | 'crisis_market_inflation'
  | 'crisis_civic_surge';

export type WeatherEventContentKind =
  | 'DROUGHT'
  | 'TORRENTIAL_RAIN'
  | 'HEATWAVE'
  | 'FROST_WAVE'
  | 'SOLAR_BLOOM';

export type AchievementId =
  | 'first_common'
  | 'successful_rescue'
  | 'first_public'
  | 'mutual_protection'
  | 'assembly_voice'
  | 'commons_architect'
  | 'sector_complete'
  | 'agora_entry'
  | 'collective_insurrection'
  | 'radical_victory';

export type SpeculatorId = '1' | '2' | '3';

export type EngineLogKey =
  | 'roundStart'
  | 'globalCardApplied'
  | 'situationCardApplied'
  | 'playerMoved'
  | 'playerMovedAgoraColumn'
  | 'playerReboundAgora'
  | 'playerBlockedRebound'
  | 'playerExitedAgora'
  | 'detentionServed'
  | 'detentionSkipped'
  | 'visitedInalienable'
  | 'visitedCommon'
  | 'visitedPublic'
  | 'visitedPrivate'
  | 'unlockCommon'
  | 'unlockPublic'
  | 'botInsufficientWellness'
  | 'passTurnReward'
  | 'passTurnSimple'
  | 'assemblyLanded'
  | 'bankPenalty'
  | 'casinoPenalty'
  | 'detainedAdmin'
  | 'bureaucracyPass'
  | 'bureaucracyConverted'
  | 'crowdfundPass'
  | 'crowdfundDonated'
  | 'rescuePaid'
  | 'tragedyTriggered'
  | 'tragedyConfirmed'
  | 'agoraEntered'
  | 'agoraInsufficientLegit'
  | 'agoraInsurrectionCompleted'
  | 'neighborhoodReferendumCalled'
  | 'neighborhoodVoteNeedStation'
  | 'neighborhoodVoteCast'
  | 'neighborhoodQuorumReached'
  | 'crisisStarted'
  | 'crisisExpired'
  | 'weatherEventStarted'
  | 'weatherEventExpired'
  | 'speculatorMoved'
  | 'speculatorFrozen'
  | 'speculatorMutualProtection'
  | 'speculatorBoughtTile'
  | 'speculatorVandalizedTile'
  | 'speculatorDetainedPlayer'
  | 'speculatorStoleWellness'
  | 'speculatorStoleLegitimacy'
  | 'achievementUnlocked';

export interface LocaleContent {
  tiles: Record<TileContentId, { name: string; description: string }>;
  globalCards: Record<
    GlobalCardId,
    {
      title: string;
      quote: string;
      description: string;
      outcomes: Record<string, string>;
    }
  >;
  situationCards: Record<
    SituationCardId,
    {
      title: string;
      description: string;
      impactText: string;
      outcomes: Record<string, string>;
    }
  >;
  characters: Record<
    CharacterId,
    {
      bio: string;
      identityTag: string;
      uniqueBonusTitle: string;
      uniqueBonusShort: string;
      uniqueBonusDesc: string;
    }
  >;
  crises: Record<CrisisId, { title: string; description: string }>;
  weatherEvents: Record<WeatherEventContentKind, { title: string; description: string }>;
  achievements: Record<AchievementId, { title: string; description: string }>;
  speculators: Record<SpeculatorId, string>;
  neighborhoodDecision: {
    title: string;
    description: string;
    rewardSummary: string;
    referendumActor: string;
  };
  actors: {
    gameMaster: string;
    globalCard: string;
    situationCard: string;
    neighborhoodDecision: string;
    agoraCenter: string;
    agoraAssembly: string;
    unexpectedCrisis: string;
    dynamicWeather: string;
    cooperativeAchievement: string;
    mutualProtection: string;
    community: string;
  };
  logs: Record<EngineLogKey, string>;
}
