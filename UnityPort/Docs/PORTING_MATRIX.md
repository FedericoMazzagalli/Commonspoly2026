# Matriz de portabilidad — Commonspoly web → Unity

| Sistema de origen | Referencia web | Destino Unity | Estado |
|---|---|---|---|
| Tipos y estado | `src/types/game.ts` | `Core/Domain` | Contratos iniciales |
| Reglas y turnos | `src/store/gameEngine.ts`, helpers | `Core/Rules`, `Gameplay` | Pendiente de portar |
| Tablero 57 nodos | `src/data/tiles.ts` | `Board/Data` ScriptableObjects | Pendiente de importar y validar |
| Personajes | `src/data/characters.ts` | `Characters/Data` | Pendiente |
| Cartas globales/situación | `src/data/cards.ts` | `Cards/Data` | Pendiente |
| Crisis y clima | `src/utils/crisisEngine.ts`, `weatherEvents.ts` | `Events`, `Environment` | Pendiente |
| Reputación y logros | `reputation.ts`, `achievements.ts` | `Progression` | Pendiente |
| Guardado/replay | `gameStorage.ts`, `replay.ts` | `Persistence`, `Replay` | Diseño pendiente |
| Multiplayer | Firebase/Firestore y payloads remotos | `Online` adaptador | Auditoría y diseño pendiente |
| 3D | Three.js `CommonspolyBoard3D.tsx` | URP + prefabs | Reconstrucción pendiente |
| Audio/háptica | `audio.ts`, `haptics.ts` | Unity Audio + Input | Pendiente |
| 17 idiomas | i18next | Unity Localization | Pendiente |

## Pruebas de paridad obligatorias
Para cada transición, ejecutar el mismo estado/acción/semilla en TypeScript y C# y comparar: fase, ronda, jugador activo, posiciones, bienestar, legitimidad, estado de casillas, especuladores, cartas y resultado. Registrar excepciones justificadas; no aceptar diferencias silenciosas.
