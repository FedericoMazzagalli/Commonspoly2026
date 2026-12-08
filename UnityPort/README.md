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
- Integrar el gateway Firebase Unity opcional con la UI/escena de conexión, configurar el proyecto Firebase real y verificar builds/runtime con los paquetes oficiales. El gateway ya cubre creación/unión por ID o código, selección de personaje, listado público, salida, presencia, heartbeat, takeover, snapshots y cola de acciones; siguen pendientes el bridge JavaScript para WebGL y el gateway HTTP/realtime de escritorio.
- Reconstruir arte, animación, sonido, accesibilidad y localización.
- Crear perfiles de rendimiento y builds por plataforma.

## Abrir el proyecto

1. Instalar Unity Hub.
2. Instalar **Unity 6.3 LTS, versión 6000.3.30f1**. Se eligió LTS para fijar una base soportada para producción; Unity indica soporte de 6.3 LTS hasta diciembre de 2027.
3. En Unity Hub, seleccionar **Add / Open project** y elegir esta carpeta `UnityPort` (la que contiene `Assets`, `Packages` y `ProjectSettings`).
4. Esperar la resolución de los paquetes declarados en `Packages/manifest.json`.
5. En el menú del Editor, ejecutar **Commonspoly → Prototype → Create 3D Board Scene**. El generador crea también `Assets/Commonspoly/Settings/CommonspolyPanelSettings.asset` para la interfaz adaptable.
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

El modelo distingue modo individual contra bots, multijugador local y multijugador online. El modo online dispone de un gateway Firebase Unity opcional detrás de `COMMONSPOLY_FIREBASE_UNITY`, con transacciones, listeners realtime, creación/unión/selección/salida de salas, listado público, presencia, heartbeat, takeover, snapshots y cola de acciones. Para sincronizar partidas reales aún faltan la configuración/proyecto Firebase, la compilación y validación con el SDK, la conexión desde la UI y gateways para WebGL/escritorio.

Objetivos de distribución: Windows, Linux, WebGL/itch.io, Steam Deck, Android, Nintendo Switch, PlayStation 5 y Xbox Series X|S. Las consolas requieren acceso oficial de desarrollador, SDK/kits, acuerdos y certificación; por eso no se declaran builds de consola disponibles en esta entrega.


## Último bloque de paridad y flujo de turnos
- `MovementParityTests.cs`: movimiento perimetral, paso/llegada exacta a SALIDA, entrada al Ágora, dado inválido y fase inválida.
- `GameEndParityTests.cs`: victoria comunitaria, empate/derrota al cierre de la ronda 20 y continuidad en ronda 20.
- `TileLandingParityTests.cs`: Asamblea, Banco, Casino, Centro de Detención, bienes inalienables y validación de fase.
- `ResourceActionParityTests.cs`: transformación Privado → Público → Común, habilidades, modificadores de reputación/personaje y consecuencias de pasar.
- `TragedyParityTests.cs`: selección de tres bienes (o todos si quedan menos), protección de bienes inalienables y validación de objetivos.
- `SpecialResourceDecisionParityTests.cs`: Burocracia y Crowdfunding, sus costos, destinatarios, límites y contexto de decisión.
- `GameTurnFlowTests.cs`: integración de movimiento, aterrizaje automático, resolución de casillas vía fachada, cartas pendientes, decisiones de recursos, entrada/votación/permanencia en el Ágora, rescates y transición de ronda.

La suite contiene actualmente **264 casos NUnit declarados** (incluye los 9 casos parametrizados) (incluye los casos de networking, ciclo de vida de salas y compatibilidad del esquema Firestore). Están incorporados como pruebas EditMode, pero no se han ejecutado aún en Unity Editor/CI. Su presencia no significa que la compilación o las pruebas hayan pasado.

## Multijugador online — base de integración

El juego web original usa Firebase Auth + Cloud Firestore, salas con código de seis caracteres, hasta cuatro participantes, anfitrión autoritativo, versiones crecientes de estado, heartbeat de anfitrión, migración controlada, acciones invitadas en una subcolección y chat reciente limitado. La especificación de seguridad original exige correo verificado, listas permitidas de campos, bloqueo de salas finalizadas y validación de membresía/autoridad en reglas de Firestore.

La migración Unity prepara una capa independiente del proveedor:
- `Platforms/Firebase/FirebaseUnityBootstrap.cs`: verifica y corrige dependencias con `FirebaseApp.CheckAndFixDependenciesAsync()`; debe ejecutarse antes de acceder a `FirebaseAuth.DefaultInstance` o `FirebaseFirestore.DefaultInstance`.
- `Platforms/Firebase/FirebaseUnityAuthProvider.cs`: adapta una sesión Firebase Auth a `ICommonspolyAuthProvider`, refresca el perfil y el ID token, expone el estado de correo verificado y permite iniciar sesión por email/contraseña sin persistir credenciales.
- `Platforms/Firebase/FirebaseFirestoreTransactionRunners.cs`: implementa los runners reales de transacción para salas y cola de acciones con `RunTransactionAsync`; lee los documentos dentro de cada transacción, vuelve a ejecutar los builders ante reintentos, transforma recursivamente los marcadores a `FieldValue.ServerTimestamp` y normaliza `Firebase.Firestore.Timestamp` a `DateTimeOffset` al leer documentos y mapas anidados.
- `Platforms/Firebase/FirebaseFirestoreRealtimeSubscriptions.cs`: mantiene un listener del documento de sala (emite descriptor antes del snapshot de partida) y una escucha de acciones filtrada por anfitrión/procesamiento con límite 25. Ambos devuelven un `IDisposable` que detiene el listener.
- Los cinco archivos Firebase se compilan solo cuando está definido `COMMONSPOLY_FIREBASE_UNITY`. Para activarlos, importar los paquetes Firebase App, Authentication y Cloud Firestore del SDK Unity, configurar los archivos de proyecto Firebase y añadir ese símbolo en **Project Settings → Player → Other Settings → Scripting Define Symbols** para cada target compatible. No activar para WebGL.
- `Core/Networking/CommonspolyFirestoreRoomProvisioning.cs`: genera códigos aleatorios de seis caracteres con el alfabeto oficial y crea el descriptor WAITING inicial; además construye el documento Firestore completo desde `BasicGameRules` y `OfficialCharacterCatalog`, con las tiradas oficiales por dificultad, el personaje creador, tablero de 40 estados y timestamps de servidor.
- `Core/Networking/CommonspolyFirestoreRoomMutations.cs`: incluye mutaciones allowlisted para unión, selección de personaje, salida de sala, lista de desconectados, publicación, heartbeat y migración de anfitrión; cada una valida la membresía/autoridad/estado contra la lectura transaccional reciente.
- `Platforms/Firebase/FirebaseFirestoreRoomGateway.cs`: implementa `ICommonspolyRoomGateway` conectando Auth, Firestore, los runners transaccionales y listeners. Cubre alta/unión por ID o código, selección, consulta de salas públicas, salida, presencia, snapshots, heartbeat, takeover, envío/ACK de acciones. Solo emite cambios de conexión cuando el estado realmente cambia, evitando re-suscripciones al recibir cada snapshot del documento.
- `Tests/Editor/CommonspolyFirestoreRoomProvisioningTests.cs`: siete casos declarados para generación de códigos, descriptor inicial del creador, esquema completo de creación, timestamps, setups por dificultad, personajes inválidos y lobby malformado.
- `Tests/Editor/CommonspolyFirestoreRoomMembershipMutationsTests.cs`: ocho casos declarados para unión, selección de personaje, capacidad, salida del anfitrión/no anfitrión, cierre de sala y presencia.
- `Core/Networking/CommonspolyFirestoreActionQueueService.cs`: coordina creación de intents y confirmación de procesamiento con lecturas transaccionales recientes de sala/acción. La creación exige miembro autenticado, alias registrado, anfitrión y ronda actuales; la confirmación exige al anfitrión vigente y modifica exclusivamente `processed`.
- `Core/Networking/CommonspolyFirestoreActionMutations.cs`: construye documentos de acción con los ocho campos admitidos por Firestore, `processed=false` y timestamp de servidor; valida UID, host epoch, ronda, alias, tipo y límite de 180 caracteres.
- `Core/Networking/CommonspolyFirestoreActionBatchMapper.cs`: valida lotes de hasta 25 acciones, descarta documentos ya procesados y ordena pendientes por `createdAt` ascendente con desempate por ID.
- `Tests/Editor/CommonspolyFirestoreActionMutationsTests.cs`: seis casos declarados para esquema de creación, UID/host/alias/ronda, duplicados, límites y confirmación exclusiva del anfitrión.
- `Tests/Editor/CommonspolyFirestoreActionQueueServiceTests.cs`: cinco casos declarados para envío transaccional, documentos duplicados, confirmación del anfitrión, rechazo de doble ACK y propagación de errores del runner.
- `Tests/Editor/CommonspolyFirestoreActionBatchMapperTests.cs`: cuatro casos declarados para orden estable, filtrado de procesadas, límite de lote y rechazo de documentos malformados.
- `Core/Networking/CommonspolyFirestoreRoomTransactionService.cs`: coordina publicación de snapshots, heartbeat y takeover leyendo el documento actual dentro de la transacción. Su runner Firebase concreto está en `Platforms/Firebase/FirebaseFirestoreTransactionRunners.cs`; aborta ante versión obsoleta/autoridad incorrecta, traduce los marcadores a `FieldValue.ServerTimestamp` y delega al SDK los reintentos ante conflictos.
- `Tests/Editor/CommonspolyFirestoreRoomTransactionServiceTests.cs`: siete casos declarados para publicación basada en lectura transaccional reciente, rechazo de versión avanzada, heartbeat con timestamps del servidor, takeover desde el documento actual, recuperación en lobby con un solo personaje y propagación de fallos del runner.
- `Core/Networking/CommonspolyFirestoreRoomMutations.cs`: construye parches allowlisted para publicación de snapshots, heartbeat y migración de anfitrión; la migración reproduce el protocolo web tanto en lobby como en partida (incremento de versión, anfitrión anterior a BOT y desconectado, nuevos flags de host) y usa un marcador de server timestamp. El driver Firestore deberá traducir el marcador a `FieldValue.serverTimestamp()`, aplicar cada parche en transacción y dejar la autorización final a `firestore.rules`.
- `Tests/Editor/CommonspolyFirestoreRoomMutationsTests.cs`: cinco casos declarados para campos permitidos, timestamps del servidor, versión consecutiva, heartbeat y takeover compatible con el protocolo web.
- `Core/Networking/CommonspolyFirestoreWireMapper.cs`: mapea en ambos sentidos snapshots, documentos de sala, miembros y acciones con los nombres exactos del esquema Firestore original; reconstruye DTOs compactos y normaliza enumeraciones a las allowlists de `firestore.rules` (`rooms/{roomId}` y `rooms/{roomId}/actions/{actionId}`), incluyendo `weatherIntensityPct`, `playersSummary`, habilidades anidadas, 40 `tileStates` y tipos de acción originales. También compone el documento inicial completo de sala uniendo metadatos del lobby y snapshot de partida, validando que roomId/hostUid coincidan. Deja `createdAt`, `updatedAt` y `hostHeartbeatAt` al gateway para escritura con timestamps de servidor, y reconstruye el heartbeat como milisegundos UTC al leer el descriptor (el adaptador Firebase concreto realiza la conversión recursiva `Timestamp` → `DateTimeOffset`); el mapper neutral no incorpora dependencias SDK ni credenciales.
- `Core/Networking/CommonspolyNetworkContracts.cs`: DTOs serializables alineados con el esquema Firestore y contratos `ICommonspolyTransport` / `ICommonspolyRoomTransport` para crear/unirse a salas, selección de personaje, heartbeat, takeover, listado público, cola de acciones y presencia.
- `Core/Networking/CommonspolyNetworkSession.cs`: incorpora `ConnectAuthenticated` para autenticar sin unirse todavía a una sala y `TryCreateRoom` para crearla como anfitrión y esperar el descriptor autoritativo. También conecta por ID o código, vincula automáticamente descriptores validados, publica snapshots solo desde el host con versión consecutiva, acepta snapshots iniciales/finales, cierra al recibir Game Over y deduplica IDs. El host recibe la cola de acciones entrantes, valida remitentes/sala/ronda/duplicados y confirma los resultados; `TryClaimHost` solicita takeover solo cuando el heartbeat supera 25 segundos o el host ya no pertenece a la sala, y espera la confirmación de Firestore.
- `Core/Networking/CommonspolyAuthenticatedRoomTransport.cs`: adaptador neutral que exige autenticación con correo verificado, vincula el UID local con el UID autenticado, encola la unión mientras termina el login y emite el descriptor de sala solo tras validar código, anfitrión, capacidad y correspondencia de miembros; valida acciones antes de delegar en el gateway. Define `ICommonspolyAuthProvider` e `ICommonspolyRoomGateway`; la implementación Firebase Unity está en `Platforms/Firebase/FirebaseFirestoreRoomGateway.cs`.
- `Presentation/CommonspolyNetworkGameBridge.cs`: conecta la sesión de red con `CommonspolyGameSession`; activa la cola del anfitrión, publica snapshots cada vez que cambia el estado autoritativo, aplica snapshots recibidos en los invitados en el hilo principal de Unity, bloquea el envío invitado hasta aplicar la última versión, verifica el personaje activo y trata chat como evento. Tras un takeover, recupera el snapshot aceptado del anfitrión anterior únicamente cuando coincide exactamente la versión del descriptor confirmado; bloquea la publicación y la cola de acciones si falta el snapshot o hay un salto de versión; al publicar el primer snapshot propio, descarta la referencia al anfitrión anterior. Al recuperar el estado `Connected`, invalida la clave de suscripción anterior y vuelve a registrar la escucha de acciones pendientes del anfitrión; el trabajo se difiere a `Update` y evita re-registros por frame.
- `Presentation/CommonspolyGameSession.cs`: expone el despacho validado de acciones de red mediante las mismas reglas que la interfaz local, incluidos recursos, cartas, rescates, tragedia, burocracia, crowdfunding, referéndum y votación del Ágora; devuelve el motivo de rechazo para descartar el intent sin aplicarlo.
- `Core/Networking/CommonspolySnapshotApplier.cs`: aplica snapshots validados sobre una copia del estado local, verifica roster, campos y 40 estados de casillas, reconstruye participantes/especuladores/crisis conocidas y reordena jugadores según el anfitrión. No serializa ni reemplaza las definiciones estáticas.
- `Core/Rules/AgoraRules.cs`: incorpora la regla de ingreso directo al Ágora del protocolo online, con umbral de legitimidad, columnas oficiales, disponibilidad de bienes y activación de asamblea al llegar tres participantes.
- `Tests/Editor/AgoraMultiplayerRulesTests.cs`: cuatro casos declarados para umbral colectivo, entrada y avance, insurrección al llegar tres participantes y acceso bajo reglas oficiales.
- `Core/Networking/CommonspolySnapshotMapper.cs`: convierte `GameState` a un DTO compacto compatible con el documento de sala web: fase, dado, clima, crisis, decisión, resultado, habilidades y métricas de participantes, especuladores y los 40 estados de bienes. Aplica límites de campos y valores sin serializar el objeto de dominio completo.
- `Tests/Editor/CommonspolySnapshotMapperTests.cs`: ocho casos declarados para resultado/fase, datos de participantes, orden y cantidad de casillas, estados explícitos de bienes inalienables, clima/especuladores y normalización de climas locales a `AUTO`.
- `Tests/Editor/CommonspolyAuthenticatedRoomTransportTests.cs`: siete pruebas declaradas para correo verificado, UID autenticado, unión diferida, acciones y emisión segura del descriptor de sala.
- `Core/Networking/CommonspolyRoomLifecycleRules.cs`: reglas puras para códigos de sala, capacidad, ingreso sólo en espera, heartbeat cada 10 s, timeout de 25 s, elección ordenada de anfitrión y autorización de acciones.
- `Tests/Editor/CommonspolyNetworkSessionTests.cs`: conexión autenticada sin sala, creación de lobby como anfitrión, conexión/unión por ID o código, incorporación automática del descriptor, publicación host-only con versión consecutiva, bloqueo en lobby, recepción inicial/final de snapshots, alias ligado a miembro, cola y confirmación de acciones, actualización de presencia, takeover condicionado al vencimiento del heartbeat y rechazo de descriptores antiguos tras el cambio de anfitrión.
- `Tests/Editor/CommonspolyNetworkGameBridgeTests.cs`: ocho casos declarados para publicación automática versionada del anfitrión, envío de acciones por invitados, bloqueo de turnos ajenos, chat/recuperación de asiento, confirmación ante excepciones de handlers, re-suscripción al recuperar la conexión y recuperación segura del snapshot durante el takeover.
- `Tests/Editor/CommonspolySnapshotApplierTests.cs`: siete casos declarados de hidratación, reordenamiento de participantes, recuperación de crisis y rechazo de snapshots inconsistentes.
- `Tests/Editor/CommonspolyGameSessionSnapshotTests.cs`: comprueba que el cliente invitado reconstruye su roster desde el snapshot del anfitrión y restaura una decisión pendiente.
- `Tests/Editor/CommonspolyRoomLifecycleRulesTests.cs`: seis casos de paridad de salas, capacidad, latido, migración y cola de acciones.

**Importante:** la estrategia de proveedor por plataforma está documentada en [NETWORKING_PROVIDER_DECISION.md](Docs/NETWORKING_PROVIDER_DECISION.md). El gateway Firebase Unity está implementado de forma opcional y aislada por símbolo de compilación, pero aún no se importaron/configuraron los paquetes Firebase ni se compiló/probó con un proyecto real; tampoco está conectado a una UI de conexión. WebGL requiere bridge JS y escritorio un gateway compatible con la distribución del SDK. El snapshot online es un DTO compacto; no se serializa `GameState` directamente. La validación local en Unity complementa, pero nunca sustituye, las reglas del backend. No considerar el modo online operativo hasta compilar y probar dos o más clientes reales.


### Reglas de ciclo de vida de salas

- El descriptor reconstruye `hostHeartbeatAt` como timestamp UTC en milisegundos; los adaptadores deben normalizar el objeto Timestamp de Firebase a DateTime/DateTimeOffset al cruzar el límite del SDK.
- `TryClaimHost` solicita una migración solo cuando el host está ausente o el heartbeat lleva más de 25 segundos vencido. La sesión conserva la autoridad anterior hasta recibir el descriptor actualizado desde el backend.
- Los códigos válidos utilizan el alfabeto sin caracteres ambiguos `I`, `O`, `0` y `1`; el identificador es `room_{CODIGO}`.
- Capacidad de 2 a 4 participantes; los nuevos ingresos sólo se admiten en estado `WAITING`.
- El anfitrión emite heartbeat cada 10 segundos. Se considera inactivo al superar 25 segundos sin latido; también puede migrarse inmediatamente si ya no figura entre los miembros.
- La elección automática respeta el orden de `memberUids`, priorizando miembros no marcados como desconectados.
- Las acciones de invitados quedan ligadas a sala, UID autenticado, anfitrión vigente y ronda, siguiendo el formato de Firestore original. La versión monotónica se aplica a snapshots del anfitrión; el anfitrión es el único que puede procesar la cola.
- `ICommonspolyRoomTransport` define las operaciones de alto nivel. `FirebaseFirestoreRoomGateway` satisface `ICommonspolyRoomGateway` cuando se activa el símbolo Firebase; cada escritura sensible se aplica mediante transacción o reglas Firestore allowlisted y queda validada también por la seguridad del backend.
