# Quest NV, versión FPV (0.6.3)

Basada en [Quest NV](https://github.com/KaiSuomi-hub/Quest3NV) 0.4.0, commit `83635cc`. Licencia: PolyForm Noncommercial (solo uso no comercial).

> **¿Quieres ver la app original?** Esta versión sale de **[Quest NV, de KaiSuomi-hub](https://github.com/KaiSuomi-hub/Quest3NV)**, que convierte las Quest 3 en visión nocturna.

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
3. Aplicar `scripts/apply-patches.ps1` y seguir "Building from source" del [README](README.md).
   Hay que ejecutar `SetupScene` antes de `BuildApk`.

## Qué necesitas

| Meta Quest 3S | Receptor UVC de 5,8 GHz |
|---|---|
| <img src="docs/Media/fpv/meta-quest-3s.jpg" width="400" alt="Meta Quest 3S con sus dos mandos"> | <img src="docs/Media/fpv/receiver.svg" width="400" alt="Dibujo del receptor con sus partes señaladas"> |
| Dos grupos de tres cámaras redondas en el frontal | Placa negra pequeña con dos botones y el logo blanco 深图智慧. [Fotos en el anuncio](https://es.aliexpress.com/item/1005006130961144.html) |

*Foto de las gafas: [Meta Quest 3S Display Unit](https://commons.wikimedia.org/wiki/File:Meta_Quest_3S_Display_Unit.jpg), de WiiBoi, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), reducida. Receptor: dibujo propio.*

## Receptor usado
**Shentu (深图智慧) UVC OTG de 5,8 GHz y 72 canales**, vendido como EWRF / SLONWAKE: [ficha en AliExpress](https://es.aliexpress.com/item/1005006130961144.html). Sin patrocinio ni enlace de afiliado.

| | Según el vendedor | Visto con esta app |
|---|---|---|
| Vídeo por USB | 720x480 a 30 fps (otra imagen dice 720p) | 720x480 MJPEG, **60 fps recibidos** |
| Retraso por USB | unos 100 ms | total sin medir |
| Canales | 72 (bandas A-L, canales 1-8), búsqueda automática | funciona con un dron analógico |
| Audio | sin salida de audio | solo ruido; la app lo silencia |
| Sensibilidad | hasta -95 dBm | sin medir |
| Antena | conector SMA, una antena incluida | |
| Salida analógica | CVBS en el conector pequeño (amarillo vídeo, rojo 5 V, negro masa), sin retraso añadido | sin usar |
| Conexión | Micro USB, cable USB-C incluido, 5 V / 320 mA | alimentado por las gafas |
| Tamaño y peso | 52 x 31 x 6 mm, 20 g con antena | |

En el receptor: **botón izquierdo** = grupo de canales (A-L); mantenerlo pulsado = **búsqueda automática**. **Botón derecho** = canal (1-8).

- **Comprueba la versión antes de comprar.** El mismo anuncio enseña otra más antigua: 56 canales, 270 mA y con cable de audio. Esta página habla de la de 72 canales.
- **Si aparece nieve en la imagen, la señal se está debilitando: vuelve.** El vendedor avisa de que la imagen puede quedarse en negro cuando la señal es muy mala.
- **Imagen negra o azul al cambiar de canal:** pasa al siguiente o usa la búsqueda automática.
- El vendedor pide un dispositivo Android con USB OTG (no Apple). Con las Quest 3S funciona, aunque no las menciona.

## Qué se ha probado
Una persona, con unas **Meta Quest 3S**, un dron analógico y el [receptor de arriba](#receptor-usado).

| Funciona en las gafas | Detalle |
|---|---|
| Detecta el receptor, imagen en color | pantalla sin señal e imagen del dron en la mesa |
| 720x480 MJPEG a 60 fps | 60,0 fps recibidos en la pantalla sin señal |
| Retraso de la app (`app=`) | entre 5 y 8 ms, sin contar receptor ni pantalla |
| La imagen sigue centrada al girar la cabeza | |
| Fondo negro y entorno oscurecido | |
| Cambiar tamaño y ancho, mover y restablecer la imagen | |
| Límite de las Quest oculto | también con el fondo negro |
| Grabación | clips cortos, guardados y reproducidos |
| Uso solo con el mando derecho | |

| Sin probar todavía |
|---|
| **Volar con ella** |
| **Latencia total**, de la cámara del dron al ojo (el receptor se anuncia con unos 100 ms) |
| Grabaciones de más de 2 minutos, que se reparten en varios archivos |
| Quest 3, otros receptores, cámaras PAL y sistemas digitales |
| Paso automático a 720x576 / 720p, y YUY2 sin comprimir |
| Ganancia, exposición y ganancia automática: este receptor no tiene control de ganancia |
| Desconectar y reconectar el receptor durante el uso |
| Que silenciar el audio USB quite el ruido en todos los casos |

Pruebas automáticas en el PC, sin gafas: 48 de la parte de Android y 50 de Unity, todas correctas.

![Imagen del dron](docs/Media/fpv/drone-1.jpg)

*Grabado con el protector de la cámara puesto; por eso se ve menos nítido.*

## Seguridad
El límite queda oculto, también con el fondo negro: úsala **sentado**. Vuela con alguien que vea el dron directamente y mide antes la latencia de tu equipo.
