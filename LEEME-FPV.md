# Quest NV, versión FPV (0.6.3)

Basada en [Quest NV](https://github.com/KaiSuomi-hub/Quest3NV) 0.4.0, commit `83635cc`. Licencia: PolyForm Noncommercial (solo uso no comercial).

## Qué cambia
- Imagen en color (RGBA) en vez de blanco y negro.
- 720x480 a 60 fps por defecto: MJPEG, que cabe en receptores USB 2 (los de chip MacroSilicon). Si no hay 720x480, prueba 720x576 y luego 720p.
- Pantalla de las gafas a 120 Hz si está disponible, para que cada fotograma dure lo mismo.
- Imagen sin girar y más grande (60 grados de ancho, 16:9).
- Grabación interna: solo la imagen del dron, en H.264, sin sonido, en `Movies/QuestFPV` de las Quest. Se reparte en archivos de 2 minutos para que un corte no estropee toda la grabación.
- Paquete `com.nv.viewer.fpv`: se instala junto a la app original.

## Latencia
La primera línea de datos muestra `app=...ms`: lo que tarda la app desde que llega el fotograma por USB hasta que lo recoge para dibujarlo. No incluye el retraso del receptor ni el de la pantalla de las gafas. Para medir el total, grabar a cámara lenta un cronómetro y las gafas a la vez.

## Controles (solo hace falta el mando derecho)
| Mando derecho | Qué hace |
|---|---|
| B | Empezar o parar la grabación, también con los datos ocultos |
| A | Ocultar los datos y bloquear los controles / desbloquear |
| Stick arriba/abajo | Tamaño de la imagen |
| Stick izquierda/derecha | Oscurecer / aclarar el entorno |
| Pulsar stick | Fondo negro o entorno |
| Mantener pulsado el stick 1 segundo | Restablecer la imagen: posición, tamaño, giro, ganancia digital y 60 fps |
| Agarre + stick | Mover la imagen |
| Agarre + pulsar stick | Volver a centrarla |
| Agarre + B | MJPEG o YUY2 (sin comprimir; en USB 2 no llega a 60 fps) |
| Gatillo + stick | Brillo: ganancia (arriba/abajo) y exposición (izquierda/derecha) |
| Gatillo + pulsar stick | 60 / 30 / 20 / 10 fps |
| Gatillo + B | Ganancia automática |
| Agarre + gatillo + stick | Ganancia digital (arriba/abajo) y solo el ancho (izquierda/derecha) |
| Agarre + gatillo + pulsar stick | Girar la imagen 180 grados |

Los ajustes se guardan al salir de la app o quitarse las gafas. El botón Meta es del sistema: abre el menú y puede cortar la imagen.

La app pide ocultar el límite de las Quest siempre, también con el fondo negro: usarla sentado. `boundary off` = oculto; `boundary on` = el sistema se ha negado.

El audio USB del receptor queda silenciado mientras la app lo usa.

Mando izquierdo (opcional): stick = ganancia digital y gamma; pulsar stick = compensación de poca luz; gatillo + stick = límites; X = MJPEG/YUY2; Y = filtro de ruido; Menú = guardar.

## Antes de compilar
1. Mover esta carpeta a una ruta corta, por ejemplo `E:\quest-fpv`. En una ruta larga, Windows da errores "Filename too long".
2. Descargar libusb y libuvc: `git submodule update --init`.
3. Aplicar `scripts/apply-patches.ps1` y seguir "Building from source" del README.
   Hay que ejecutar `SetupScene` antes de `BuildApk`.

## Probado
Con unas Quest y un receptor OTG genérico (chip MacroSilicon, USB 2): 60 fps, `app=` entre 5 y 8 ms, grabación, límite oculto e imagen del dron en la mesa. Falta medir la latencia total y probarla en vuelo.

![Imagen del dron](docs/Media/fpv/drone-1.jpg)

*Grabado con el protector de la cámara puesto; por eso se ve menos nítido.*

## Seguridad
El límite queda oculto, también con el fondo negro: úsala **sentado**. Vuela con alguien que vea el dron directamente y mide antes la latencia de tu equipo.
