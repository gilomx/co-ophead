# Prueba 0.12.13 de reanimación en Goopy con ping alto

**Estado:** pendiente de prueba manual en dos equipos.

Usar en ambos extremos exactamente:

- `releases/Coophead-0.12.13-Windows-x64-PRUEBA-NORMAL.zip`
- `RunInBackground = false`
- `BlockLocalInputWhenUnfocused = false`

La sala comprueba la versión del mod. Instalar la 0.12.13 en ambas PCs.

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

La 0.12.13 incluye la corrección del alma duplicada. Falta verificarla en dos PCs.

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

## Regresión de conexión y equipamiento

1. Mantener el equipamiento actual de los dos saves. Crear una sala con un código
   nuevo y unirse desde la otra PC.
2. Al conectarse el invitado, el host debe ver **EMPEZAR** y poder abrir el selector de
   partida. Elegir el mismo slot del mundo 3 al repetir el intento con roles invertidos.
3. Comprobar que ambos equipos lleguen al mapa. En un combate normal sin Djimmi, los dos
   personajes deben usar Lanzaguisantes y empezar con 3 HP en ambas PCs. El EX del arma
   debe seguir funcionando; las ranuras secundaria, súper equipado y amuleto van vacías.
4. Desconectar y cargar una partida local. Verificar que cada jugador conserve el
   equipamiento que tenía guardado. Si el invitado sale en pleno combate, el host
   puede seguir con el equipo de prueba hasta recargar.
5. Si se queda esperando, guardar ambos `BepInEx/LogOutput.log` e indicar quién creó la
   sala y si el bloqueo ocurrió antes del selector, en el mapa o al entrar a un jefe.

## Qué se debe probar

1. Abrir el host y el invitado en equipos distintos. Al cambiar de ventana, Cuphead
   debe comportarse normalmente: no continúa ejecutando input en segundo plano y no
   aparece ningún bloqueo o rearme del filtro experimental.
2. Usar en el invitado una configuración de teclado o mando distinta a la del host.
   Cada tecla debe ejecutar una sola acción; no debe aparecer caminar agachado por
   combinar Player One, Player Two o teclas fijas.
3. Acercar al invitado a una interacción del mapa. El globo debe incluir la tecla o
   botón configurado localmente, no quedar vacío.
4. Separar a ambos jugadores en el mapa y caminar al mismo tiempo. En el invitado no
   debe haber regresos a posiciones anteriores ni rutas transitables sólo por unos
   segundos. Ambos actores deben moverse de forma continua desde el estado del host.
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
11. Observar las tres fases de Goopy. El movimiento remoto puede llevar el retraso del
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
