# Prueba de Co-ophead 0.12.14 en dos PC

**Pendiente de validación en partida real.** Con Cuphead cerrado, instalar el
[mismo paquete de Windows x64](../releases/Coophead-0.12.14-Windows-x64-PRUEBA-INTEGRADA.zip)
en ambas computadoras. El registro de cada una debe mostrar `Co-ophead 0.12.14 cargado`.
No mezclar con los ZIP 0.12.13. Mantener `RunInBackground = false` y
`BlockLocalInputWhenUnfocused = false`.

## Sala, equipo y menús

1. Crear una sala P2P y unirse con el código de seis caracteres. Comprobar que
   **EMPEZAR** aparece al conectar. El anfitrión elige su partida.
2. Abrir el equipo desde el mapa. Ambos jugadores deben ver Lanzaguisantes
   sin arma secundaria, súper equipado ni amuleto. Intentar cambiarlo.
   En combate normal sin bonificadores deben iniciar con 3 HP y poder usar EX.
3. Iniciar un diálogo desde P2 y probar las entradas de nivel y dificultad.
   Verificar que ambos ven la misma selección y que confirmar avanza una sola vez.
4. Pausar desde P2 durante el combate. Confirmar que el anfitrión controla
   la selección y que el juego se detiene en las dos pantallas. Pulsar salto,
   dash y EX durante la pausa. Al reanudar, verificar que no se ejecuten acciones
   acumuladas ni se descuenten cartas.

## Simple → Experto → Normal → Simple

El anfitrión necesita una partida con Experto desbloqueado. Si se puede, usar
un invitado que aún lo tenga bloqueado en su partida local.

| Dificultad | Modo y vida máxima en el log del invitado | Fases y formas esperadas |
| --- | --- | --- |
| Simple | `Easy`, 1000 | Pequeño (0 → 1), grande (2), KO sin lápida |
| Normal | `Normal`, 1200 | Pequeño (0), grande (2), lápida (3) por debajo del 31 % de vida |
| Experto | `Hard`, 1400 | Pequeño (0), grande (2), lápida (3) por debajo del 36 % de vida |

En `BepInEx/LogOutput.log`, buscar `[BossSync] Goopy`. La fase puede adelantarse
a la animación. Durante la caída de la lápida es normal ver `actores=6` antes de
`actores=4`. Si aparece `estado incompatible` o se pierde el KO, conservar ambos
logs antes de reiniciar Cuphead y anotar dificultad, acción y ping.

En cada dificultad, perder, elegir **RETRY** y comprobar la vida y la forma
inicial. Ganar y verificar un único KO, una pantalla de resultados y el regreso
al mismo mapa. En Simple, intentar dar el golpe final durante un salto.

## Prueba recomendada con Brasil

1. Conectar desde **CO-OPHEAD** y entrar a Goopy en dificultad normal. Anotar
   el ping y quién es el invitado. Mantener ambas ventanas activas.
2. Durante la primera fase, el invitado corre, invierte dirección varias veces y
   encadena salto y dash. Revisar en ambas PCs si se frena sin motivo, vuelve a
   un lugar anterior, omite una acción o la repite.
3. Esquivar un aterrizaje hacia afuera en el último momento. Luego dejar que
   Goopy golpee a P2 mientras está quieto. El segundo contacto debe quitar
   exactamente una vida en ambas PCs. Comparar la dirección del retroceso y
   comprobar que al recuperar el control no haya un segundo tirón.
4. Repetir contra Goopy grande y la lápida. El dash básico que atraviesa al jefe
   puede recibir daño. Probar un EX, una reanimación y un reintento.
5. Intercambiar roles y repetir. Si algo falla, conservar los dos archivos
   `BepInEx/LogOutput.log` antes de volver a abrir el juego. Anotar fase, acción
   y vidas antes y después. Con el launcher el registro está en
   `%LOCALAPPDATA%/CupheadModLauncher/runtime/game/BepInEx/LogOutput.log`.

En el host, `[GoopySync]` registra la revisión de contactos, el mayor intervalo
entre entregas de controles, el tamaño máximo de ráfaga y los controles recuperados.
En el invitado, `[StateSync] errorP2` registra la mayor diferencia de posición
entre muestras del mismo control durante la pelea. Un cero también puede significar
que aún no hubo muestras comparables.

## Reanimación en Goopy

Probar el parry con ambos jugadores y repetir cerca del KO. Si es posible,
comparar una partida de baja latencia con una cercana a 285 ms.

1. Dejar morir al invitado y hacer parry al alma en cuanto aparezca. Ambas
   pantallas deben mostrar una sola alma, una sola salida y el mismo jugador
   recuperando el control con 1 HP. Comprobar que el rebote no se corta.
2. Repetir en la misma pelea, esta vez esperando a que el alma suba. Repetir
   con los roles invertidos y, si es posible, con ping alto.
3. Probar la recuperación de vida fuera de pantalla cuando el compañero pueda
   cederla. Revisar que se descuente una sola vida y el personaje vuelva a escena.
4. Si falla, guardar el registro del invitado y anotar si hubo dos almas a la vez
   o si la misma animación volvió a empezar. Revisar las entradas `[BossSync]`
   y cualquier aviso `Alma duplicada retirada`.

## Desconexión y nuevos intentos

- Provocar una desconexión o reintento con un menú abierto y volver a conectar.
  Verificar que no reaparezcan diálogos, almas, daño ni acciones anteriores.
- Cerrar la sesión y cargar una partida local. Cada jugador debe conservar el
  equipamiento de su partida. Revisar también las monedas y la posición del invitado.
  Si el invitado sale en pleno combate, el host puede conservar el equipo de
  prueba hasta recargar.
- Conservar ambos registros antes de reiniciar. Anotar rol, ping, dificultad,
  fase, acción y vidas antes y después de la primera diferencia.

## Regresiones adicionales

1. Abrir el host y el invitado en equipos distintos. Al cambiar de ventana, Cuphead
   debe comportarse normalmente: no continúa ejecutando input en segundo plano y no
   aparece ningún bloqueo o rearme del filtro experimental.
2. Usar en el invitado una configuración de teclado o mando distinta a la del host.
   Cada tecla debe ejecutar una sola acción; no debe aparecer caminar agachado por
   combinar Player One, Player Two o teclas fijas.
3. Acercar al invitado a una interacción del mapa. En el invitado, el globo debe usar
   su tecla o botón local. En el host puede usar el respaldo `P2`, pero no quedar vacío.
4. Separar a ambos jugadores en el mapa y caminar al mismo tiempo. Player Two debe
   responder localmente y reconciliarse con el host al quedar neutral, sin regresos a
   posiciones anteriores ni rutas transitables sólo por unos segundos.
5. Con Player Two, confirmar Goopy. Sólo el host debe abrir y resolver el menú de
   dificultad; el invitado espera la orden autoritativa y ambos cargan el mismo nivel.
   El menú ya no debe alternarse entre una ventana y la otra.
6. Perder la partida y seleccionar **RETRY**. El invitado debe cargar una generación
   nueva de la escena; el menú de derrota anterior no puede permanecer sobre el juego.
7. Durante una carga lenta, volver a reintentar si es posible. El loader anterior debe
   terminar antes de iniciar el nuevo y ninguna pantalla puede quedar retenida.
8. En el invitado, probar caminar, salto, disparo, dash, fijar dirección y EX usando
   sus bindings reales, no teclas predeterminadas del mod.
9. Hacer varios EX desde Player Two, incluyendo uno cerca de una transición o pausa.
   Deben verse tanto en el invitado como en el host y descontar una sola carta.
10. Hacer EX desde Player One. En el invitado deben verse la animación, sonido y
   proyectil completos, no sólo el retroceso del personaje.
11. Observar todas las fases de la dificultad elegida. El movimiento remoto puede llevar el retraso del
   ping, pero no debe frenarse a intervalos regulares ni teletransportarse en distancias
   pequeñas. Las transiciones de actor/fase sí pueden hacer una corrección inmediata.
12. Matar a Player One y revivirlo desde Player Two. El fantasma debe reproducir una
    sola salida, desaparecer y reactivar al jugador una vez, sin caídas o reapariciones.
13. Hacer un dash de Player Two contra Goopy desde ambos lados. Después del golpe deben
    coincidir vida, posición y dirección del knockback, sin doble daño ni control trabado.
14. Quitar el foco hasta mostrar la espera. **Seguir esperando** debe iniciar seleccionado
    y se debe poder cambiar/aceptar con teclado o mando, sin mouse.
15. Desde el invitado seleccionar **Desconectar**. El host debe recibir el aviso de
    salida y continuar solo inmediatamente, sin esperar el timeout.
16. Volver a conectar y seleccionar **Remover Player Two**. Ambos juegos deben cerrar
    la sesión y volver al inicio; Player Two no debe reaparecer.
17. Probar un código inexistente. Debe decir que la sala no existe o expiró, sin
    `Generic/unknown HTTP error`.
18. Completar el combate, KO, resultados y regreso al mapa en ambos equipos.

## Resultado aceptable y diagnóstico

Con 90–100 ms de ping es aceptable una diferencia visual breve en el instante del
contacto. Se considera fallo si:

- el mapa o la selección de nivel divergen;
- queda un menú de derrota sobre una partida reiniciada;
- EX no aparece, se ejecuta dos veces o descuenta dos cartas;
- Goopy avanza a cortes regulares o queda en una fase distinta;
- un jugador conserva una posición, golpe o bloqueo diferente;
- la sesión muestra conectada una versión incompatible.

Si ocurre un fallo, guardar `BepInEx/LogOutput.log` de ambos equipos antes de volver
a abrir Cuphead. Anotar la primera acción diferente, el ping mostrado y si ocurrió
durante mapa, carga, pausa, EX o cambio de fase.
