# Commonspoly Unity — base de migración

Esta carpeta inicia la migración del juego web Commonspoly 2026 a Unity. El proyecto original React/TypeScript permanece intacto; esta base vive en la rama `unity-port-foundation`.

## Estado honesto
Esta entrega contiene contratos de dominio y arquitectura inicial, no una conversión completa del motor ni un juego listo para publicar. Las reglas de producción deben portarse desde `src/store/gameEngine.ts` y sus módulos auxiliares, conservando sus resultados y cubriéndolos con pruebas de paridad.

## Objetivos confirmados
- Recreación fiel de las reglas y contenidos existentes.
- Presentación 3D optimizada y escalable.
- Modo individual, IA, multijugador local y online.
- Plataformas: Windows, Linux, WebGL/itch.io, Steam Deck, Android y, sujeto a programas/SDK/certificación, Nintendo Switch, PS5 y Xbox Series X|S.

## Arquitectura
- `Assets/Commonspoly/Core`: modelo de dominio, estado, reglas puras y aleatoriedad reproducible.
- `Gameplay`: orquestación de turnos, fases y acciones.
- `Board`: tablero, casillas y representación visual.
- `AI`: decisiones de bots.
- `Online`: sincronización autoritativa y salas; no acoplada al motor.
- `Persistence`: guardado versionado y migraciones.
- `Presentation`: UI, animaciones, audio, clima y cámara.
- `Platforms`: adaptadores de entrada, almacenamiento, red y ciclo de vida.

## Reglas que ya aparecen en el dominio original
- Bienes: Salud, Urbanos, Conocimiento y Medioambiente.
- Estados de bienes: Privado, Público y Común.
- Dificultades: MAD_MAX, EN_TRANSICION y COMUNLANDIA.
- Reglaset: OFICIAL y EXPANDED.
- Fases: título, configuración, carta global, turno, tirada, movimiento, decisión de casilla, Ágora, turno de especuladores, transición y fin.
- Recursos de jugador: Bienestar y Legitimidad.
- 20 rondas, hasta 8 participantes y tablero de 57 nodos (validar los datos exactos al portar `src/data/tiles.ts`).

## Criterio de fidelidad
No simplificar eventos, cartas, crisis, reputación, clima, especuladores, decisiones vecinales, estadísticas, logros, replay ni reglas ampliadas. Cada módulo TypeScript deberá tener un equivalente C# y pruebas de paridad. No reemplazar contenido original con datos inventados.

## Abrir en Unity
1. Crear/abrir un proyecto Unity 6 LTS con plantilla 3D URP.
2. Copiar el contenido de `Assets` de esta carpeta al `Assets` del proyecto.
3. Activar Input System y TextMeshPro desde Package Manager cuando se incorporen las capas de presentación.
4. Ejecutar EditMode tests antes de integrar reglas portadas.

## Siguientes hitos
1. Inventario exhaustivo de reglas y contenidos (cartas, personajes, casillas, eventos).
2. Portar el motor de estado/turnos y RNG con pruebas de paridad.
3. Portar tablero de 57 nodos y personajes.
4. Implementar IA y modalidad local.
5. Añadir persistencia versionada y replay.
6. Añadir multijugador online con autoridad de servidor, reconexión y validación.
7. UI/3D escalable, localización, accesibilidad y audio.
8. Builds, QA por plataforma, rendimiento y certificación.

## Limitaciones de plataforma
WebGL tiene restricciones de threading, almacenamiento y networking respecto de escritorio. Consolas requieren acceso de desarrollador, SDK propietario, kits y certificación oficial. No se prometen builds de consola sin esos requisitos.
