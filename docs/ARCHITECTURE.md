# Tower Magnate: arquitectura

Versión 0.3, 5 de diciembre de 2026.

## Resumen

El juego es un cliente de Unity para Windows que corre toda la simulación en la máquina del jugador. El servidor solo guarda cuentas y partidas. El repositorio tiene estas partes:

| Parte | Qué contiene |
|---|---|
| `apps/unity` | El proyecto de Unity 6 (6000.6.3f1, Mono, URP). Cliente del juego: escena, interfaz, audio, herramientas de desarrollo y tests. |
| `packages/engine-cs` | El motor de la simulación en C#, una biblioteca `netstandard2.1` sin referencias a UnityEngine, con sus tests en xUnit, fixtures congelados y un benchmark. |
| `apps/server` | Node 22 con Fastify y PostgreSQL. Autenticación y partidas guardadas. No simula nada. |
| `tools/art` | Dibuja los sprites y arma los atlas en `assets/` (`pnpm art:build`). |
| `tools/sfx` | Genera los efectos de sonido y la música de `assets/sfx` y `assets/music` con ElevenLabs. |
| `scripts/unity` | Scripts de PowerShell que corren Unity en modo batch: sincronizar, tests, capturas, builds y mediciones. |
| `scripts/stack.ts` | `pnpm stack`, que envuelve `docker compose` para el stack de desarrollo y el de producción. |

En desarrollo, `pnpm stack up -d` levanta `postgres` (puerto 4100) y `server` (puerto 4101) en docker, y el cliente se compila con `scripts/unity/build.ps1 -Development`.

## Motor

El motor está en `packages/engine-cs`. Recibe un estado, una lista de comandos y una cantidad de pasos, y devuelve el estado nuevo y los eventos que ocurrieron. No sabe nada de usuarios ni de red. Con eso se puede probar sin cliente y sin base de datos.

- Paso fijo: 1 paso son 10 segundos del juego, o sea 8.640 pasos por día del juego, unos 9,6 pasos por segundo real a velocidad 1.
- Es determinista: la aleatoriedad sale de un generador con semilla guardada en el estado. El mismo estado con los mismos comandos da siempre el mismo resultado, en .NET y en Mono.
- La fecha del juego se calcula desde el número de paso: el paso 0 es el lunes 1 de enero del año 1, 00:00. El calendario es propio y no usa `DateTime`.
- Los comandos son los del jugador: construir, demoler, cambiar precio, configurar ascensor, responder a un evento, cambiar película, poner nombre.
- Cada comando se valida dentro del motor y corre sobre una copia del estado. Si es inválido se rechaza con un código de error y el estado no cambia.
- Las partidas son el JSON del estado comprimido con gzip, con `schemaVersion` 1 (`EngineApi.ToGzip` y `EngineApi.FromGzip`).

Módulos internos: calendario, torre y grilla, catálogo, economía y contratos, personas y horarios, rutas, ascensores, estrés y evaluación, estrellas, eventos.

El motor empezó como port del motor de TypeScript (`packages/engine` y `packages/shared`), que el proyecto 5 quitó el 4 de diciembre de 2026. Los fixtures y las trazas de `packages/engine-cs/fixtures` los escribió ese motor y están congelados: guardan, para cada escenario, los comandos y un hash del estado y los eventos de cada día. Un cambio de reglas que altera una traza la actualiza a mano en el mismo cambio. La carpeta `Js/` reemplaza el comportamiento de JavaScript del que dependen esos fixtures (orden de claves, redondeo, texto de números). Las reglas para escribir código del motor, los tests y las mediciones están en [`packages/engine-cs/README.md`](../packages/engine-cs/README.md). El diseño del port está en [`docs/superpowers/specs/2026-12-02-unity-port-design.md`](superpowers/specs/2026-12-02-unity-port-design.md).

## Cliente de Unity

El proyecto está en `apps/unity`. `scripts/unity/sync.ps1` compila el motor y copia la DLL a `Assets/Plugins`, junto con los atlas, la música, los efectos, las torres de desarrollo y los archivos que usan los tests. Los demás scripts lo corren antes, salvo con `-NoSync`.

Ensamblados, en `Assets/TowerMagnate`:

- `Core`: todo lo que no necesita la escena. `Host` (`SimHost`), `Saves` (inicio, sesión, guardado), `Views` y `Frames` (lo que se dibuja, armado desde el estado), `Plans` e `Interior` (dónde va cada sprite), `Ui` (modelos de la interfaz y la tabla de textos), `Audio` (reglas de efectos y música) y `Console` (el parser de la consola de desarrollo). Se prueba en EditMode sin escena.
- `Scene`: `TowerBootstrap`, la cámara, los renderers de la torre, el cielo, la luz y el posprocesado.
- `Ui`: la interfaz en UI Toolkit (UXML y USS en `Ui/Resources`), los presentadores de cada ventana y `Ui/Audio` (`AudioDirector` y `MusicPlayer`).
- `Dev`: la consola, el overlay de depuración, los argumentos `-tm` de la línea de comandos, el plan de capturas y el registrador de rendimiento. Un build de release no lo incluye.
- `Editor`: los builds del player y las tareas que corren los scripts en modo batch.

Hilos y frames:

- `SimHost` corre una torre en su propio hilo ("TowerMagnate.Sim"). Ese hilo es dueño del estado y el único que llama al motor. El hilo principal le manda comandos, cambios de velocidad y consultas por una cola, y recibe resultados y eventos por otra. Ningún hilo espera al otro, salvo al salir.
- Después de cada avance el hilo de simulación arma un frame de dibujo con lo que muestra la escena y la interfaz, y lo publica en un triple buffer. La escena toma el último frame en `Update`.
- Los textos de la interfaz salen de `Ui/Resources/Strings/es.json`. La interfaz está en español; el código, en inglés.

Inicio y guardado:

- `ServerAddress` elige el servidor: `TM_SERVER_URL`, después `StreamingAssets/server.json` (`{ "url": "..." }`) y, en un build de desarrollo, `http://localhost:4101`.
- `SessionStore` guarda el token de sesión en `persistentDataPath/session.json`. `StartFlow` pide `/api/auth/me` y `POST /api/v2/tower/play`, baja la partida con `GET /api/v2/tower/save` o crea una torre nueva con la semilla del servidor. Si hay una copia local más nueva que nunca se subió, juega esa. Si la copia local pierde contra la del servidor, la renombra como archivo de conflicto antes de pisarla.
- `SaveCoordinator` guarda cada 30 segundos, 5 segundos después de un cambio y al salir. El hilo de simulación clona el estado entre pasos, y un hilo aparte lo serializa, escribe la copia local en `persistentDataPath/towers/<userId>/latest.tmsave` y la sube con `PUT /api/v2/tower/save`. Un guardado fallido se reintenta a los 5, 15, 30 y 60 segundos. Pasados 2 minutos sin guardar, la barra superior lo avisa en rojo. Sin servidor, el juego sigue y guarda solo la copia local.
- Si el servidor responde 409 (`staleToken`), otro cliente pidió la torre después. El cliente deja de guardar y muestra "La torre se abrió en otra computadora."
- La torre solo avanza con el juego abierto. Al cerrarlo se pausa y no se recupera ese tiempo.

Audio: `Core/Audio` decide qué efecto suena y cuándo (`SfxTriggers`, `SfxCues`) y qué pista de música sigue (`MusicPlaylist`). `Ui/Audio` los reproduce con `AudioSource`. El sonido, el volumen de efectos y el de música se guardan en `settings.json` con el resto de la configuración.

Ventana: el juego corre siempre en una ventana con bordes que el jugador puede cambiar de tamaño, y el tamaño de la ventana es la resolución. No hay pantalla completa.

El diseño del cliente está en [`2026-12-02-unity-client-design.md`](superpowers/specs/2026-12-02-unity-client-design.md), el de la interfaz en [`2026-12-03-unity-ui-design.md`](superpowers/specs/2026-12-03-unity-ui-design.md) y el del audio y el cierre del port en [`2026-12-04-unity-project5-design.md`](superpowers/specs/2026-12-04-unity-project5-design.md).

## Servidor

El servidor no simula torres ni abre las partidas: guarda el bloque que manda el cliente y lo devuelve. El diseño está en [`docs/superpowers/specs/2026-12-02-unity-server-design.md`](superpowers/specs/2026-12-02-unity-server-design.md).

- Autenticación: registro y login con usuario y contraseña. Las contraseñas se guardan con argon2id. `POST /api/auth/login` y `POST /api/auth/register` con el encabezado `x-session-mode: token` devuelven `{ user, token }` y el cliente manda el token como `Authorization: Bearer <token>`. Sin ese encabezado la sesión va en una cookie `httpOnly`, `SameSite=Lax`. La tabla `sessions` guarda el hash del token. Las sesiones no vencen; `POST /api/auth/logout` borra la sesión. `GET /api/auth/me` devuelve el usuario y si tiene el menú de desarrollo. Un encabezado `Authorization` que no es `Bearer` o un token sin sesión dan 401.
- Login y registro aceptan 10 intentos por minuto por IP y ruta (`AUTH_ATTEMPTS_PER_MINUTE` cambia el número).
- Las peticiones que cambian algo y traen un encabezado `Origin` de otro sitio reciben 403. El cliente de Unity no manda `Origin`. `ALLOWED_ORIGINS` agrega orígenes permitidos.
- `POST /api/v2/tower/play` crea la torre del usuario la primera vez, con una semilla al azar en `[0, 2^32)`, y emite un token de juego nuevo que deja viejos a los anteriores. Devuelve `{ token, seed, save }`; `save` es `null` si la torre nunca se guardó y si no trae `{ schemaVersion, savedAt, bytes }`.
- `GET /api/v2/tower/save` devuelve la última partida tal como se subió, en `application/octet-stream`, sin `Content-Encoding`, con los encabezados `x-save-schema-version` y `x-saved-at`.
- `PUT /api/v2/tower/save` recibe los bytes de `EngineApi.ToGzip`, con `x-play-token` y `x-save-schema-version`. Revisa, en este orden: sesión, token y cuerpo presentes, que el token sea el vigente (antes de descomprimir), que la versión esté en `[1]`, y que el cuerpo sea gzip entero de hasta 32 MB descomprimido. Lo descomprimido se descarta. El token se vuelve a revisar con la fila bloqueada en la misma transacción que escribe. Límite de 4 MB comprimido.
- `POST /api/v2/tower/reset` con `{ "confirm": true }` borra las partidas, elige otra semilla y borra el token de juego. Devuelve `{ seed }`.
- Los errores son `{ error, code }`: `notLoggedIn` (401), `noTower` y `noSave` (404), `invalidSave` y `unsupportedSchema` (400), `staleToken` (409), `saveTooLarge` (413) y `resetNotConfirmed` (400). El texto en español es para mostrar; el cliente decide por el código.
- `/health` y `/api/health` responden `{ status, version, database }`.
- Tablas: `users`, `sessions`, `towers_v2` (una fila por usuario con semilla y token de juego) y `tower_saves_v2` (las 3 partidas más nuevas, con `save_gz` en almacenamiento `external` porque ya viene comprimido). La migración `0007_drop_web_towers.sql` borró las tablas del cliente web.
- Costo por jugador: un guardado cada 30 segundos como máximo, con un gunzip para validar y una fila escrita. Una torre completa (15.000 personas) pesa unos 200 KB con gzip.
- El código de las partidas está en `apps/server/src/towers-v2/`. Los tests suben `fixtures/engine-cs-new-tower.save.gz`, una partida escrita por `EngineApi.ToGzip`, y un test en C# comprueba que ese archivo carga como una torre nueva con semilla 42.

## Assets

- `assets/sprites/` y `assets/atlases/`: PNG generados por `tools/art` con `pnpm art:build`. No se suben al repositorio; `sync.ps1` los genera y los copia al proyecto de Unity.
- `assets/sfx/` y `assets/music/`: efectos y música generados con ElevenLabs por `tools/sfx`. La clave se lee del entorno, de un `.env` local que no se sube o de `~/.claude/elevenlabs.env`.

## Calidad

- xUnit para el motor (`dotnet test packages/engine-cs`), con las trazas congeladas como oráculo.
- Tests de EditMode y PlayMode de Unity (`scripts/unity/test.ps1`). Los de la categoría `Server` hablan con el stack local y se ignoran si no responde.
- Capturas de cada pantalla con `scripts/unity/shots.ps1` y mediciones de rendimiento con `scripts/unity/perf.ps1`.
- Vitest para el servidor, las herramientas y los scripts (`pnpm test`).
- ESLint y Prettier para el código TypeScript.
- GitHub Actions corre lint, tipos, Vitest y los tests del motor en cada PR. Los tests de Unity se corren en una máquina con Unity.

## Ramas y versiones

- `master` es la rama estable y `develop` la de integración.
- Idioma: código, nombres de archivo, commits, ramas y PRs en inglés. La interfaz del juego en español.
- Los commits y los PR no mencionan herramientas de generación de código. Los comentarios en el código son cortos y solo aparecen cuando algo no se entiende leyendo. Se prefiere código largo y claro antes que código compacto y difícil de leer.
