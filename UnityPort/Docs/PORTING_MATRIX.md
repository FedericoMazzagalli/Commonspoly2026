# Matriz de portabilidad — Commonspoly web → Unity

| Sistema de origen | Referencia web | Destino Unity | Estado |
|---|---|---|---|
| Tipos y estado | `src/types/game.ts` | `Core/Domain` | Parcial; ampliar durante cada sistema |
| Tablero 57 nodos | `src/data/tiles.ts` | `Core/Data/BoardTileCatalog.cs` | **Datos importados; IDs verificados por prueba** |
| Columnas del Ágora | `computeAgoraColumnMove`, `AGORA_COLUMNS` | `Core/Rules/BoardInitializationRules.cs` | **Lógica portadda; pruebas añadidas** |
| Estado inicial por dificultad | `applyInitialDifficultyToTiles` | `BoardInitializationRules.cs` | **Lógica portada** |
| Personajes oficiales | `src/data/characters.ts` | `Core/Data/OfficialCharacterCatalog.cs` | **8 perfiles importados** |
| Textos de cartas | `src/data/cards.ts` | `Core/Data/CardCatalog.cs` | **20 Globales + 24 Situación** |
| Barajado y extracción | `createShuffledCardIds`, `drawCardFromQueue` | `Core/Data/CardDeckUtility.cs` | **Utilidad determinista portada** |
| RNG | `src/utils/prng.ts` | `Core/Random/DeterministicRandom.cs` | **Mulberry32 con golden vectors** |
| Reglas y turnos | `src/store/gameEngine.ts`, helpers | `Core/Rules`, `Gameplay` | Pendiente por fases |
| Efectos de cartas | callbacks `effect` y `apply` en `cards.ts` | `Cards/Effects` | Pendiente: trasladar cada efecto y paridad |
| Especuladores | `runSpeculatorsTurn` | `Gameplay/Speculators` | Pendiente |
| Crisis y clima | `crisisEngine.ts`, `weatherEvents.ts` | `Gameplay/Events` | Pendiente |
| Reputación y logros | `reputation.ts`, `achievements.ts` | `Gameplay/Progression` | Pendiente |
| Guardado/replay | `gameStorage.ts`, `replay.ts` | `Persistence`, `Replay` | Diseño pendiente |
| Multiplayer | Firebase/Firestore y payloads remotos | `Online` adaptador | Pendiente de diseño de autoridad y reconexión |
| 3D | Three.js `CommonspolyBoard3D.tsx` | URP + prefabs | Reconstrucción pendiente |
| Audio/háptica | `audio.ts`, `haptics.ts` | Unity Audio + Input | Pendiente |
| 17 idiomas | i18next | Unity Localization | Pendiente |

## Pruebas de paridad obligatorias
Para cada transición, ejecutar el mismo estado/acción/semilla en TypeScript y C# y comparar: fase, ronda, jugador activo, posiciones, bienestar, legitimidad, estado de casillas, especuladores, cartas y resultado. Registrar excepciones justificadas; no aceptar diferencias silenciosas.

## Alcance de esta etapa
Los catálogos de cartas incluyen el texto original pero todavía no ejecutan sus callbacks TypeScript. No integrar una carta en partidas hasta portar su efecto a C# y cubrirlo con pruebas.
