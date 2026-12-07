# Matriz de portabilidad — Commonspoly web → Unity

| Sistema de origen | Referencia web | Destino Unity | Estado |
|---|---|---|---|
| Tipos y estado | `src/types/game.ts` | `Core/Domain` | Parcial; ampliar durante cada sistema |
| Tablero 57 nodos | `src/data/tiles.ts` | `Core/Data/BoardTileCatalog.cs` | **Datos importados; 57 IDs únicos verificados** |
| Columnas del Ágora | `computeAgoraColumnMove`, `AGORA_COLUMNS` | `Core/Rules/BoardInitializationRules.cs` | **Lógica portada y probada** |
| Estado inicial por dificultad | `applyInitialDifficultyToTiles` | `BoardInitializationRules.cs` | **Lógica portada y probada** |
| Personajes oficiales | `src/data/characters.ts` | `Core/Data/OfficialCharacterCatalog.cs` | **8 perfiles importados** |
| Textos de cartas | `src/data/cards.ts` | `Core/Data/CardCatalog.cs` | **20 Globales + 24 Situación** |
| Efectos de cartas | callbacks `effect` y `apply` | `Core/Rules/CardEffectEngine.cs` | **44 efectos implementados; pruebas añadidas** |
| Barajado y extracción | `createShuffledCardIds`, `drawCardFromQueue` | `Core/Data/CardDeckUtility.cs`, `CardRuntimeRules.cs` | **Utilidad y ciclo básico portados** |
| RNG | `src/utils/prng.ts` | `Core/Random/DeterministicRandom.cs` | **Mulberry32 con golden vectors** |
| Movimiento | `executePlayerMove` | `Core/Rules/MovementRules.cs` | **Perímetro, rebote, Salida y columnas radiales** |
| Recursos | `unlockCurrentTile`, `passCurrentTile` | `ResourceActionRules.cs` | **Transformación y reputación base portadas** |
| Casillas especiales | `handleLandedTile` | `TileLandingRules.cs` | **Efectos y decisiones principales portados** |
| Ágora | `tryEnterAgora`, `executeInsurrectionForCategory` | `AgoraRules.cs` | **Umbral, asamblea de 3 y voto de categoría portados** |
| Condición final | `checkEndGameConditions` | `GameEndRules.cs` | **Victoria, empate y derrota portados** |
| Especuladores | `runSpeculatorsTurn` | `SpeculatorTurnRules.cs` | **Movimiento estándar, ataques y presión de bienes portados; Sandbox pendiente** |
| Ciclo de rondas | `advanceToNextTurn`, `startNextRound` | `TurnCycleRules.cs` | **Ciclo base y rescate; crisis/clima dinámicos pendientes** |
| IA | `autoBotActionForTile`, decisiones cooperativas | `Gameplay/AI` | Pendiente de integrar y validar |
| Crisis y clima | `crisisEngine.ts`, `weatherEvents.ts` | `Gameplay/Events` | Pendiente |
| Reputación avanzada y referéndum vecinal | `reputation.ts`, decisiones vecinales | `Gameplay/Progression` | Reputación base portada; votación vecinal ponderada pendiente |
| Guardado/replay | `gameStorage.ts`, `replay.ts` | `Persistence`, `Replay` | Pendiente |
| Multiplayer | Firebase/Firestore y payloads remotos | `Online` adaptador | Pendiente de autoridad, salas y reconexión |
| 3D | Three.js `CommonspolyBoard3D.tsx` | `Presentation/Board` | **Prototipo procedural; arte/cámara/animación final pendiente** |
| Audio/háptica | `audio.ts`, `haptics.ts` | Unity Audio + Input | Pendiente |
| 17 idiomas | i18next | Unity Localization | Pendiente |

## Pruebas de paridad obligatorias

Para cada transición, ejecutar el mismo estado/acción/semilla en TypeScript y C# y comparar: fase, ronda, jugador activo, posiciones, Bienestar, Legitimidad, estado de casillas, especuladores, cartas y resultado. Registrar excepciones justificadas; no aceptar diferencias silenciosas.

## Alcance de esta etapa

Los catálogos y efectos de cartas están portados. Las funciones de crisis/clima avanzados, decisiones vecinales, IA completa, guardado/replay y networking siguen siendo trabajos independientes; no se deben considerar implementados por el mero hecho de que el modelo tenga campos preparatorios.
