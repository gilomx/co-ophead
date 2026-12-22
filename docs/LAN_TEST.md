# Prueba LAN de entradas

Esta fase comprueba transporte de entradas y carga de escenas entre dos equipos.
Goopy cuenta con sincronización específica. El host ejecuta la partida y el
cliente sigue sus cambios de mapa y nivel mediante el cargador interno de Cuphead.

Ambos equipos necesitan la misma versión de Cuphead, BepInEx 5 y `Coophead.dll`.
Antes de aceptar entradas, intercambian versión de mod/protocolo. El host 0.12.14 usa el protocolo 15 y responde a las dos variantes 0.12.13
con un aviso de incompatibilidad que esas versiones pueden leer.

## Host

1. Ejecuta Cuphead una vez para generar `BepInEx/config/mx.gilomx.coophead.cfg`.
2. Cierra el juego.
3. Configura:

```ini
[InputLab]
Transport = LanHost
LanHostAddress = 127.0.0.1
LanPort = 27182
```

4. Permite UDP entrante al puerto `27182` en la red privada si Windows pregunta.
5. Abre Cuphead, pulsa `F8` en el título y entra a una partida.

## Cliente

1. Obtén la IPv4 privada del host, por ejemplo `192.168.1.50`.
2. Configura:

```ini
[InputLab]
Transport = LanClient
LanHostAddress = 192.168.1.50
LanPort = 27182
```

3. Abre Cuphead y pulsa `F8`. El host dirigirá sus cambios de escena.
4. Usa el teclado o mando configurado para Player One en ese Cuphead. Co-ophead lee
   sólo ese perfil y envía acciones semánticas al host; no mezcla el perfil de Player
   Two ni teclas fijas. En una VM, su ventana debe tener el foco y el controlador debe
   estar conectado o capturado por el sistema invitado.

## Resultado esperado

Player Two aparece en el host y responde a los controles de Player One configurados
en el cliente. El host no necesita compartir los mismos bindings: recibe `salto`,
`disparo`, ejes y demás acciones ya traducidas. Al cambiar de mapa o entrar a un
nivel, el cliente carga la misma escena localmente.

Co-ophead también envía un contexto fiable con el slot seleccionado, personaje
principal, dificultad, mapa y nivel. En la 0.12.14 los dos jugadores usan equipamiento
básico temporal y el host puede iniciar cuando se establece la conexión. El sender
imprime el contexto como `contexto #N`. Un cliente Cuphead aplica el slot, personaje y
dificultad del host. Usa el identificador de nivel para cargar mediante `SceneLoader`.
El cliente mantiene el equipamiento en memoria y protege el progreso local. Antes
de usar un slot conserva su JSON completo en memoria, bloquea las tres rutas nativas de
guardado y restaura ese JSON al cerrar la sesión.
El host refresca el contexto cada cinco segundos para que un cliente reconectado lo
reciba; el sender oculta refrescos idénticos y solo imprime cambios reales.
Además, el host envía snapshots de posición, vida actual/máxima, muerte y revive de ambos jugadores
en cada actualización de red. En el mapa, Player One se representa desde el estado del host y Player Two
responde localmente con correcciones de posición al detenerse. En combate,
Player One usa ese buffer para suavizar el movimiento remoto y Player Two conserva
predicción local mientras recibe controles. La revive remota reutiliza una sola vez la
transición nativa del fantasma.

Ambos lados muestran RTT y pérdida estimada en la esquina superior derecha. Si dejan
de llegar frames durante tres segundos, la partida queda pausada bajo un overlay. La
primera opción queda seleccionada y el menú acepta teclado o mando. El invitado avisa
al host mediante el siguiente frame disponible y ambos reanudan después de una cuenta
regresiva de tres segundos. Las entradas mantenidas durante la espera se neutralizan
para que no se ejecuten acciones atrasadas al volver. Una salida voluntaria usa una
despedida explícita y no espera este timeout ni intenta reconectar automáticamente.

Los niveles usan además una compuerta de carga. La coroutine original de `SceneLoader`
se retiene después de `UnloadUnusedAssets` y antes de ocultar el reloj de arena. El
invitado anuncia `LevelReady` después de `Level.Start`; el host publica la liberación
en el contexto fiable y ambos permiten que continúe la apertura normal del iris. No
hay una cuenta regresiva visible.

## Límites actuales

- No hay cifrado, autenticación, lobby ni NAT traversal.
- Debe usarse solo en una LAN de confianza.
- Durante Goopy cada envío UDP puede incluir el control actual y los dos anteriores.
  Los paquetes fuera de combate conservan una muestra. La estimación de pérdida
  cuenta los saltos de tick antes de recuperar controles.
- El puerto no debe exponerse directamente a Internet.
- Hay ping periódico y timeout de quince segundos para tolerar cargas de escena. Un
  microcorte entra en espera; una desconexión voluntaria se distingue y se resuelve de
  inmediato.
- El sender de desarrollo resume el ping cada cinco segundos para mantener legible la
  secuencia de conexión y escenas.
- La prueba usa el comportamiento normal de Cuphead:
  `[Testing] RunInBackground = false`. Al perder el foco, el otro equipo puede entrar
  en la espera coordinada hasta que Cuphead vuelva a estar activo.

## Prueba con una sola PC

`tools/CoopheadLanSender` simula el cliente sin abrir una segunda copia de Cuphead.
Configura Cuphead como `LanHost`, inicia el sender y usa el teclado numérico mientras
el juego conserva el foco:

```powershell
dotnet run --project .\tools\CoopheadLanSender\CoopheadLanSender.csproj
```

El sender se conecta a `127.0.0.1:27182` por defecto. `F7` lo cierra. También acepta
dirección y puerto como argumentos para futuras pruebas:

```powershell
dotnet run --project .\tools\CoopheadLanSender\CoopheadLanSender.csproj -- 192.168.1.84 27182
```
