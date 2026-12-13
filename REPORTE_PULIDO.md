# Reporte de pulido

## Bloque A: bugs (1–7)
Menús: el foco siempre queda a la vista y da la vuelta. Llantas del E30: cambiaban de brillo porque sus mapas de normales se importaban como color y la malla decimada tenía ~1400 normales rotas por rueda (variación 43 % → 1,3 %; el Mazda no tenía el problema). Espejos: se usan las superficies del modelo, uno por lugar. Validación: aeródromo de 3 km y flujo corregido.
Repetición y fantasma: el piloto entero (antes no se copiaban las mallas con huesos). Cada cámara tiene su vista atrás sin cortar la carrocería. El juego se llama Hot Laps (ejecutable `Hot Laps.exe`; la carpeta de registros no cambió).

## Bloque B: cabina y piloto (8–10)
Manos a las nueve y cuarto por fuera del aro, mano sobre mano desde ~100–130° (de a una, codos hacia afuera). Los dos pilotos tienen arnés de 6 puntos, HANS, puños, botas y costuras por mapa de normales; el hombre sin rodilleras de moto (`Tools/prepare_pilot_blender.py`, capturas en `Capturas/piloto/antes` y `despues`).
Pantalla Piloto: color elegido con tilde, borde y nombre, la pieza parpadea en la vista previa, y se gira y acerca con mouse o mando.

## Bloque C: luces (11)
- Cada faro sale de su óptica (haz con corte asimétrico, 3200 K; en el Mazda con los rebatibles) y las traseras emiten en su forma, con luz roja al piso. Se agregó "Hora: Día/Noche" (pestaña Pista), que el plan no tenía.
- Smoketest Alta y Baja OK, sin excepciones; en Alta los fps dan igual que con las luces viejas. Capturas en Capturas/luces/antes y despues.

## Bloque D: ruedas (12)
- La goma es un resorte en serie (200 y 250 N/mm, estimados); la rueda se apoya en el piso real, se aplasta y el flanco se abomba, sin vértices bajo el suelo. Con la trasera interior en el aire el ABS la trababa: ahora mira su giro.
- EditMode 126 y PlayMode 58 en verde (también los 5 del Corkscrew que fallaban), validación sin recalibrar. Deformar cuesta en Alta: promedios de 105 a 175 fps contra 122 a 178.

## Bloque E: cubiertas y clima (13–16)
- Slick, intermedia y lluvia en vez del agarre μ (los setups viejos cargan con slicks); agua por celdas con huella seca, charcos y aquaplaning; aviso en el setup e indicador en el HUD. Se agregó "Lluvia fuerte". 13–15 van en un commit.
- Lluvia nueva con salpicaduras, spray, gotas en cabina y asfalto mojado con charcos. Con lluvia fuerte en Alta: 193 fps (propio) y 120 (Laguna), mínimos 36 y 54. Capturas en Capturas/lluvia/.

## Bloque F: pista y ayudas (17–18)
- Pianos con relieve de 2,1 cm (lomos en el propio, dientes en Laguna) que se ven, se sienten y suenan; en el Corkscrew quedan lisos porque pegaban 4 veces la carga. Probados con el piloto automático y en una recta a 162 km/h.
- Trazada con flechas cada 3 m; en Ayudas: apagada, solo frenadas, cinta o flechas.
