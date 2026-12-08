# Decisión de proveedor para el multijugador

## Objetivo

Conservar el protocolo de salas del juego web (Firebase Authentication + Cloud Firestore) sin acoplar el motor de reglas de Unity a un SDK que no esté soportado en todas las plataformas previstas.

## Compatibilidad verificada

La documentación oficial de Firebase para Unity distingue entre:

- **Android e iOS:** plataformas móviles admitidas por el SDK de Firebase Unity, incluyendo Authentication y Cloud Firestore.
- **Windows, macOS y Linux:** el soporte de escritorio se declara beta y destinado a flujos de desarrollo en el Editor/desktop, no a distribuir públicamente el juego.
- **WebGL:** no figura como plataforma soportada por el SDK Firebase Unity. Para este destino se debe integrar el Firebase JavaScript SDK mediante un bridge JavaScript de WebGL o un backend HTTP compatible.

Fuentes oficiales consultadas:
- https://firebase.google.com/docs/unity/setup
- https://firebase.google.com/docs/unity/learn-more

## Arquitectura elegida

- `Core/Networking/CommonspolyAuthenticatedRoomTransport.cs` ya implementa el adaptador de transporte de alto nivel: exige correo verificado y token de identidad, vincula el UID autenticado al UID local solicitado, limita payloads y solo emite el descriptor después de validar el documento de sala y su membresía. También resuelve el carácter asíncrono del login en la llamada síncrona de la sesión, encolando la primera unión hasta terminar la autenticación.
- `CommonspolyNetworkSession` acepta un descriptor automáticamente al recibir el evento de sala, tanto por ID como por código. Valida la concordancia `roomCode` / `roomId`, anfitrión, capacidad, orden de miembros, UID local, versión y ronda. `TryClaimHost(nowUnixMilliseconds)` exige conexión activa y aplica localmente la misma condición de host ausente o heartbeat con más de 25 s; el gateway debe ejecutar el takeover como escritura/transacción condicional, y la sesión no cambia su autoridad hasta recibir el descriptor actualizado.
- `Core/Networking/CommonspolyFirestoreActionQueueService.cs` y `ICommonspolyFirestoreActionTransactionRunner` definen el contrato transaccional para crear intents y confirmar su procesamiento. El driver debe leer el documento de sala (y, al confirmar, también el documento de acción) dentro de una misma transacción, construir el patch usando los datos frescos, crear solo si el ID no existe y actualizar solo `processed=true` al confirmar. La autorización final corresponde a las reglas de `rooms/{roomId}/actions/{actionId}`.
- `Core/Networking/CommonspolyFirestoreActionMutations.cs` replica el esquema de acción web: ocho campos permitidos, UID autenticado, host epoch, alias de miembro, ronda y payload de hasta 180 caracteres; `createdAt` usa el marcador de timestamp del servidor. La confirmación requiere host actual y acción no procesada, sin cambiar el payload.
- `Core/Networking/CommonspolyFirestoreActionBatchMapper.cs` transforma los resultados de la consulta del anfitrión; la implementación Firestore debe conservar la consulta web `where(hostUid == hostUID)`, `where(processed == false)` y `limit(25)`; el mapeador ordena localmente por `createdAt` ascendente y desempata por ID. Así no se amplía el alcance de lectura más allá del anfitrión corriente ni se exige un índice compuesto nuevo. El mapeador comprueba el esquema, rechaza IDs/tipos inválidos y filtra procesadas.
- `Platforms/Firebase/FirebaseFirestoreTransactionRunners.cs` implementa `ICommonspolyFirestoreRoomTransactionRunner` y `ICommonspolyFirestoreActionTransactionRunner` con `FirebaseFirestore.RunTransactionAsync`: lee la sala (y para acciones también el documento de acción) dentro de la transacción, ejecuta los builders sobre valores actuales, aborta sin escribir cuando son rechazados, convierte recursivamente el marcador a `FieldValue.ServerTimestamp`, normaliza `Firebase.Firestore.Timestamp` a `DateTimeOffset` al recibir datos y deja al SDK reintentar conflictos.
- `Core/Networking/CommonspolyFirestoreRoomMutations.cs` prepara los parches limitados de publicación, heartbeat y takeover. La mutación de takeover incrementa `stateVersion`, cambia los flags `isHost`, agrega el anfitrión previo a `disconnectedUids` y pone su personaje bajo control BOT, conservando el resto del snapshot y permitiendo la migración en lobby con un único personaje. Los campos de hora son marcadores que el adaptador debe traducir a `FieldValue.ServerTimestamp`; la ventana de 25 segundos nunca se autoriza con el reloj local: las reglas Firestore comparan `request.time` con el heartbeat persistido. Los parches deben aplicarse dentro de una transacción que vuelva a leer el documento actual.
- `Core/Networking/CommonspolySnapshotApplier.cs` convierte el DTO de snapshot en una copia de `GameState`: verifica la versión del descriptor, fase, ronda, roster y estados de casillas; actualiza participantes/especuladores, recupera crisis conocidas por ID y alinea el orden de participantes con `activePlayerIndex`.
- `Core/Networking/CommonspolyNetworkSession.TryPublishSnapshot` acepta publicaciones únicamente del anfitrión autenticado y exige `stateVersion` consecutiva. `TryAcceptSnapshot` permite el snapshot inicial en la misma versión del descriptor y el estado final `GAME_OVER`, pero rechaza duplicados y retrocesos.
- La publicación solo está permitida cuando la sala ya está en `PLAYING`; el inicializador no puede iniciar una partida por sí solo desde el lobby. Antes de escribir, el host valida fases/modalidades, resultado, límites de jugador/especulador, campos de clima/crisis y las 40 casillas.
- Las acciones invitadas se vinculan al UID y alias registrados en la sala; el host no puede enviar intents por la cola de invitados. El procesamiento de `RECLAIM_SEAT` exige que el miembro esté marcado desconectado o que el personaje correspondiente figure bajo control BOT.
- El mapeador de snapshots replica los estados de todas las casillas que tienen `HasExplicitState`, incluidas las casillas de Bien Común Inalienable, como hace el serializador web.
- `Presentation/CommonspolyNetworkGameBridge` escucha los cambios del motor, serializa el snapshot y lo publica a través del contrato del gateway; en invitados aplica la última versión válida y bloquea el envío de jugadas si esa versión no se pudo hidratar.
- `Presentation/CommonspolyGameSession.cs` crea una base de réplica con los IDs oficiales del snapshot cuando el cliente todavía tiene otro roster, aplica el snapshot y bloquea la simulación local de bots en el invitado. `Presentation/CommonspolyNetworkGameBridge.cs` entrega snapshots en el hilo principal y no permite enviar jugadas hasta que la última versión se haya aplicado correctamente.
- El gateway debe implementar `ClaimHost` como operación atómica/condicional basada en el documento actual: validar `request.auth.uid` miembro, anfitrión previo distinto, sala no finalizada, host ausente o `hostHeartbeatAt` vencido (>25 s), fijar el nuevo UID y `hostHeartbeatAt = serverTimestamp()`, preservar o incrementar `stateVersion` y actualizar únicamente los campos permitidos por la regla Action 5 de `firestore.rules`. Nunca confiar en el reloj local como autoridad del servidor; `nowUnixMilliseconds` solo evita solicitudes prematuras en el cliente.
- La sesión del anfitrión puede suscribirse a las acciones de invitados. Antes de exponerlas, valida UID, anfitrión vigente, membresía, ronda, tipo, longitud y estado procesado; las entrega ordenadas por fecha y evita duplicados. Tras aplicar una acción, el juego puede confirmar su procesamiento en Firestore a través del transporte.
- `Platforms/Firebase/FirebaseUnityAuthProvider.cs` implementa `ICommonspolyAuthProvider` con Firebase Auth: permite reutilizar una sesión autenticada o iniciar sesión por email/contraseña desde la UI, recarga el usuario, exige token actual y expone el indicador de correo verificado. `FirebaseUnityBootstrap` comprueba dependencias antes de instanciar Auth/Firestore. Ambos archivos están bajo `#if COMMONSPOLY_FIREBASE_UNITY`.
- `Presentation/CommonspolyNetworkGameBridge.cs` activa la cola de acciones en el anfitrión, procesa sus callbacks en el hilo principal de Unity, verifica que el UID remitente sea dueño del personaje activo y despacha las acciones a `CommonspolyGameSession`. También ofrece el envío validado de intenciones para invitados, y emite el chat como evento para conectarlo a una futura vista.
- `CommonspolyGameSession.UiApplyNetworkAction` reutiliza las reglas de juego para decisiones de recursos, cartas, rescate, tragedia, burocracia, crowdfunding, Ágora y votaciones vecinales. Los rechazos de las reglas no se confirman como acciones aplicadas.

1. El dominio, las reglas, `CommonspolyNetworkSession` y `CommonspolySnapshotMapper` permanecen independientes de Firebase.
2. La implementación concreta satisface `ICommonspolyRoomTransport`; no se agrega el SDK de Firebase al manifiesto Unity mientras no exista una estrategia por plataforma validada.
3. Android/iOS podrán utilizar el SDK Firebase Unity oficial para Auth y Firestore.
4. WebGL necesitará un bridge hacia Firebase JavaScript SDK, manteniendo el mismo esquema de documentos y acciones.
5. Windows/Linux/Steam Deck no deben depender de la distribución pública del SDK Firebase Unity desktop beta. Para esos targets se evaluará un cliente HTTP autenticado o un gateway realtime que valide Firebase ID tokens y aplique el protocolo de salas. Las escrituras no deben usar credenciales privilegiadas desde el cliente.
6. Todas las variantes deben respetar las reglas Firestore existentes: correo verificado, allowlist de campos, miembro autenticado, anfitrión vigente, sala no finalizada y cola de acciones.

## Estado

- Contratos de transporte y ciclo de vida: implementados.
- Solicitud Unity de migración condicionada al heartbeat, lectura del timestamp del anfitrión y espera del descriptor autoritativo: implementada; el takeover real sigue pendiente del gateway y transacción Firestore.
- Adaptador autenticado neutral, recepción validada de descriptores, cola de acciones del anfitrión y puente de despacho a las reglas Unity: implementados; pruebas EditMode declaradas (sin backend concreto).
- Mapeo de `GameState` al snapshot compacto de Firestore y contrato neutral de publicación de snapshots por el anfitrión: implementados.
- Builders allowlisted, coordinadores de transacción y mapeador de lotes: implementados y cubiertos por pruebas EditMode declaradas. Drivers Firebase Unity para transacciones de sala/acciones, traducción de timestamps de servidor y listeners realtime: incorporados detrás de `COMMONSPOLY_FIREBASE_UNITY`; quedan pendientes integración con un gateway completo y pruebas de compilación/runtime con los paquetes reales.
- Gateway completo por plataforma, operaciones de alta/unión/listado/salida/presencia, integración de las piezas Firebase en `ICommonspolyRoomGateway`, bridge WebGL, gateway HTTP escritorio, heartbeat/migración end-to-end y pruebas de integración con un proyecto Firebase: pendientes.
- El snapshot Firestore vigente no contiene todos los subsistemas: omite detalles de eventos meteorológicos dinámicos, identidad y peso de votos vecinales, y registros/replay. El invitado muestra una advertencia cuando aplica una réplica con estos datos incompletos; para fidelidad total habrá que ampliar el contrato y actualizar de forma compatible las reglas Firestore y el cliente web.
- No hay credenciales, archivos de configuración Firebase ni proyecto de backend incluidos en el repositorio.

No declarar el multijugador online operativo hasta que los adaptadores se implementen y se prueben con dos o más clientes reales.
