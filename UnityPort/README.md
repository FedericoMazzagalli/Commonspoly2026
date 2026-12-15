# Commonspoly Unity — proyecto de migración

Esta carpeta es un proyecto Unity independiente que inicia la reconstrucción del juego web Commonspoly 2026. El repositorio original permanece intacto; todo el trabajo vive en la rama `unity-port-foundation`.

## Estado de esta entrega

**Base Unity importable + motor C# parcial + prototipo de tablero 3D.** No es todavía una versión final ni está certificada para distribución.

### Incluido

- Pantalla principal UI Toolkit con elección de partida individual, multijugador local (2–8 participantes) y acceso online condicionado a Firebase.
- Configuración de modalidad y dificultad que cruza la carga de escena mediante una solicitud validada de un solo uso; la sesión de juego la consume al inicializarse.
- Generador de escena principal y perfil de compilación `menu` que incluye el menú, la escena de juego y el lobby como destinos del ejecutable.
- Estructura Unity con versión fijada en `6000.3.30f1`.
- Universal Render Pipeline 17.3.0 declarado como dependencia del proyecto.
- Núcleo de dominio C# separado de UnityEngine.
- Tablero original de 57 nodos, 8 personajes oficiales y textos de 44 cartas.
- Efectos de las 44 cartas, barajado determinista y RNG Mulberry32.
- Setup, asignación de estados iniciales, movimiento del perímetro y columnas del Ágora.
- Acciones de recursos, reputación, casillas especiales, especuladores, ciclo de ronda y reglas de victoria.
- `GameTurnCoordinator`: conecta tirada, movimiento, aterrizaje automático, decisiones pendientes, entrada al Ágora, avance de turno, rescates, fin de ronda y carta global; expuesto a través de `IGameRules` / `BasicGameRules`.
- `CommonspolyGameSession`: el HUD de prototipo resuelve aterrizajes y decisiones a través de la fachada; la selección de Tragedia exige los objetivos exactos, maneja turnos detenidos sin movimiento y permite a personas y bots sostener el Ágora.
- Interfaz runtime con UI Toolkit (`CommonspolyHudView`): barra superior, panel comunitario y centro de decisiones, con métricas, barras de progreso, cartas y controles para votaciones, rescates y acciones.
- La interfaz se adapta a pantallas compactas y verticales mediante pestañas Comunidad/Decisiones y se conecta a la sesión sin alterar las reglas del núcleo. El generador de escena crea `CommonspolyPanelSettings.asset` con escalado por resolución y enlaza un `UIDocument`; el HUD IMGUI queda como fallback de seguridad. Los botones tienen orden de foco explícito, nombre/tooltip accesible y un contorno de alto contraste al recibir foco; la navegación estándar de UI Toolkit permite recorrerlos con Tab/Mays+Tab y activarlos con Enter/Espacio. Se añadió navegación con Gamepad mediante cruceta o stick izquierdo, A para activar y B para alternar pestañas en pantallas compactas; requiere el paquete Input System y que el proyecto lo habilite en Player Settings.
- Renderer 3D procedural con casillas en capas y bordes oscuros, peones de participantes con base/cuerpo/cabeza y emblema, figuras diferenciadas de especuladores y un marco luminoso para la casilla activa. Los modelos son geometría provisional generada por código, no arte final.
- Cámara de tablero interactiva para escritorio: rotación con botón derecho, desplazamiento con botón central o WASD/flechas, zoom con rueda y restablecimiento con INICIO.
- Movimiento visual de fichas de participantes con interpolación suave, pequeño arco y pulso de escala al cambiar de casilla; la animación no altera el estado ni las reglas de dominio.
- Pruebas EditMode para datos y transiciones centrales, más casos de movimiento: paso por SALIDA, llegada exacta a SALIDA, entrada al Ágora, dado inválido y fase inválida.

### Aún pendiente
- Ejecutar importación y compilación en Unity Editor.
- Ejecutar realmente las pruebas EditMode y corregir cualquier diferencia detectada.
- Completar verificación de navegación con Gamepad en Unity Editor y mando físico, accesibilidad, localización y estilos externos USS/UXML; la interfaz UI Toolkit actual es funcional pero sigue siendo una primera versión procedural.
- Terminar portabilidad de reglas ampliadas: crisis dinámicas, clima avanzado, eventos, reputación contextual, votaciones vecinales, logros, estadísticas y replay.
- Completar toma de decisiones de IA y el bucle completo de interfaz.
- Configurar un proyecto Firebase real, importar los paquetes oficiales y verificar builds/runtime con el SDK. El gateway y el vestíbulo UI ya están conectados en la escena online; siguen pendientes el bridge JavaScript para WebGL, un gateway HTTP/realtime de escritorio y las pruebas reales de dos o más clientes.
- Reconstruir arte, animación, sonido, accesibilidad y localización.
- Establecer y medir presupuestos de rendimiento por dispositivo y completar la verificación de builds generados; los perfiles iniciales de Windows/Linux/WebGL/Android ya están automatizados, pero todavía no se han compilado en Unity Editor.

## Abrir el proyecto

1. Instalar Unity Hub.
2. Instalar **Unity 6.3 LTS, versión 6000.3.30f1**. Se eligió LTS para fijar una base soportada para producción; Unity indica soporte de 6.3 LTS hasta diciembre de 2027.
3. En Unity Hub, seleccionar **Add / Open project** y elegir esta carpeta `UnityPort` (la que contiene `Assets`, `Packages` y `ProjectSettings`).
4. Esperar la resolución de los paquetes declarados en `Packages/manifest.json`.
5. En el menú del Editor, ejecutar **Commonspoly → Main Menu → Create Main Menu Scene**. El generador crea también las escenas de prototipo y lobby necesarias, registra las tres en Build Settings y coloca el menú como primera escena de inicio.
6. Abrir `Assets/Scenes/CommonspolyMainMenu.unity` si no queda abierta automáticamente y pulsar Play. Desde allí podés iniciar una partida individual o multijugador local.

El generador del menú principal crea las escenas destino y las registra sin quitar otras escenas ya registradas. El menú queda en primera posición de Build Settings para ser el punto de entrada del ejecutable; los generadores de prototipo y lobby mantienen el resto de escenas disponibles. El renderer usa geometría procedural temporal; no pretende ser el arte final.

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


## Compilaciones reproducibles por plataforma

El comando CommonspolyBuildCommand compila la escena seleccionada. Para entregar el juego con pantalla inicial, usar `-commonspolyScene menu`; el ejecutable incluye el menú, el prototipo y el lobby para permitir navegación entre escenas. Perfiles abiertos:

| Target | Escena | Salida predeterminada |
|---|---|---|
| Windows x64 (win64) | prototype | Builds/Windows64/Commonspoly.exe |
| Linux x86_64 (linux64) | prototype | Builds/Linux64/Commonspoly.x86_64 |
| Steam Deck | mismo binario Linux x86_64 | Builds/Linux64/Commonspoly.x86_64 |
| WebGL (webgl) | prototype | Builds/WebGL/ |
| Android ARM64 (android) | prototype | Builds/Android/Commonspoly.apk |

También acepta la escena online, pero ese perfil exige importar Firebase App/Auth/Firestore, configurar el proyecto y definir COMMONSPOLY_FIREBASE_UNITY. En una compilación sin ese símbolo, la opción online del menú aparece deshabilitada en lugar de simular una conexión. Android usa ARM64, IL2CPP, API mínima 26 y target API automático; WebGL usa Brotli con fallback de descompresión. Son opciones iniciales, no resultados de benchmark.

Ejemplo de compilación Linux (ejecutar cada plataforma en una sesión Unity independiente):

```bash
Unity -batchmode -nographics -quit -projectPath "$PWD/UnityPort" \
  -buildTarget linux64 \
  -executeMethod Commonspoly.Editor.CommonspolyBuildCommand.BuildFromCommandLine \
  -commonspolyTarget linux64 -commonspolyScene prototype -logFile -
```

Para Windows, WebGL o Android sustituir linux64 por win64, webgl o android. El parámetro opcional -commonspolyOutput reemplaza la salida; conservar .exe, .x86_64 o .apk para ejecutables, mientras que WebGL requiere una carpeta. Para una entrega con menú, cambiar `-commonspolyScene prototype` por `-commonspolyScene menu`. Instalar Unity Build Support antes de ejecutar. La escena seleccionada se genera automáticamente si aún no existe.

La sesión del Editor debe arrancar con -buildTarget correcto. El script no cambia de plataforma a mitad de sesión porque Unity fija los símbolos integrados del target durante el inicio/recompilación del Editor. Switch, PlayStation y Xbox siguen excluidas de estos comandos abiertos: necesitan acceso de desarrollador, módulos privados, SDK/kits y certificación del fabricante.

## Modos y plataformas previstos

El modelo distingue modo individual contra bots, multijugador local y multijugador online. El modo online dispone de un gateway Firebase Unity opcional detrás de `COMMONSPOLY_FIREBASE_UNITY`, con transacciones, listeners realtime, creación/unión/selección/salida de salas, listado público, presencia, heartbeat, takeover, snapshots y cola de acciones. Para sincronizar partidas reales aún faltan la configuración del proyecto Firebase, la importación del SDK, la compilación y validación con el SDK, además del bridge para WebGL y un gateway compatible para escritorio.

Objetivos de distribución: Windows, Linux, WebGL/itch.io, Steam Deck, Android, Nintendo Switch, PlayStation 5 y Xbox Series X|S. Las consolas requieren acceso oficial de desarrollador, SDK/kits, acuerdos y certificación; por eso no se declaran builds de consola disponibles en esta entrega.


## Último bloque de paridad y flujo de turnos
- `MovementParityTests.cs`: movimiento perimetral, paso/llegada exacta a SALIDA, entrada al Ágora, dado inválido y fase inválida.
- `GameEndParityTests.cs`: victoria comunitaria, empate/derrota al cierre de la ronda 20 y continuidad en ronda 20.
- `TileLandingParityTests.cs`: Asamblea, Banco, Casino, Centro de Detención, bienes inalienables y validación de fase.
- `ResourceActionParityTests.cs`: transformación Privado → Público → Común, habilidades, modificadores de reputación/personaje y consecuencias de pasar.
- `TragedyParityTests.cs`: selección de tres bienes (o todos si quedan menos), protección de bienes inalienables y validación de objetivos.
- `SpecialResourceDecisionParityTests.cs`: Burocracia y Crowdfunding, sus costos, destinatarios, límites y contexto de decisión.
- `GameTurnFlowTests.cs`: integración de movimiento, aterrizaje automático, resolución de casillas vía fachada, cartas pendientes, decisiones de recursos, entrada/votación/permanencia en el Ágora, rescates y transición de ronda.

La suite contiene actualmente **346 casos NUnit declarados**, con cobertura de reglas, networking, ciclo de vida de salas, esquema Firestore, configuración de modos, rutas del menú y registro de escenas/builds. Están incorporados como pruebas EditMode, pero no se han ejecutado aún en Unity Editor/CI. Su presencia no significa que la compilación o las pruebas hayan pasado. CommonspolyBuildCommand incorpora perfiles reproducibles para Windows x64, Linux x86_64, WebGL y Android ARM64; genera la escena si falta, valida el módulo de plataforma y exige iniciar Unity con el target correcto.

## Multijugador online — base de integración

El juego web original usa Firebase Auth + Cloud Firestore, salas con código de seis caracteres, hasta cuatro participantes, anfitrión autoritativo, versiones crecientes de estado, heartbeat de anfitrión, migración controlada, acciones invitadas en una subcolección y chat reciente limitado. La especificación de seguridad original exige correo verificado, listas permitidas de campos, bloqueo de salas finalizadas y validación de membresía/autoridad en reglas de Firestore.

La migración Unity prepara una capa independiente del proveedor:
- `Platforms/Firebase/FirebaseUnityBootstrap.cs`: verifica y corrige dependencias con `FirebaseApp.CheckAndFixDependenciesAsync()`; debe ejecutarse antes de acceder a `FirebaseAuth.DefaultInstance` o `FirebaseFirestore.DefaultInstance`.
- `Platforms/Firebase/FirebaseUnityAuthProvider.cs`: adapta una sesión Firebase Auth a `ICommonspolyAuthProvider`, refresca el perfil y el ID token, expone el estado de correo verificado y permite iniciar sesión por email/contraseña sin persistir credenciales.
- `Platforms/Firebase/FirebaseFirestoreTransactionRunners.cs`: implementa los runners reales de transacción para salas y cola de acciones con `RunTransactionAsync`; lee los documentos dentro de cada transacción, vuelve a ejecutar los builders ante reintentos, transforma recursivamente los marcadores a `FieldValue.ServerTimestamp` y normaliza `Firebase.Firestore.Timestamp` a `DateTimeOffset` al leer documentos y mapas anidados.
- `Platforms/Firebase/FirebaseFirestoreRealtimeSubscriptions.cs`: mantiene el listener del documento de sala (descriptor antes del snapshot), la escucha host-only de acciones pendientes (límite 25) y la escucha host-only de presencia por sala (límite cuatro), filtrada por los UID que siguen en `memberUids` para que documentos históricos no ocupen plazas de consulta. Los listeners implementan `IDisposable` y se recrean después de errores transitorios.
- Los cinco archivos Firebase se compilan solo cuando está definido `COMMONSPOLY_FIREBASE_UNITY`. Para activarlos, importar los paquetes Firebase App, Authentication y Cloud Firestore del SDK Unity, configurar los archivos de proyecto Firebase y añadir ese símbolo en **Project Settings → Player → Other Settings → Scripting Define Symbols** para cada target compatible. No activar para WebGL.
- `Core/Networking/CommonspolyFirestoreRoomProvisioning.cs`: genera códigos aleatorios de seis caracteres con el alfabeto oficial y crea el descriptor WAITING inicial; además construye el documento Firestore completo desde `BasicGameRules` y `OfficialCharacterCatalog`, con las tiradas oficiales por dificultad, el personaje creador, tablero de 40 estados y timestamps de servidor. `TryCreateLaunchGameState` arma el inicio online con los miembros reales en orden como HUMAN y completa cuatro puestos con personajes oficiales BOT, aplicando tiradas por dificultad y validando el estado.
- `Core/Networking/CommonspolyFirestoreRoomMutations.cs`: incluye mutaciones allowlisted para unión, selección de personaje, salida de sala, lista de desconectados, publicación, heartbeat, migración de anfitrión y `TryBuildLaunchRoomUpdate`, que valida al host, la sala WAITING, el roster de cuatro personajes y la versión consecutiva para iniciar la partida en una sola escritura.
- `Platforms/Firebase/FirebaseFirestoreRoomGateway.cs`: implementa `ICommonspolyRoomGateway` e `ICommonspolyRoomLaunchGateway`, conectando Auth, Firestore, runners y listeners. Cubre alta protegida contra códigos duplicados, unión por ID/código, selección, salas públicas, salida, presencia, snapshots, heartbeat, takeover, lanzamiento atómico WAITING→PLAYING y envío/ACK de acciones. Cada cliente escribe su propio `rooms/{roomId}/presence/{uid}` con `connected` y `lastSeenAt` de servidor; el anfitrión recibe la colección completa y reconcilia expiraciones.
- `Tests/Editor/CommonspolyFirestoreRoomProvisioningTests.cs`: nueve casos declarados para generación de códigos, descriptor inicial del creador, esquema completo de creación, timestamps, setups por dificultad, personajes inválidos, lobby malformado y armado del roster de lanzamiento online con humanos y bots.
- `Tests/Editor/CommonspolyFirestoreRoomMembershipMutationsTests.cs`: ocho casos declarados para unión, selección de personaje, capacidad, salida del anfitrión/no anfitrión, cierre de sala y presencia.
- `Core/Networking/CommonspolyFirestoreActionQueueService.cs`: coordina creación de intents y cierre de acciones con lecturas transaccionales recientes de sala/acción. `CommitProcessed` genera en una sola operación el parche del snapshot autoritativo, el recibo de la acción y, al recuperar un asiento, la lista de desconectados; la autorización sigue dependiendo de las reglas Firestore.
- `Core/Networking/CommonspolyFirestoreActionMutations.cs`: construye documentos de acción con diez campos allowlisted, `processed=false`, `resultStatus=PENDING`, `resultCode` vacío y timestamp de servidor; valida UID, host epoch, ronda, alias, tipo y límite de 180 caracteres. El recibo conserva la mutación mínima de `processed`, `resultStatus` y `resultCode`; el commit de juego usa además el parche allowlisted del snapshot en la misma transacción.
- `Core/Networking/CommonspolyFirestoreActionBatchMapper.cs`: valida lotes de hasta 25 acciones y el estado de los recibos, descarta documentos ya procesados y ordena pendientes por `createdAt` ascendente con desempate por ID.
- `Tests/Editor/CommonspolyFirestoreActionMutationsTests.cs`: ocho casos declarados para esquema de creación, UID/host/alias/ronda, duplicados, límites y confirmación exclusiva del anfitrión.
- `Tests/Editor/CommonspolyFirestoreActionQueueServiceTests.cs`: siete casos declarados para envío transaccional, documentos duplicados, confirmación del anfitrión, commit atómico snapshot+recibo, reintento idempotente, rechazo de doble ACK y propagación de errores del runner.
- `Tests/Editor/CommonspolyFirestoreActionBatchMapperTests.cs`: seis casos declarados para orden estable, filtrado de procesadas, límite de lote y rechazo de documentos malformados.
- `Core/Networking/CommonspolyFirestoreRoomTransactionService.cs`: coordina publicación de snapshots, heartbeat, takeover y lanzamiento. `LaunchRoom` vuelve a leer el documento actual y cambia WAITING→PLAYING con el snapshot inicial y timestamps de servidor en una sola transacción. Su runner Firebase concreto está en `Platforms/Firebase/FirebaseFirestoreTransactionRunners.cs`.
- `Tests/Editor/CommonspolyFirestoreRoomTransactionServiceTests.cs`: nueve casos declarados para publicación, rechazo de versiones avanzadas, heartbeat, takeover, recuperación en lobby, lanzamiento WAITING→PLAYING con lectura fresca y rechazo de arranques duplicados u obsoletos.
- `Core/Networking/CommonspolyFirestoreRoomMutations.cs`: construye parches allowlisted para publicación de snapshots, heartbeat y migración de anfitrión; la migración reproduce el protocolo web tanto en lobby como en partida (incremento de versión, anfitrión anterior a BOT y desconectado, nuevos flags de host) y usa un marcador de server timestamp. El driver Firestore deberá traducir el marcador a `FieldValue.serverTimestamp()`, aplicar cada parche en transacción y dejar la autorización final a `firestore.rules`.
- `Tests/Editor/CommonspolyFirestoreRoomMutationsTests.cs`: siete casos declarados para campos permitidos, timestamps del servidor, versión consecutiva, heartbeat, takeover y lanzamiento atómico compatible con las reglas de Firestore.
- `Core/Networking/CommonspolyFirestoreWireMapper.cs`: mapea en ambos sentidos snapshots, documentos de sala, miembros y acciones con los nombres exactos del esquema Firestore original; reconstruye DTOs compactos y normaliza enumeraciones a las allowlists de `firestore.rules` (`rooms/{roomId}` y `rooms/{roomId}/actions/{actionId}`), incluyendo `weatherIntensityPct`, `playersSummary`, habilidades anidadas, 40 `tileStates` y tipos de acción originales. También compone el documento inicial completo de sala uniendo metadatos del lobby y snapshot de partida, validando que roomId/hostUid coincidan. Deja `createdAt`, `updatedAt` y `hostHeartbeatAt` al gateway para escritura con timestamps de servidor, y reconstruye el heartbeat como milisegundos UTC al leer el descriptor (el adaptador Firebase concreto realiza la conversión recursiva `Timestamp` → `DateTimeOffset`); el mapper neutral no incorpora dependencias SDK ni credenciales.
- `Core/Networking/CommonspolyNetworkContracts.cs`: DTOs serializables alineados con el esquema Firestore y contratos `ICommonspolyTransport` / `ICommonspolyRoomTransport` para crear/unirse a salas, selección de personaje, heartbeat, takeover, listado público, cola de acciones y presencia.
- `Core/Networking/CommonspolyNetworkSession.cs`: incorpora `ConnectAuthenticated`, `TryCreateRoom` y `TryLaunchRoom`. El lanzamiento exige host autenticado, sala WAITING y snapshot inicial con versión consecutiva; no cambia el descriptor local hasta recibir la confirmación del backend. También conecta por ID o código, publica snapshots solo desde el host, recibe acciones y gestiona el takeover.
- `Core/Networking/CommonspolyAuthenticatedRoomTransport.cs`: adaptador neutral que exige autenticación con correo verificado, vincula el UID local con el UID autenticado, encola la unión mientras termina el login y emite el descriptor de sala solo tras validar código, anfitrión, capacidad y correspondencia de miembros; valida acciones antes de delegar en el gateway. Define `ICommonspolyAuthProvider` e `ICommonspolyRoomGateway`; la implementación Firebase Unity está en `Platforms/Firebase/FirebaseFirestoreRoomGateway.cs`.
- `Presentation/CommonspolyNetworkGameBridge.cs`: conecta la sesión de red con `CommonspolyGameSession`; activa la cola del anfitrión, publica snapshots autoritativos y aplica snapshots invitados en el hilo principal. `TryLaunchOnlineRoom` arma el estado con miembros HUMAN y bots hasta completar cuatro personajes, mantiene el motor pausado y restaura el estado previo si Firestore rechaza el arranque. Tras un takeover, recupera el snapshot aceptado del anfitrión anterior únicamente cuando coincide exactamente la versión del descriptor confirmado.
- `Presentation/CommonspolyGameSession.cs`: expone el despacho validado de acciones de red mediante las mismas reglas que la interfaz local, incluidos recursos, cartas, rescates, tragedia, burocracia, crowdfunding, referéndum y votación del Ágora; devuelve el motivo de rechazo para descartar el intent sin aplicarlo.
- `Core/Networking/CommonspolySnapshotApplier.cs`: aplica snapshots validados sobre una copia del estado local, verifica roster, campos y 40 estados de casillas, reconstruye participantes/especuladores/crisis conocidas y reordena jugadores según el anfitrión. No serializa ni reemplaza las definiciones estáticas.
- `Core/Rules/AgoraRules.cs`: incorpora la regla de ingreso directo al Ágora del protocolo online, con umbral de legitimidad, columnas oficiales, disponibilidad de bienes y activación de asamblea al llegar tres participantes.
- `Tests/Editor/AgoraMultiplayerRulesTests.cs`: cuatro casos declarados para umbral colectivo, entrada y avance, insurrección al llegar tres participantes y acceso bajo reglas oficiales.
- `Core/Networking/CommonspolySnapshotMapper.cs`: convierte `GameState` a un DTO compacto compatible con el documento de sala web: fase, dado, clima, crisis, decisión, resultado, habilidades y métricas de participantes, especuladores y los 40 estados de bienes. Aplica límites de campos y valores sin serializar el objeto de dominio completo.
- `Tests/Editor/CommonspolySnapshotMapperTests.cs`: ocho casos declarados para resultado/fase, datos de participantes, orden y cantidad de casillas, estados explícitos de bienes inalienables, clima/especuladores y normalización de climas locales a `AUTO`.
- `Tests/Editor/CommonspolyAuthenticatedRoomTransportTests.cs`: siete pruebas declaradas para correo verificado, UID autenticado, unión diferida, acciones y emisión segura del descriptor de sala.
- `Core/Networking/CommonspolyRoomLifecycleRules.cs`: reglas puras para códigos de sala, capacidad, ingreso sólo en espera, heartbeat cada 10 s, timeout de 25 s, elección ordenada de anfitrión y autorización de acciones.
- `Tests/Editor/CommonspolyNetworkSessionTests.cs`: conexión autenticada sin sala, creación de lobby como anfitrión, conexión/unión por ID o código, lanzamiento host-only con callback y sin autoridad optimista, publicación de snapshots, cola/confirmación de acciones, presencia, takeover y rechazo de descriptores antiguos.
- `Tests/Editor/CommonspolyNetworkGameBridgeTests.cs`: once casos declarados para publicación automática versionada del anfitrión, envío de acciones por invitados, bloqueo de turnos ajenos, ida/vuelta del primer dado entre dos sesiones, recibos de rechazo/aceptación, chat/recuperación de asiento, confirmación ante excepciones de handlers, re-suscripción al recuperar la conexión y recuperación segura del snapshot durante el takeover.
- `Tests/Editor/CommonspolySnapshotApplierTests.cs`: siete casos declarados de hidratación, reordenamiento de participantes, recuperación de crisis y rechazo de snapshots inconsistentes.
- `Tests/Editor/CommonspolyGameSessionSnapshotTests.cs`: comprueba que el cliente invitado reconstruye su roster desde el snapshot del anfitrión y restaura una decisión pendiente.
- `Tests/Editor/CommonspolyRoomLifecycleRulesTests.cs`: seis casos de paridad de salas, capacidad, latido, migración y cola de acciones.

**Importante:** la estrategia de proveedor por plataforma está documentada en [NETWORKING_PROVIDER_DECISION.md](Docs/NETWORKING_PROVIDER_DECISION.md). El gateway Firebase Unity está implementado de forma opcional y aislada por símbolo de compilación, y la escena online ya cablea el bootstrap, la sesión de red, el bridge de juego y la UI del vestíbulo. Aún no se importaron/configuraron los paquetes Firebase ni se compiló/probó con un proyecto real; WebGL requiere bridge JS y escritorio un gateway compatible con la distribución del SDK. El snapshot online es un DTO compacto; no se serializa `GameState` directamente. La validación local en Unity complementa, pero nunca sustituye, las reglas del backend. No considerar el modo online operativo hasta compilar y probar dos o más clientes reales.


### Reglas de ciclo de vida de salas

- El descriptor reconstruye `hostHeartbeatAt` como timestamp UTC en milisegundos; los adaptadores deben normalizar el objeto Timestamp de Firebase a DateTime/DateTimeOffset al cruzar el límite del SDK.
- `TryClaimHost` solicita una migración solo cuando el host está ausente o el heartbeat lleva más de 25 segundos vencido. La sesión conserva la autoridad anterior hasta recibir el descriptor actualizado desde el backend.
- Los códigos válidos utilizan el alfabeto sin caracteres ambiguos `I`, `O`, `0` y `1`; el identificador es `room_{CODIGO}`.
- Capacidad de 2 a 4 participantes; los nuevos ingresos sólo se admiten en estado `WAITING`.
- El anfitrión emite heartbeat cada 10 segundos. Se considera inactivo al superar 25 segundos sin latido; también puede migrarse inmediatamente si ya no figura entre los miembros.
- La elección automática respeta el orden de `memberUids`, priorizando miembros no marcados como desconectados.
- Las acciones de invitados quedan ligadas a sala, UID autenticado, anfitrión vigente y ronda, siguiendo el formato de Firestore original. La versión monotónica se aplica a snapshots del anfitrión; el anfitrión es el único que puede procesar la cola.
- `ICommonspolyRoomTransport` define las operaciones de alto nivel. `FirebaseFirestoreRoomGateway` satisface `ICommonspolyRoomGateway` cuando se activa el símbolo Firebase; cada escritura sensible se aplica mediante transacción o reglas Firestore allowlisted y queda validada también por la seguridad del backend.


## Vestíbulo online — primera interfaz runtime
- `Presentation/CommonspolyOnlineLobbyView.cs` agrega una pantalla UI Toolkit adaptable con inicio de sesión, alias, selección de los ocho personajes oficiales, dificultad, creación de sala pública/privada, unión por código de seis caracteres, listado de salas públicas, disponibilidad y salida.
- La vista recibe un `ICommonspolyRoomTransport` mediante `Configure(...)`; para las funciones que dependen del UID autenticado utiliza `CommonspolyAuthenticatedRoomTransport`. No guarda contraseñas ni crea una sesión Firebase por sí misma.
- Para mostrarla, agregar un `UIDocument` y este componente a un GameObject de la escena, y llamar a `Configure(transport)` desde el bootstrap de plataforma después de construir el transporte. El documento genera sus controles en runtime, por lo que no necesita UXML/USS adicional.
- La lista pública y los cambios de sala se muestran con datos devueltos por el transporte. La pantalla no declara conectividad real por sí sola: la cuenta Firebase, el gateway compatible con el target y las reglas del proyecto backend deben estar configurados.
- El bootstrap Firebase de la escena online crea el transporte, la sesión de red y el bridge de juego. El botón de lanzamiento de anfitrión invoca la transición autoritativa de sala. La vista muestra rechazos del bridge y se oculta cuando la sala pasa a PLAYING. La verificación de compilación, UI runtime y conectividad real de dos clientes siguen pendientes.


## Lobby online: autenticación por credenciales y bootstrap de escena
- `ICommonspolyCredentialAuthProvider` agrega una capacidad opcional de autenticación interactiva sin exponer contraseñas en `NetworkAuthIdentity`. `CommonspolyAuthenticatedRoomTransport.ConnectWithCredentials` valida UID esperado, correo verificado y token antes de abrir la conexión al gateway.
- `FirebaseUnityAuthProvider` implementa el contrato con Firebase Auth email/password. La contraseña se usa únicamente durante la llamada de inicio de sesión; el formulario la limpia al enviar.
- `FirebaseOnlineLobbyBootstrap` espera `FirebaseUnityBootstrap.CheckDependencies` y recién entonces crea los singletons Auth/Firestore, el gateway Firebase y el transporte autenticado. Se activa con el símbolo `COMMONSPOLY_FIREBASE_UNITY` y los paquetes oficiales instalados.
- La pantalla UI Toolkit incluye correo/contraseña, utiliza los IDs reales del catálogo oficial (carolina, chelsea, matsuko, moha, prafulla, temple, whina, yayo) y dispone de un botón de lanzamiento que invoca `CommonspolyNetworkGameBridge.TryLaunchOnlineRoom`. El bootstrap de la escena crea y asigna el bridge automáticamente.
- Este wiring no crea credenciales Firebase ni configura reglas/índices de proyecto. La cuenta debe tener correo verificado y el proyecto Firebase debe tener Auth email/password y Firestore habilitados. WebGL y desktop requieren además su configuración específica de plataforma.
- Verificación pendiente: importar SDK, abrir proyecto en Unity 6.3, compilar con y sin `COMMONSPOLY_FIREBASE_UNITY`, ejecutar EditMode tests y probar dos clientes conectados.


## Escena online y cableado de sesiones
- En Unity Editor, ejecutar **Commonspoly → Online → Create Online Lobby Scene**. El generador crea `Assets/Scenes/CommonspolyOnline.unity` con dos UIDocuments independientes: HUD del tablero y panel del lobby; incorpora el bootstrap Firebase si su assembly está habilitado.
- `FirebaseOnlineLobbyBootstrap` espera a que `CommonspolyGameSession.Start()` haya creado el estado inicial, verifica dependencias Firebase y crea el transporte autenticado, `CommonspolyNetworkSession` y `CommonspolyNetworkGameBridge`. El bridge se agrega al GameObject de la sesión de juego y se inicializa antes de configurar la vista del lobby.
- La vista ya no crea/unifica salas directamente desde el gateway: creación, unión por código, unión desde listado público y selección de personaje se canalizan a través de `CommonspolyNetworkSession`, que valida identidad local, estado de conexión y descriptor recibido del servidor.
- `AdoptAuthenticatedConnection` permite que la sesión de red adopte una autenticación interactiva ya completada sin pedir un segundo inicio de sesión. Las operaciones de unión autenticada conservan la verificación de UID y código de sala.
- Cuando la sala pasa a PLAYING, el documento del lobby se oculta y el HUD del tablero queda visible. Escape permite alternar nuevamente el panel online; al volver a un estado no activo se reconstruye su contenido.
- Los adaptadores Firebase ahora están aislados en `Platforms/Firebase/Commonspoly.Platforms.Firebase.asmdef`, dependiente de Core y Presentation y condicionado por `COMMONSPOLY_FIREBASE_UNITY`. Así el código Firebase que usa UnityEngine ya no se compila dentro de la assembly Core, que conserva `noEngineReferences=true`.
- La escena generada todavía necesita el Firebase Unity SDK, `google-services.json` / `GoogleService-Info.plist` según plataforma, proveedor Email/Password habilitado y reglas/índices publicados. La conexión realtime de dos clientes y la compilación con SDK quedan pendientes de ejecución en Unity.
- Se incorporaron cuatro pruebas EditMode para adopción de identidad autenticada, rechazo de identidad no verificada/distinta, unión por código, creación de sala, selección y consulta pública. La suite declara ahora 303 casos; no se han ejecutado en Unity Editor.


## Primer turno online: envío del invitado y resolución del anfitrión
- `CommonspolyGameSession` conserva el modo de autoridad: cuando se ejecuta como réplica invitada, las acciones de la interfaz ya no modifican localmente el `GameState`; se traducen a intents de red enviados por `CommonspolyNetworkGameBridge.TrySendGuestAction`.
- El botón **LANZAR DADO** y la tecla Espacio usan `UiRollActivePlayer`, por lo que ambos siguen el mismo camino. El invitado bloquea nuevas acciones mientras espera la instantánea siguiente y libera ese bloqueo recién después de aplicar el snapshot autoritativo.
- Se conectaron también las decisiones de recurso, carta, burocracia, crowdfunding, tragedia, Ágora, rescate, omisión de rescate, referéndum y cierre de decisiones opcionales al mismo canal de acciones. `SKIP_DETENTION_RESCUE` tiene nombre de cable Firestore explícito.
- El anfitrión procesa la cola de acciones, verifica que la acción corresponda al miembro y personaje activos, aplica las reglas existentes, registra el resultado `ACCEPTED` o `REJECTED` y publica una nueva versión del estado. También publica después de una intención rechazada o sin cambios para que el cliente pueda salir del estado pendiente. El invitado recibe un recibo escuchando únicamente su propio documento de acción y reconstruye el tablero desde el snapshot; no genera resultados de dados por su cuenta.
- Se agregaron pruebas EditMode para el recorrido entre dos sesiones simuladas: snapshot inicial, envío de `ROLL_DICE` desde el botón público del invitado, recepción en la cola del anfitrión, aplicación de reglas, confirmación, publicación y aplicación de la instantánea nueva en el invitado. También se prueba el bloqueo contra doble envío, la publicación de una versión nueva cuando el anfitrión rechaza una intención y el mapeo Firestore del nuevo tipo de acción.
- La suite pasa a 294 casos declarados. Estos son tests escritos, no ejecutados: hace falta abrir el proyecto con Unity 6.3 y ejecutar Test Runner/compilación. El test de dos sesiones usa transportes falsos y no sustituye una prueba real contra Firestore con dos clientes.


## Recibos de aceptación/rechazo de acciones invitadas
- Los documentos nuevos de `rooms/{roomId}/actions/{actionId}` usan diez campos allowlisted: los ocho originales más `resultStatus` (`PENDING`, `ACCEPTED` o `REJECTED`) y `resultCode` (hasta 80 caracteres, token estable sin detalles internos). Las reglas y el mapper también aceptan los documentos web antiguos de ocho campos; el anfitrión añade los dos campos de recibo al completarlos. El invitado no puede escribir el resultado.
- `CommonspolyAuthenticatedRoomTransport` inicia la escucha cuando `FirebaseFirestoreRoomGateway` confirma que la creación transaccional del documento ya finalizó. Así no se intenta leer un documento inexistente. El listener valida el UID propietario y el código de resultado, entrega el recibo a `CommonspolyNetworkSession` y el bridge lo aplica en el hilo principal de Unity.
- El anfitrión finaliza la acción con una transacción que modifica exclusivamente `processed`, `resultStatus` y `resultCode`. `firestore.rules` permite leer el documento al dueño y al anfitrión actual, y reserva el cambio de resultado al anfitrión. Los fallos al crear la acción o al iniciar su listener devuelven un rechazo local explícito al invitado.
- Un recibo `ACCEPTED` mantiene el bloqueo de entrada hasta que el snapshot autoritativo llega; un `REJECTED` libera el bloqueo y presenta el código devuelto. Un fallo local del listener se comunica como `FAILED` y no libera el bloqueo, porque la acción todavía puede procesarse en el anfitrión. El ID de acción se conserva para correlacionar un recibo tardío si el snapshot llegó primero.
- Se añadieron pruebas EditMode para round-trip de campos, reglas de mutación, transacción de aceptación/rechazo, filtrado de recibos por UID, desbloqueo del cliente y recorrido del evento por la sesión/bridge. La suite declara 303 casos; no se han ejecutado en Unity Editor ni contra Firebase real.
- Guía de integración manual de dos clientes: [Docs/ONLINE_TWO_CLIENT_FIREBASE_SMOKE_TEST.md](Docs/ONLINE_TWO_CLIENT_FIREBASE_SMOKE_TEST.md). Requiere dos cuentas verificadas, Firebase Unity SDK y reglas publicadas en un proyecto de prueba; no se ha ejecutado todavía.


## Compatibilidad del protocolo web/Unity
- `src/utils/multiplayerRooms.ts` del cliente web original crea acciones con el esquema anterior de ocho campos. `firestore.rules` conserva ese formato para nuevas acciones web y acepta también las acciones Unity con diez campos.
- `CommonspolyFirestoreActionBatchMapper` interpreta una acción web antigua sin recibo como `PENDING` y vacío; `CommonspolyFirestoreActionMutations` permite que el anfitrión la complete agregando `resultStatus` y `resultCode` sin alterar su payload original.
- Se añadieron pruebas de compatibilidad para lectura de acciones web de ocho campos, upgrade transaccional a recibo de diez campos y decodificación del ACK heredado de solo `processed=true`. La suite declara 303 casos; están escritos, no ejecutados.


## Recuperación automática del anfitrión

El puente online envía un heartbeat del anfitrión cada 10 segundos mientras el transporte está conectado y la sala no está finalizada. Los clientes invitados conectados comprueban el vencimiento del heartbeat y solicitan una toma de control transaccional cuando supera los 25 segundos. La autoridad local no cambia por la solicitud: solo cambia al recibir el descriptor de sala autenticado que confirma el nuevo `hostUid`. Las reclamaciones simultáneas quedan arbitradas por la transacción Firestore y sus reglas. El listener de sala emite primero el descriptor y después el snapshot; si el nuevo descriptor ya avanzó `stateVersion`, el sucesor mantiene la recuperación y la cola pausadas hasta recibir el snapshot de esa versión exacta. Un desfase breve entre ambos callbacks no se presenta como fallo inmediato; si el snapshot no llega dentro de cinco segundos se informa el problema, sin publicar el estado local.

## Recuperación de acciones pendientes

El anfitrión sucesor puede enumerar acciones aún no procesadas de épocas anteriores y cerrarlas con un rechazo terminal sin ejecutarlas sobre el estado nuevo. Para acciones resueltas por Unity, el snapshot autoritativo y el recibo se confirman juntos en una única transacción Firestore, y el puente procesa una sola acción por vez hasta recibir la respuesta. Si el proceso cae antes del commit, el documento sigue pendiente y el sucesor puede volver a resolverlo desde el último snapshot confirmado; si cae después, el snapshot y el recibo ya quedaron guardados juntos. Ante una respuesta perdida, la sesión reintenta el mismo payload y el servicio reconoce el recibo idéntico sin avanzar dos veces la versión; incluso el recibo de la acción que termina la partida sigue siendo reintentable cuando la sala ya figura como `FINISHED`. Cuando llega un descriptor con otro `hostUid`, se descartan los commits y callbacks pendientes en memoria de la época anterior; el nuevo anfitrión redescubre las acciones sin procesar desde Firestore. Un invitado que vuelve a conectarse o reabre la escena online intenta recuperar automáticamente su asiento si su UID sigue en la sala y su personaje está marcado como desconectado o bajo control BOT. La petición `ReclaimSeat` espera a que el snapshot de la versión actual esté aplicado, se envía una sola vez mientras espera el recibo y confirma junto con el snapshot la vuelta a HUMAN y la retirada del UID de `disconnectedUids`; no se envía cuando el asiento ya está activo. Cualquier intent de juego que haya quedado en cola de un miembro marcado como desconectado o cuyo asiento siga controlado por BOT se cierra con `ACTION_MEMBER_DISCONNECTED`; solo `ReclaimSeat` puede pasar ese control. El puente actualiza la presencia de cada miembro cada 10 segundos, publica `connected=false` al pausar o cerrar limpiamente, y el anfitrión considera vencida una concesión después de 25 segundos. Las concesiones explícitamente offline o vencidas se agrupan: todos los jugadores afectados pasan a BOT y `disconnectedUids` se guarda en el mismo commit que `playersSummary` y `stateVersion`. Una presencia fresca retira el UID de la lista, pero el personaje permanece BOT hasta confirmar `ReclaimSeat`. El anfitrión pausa tanto el drenaje de la cola como la publicación de snapshots mientras el transporte está `RECONNECTING` o `DISCONNECTED`; conserva los intents hasta recuperar la conexión, y los descarta si el descriptor confirma que perdió la autoridad o que la sala dejó de estar `PLAYING`. Esta garantía cubre la transición de estado persistida en Firestore; todavía requiere validación de integración con Firebase real y no cubre efectos externos ajenos a esa transacción.

## Diagnóstico de recibos online

El panel de diagnóstico se compila únicamente en Unity Editor o builds con `Development Build`. Desde el invitado permite enviar `StayAgora` cuando el personaje está fuera del Ágora, para comprobar un rechazo autoritativo real de Firestore. Ver `Docs/ONLINE_TWO_CLIENT_FIREBASE_SMOKE_TEST.md`.

## Pausa de partida y retorno al menú

- El HUD de partidas locales incluye un control de pausa y permite abrir/cerrar el panel con **Escape** o **Start** en gamepad. La navegación por botones admite **Tab / Mayús+Tab**, **Enter / Espacio**, cruceta o stick; **A** activa el botón enfocado. En pantallas compactas, LB/RB o izquierda/derecha cambian entre las pestañas Comunidad y Decisiones.
- Mientras la pausa está activa, `CommonspolyGameSession.Update()` no procesa turnos automáticos ni decisiones de la IA. No se cambia `Time.timeScale`, por lo que no se congelan globalmente los componentes de presentación ni los servicios de red.
- El panel permite reanudar o regresar a `Assets/Scenes/CommonspolyMainMenu.unity`. El retorno valida primero que la escena esté incluida y habilitada en Build Settings; si falta, muestra un mensaje en el HUD en vez de intentar una carga inválida.
- La pantalla de partida finalizada también ofrece volver al menú.
- La pausa local no se ofrece en modo online: detener únicamente la simulación de un cliente no sería una pausa autoritativa compartida. La coordinación de pausas online requiere una regla de sala explícita y acuerdo del anfitrión/backend.
- La navegación de gamepad filtra los controles ocultos/deshabilitados y actualiza el foco al cambiar de pestaña; la pantalla de fin de partida también incluye el botón de retorno y registra sus controles para navegación.
- Pendiente de verificación: abrir el proyecto en Unity 6.3, comprobar la interacción visual/teclado/gamepad y ejecutar EditMode tests. La compilación y las pruebas de runtime no se han ejecutado en este entorno.
