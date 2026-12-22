# Integración de main y Brasil en 0.12.14

La rama `codex/integracion-goopy-brasil` combina `main` (`c92ef35`) y
`codex/goopy-brasil-0.12.13` (`cb3593b`, código en `af724d1`).
El ancestro común es `d1d56b6`.

Para probar, instalar el [ZIP integrado](../releases/Coophead-0.12.14-Windows-x64-PRUEBA-INTEGRADA.zip)
en las dos PC y seguir la [prueba de partida](PENDING_TESTS.md).
La validación dentro de Cuphead con dos equipos sigue pendiente.

## Decisiones

- **Equipo básico temporal.** El host habilita **EMPEZAR** al conectar. Durante
  la sesión, P1 y P2 usan Lanzaguisantes sin secundaria, súper equipado ni amuleto.
  La tarjeta permite consultar el equipo y bloquea los cambios. El EX sigue
  disponible. La negociación del equipo personalizado se puede recuperar del
  [código original de main](https://github.com/gilomx/co-ophead/blob/c92ef3547bf27056345143a6abad40fb06bb2f79/src/Coophead/RemoteInputLab.cs)
  en otra ronda, junto con su prueba de vida 5/3.
- **Menús y pausa.** El invitado refleja la interfaz del host. Los controles
  del menú se conservan mientras se descartan las acciones de combate. El
  movimiento de P2 usa el control asociado al paso de física.
- **Goopy.** El anfitrión elige la dificultad. La velocidad remota usa el
  intervalo medido en el host y respeta el límite de la lápida de cada modo.
  El host revisa contactos y confirma las reanimaciones. Al terminar el combate,
  se descartan golpes pendientes y estados de vida tardíos. `scene_win` sigue
  fuera de la espera de carga de mapas y niveles.

## Compatibilidad

Las dos variantes 0.12.13 usaban el token `0x001213` y el protocolo 14 pese
a tener formatos distintos. La 0.12.14 usa `0x001214` y el **protocolo 15**.
En LAN, el anfitrión nuevo responde al saludo antiguo con un rechazo en el
formato que ambas variantes reconocen. En P2P, la sala comprueba el token.

| Mensaje | main (bytes) | Brasil (bytes) | Integración (bytes) |
| --- | ---: | ---: | ---: |
| Control individual | 58 | 75 | 75 |
| Estado del jugador | 74 | 82 | 82 |
| Estado del jefe | 54 | 58 | 58 |

El tipo 15 corresponde a la interfaz, el 16 a su confirmación y el 17 a los
controles redundantes. El búfer UDP de 2048 bytes admite el mensaje máximo de
interfaz de 1357 bytes y el de tres controles de 232 bytes. El reinicio descarta
el historial de controles y los mensajes pendientes de la sesión anterior.

## Comprobaciones locales

Se compilaron el mod, el emisor LAN y las herramientas de prueba. Pasó
`TransportChecks`, incluidas las pruebas de dificultad, escenas, reanimación,
predicción con latencias simuladas de 32 a 450 ms, rechazo de la 0.12.13
en LAN e intercambio de interfaz máxima y controles con pérdida de dos
paquetes, duplicados y datos de la sesión anterior.

También se probó la señalización P2P con el worker local, STUN simulado
y un adaptador HTTP de prueba en lugar de UnityWebRequest. Se verificaron la
creación de sala, el rechazo de versiones distintas en ambos sentidos y la
entrega de controles e interfaz por UDP. Queda pendiente probar la conexión
desde el juego por Internet.

Para repetir desde la raíz, ajustar la ruta de Cuphead y extraer el paquete
en la carpeta indicada si se quiere compilar con el BepInEx incluido.

```powershell
$gameDir = 'E:\SteamLibrary\steamapps\common\Cuphead'
$bepDir = Join-Path $PWD 'dist\Coophead-0.12.14-Universal\BepInEx'
dotnet build src/Coophead -c Release "-p:GameDir=$gameDir" "-p:BepInExDir=$bepDir"
dotnet build tools/CoopheadLanSender -c Release
dotnet build server/Coophead.Relay -c Debug
dotnet build tools/TransportChecks -c Release "-p:GameDir=$gameDir"
dotnet tools/TransportChecks/bin/Release/net8.0/TransportChecks.dll
```

## Historial

| Rama | Código revisado | ZIP de Windows x64 | Funciones de origen |
| --- | --- | --- | --- |
| `main` | [c92ef35](https://github.com/gilomx/co-ophead/commit/c92ef3547bf27056345143a6abad40fb06bb2f79) | `Coophead-0.12.13-Windows-x64-PRUEBA-GOOPY.zip` | Menús del mapa y pausa sincronizados, controles de equipamiento, dificultad, KO, resultados y regreso al mapa. |
| `codex/goopy-brasil-0.12.13` | [af724d1](https://github.com/gilomx/co-ophead/commit/af724d1e28933275326b863c7162941b814952a6) | `Coophead-0.12.13-Windows-x64-PRUEBA-NORMAL.zip` | Controles redundantes, predicción de P2, revisión del daño por el host, reanimación confirmada y equipo básico temporal. |

Los dos ZIP 0.12.11 llamados `PRUEBA-NORMAL` tenían contenido distinto.
El de `main` conserva el nombre original y el de Brasil lleva el sufijo
`-BRASIL`. Sus sumas figuran en [SHA256SUMS.txt](../releases/SHA256SUMS.txt).
Se conservan también el [plan original](https://github.com/gilomx/co-ophead/blob/cb3593b/docs/INTEGRACION_MAIN_BRASIL.md)
y las pruebas originales de [main](https://github.com/gilomx/co-ophead/blob/c92ef3547bf27056345143a6abad40fb06bb2f79/docs/PENDING_TESTS.md)
y [Brasil](https://github.com/gilomx/co-ophead/blob/af724d1e28933275326b863c7162941b814952a6/docs/PENDING_TESTS.md).
