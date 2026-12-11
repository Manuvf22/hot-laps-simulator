# Hot Laps MX-5

Simulador de un Mazda MX-5 NA 1.6 en un circuito propio, contra el reloj. Proyecto final de Simuladores (UAI).
Unity 6.3 LTS, URP, física propia (sin WheelCollider).

## Cómo correrlo

**Build:** abrir `Build/HotLapsMX5.exe`. Arranca en el circuito, con el auto retenido en boxes.
Elegí el setup en el panel y tocá **Salir a pista**.

**Desde el editor:** abrir el proyecto con Unity 6.3 y la escena `Assets/Scenes/Circuit.unity` (o `Validation.unity`) y darle Play.
Las escenas se regeneran con el menú `HotLaps/`:
- `Construir circuito` → `Circuit.unity`
- `Construir escena de validación` → `Validation.unity`
- `Construir escena de prueba` → `TestDrive.unity` (plano con rampa, slalom y círculos)

**Rehacer el build:** `File > Build Profiles > Windows > Build`, con las escenas `Circuit` y `Validation` en ese orden.

## Controles

| Acción | Teclado | Joystick |
|---|---|---|
| Acelerar / frenar | W / S | RT / LT |
| Doblar | A / D | stick izquierdo |
| Subir / bajar marcha | E / Q | B / X |
| Freno de mano | Espacio | A |
| Caja automática sí/no | T | — |
| Cámara (cockpit, capó, exterior) | C | Y |
| Volver a boxes (descarta la vuelta) | Tab | Start |
| Volver a la pista (invalida la vuelta) | R | Select |
| Cerrar el aviso de vuelta | Enter | — |
| Mostrar/ocultar HUD | H | — |
| Datos de depuración | F3 | — |
| Ir al circuito / a la validación | F1 / F2 | — |

- Arranca con caja automática. La marcha atrás entra con S estando detenido, soltándola y volviéndola a pisar.
- El volante Moza R5 es opcional (Fase 8); sin él se juega con teclado o joystick.

## Validación (F2)

Recta de 8 km. El botón **Correr validación** vuelve el auto al inicio con el setup de fábrica y acelera a fondo
120 s solos, con caja automática (la prueba corre a 4× para no esperar dos minutos). Muestra real / simulado / error %.

| | Real | Simulado | Error |
|---|---|---|---|
| 0–100 km/h | 8,7 s | 8,78 s | +1,0 % |
| Velocidad máxima | 185 km/h | 188,2 km/h | +1,7 % |

Tolerancia: 8,7 ± 0,4 s y 185 ± 5 km/h. Lo mismo se comprueba en el test `ValidationPlayModeTests`.

## Dónde quedan los archivos

Todo va a `Application.persistentDataPath`, que en Windows es:

```
%USERPROFILE%\AppData\LocalLow\DefaultCompany\HOT LAPS SIMULATOR\
```

- `sesion_AAAA-MM-DD_HH-mm-ss\` — una carpeta por sesión:
  - `vueltas.csv`: vuelta, tiempo, sectores, velocidad máxima, válida, setup.
  - `cambios.csv`: cada cambio de setup (hora, vuelta, parámetro, valor anterior y nuevo).
  - `telemetria_vuelta_N.csv`: 20 Hz (velocidad, rpm, marcha, pedales, volante, G).
  - `setups\<id>.json`: cada setup usado en una vuelta.
- `Setups\`: los setups guardados desde el panel.

Los CSV usan punto decimal y coma como separador (`InvariantCulture`), así abren bien en cualquier Windows.

## Tests

`Window > General > Test Runner`: EditMode (física pura, banco de aceleración, circuito, registro) y PlayMode
(auto completo, circuito, setup, validación y setups extremos).

## Créditos

"1990 Mazda Miata NA" (https://sketchfab.com/3d-models/1990-mazda-miata-na-7acee5044310499f85df631b203227b5) by Ricy (https://sketchfab.com/ngon_3d) is licensed under CC BY 4.0 (http://creativecommons.org/licenses/by/4.0/). Modificado.

"1990 BMW M3 Sport Evolution (E30)" (https://sketchfab.com/3d-models/1990-bmw-m3-sport-evolution-e30-99eaf66a49764c13b80bf8145ebefb2d) by OUTPISTON (https://sketchfab.com/outpiston) is licensed under CC Attribution-NonCommercial-ShareAlike (http://creativecommons.org/licenses/by-nc-sa/4.0/). Modificado (sin motor, menos triángulos, ruedas separadas, pintura blanca).

Laguna Seca:
- Trazado, muros, puentes y edificios: © OpenStreetMap contributors (ODbL).
- Relieve: USGS 3DEP (dominio público).
- Foto aérea del suelo: NAIP, USDA, servida por USGS The National Map (dominio público).
- Logos de los carteles (Wikimedia Commons, marcados como dominio público por ser tipografía o forma simple): WeatherTech Raceway Laguna Seca, Mazda, Bosch, Yokohama, Yamaha, GoPro y Road & Track. Son marcas registradas de sus dueños y se usan solo como referencia del circuito real. Con `useRealBranding` apagado (componente `BrandingSwitch` del objeto Branding) se reemplazan por carteles neutros.
- Fotos de referencia (no están en el juego): Wikimedia Commons, con las licencias de `TrackData/LagunaSeca/fotos/fuentes.json` (CC BY 2.0, CC BY-SA 2.0/3.0/4.0 y dominio público).
- Texturas hechas por código para este proyecto: alambrado, detalle del suelo, grava y franjas de la barrera. Los robles, muros, puentes y edificios también se generan por código: no hay modelos 3D descargados.
