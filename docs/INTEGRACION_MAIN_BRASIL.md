# Integración pendiente de main y Brasil

**Estado actual.** Las dos ramas siguen separadas. La meta es conservar los
menús y las tres dificultades de Goopy de `main`, junto con las mejoras de
movimiento, daño y reanimación de Brasil. La integración propuesta se haría
en una tercera rama. **Todavía no existe una entrega integrada.**

## Puntos de partida

| Rama | Código revisado | ZIP de Windows x64 | Qué conservar |
| --- | --- | --- | --- |
| `main` | [c92ef35](https://github.com/gilomx/co-ophead/commit/c92ef3547bf27056345143a6abad40fb06bb2f79) | `Coophead-0.12.13-Windows-x64-PRUEBA-GOOPY.zip` | Menús del mapa y pausa sincronizados, controles de equipamiento, dificultad, KO, resultados y regreso al mapa. |
| `codex/goopy-brasil-0.12.13` | [af724d1](https://github.com/gilomx/co-ophead/commit/af724d1e28933275326b863c7162941b814952a6) | `Coophead-0.12.13-Windows-x64-PRUEBA-NORMAL.zip` | Controles redundantes, predicción de P2, revisión del daño por el host, reanimación confirmada y equipo básico temporal. |

El ancestro común es `d1d56b6`. La rama local `main` quedó en ese punto en esta
PC. Usar `origin/main` actualizado para iniciar la integración. Si las ramas
avanzaron, revisar primero los commits posteriores a los de la tabla.

**Para jugar ahora, ambos deben usar el mismo ZIP.** La versión del launcher de
esta PC en el momento de la entrega era `PRUEBA-NORMAL`. Las dos compilaciones
anuncian 0.12.13, token `0x001213` y protocolo 14. El número de versión por sí
solo no permite detectar que hablan formatos distintos. Comprobar el SHA-256
contra `releases/SHA256SUMS.txt` de la rama correspondiente.

## Cómo empezar cuando se retome el trabajo

Con el árbol de trabajo limpio, desde la raíz del repositorio en PowerShell,
crear una rama independiente. Estos comandos son para la integración futura.

```powershell
git status --short --branch
git fetch origin
git log --oneline --left-right origin/main...origin/codex/goopy-brasil-0.12.13
git switch --no-track -c codex/integracion-goopy-brasil origin/main
git merge --no-commit --no-ff origin/codex/goopy-brasil-0.12.13
git diff --name-only --diff-filter=U
```

En esta dirección de la fusión, `ours` corresponde a la rama creada desde
`main` y `theirs` a Brasil. Resolver los bloques por función. Elegir un archivo
completo de un solo lado perdería cambios en los puntos que siguen.

## Decisión pendiente sobre el equipamiento

En `main`, el host espera el equipamiento del invitado antes de habilitar
**EMPEZAR**. Brasil permite empezar al conectar y aplica a ambos un equipo
temporal con Lanzaguisantes, sin secundaria, súper ni amuleto. También bloquea
los cambios del menú de equipo en `Patches/PlayerSpawnPatches.cs`.

**Propuesta para la primera prueba.** Mantener el equipo básico para aislar
los fallos de red y conservar la lógica de personalización de `main` para
probarla por separado. La elección definitiva sigue abierta. Revisar juntos
`MainMenuIntegration.cs`, `RemoteInputLab.cs` y los parches del menú. Evitar que
el host espere datos que el invitado no envía. Si se usa el equipo básico,
el menú debe mostrarlo sin aceptar cambios. Si se habilita la personalización,
comprobar arma, amuleto y vida máxima de cada jugador en ambas pantallas.
Al desconectar se deben conservar las partidas y los equipos originales.

## Orden recomendado de integración

Las rutas de código siguientes parten de `src/Coophead/`. Revisar también
las partes que Git combine automáticamente.

### 1. Transporte y compatibilidad

Los tamaños actuales en bytes permiten detectar si se perdió algún campo
al combinar los archivos en `Transport/`.

| Mensaje | Archivo | main | Brasil |
| --- | --- | ---: | ---: |
| Controles | `InputFramePacketCodec.cs` | 58 | 75 |
| Estado del jugador | `LanPlayerStatePacketCodec.cs` | 74 | 82 |
| Estado del jefe | `LanBossStatePacketCodec.cs` | 54 | 58 |

- Proponer **0.12.14**, token `0x001214` y **protocolo 15** si siguen libres.
  Actualizar `Plugin.cs`, `RemoteInputLab.cs`, `InputFramePacketCodec.cs`,
  `tools/CoopheadLanSender/Program.cs` y la comprobación de versión de
  `tools/TransportChecks/Program.cs`. Probar el rechazo de ambas 0.12.13.
- Hay un conflicto adicional entre tipos de mensaje. `LanUiStatePacketCodec`
  y `RedundantInputPacketCodec` usan el tipo 15. Conservar 15 para la interfaz
  y 16 para `UiStateAck`. Proponer 17 para los controles redundantes y comprobar
  que ningún otro mensaje lo use. La versión de protocolo y el tipo de mensaje
  ocupan bytes diferentes.
- En `UdpInputTransport.cs` conservar los 2048 bytes de recepción de `main`.
  La interfaz puede ocupar 1357 bytes. Los 233 bytes de Brasil solo cubren el
  paquete redundante de 232 bytes y un byte adicional. Mantener el control actual
  y hasta dos anteriores, procesados en orden y una sola vez.
- Combinar `ResetInputHistory()` con `RetireCurrentInputSessionNonce()` y
  `RetireCurrentStateSessionNonce()`. Al reconectar, descartar mensajes y menús
  de la sesión previa. Verificar también las implementaciones de
  `IInputFrameTransport` y las referencias en los dos proyectos de herramientas.

### 2. Movimiento y menús

En `RemoteInputLab.cs` conservar `GoopyMovementQueue` y `CurrentPlayerTwoInput`
para aplicar el control correcto en cada paso de física. Respetar antes el
bloqueo de `MapUiSynchronizer.ClientModalVisible` en ejes y botones. Los
controles del menú deben seguir funcionando sin mover al personaje. Comprobar
que al cerrar la pausa no se ejecuten acciones acumuladas. Mantener el mapa
bajo la autoridad del host y la respuesta local de P2.

### 3. Dificultad, movimiento del jefe y daño

Conservar `RestoreSlimeTransitionMode()`, `SlimeFightPolicy` y la validación de
escena y dificultad de `SceneTransitionPolicy`. En `SlimeBossSynchronizer.cs`
combinar la medición basada en el tiempo del host y los cambios de dirección
de Brasil con el límite de velocidad de la lápida de cada dificultad.

Revisar `GoopyCombatSync.Playing` y `UpdateHost()` para descartar golpes
pendientes al finalizar el combate, cambiar de intento o desconectar. Probar
una esquiva tardía y un golpe deliberado. Solo el host confirma el daño.

### 4. Muerte, reanimación y resultados

Combinar `ClientFightEnding` de `main` con `AllowGhostRevive`,
`GoopyGhostRevivePatch` y `GoopyLifeSync` de Brasil. La confirmación del host
debe producir una sola reanimación. Descartar repeticiones y evitar que un
estado retrasado reproduzca el fantasma, el golpe o el movimiento tras el KO.
Conservar la excepción de `scene_win` en la política de transiciones. La
pantalla de resultados debe avanzar sin esperar el `ReadyGate` de un nivel.

### 5. Pruebas y entrega

Conservar las pruebas de menús, escenas y dificultad de `main` junto con
`PredictionPacketChecks`, `RedundantInputChecks`, `GoopyLatencyChecks` y
`GoopyLifeChecks` de Brasil. Añadir una prueba que intercale el mensaje de
interfaz de tamaño máximo con controles redundantes antes y después de
reiniciar la sesión. Incluir pérdida de dos paquetes consecutivos, duplicados
y mensajes atrasados del intento previo.

Para compilar en esta PC, usar la copia del juego con BepInEx del launcher.
En otra PC, ajustar `$gameDir` al directorio que contiene `Cuphead.exe`.

```powershell
$gameDir = Join-Path $env:LOCALAPPDATA 'CupheadModLauncher\runtime\game'
dotnet build src/Coophead/Coophead.csproj -c Release "-p:GameDir=$gameDir"
dotnet build tools/CoopheadLanSender/CoopheadLanSender.csproj -c Release
dotnet build tools/TransportChecks/TransportChecks.csproj -c Release "-p:GameDir=$gameDir"
dotnet tools/TransportChecks/bin/Release/net8.0/TransportChecks.dll
```

**Validación pendiente en dos PCs.** Probar por P2P con ping bajo y, si se
puede, cerca de los 285 ms observados con Brasil. Intercambiar roles. Mantener
`RunInBackground = false` y `BlockLocalInputWhenUnfocused = false`.

| Prueba | Resultado esperado en ambas PCs |
| --- | --- |
| Sala, partida y equipo | **EMPEZAR** funciona, coinciden armas y HP, los saves se conservan. |
| Mapa, diálogo, dificultad y pausa | Misma selección y cierre. Una pulsación avanza una vez. Al reanudar no queda ningún menú encima. |
| Simple → Experto → Normal → Simple | El host tiene Experto desbloqueado. Simple usa 1000 HP y termina sin lápida. Experto usa 1400 HP y Normal 1200 HP, ambos con lápida. |
| P2 corre, gira, salta, usa dash y EX | Sin frenadas prolongadas, retrocesos bruscos ni acciones duplicadas. Un impacto válido quita una sola vida. |
| Muerte de P2 y parry inmediato o tardío | Una sola alma por muerte, una sola reanimación con 1 HP y recuperación del control. Repetir con P1 y cerca del KO. |
| Derrota, reintento, victoria y reconexión | Sin menús, daño ni almas del intento anterior. Una sola pantalla de resultados y regreso al mismo mapa. |

Guardar ambos `BepInEx/LogOutput.log` antes de reiniciar el juego. Anotar rol,
ping, dificultad, fase, acción y HP. Revisar `[GoopySync]`, `[StateSync]` y
`[BossSync]`. Distinguir los casos simulados de los ejecutados en dos equipos.
Consultar las pruebas originales de
[main](https://github.com/gilomx/co-ophead/blob/c92ef3547bf27056345143a6abad40fb06bb2f79/docs/PENDING_TESTS.md)
y [Brasil](https://github.com/gilomx/co-ophead/blob/af724d1e28933275326b863c7162941b814952a6/docs/PENDING_TESTS.md).

**Al empaquetar**, conservar los ZIP históricos. Las dos ramas tienen un
`Coophead-0.12.11-Windows-x64-PRUEBA-NORMAL.zip` con contenido diferente.
Mantener el nombre original de `main` y distinguir el de Brasil con un sufijo
al integrar. Verificar los hashes y nombres de los dos en `releases/SHA256SUMS.txt`.
Crear un ZIP nuevo para la integración y actualizar el README y las pruebas
pendientes. Registrar qué se validó antes de recomendar esa versión.
