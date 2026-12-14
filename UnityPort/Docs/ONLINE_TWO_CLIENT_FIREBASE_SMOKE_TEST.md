# Commonspoly Unity — prueba manual online con dos clientes Firebase

Este procedimiento comprueba el flujo online real entre dos clientes Unity y Firestore. No utiliza los transportes falsos de NUnit. Debe ejecutarse con un proyecto Firebase de prueba y dos cuentas distintas con correo verificado.

## 1. Requisitos previos

- Abrir `UnityPort` con la versión de Unity fijada en `ProjectSettings/ProjectVersion.txt`.
- Importar los paquetes oficiales de Firebase Unity Auth y Firestore, además de Firebase App/Core.
- Configurar los archivos oficiales de plataforma (`google-services.json` o `GoogleService-Info.plist`) en el proyecto local. No subir claves privadas o archivos de configuración sensibles al repositorio.
- Habilitar Email/Password en Firebase Authentication y verificar las dos cuentas que se usarán.
- Publicar el archivo raíz `firestore.rules` de esta rama en un proyecto Firebase de pruebas.
- Las reglas y el gateway admiten acciones web antiguas de ocho campos y acciones Unity nuevas de diez campos; no hace falta migrar manualmente los documentos históricos. El ACK web antiguo de solo `processed=true` también se interpreta como confirmación genérica por Unity.
- Publicar los índices compuestos que Firestore solicite para las consultas de salas/acciones. No desactivar las reglas para que el test pase.
- Definir `COMMONSPOLY_FIREBASE_UNITY` en los Player Settings y comprobar que la assembly `Commonspoly.Platforms.Firebase` queda habilitada.

## 2. Crear una escena de prueba

1. Abrir el proyecto en Unity Editor.
2. Ejecutar **Commonspoly → Online → Create Online Lobby Scene**.
3. Abrir `Assets/Scenes/CommonspolyOnline.unity`.
4. Comprobar que hay un objeto `CommonspolyGameplay` con tablero/HUD y otro `CommonspolyOnlineLobby` con el documento del vestíbulo.
5. Ejecutar Play Mode y comprobar que el bootstrap informa correctamente si Firebase está listo. Si falta el SDK, configuración o dependencias, corregir eso antes de probar la partida.

## 3. Preparar dos clientes

- Cliente A: iniciar una build Standalone o una primera instancia de la aplicación con la cuenta Firebase A.
- Cliente B: iniciar una segunda build/instancia con la cuenta Firebase B.
- No utilizar la misma cuenta en ambas instancias: el test necesita dos UID autenticados diferentes.
- En ambos clientes, comprobar que el vestíbulo reconoce el usuario autenticado y que el email está verificado.

Para evitar conflictos con el Editor, es preferible usar dos builds Standalone de prueba; también puede utilizarse el Editor más una build si el entorno Firebase y el backend aceptan ambas conexiones.

## 4. Crear y lanzar la sala

1. En el cliente A, introducir un alias, elegir personaje y crear una sala pública o privada.
2. Copiar el código de seis caracteres que muestra el anfitrión.
3. En el cliente B, entrar mediante ese código, elegir otro personaje y marcar disponibilidad.
4. En A, comprobar que B aparece como miembro, con el personaje y estado de disponibilidad correctos.
5. El anfitrión pulsa **INICIAR PARTIDA**.
6. Verificar que ambos clientes muestran la misma ronda inicial, los mismos participantes, posiciones y estado de los bienes. El panel del lobby se oculta al entrar en `PLAYING`.

## 5. Verificar una acción aceptada

1. Comprobar en el snapshot inicial qué personaje ocupa el turno activo.
2. En el cliente que controla ese personaje, pulsar **LANZAR DADO**.
3. En Firestore, abrir `rooms/{roomId}/actions/{actionId}`. Verificar que la acción comienza con `processed=false`, `resultStatus=PENDING` y `resultCode=""`.
4. Si el anfitrión es Unity, el documento debe quedar `processed=true`, `resultStatus=ACCEPTED`, `resultCode=OK` (o un código explícito del anfitrión). Si el anfitrión es el cliente web antiguo, puede cambiar solo `processed=true`; los campos de recibo siguen ausentes (acción web antigua) o en `PENDING`/vacío (acción Unity nueva), y el listener Unity interpreta ese ACK como `ACCEPTED / LEGACY_ACK`.
5. Si el anfitrión es Unity, comprobar que el documento de sala avanza exactamente una versión y contiene el resultado autoritativo correspondiente. El snapshot y el recibo deben quedar confirmados en la misma transacción; no debe quedar persistido un recibo procesado con el snapshot anterior ni un snapshot avanzado con la acción todavía pendiente.
6. Comprobar que el cliente invitado sincroniza el mismo dado, fase, ronda y posiciones.
7. Verificar que el cliente invitado deja de mostrar la espera cuando aplica la nueva instantánea.

## 6. Verificar un rechazo y el aislamiento del recibo

1. Preparar una build de invitado con **Development Build** activado, o ejecutar el cliente invitado en el Editor. El panel de diagnóstico está compilado solo bajo `UNITY_EDITOR` o `DEVELOPMENT_BUILD`; no aparece en builds de producción.
2. Esperar hasta que el personaje seleccionado por el cliente invitado sea el jugador activo, esté en `PlayerTurnReady` y no se encuentre en el Ágora. El panel **DIAGNÓSTICO ONLINE** aparece abajo a la derecha solo en el cliente invitado online.
3. Pulsar **ENVIAR RECHAZO CONTROLADO**. El cliente envía `StayAgora` por el mismo método y canal de recibos que una acción de juego normal. Como el personaje no está en el Ágora, el anfitrión debe rechazarla con `ACTIVE_PLAYER_NOT_IN_AGORA`.
4. En Firestore, comprobar que el documento queda `processed=true`, `resultStatus=REJECTED` y `resultCode=ACTIVE_PLAYER_NOT_IN_AGORA`. El anfitrión no debe modificar el estado de juego por esta acción; sí publica el snapshot autoritativo posterior que permite cerrar la espera del invitado.
5. Verificar que el panel del invitado muestra el rechazo y que el bloqueo de acción se libera. Se puede repetir la prueba en el siguiente turno propio, siempre que el personaje siga fuera del Ágora.
6. Comprobar que otra cuenta miembro no puede leer el documento de acción ajeno, mientras que el anfitrión sí puede leerlo para completar su transacción.
7. Comprobar que un cliente invitado no puede actualizar `processed`, `resultStatus` o `resultCode` directamente.

No editar manualmente el documento para simular una decisión del host: las reglas solo deben permitir que el anfitrión escriba el resultado.

## 7. Verificar heartbeat y migración automática del anfitrión

1. Iniciar una sala con A como anfitrión y B como invitado, lanzar la partida y mantener ambas instancias conectadas. La migración automática se prueba en `PLAYING`; las salas `WAITING` mantienen heartbeat pero no ejecutan esta recuperación con snapshot.
2. En el documento `rooms/{roomId}`, observar `hostHeartbeatAt`: debe renovarse aproximadamente cada 10 segundos mientras A siga conectado, incluso cuando nadie esté jugando ni enviando acciones.
3. Cerrar abruptamente A (sin usar **SALIR DE LA SALA**) o desconectar su red. Mantener B conectado.
4. Esperar a que el último heartbeat supere el umbral de 25 segundos. B solicitará la migración desde el puente online; no debe declararse anfitrión antes de recibir la actualización confirmada por Firestore.
5. Verificar en el documento de sala que `hostUid` pasa a B, `hostHeartbeatAt` se renueva y `stateVersion` avanza. El personaje del anfitrión anterior queda bajo control BOT en `playersSummary` y su UID se agrega a `disconnectedUids`.
6. Confirmar que B aplica el snapshot migrado, se suscribe a las acciones pendientes y publica la siguiente versión autoritativa. La partida debe continuar desde las mismas posiciones, ronda, fase y bienes.
7. Volver a conectar A con la misma cuenta, tanto recuperando la conexión como reabriendo el cliente y uniéndose otra vez a la sala existente. Verificar que A recibe el nuevo `hostUid`, pasa a ser invitado y no publica snapshots ni procesa acciones como anfitrión. Cuando el snapshot vigente ya esté aplicado, A debe enviar automáticamente una sola acción `ReclaimSeat` si su UID figura en `disconnectedUids` o su personaje está en control BOT. B debe confirmarla y guardar en una transacción el snapshot con el personaje en HUMAN, la retirada del UID de `disconnectedUids` y el recibo de la acción.
8. Repetir la prueba con dos invitados conectados durante el vencimiento. Aunque ambos soliciten la toma de control, Firestore debe aceptar un solo ganador y ambos clientes deben converger al mismo `hostUid`.
9. Repetir con una acción de invitado y detener abruptamente A mientras su transacción atómica está en vuelo. Si Firestore alcanzó a confirmar, el documento de sala y el recibo deben reflejar ambos el mismo commit, y B debe continuar desde esa versión sin reprocesar la acción. Si la transacción no se confirmó, la acción seguirá pendiente y B debe cerrarla como `HOST_EPOCH_EXPIRED` sin aplicar sus reglas al nuevo estado.
10. Reconectar A y comprobar que no reintenta el callback ni el snapshot de su época anterior. Si vuelve a obtener el rol de anfitrión más adelante, debe volver a consultar únicamente las acciones todavía pendientes bajo el nuevo descriptor.

No adelantar el reloj del equipo para forzar el test: las reglas de Firestore comparan el heartbeat con `request.time` del servidor. No borrar ni editar manualmente el documento de sala durante la prueba.

## 8. Verificar presencia individual y desconexiones simultáneas

1. Crear una sala de cuatro participantes: A como anfitrión y B, C y D como invitados. Confirmar que aparecen los documentos `rooms/{roomId}/presence/{uid}`, cada uno con los campos `uid`, `connected` y `lastSeenAt`. El timestamp debe ser de servidor.
2. Observar que cada cliente actualiza su propio documento aproximadamente cada 10 segundos. El listener del anfitrión debe consultar solo los UID que siguen en `memberUids`, para que documentos históricos de antiguos miembros no desplacen las concesiones activas del límite de cuatro. Intentar desde B escribir el documento de C: Firestore debe denegar la operación. Intentar listar la colección desde un invitado: también debe denegarse.
3. En B y C, cerrar la aplicación o ponerla en segundo plano al mismo tiempo. En un cierre limpio, ambos deben publicar `connected=false`; en una caída abrupta, el anfitrión debe detectar la expiración cuando `lastSeenAt` supere 25 segundos.
4. Mantener A conectado. Confirmar que el anfitrión recibe ambas presencias, agrupa los dos UIDs desconectados y realiza una sola transacción de reconciliación. En el documento de sala deben avanzar juntos `stateVersion`, `disconnectedUids` y `playersSummary`; los personajes de B y C deben pasar a `BOT`. D debe seguir en `HUMAN`.
5. Volver a conectar B y C. Sus concesiones nuevas deben retirar sus UIDs de `disconnectedUids`, pero los personajes deben seguir en `BOT` hasta que cada uno envíe `ReclaimSeat`. Verificar que cada recuperación cambia su personaje a `HUMAN` y guarda el recibo, todo en la misma transacción de acción.
6. Repetir en un dispositivo móvil dejando la aplicación en segundo plano y reanudándola sin cortar la conexión. Al volver, el cliente debe actualizar `connected=true` y, si el asiento pasó a `BOT` durante la pausa, enviar una única acción `ReclaimSeat` sin requerir un evento de reconexión del socket.
7. Repetir el escenario con un invitado que se desconecta y vuelve antes de que venza el plazo. Su concesión fresca no debe convertirlo en BOT ni generar una reconciliación innecesaria.
8. Repetir la desconexión múltiple mientras el anfitrión está reconectando. No debe procesar acciones ni publicar snapshots durante la desconexión; al recuperar la conexión debe reanudar el listener de presencia y reconciliar con el estado completo más reciente. No debe usar concesiones almacenadas antes del corte: debe esperar el snapshot inicial fresco del listener y no marcar como BOT a miembros cuyas concesiones ya se renovaron.

No adelantar el reloj del dispositivo para acelerar los vencimientos. Usar los timestamps de servidor de Firestore. Esta prueba requiere un proyecto Firebase real con las reglas actualizadas publicadas.

## 9. Criterios de aceptación

- Dos UID distintos están en la misma sala y cada uno controla el personaje seleccionado.
- Solo el anfitrión aplica las reglas y publica snapshots.
- El anfitrión conectado renueva su heartbeat aproximadamente cada 10 segundos; los invitados esperan más de 25 segundos sin heartbeat antes de solicitar la migración.
- Tras la migración, solo el cliente cuyo UID confirma Firestore en `hostUid` toma autoridad y reconstruye la partida desde el último snapshot autoritativo.
- El listener puede emitir el descriptor de takeover antes del snapshot de la misma versión: el nuevo anfitrión debe mantener la cola pausada, esperar ese snapshot exacto y no publicar estado local durante la ventana de sincronización.
- Cuando cambia `hostUid`, cualquier commit en memoria perteneciente a la época anterior se descarta; solo el anfitrión vigente vuelve a descubrir acciones sin procesar.
- Al reconectarse o reabrir la sala, un antiguo jugador desconectado recupera su asiento con una sola acción `ReclaimSeat` después de aplicar el snapshot actual; si el personaje ya está HUMAN y no figura como desconectado, no envía esa acción.
- Los intents de juego que quedaron pendientes de un miembro desconectado o con asiento BOT se rechazan con `ACTION_MEMBER_DISCONNECTED`; antes de recuperar el asiento, el invitado tampoco puede enviar chat u otras acciones normales. `ReclaimSeat` es la única excepción.
- Si el anfitrión pierde conexión temporalmente, la cola de acciones se conserva pero no se procesa ni se publican snapshots hasta que el transporte vuelva a `Connected`.
- Si el descriptor confirma un cambio de `hostUid` o la sala deja de estar `PLAYING`, el puente anterior descarta su cola local y no intenta ejecutar intents de esa época.
- El nuevo anfitrión consulta todos los documentos aún no procesados; los intents de una época anterior o de una ronda ya cerrada se rechazan con recibos terminales `HOST_EPOCH_EXPIRED` o `ACTION_ROUND_EXPIRED`, sin aplicarlos al estado nuevo.
- Las acciones cuyo autor ya abandonó la sala también reciben `ACTION_MEMBER_NOT_FOUND`; no quedan invisibles por la ausencia del miembro en el roster actual.
- Para una acción resuelta por Unity, verificar que el anfitrión confirma el snapshot y el recibo (`processed`, `resultStatus`, `resultCode`) mediante una única transacción Firestore. No debe existir un estado persistido donde solo uno de esos dos documentos refleje el commit.
- Mientras el commit está en vuelo, el anfitrión no procesa la siguiente acción de la cola.
- Si la transacción devuelve un error temporal, el anfitrión reintenta el mismo snapshot y recibo; no vuelve a ejecutar las reglas de juego ni calcula una segunda versión.
- Si Firestore confirmó la transacción pero se perdió la respuesta al cliente, el reintento del mismo snapshot/recibo se acepta idempotentemente y no avanza dos veces `stateVersion`.
- Repetir el caso con una acción que termine la partida: si el descriptor ya muestra `FINISHED` pero el cliente no recibió el resultado del commit, el anfitrión conectado aún debe poder reintentar y cerrar el recibo pendiente; esto no habilita nuevas acciones.
- La atomicidad está implementada en el adaptador `RunTransactionAsync`; la prueba de dos clientes, las reglas publicadas y una interrupción controlada del proceso anfitrión todavía deben validarse con un proyecto Firebase real.
- El cliente invitado no calcula ni modifica localmente el resultado del dado.
- Cada acción propia recibe un estado `ACCEPTED` o `REJECTED` desde el documento que le pertenece.
- Los recibos de otros usuarios no llegan al cliente local.
- El snapshot final de ambos clientes coincide.
- Un error local del listener se informa como fallo de verificación, no como rechazo del anfitrión; la interfaz mantiene el bloqueo hasta recibir el snapshot autoritativo para evitar duplicar la acción.
- Las reglas de Firestore permanecen habilitadas y no se conceden escrituras adicionales al invitado.
- La consulta de presencia del anfitrión queda limitada a los UID que actualmente pertenecen a la sala; documentos antiguos de miembros que salieron no ocupan el máximo de cuatro resultados.

## 10. Datos a registrar si falla

Anotar el código de sala (no publicar credenciales), plataformas/builds utilizadas, versión de snapshot antes y después, UID parcialmente enmascarado, estado de conexión y código de error. No compartir contraseñas, ID tokens, API keys privadas ni documentos completos de autenticación.

**Estado del procedimiento:** guía creada; todavía no ejecutada contra un proyecto Firebase real. Los tests EditMode existentes utilizan dobles de transporte y no sustituyen esta prueba de integración.
