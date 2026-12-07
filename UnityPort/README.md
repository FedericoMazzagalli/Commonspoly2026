# Commonspoly Unity — proyecto de migración

Esta carpeta es un proyecto Unity independiente que inicia la reconstrucción del juego web Commonspoly 2026. El repositorio original permanece intacto; todo el trabajo vive en la rama `unity-port-foundation`.

## Estado de esta entrega

**Base Unity importable + motor C# parcial + prototipo de tablero 3D.** No es todavía una versión final ni está certificada para distribución.

### Incluido
- Estructura Unity con versión fijada en `6000.3.30f1`.
- Universal Render Pipeline 17.3.0 declarado como dependencia del proyecto.
- Núcleo de dominio C# separado de UnityEngine.
- Tablero original de 57 nodos, 8 personajes oficiales y textos de 44 cartas.
- Efectos de las 44 cartas, barajado determinista y RNG Mulberry32.
- Setup, asignación de estados iniciales, movimiento del perímetro y columnas del Ágora.
- Acciones de recursos, reputación, casillas especiales, especuladores, ciclo de ronda y reglas de victoria.
- Primer renderer 3D procedural que crea casillas y fichas a partir del estado de dominio.
- Pruebas EditMode para datos y transiciones centrales, más casos de movimiento: paso por SALIDA, llegada exacta a SALIDA, entrada al Ágora, dado inválido y fase inválida.

### Aún pendiente
- Ejecutar importación y compilación en Unity Editor.
- Ejecutar realmente las pruebas EditMode y corregir cualquier diferencia detectada.
- Terminar portabilidad de reglas ampliadas: crisis dinámicas, clima avanzado, eventos, reputación contextual, votaciones vecinales, logros, estadísticas y replay.
- Completar toma de decisiones de IA y el bucle completo de interfaz.
- Implementar networking autoritativo, salas, reconexión, chat y persistencia multiplataforma.
- Reconstruir arte, animación, sonido, accesibilidad y localización.
- Crear perfiles de rendimiento y builds por plataforma.

## Abrir el proyecto

1. Instalar Unity Hub.
2. Instalar **Unity 6.3 LTS, versión 6000.3.30f1**. Se eligió LTS para fijar una base soportada para producción; Unity indica soporte de 6.3 LTS hasta diciembre de 2027.
3. En Unity Hub, seleccionar **Add / Open project** y elegir esta carpeta `UnityPort` (la que contiene `Assets`, `Packages` y `ProjectSettings`).
4. Esperar la resolución de los paquetes declarados en `Packages/manifest.json`.
5. En el menú del Editor, ejecutar **Commonspoly → Prototype → Create 3D Board Scene**.
6. Abrir `Assets/Scenes/CommonspolyPrototype.unity` si no queda abierta automáticamente y pulsar Play.

El menú de prototipo genera la escena y registra la escena en Build Settings. El renderer usa geometría procedural temporal; no pretende ser el arte final.

## Universal Render Pipeline

El paquete URP está declarado en el manifiesto. Tras la primera importación, crear un URP Pipeline Asset desde el menú de creación de Rendering y asignarlo en **Project Settings → Graphics** y en los niveles de calidad de **Project Settings → Quality**. Unity separa la instalación del paquete de la asignación del pipeline en el proyecto; revisar la configuración al abrirlo.

El renderer 3D intenta usar el shader URP/Lit cuando hay un pipeline SRP activo y usa Standard como fallback de vista previa mientras el proyecto no esté configurado con URP.

## Ejecutar las pruebas

En Unity Editor: **Window → General → Test Runner → EditMode → Run All**. La suite está en `Assets/Commonspoly/Tests/Editor`.

Estas pruebas están incorporadas al repositorio, pero todavía no se han ejecutado en una instalación real de Unity en esta sesión. La primera importación debe tratarse como paso de verificación.

## Arquitectura

- `Assets/Commonspoly/Core`: modelo, reglas, RNG y catálogos sin dependencias de UnityEngine.
- `Assets/Commonspoly/Presentation`: vista 3D y sesión de escena.
- `Assets/Commonspoly/Editor`: herramientas para generar escenas y configuración de desarrollo.
- `Assets/Commonspoly/Tests`: pruebas automatizadas del núcleo.

## Modos y plataformas previstos

El modelo distingue modo individual contra bots, multijugador local y multijugador online. El modo online todavía necesita una capa de autoridad de servidor y sincronización; declarar el modo no equivale a tener salas online implementadas.

Objetivos de distribución: Windows, Linux, WebGL/itch.io, Steam Deck, Android, Nintendo Switch, PlayStation 5 y Xbox Series X|S. Las consolas requieren acceso oficial de desarrollador, SDK/kits, acuerdos y certificación; por eso no se declaran builds de consola disponibles en esta entrega.


## Latest parity-test increment
- `MovementParityTests.cs`: perimeter movement, passing or landing exactly on SALIDA, Ágora entry, invalid die and invalid phase.
- `GameEndParityTests.cs`: communal victory, round-20 draw, round-20 defeat and round-20 continuation.
- `TileLandingParityTests.cs`: Assembly, Bank, Casino, Detention Center, inalienable commons and phase validation.
- `ResourceActionParityTests.cs`: private-to-public and public-to-common transitions, skill cost mapping, expanded reputation/character modifiers, character bonuses, insufficient resources, invalid targets and the reputation consequences of passing.
- `TragedyParityTests.cs`: exactly-three selection (or all available when fewer remain), inalienable-good protection, invalid/duplicate selections, empty-candidate handling and decision-state validation.
- `SpecialResourceDecisionParityTests.cs`: Burocracia context/cost/target checks and Crowdfunding amount, recipient, resource-transfer and decision-context checks.

The resource-action suite adds 12 NUnit cases, the tragedy suite 8, and the Burocracia/Crowdfunding suite 10. All are committed as Unity EditMode tests but have not yet been executed in Unity Editor/CI. Their presence is not a claim of a passing test run.
