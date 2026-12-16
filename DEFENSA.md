# Defensa: Hot Laps

## Qué hace cada parte
**Física (C# puro, `Assets/Scripts/Physics`, sin Unity, testeable sola):**
`CarData`/`CarSpecs` (datos de cada auto real), `CarSetup` (lo que toca el jugador; se lee en cada paso), `TireModel`
(Pacejka, deslizamiento combinado, relajación, giro de rueda), `SuspensionModel`, `Powertrain` (motor, embrague, caja,
diferencial), `BrakeModel` (freno, ABS, TC), `AeroModel`, `TireThermal`, `BrakeThermal`, `TireDirt`, `MinimumCurvature`,
`RacingLine` (perfil de velocidad), `SteeringFeel`, `DrivingIndicators`.

**Unity (solo conectan):** `CarController` (rayos y fuerzas al Rigidbody), `CarInput`, `CarVisual`, cámaras, piloto
(`DriverBody`, `PilotModel`), sonido (`EngineAudio`, `CarAudio`); circuito por código (`TrackBuilder`, `TrackPath`, `Surface`),
cronometraje y boxes, fantasma y repetición; interfaz (menú, setup, HUD, resultados) y registro en CSV/JSON.

## Las fórmulas en palabras
- **Orden por paso (200 Hz):** rayos → suspensión → motor y frenos → neumáticos (4 subpasos) → fuerzas → aire.
- **Suspensión:** `Fz = precarga + k·x + c·ẋ ± barra`, nunca negativa. La precarga es el peso estático de la rueda, así
  cambiar el resorte no cambia la altura. La barra empuja según la diferencia de compresión entre izquierda y derecha.
- **Neumático (Pacejka):** `F = D·sin(C·atan(Bx − E(Bx − atan Bx)))`. D es el pico (μ·superficie·condición·Fz, con 8 %
  menos de μ por cada 100 % de carga extra), B la pendiente inicial, C la forma, E cuánto cae después del pico.
- **Combinado:** cada deslizamiento se divide por el de su pico; ρ = √(κn² + αn²). Se evalúa la curva en ρ y se reparte
  entre Fx y Fy. Así frenar en curva quita agarre lateral (círculo de fricción).
- **Rueda:** `I·dω/dt = Tmotor − R·Fx − Tfreno − Trodadura`. Freno y rodadura frenan hasta ω = 0, nunca invierten el giro.
- **Tren motriz:** el motor tiene su propia ω; el embrague transmite hasta su capacidad y se traba al igualarse; después
  caja, relación final y diferencial (abierto, o autoblocante que tiende a igualar las ruedas).
- **ABS:** si κ < −0,15 baja el freno de esa rueda en forma progresiva (cero en κ = −0,25). **TC:** si κ trasero > 0,15 corta el acelerador.
- **Aire:** `F = ½·ρ·CdA·v²`. **Transferencia de carga:** sale sola del Rigidbody (fuerzas en el suelo, masa arriba).

## La cubierta también es un resorte
La goma (≈200 N/mm en el MX-5 con 185/60 R14, ≈250 N/mm en el E30 con 225/45 R16; **valores estimados**) está en serie
con la suspensión: entre las dos se reparten la compresión `x = x_s + x_t` y llevan la misma fuerza,
`k_s·x_s + c·ẋ_s ± barra + tope = k_t·x_t` (se resuelve con x_s implícito, estable a 200 Hz; el tope progresivo, con
Newton). Como la goma es ~14 veces más rígida, la rigidez total baja poco: `k = k_s·k_t/(k_s+k_t)`.
El radio bajo carga es `R − Fz/k_t`: con 2300 N se aplasta 12 mm; en curva, la rueda de afuera, más de 20 mm.
Para que nada se hunda en el piso, el dibujo apoya la rueda sobre el punto de contacto real a ese radio y deforma por
vértices solo la goma (aplastada abajo, flanco abombado, banda corrida con la fuerza lateral); la llanta no se deforma.

**ABS con la rueda en el aire:** en curva fuerte la trasera interior se levanta. Sin carga no hay κ de neumático, así
que el ABS mira el giro de la rueda contra la velocidad del auto (como el sensor real) y suelta antes de que la toque
el piso trabada.

## Compuestos y agua en la pista
El agarre ya no es un número que elige el jugador: sale del compuesto, del agua bajo cada rueda y de la goma.
`μ = superficie · G_compuesto(agua) · aquaplaning · f(T) · desgaste` (todos los valores son **estimados**).

| G(agua) | 0 (seco) | 0,3 (húmedo) | 1 (inundado) |
|---|---|---|---|
| Slick | 1,00 | 0,70 | 0,45 |
| Intermedia | 0,94 | 0,82 | 0,60 |
| Lluvia | 0,88 | 0,78 | 0,70 |

Entre columnas se interpola lineal. Se cruzan en 0,1 (slick → intermedia) y 0,5 (intermedia → lluvia).
- **Temperatura:** `f = 1 − 0,15·((T − T_opt)/ventana)²`, con T_opt/ventana 70/45 (slick), 60/40 (intermedia) y 45/30 °C
  (lluvia, que puede caer hasta 0,75).
- **Desgaste:** proporcional a la energía de fricción; en seco la intermedia se gasta el doble y la de lluvia el cuádruple,
  y recalentada, el doble. Una banda gastada del todo resta 12 %.
- **Aquaplaning** (regla de Horne, `v ≈ 6,36·√p` km/h con p en kPa): con más de 0,4 de agua y sobre 22 / 30 / 38 m/s
  (slick / intermedia / lluvia) la goma flota y pierde hasta 60 % del agarre.
- **Agua en la pista:** celdas de 10 m × 1,5 m. El nivel sube 0,03 por segundo con lluvia (tiende a 0,3, o 0,7 con lluvia
  fuerte) y baja 0,004 sin ella; cada metro que rueda una goma seca 1 % de la celda (hasta 70 %), así la huella se seca
  antes; los puntos bajos del relieve y los bordes juntan charcos que suman agua.

Slick en seco es exactamente lo que había antes (G = 1 y la misma curva de temperatura), así que la validación no cambia.
Un setup guardado con el viejo "agarre μ" se carga con slicks.

## Por qué no WheelCollider
Es una caja negra: no se puede ver ni explicar su fricción y se comporta mal a baja velocidad. Con física propia cada
número sale de una fórmula, se testea sin Unity y se compara contra el auto real.

## Baja velocidad
κ = (ωR − V)/V explota cuando V → 0 y con Euler a 200 Hz es inestable debajo de ~9 m/s. Solución: (1) **relajación**: κ y
tanα son estados que tienden a su valor en 0,30 y 0,40 m de recorrido (la goma se deforma antes de deslizar);
(2) **integración implícita** `κ = (κ + dt·(ωR−V)/L) / (1 + dt·|V|/L)`, estable para cualquier dt; (3) debajo de 3 m/s,
amortiguación sobre la velocidad de deslizamiento y tope de κ; (4) 4 subpasos de rueda (800 Hz).

## Temperaturas y suciedad
- **Cubierta:** un nodo térmico. `C·dT/dt = 0,3·Pdesl + 0,5·Prod − (5 + 0,35·v)·(T − Tamb)`, con
  `Pdesl = |Fx·(ωR − Vx)| + |Fy·Vy|` y `Prod = Crr·Fz·|Vx|`; con agua enfría el doble. El agarre es
  `1 − 0,15·((T − 70)/45)²`, entre 0,88 y 1: máximo a 70 °C.
- **Freno:** `C·dT/dt = 0,9·T·|ω| − (3 + 1·v)·(T − Tamb)` (C: 1900 J/K adelante, 1400 atrás). Desde 500 °C hay *fade*
  (lineal hasta rendir la mitad a 700 °C) y la pastilla se gasta el triple. El desgaste es proporcional a la energía.
  El disco se pinta por bandas y brilla desde 550 °C.
- El enfriamiento se integra exacto, `T ← Teq + (T − Teq)·e^(−h·dt/C)` con `Teq = Tamb + Q/h`: no oscila con dt grande.
- **Tierra en las gomas:** cada rueda acumula suciedad d (0 a 1): se llena en 30 m fuera de la pista y se limpia en 400 m
  de asfalto. Sobre asfalto, el agarre se multiplica por `1 − 0,15·d`.

## Dos autos y validación
La física es la misma; cambian los datos (`CarData`): el M3 E30 pesa 1200 kg, tiene motor S14 (175 kW, 240 Nm, corte
7250), caja Getrag "dogleg", final 3,25 con autoblocante y gomas 225/45 R16.

| | 0–100 real / simulado | Máxima real / simulada |
|---|---|---|
| Mazda MX-5 NA 1.6 | 8,7 s / 8,78 s (+1,0 %) | 185 / 188,2 km/h (+1,7 %) |
| BMW M3 E30 Sport Evolution | 6,5 s / 6,77 s (+4,2 %) | 248 / 248,7 km/h (+0,3 %) |

Tolerancia: ±0,4 s y ±5 km/h, comprobada con tests. **Calibración del MX-5:** solo valores marcados calibrables
(eficiencia 0,87 → 0,92, cambio 0,35 → 0,25 s, torque bajo 5000 rpm +2 a +6 Nm, Cd·A 0,70 → 0,82, rodadura
0,013 → 0,010). El M3 se validó sin tocar datos reales. Un error encontrado al validar: la suspensión empujaba según el
chasis y, con el auto cabeceado, parte frenaba (≈90 N); ahora Fz va según la normal del suelo.

## Piloto
El cuerpo es un modelo importado con huesos; no tiene colliders ni masa (la masa del piloto ya está en `CarData`).
**IK de dos huesos** (brazos y piernas): con el hombro, la mano buscada y los largos `a` y `b`, el codo sale del
teorema del coseno, `cos θ = (a² + d² − b²) / (2·a·d)`, donde `d` es la distancia hombro–mano (limitada a `a + b`); un
"polo" dice hacia qué lado dobla. Las manos van a las 9 y 3 del aro y giran con `ángulo de rueda × relación de
dirección`; la derecha va a la palanca al cambiar y los pies al pedal que se está usando. La cabeza cede con las G y
mira al vértice. En cabina se sacan de la malla los triángulos de torso y cuello.

## Laguna Seca
- **Datos:** trazado de OpenStreetMap, altura de USGS 3DEP (360 puntos), foto aérea NAIP para pintar el suelo. Scripts en
  `TrackData/LagunaSeca/`.
- **Validación:** largo 3600,4 m (objetivo 3602 ±2 %), desnivel 54,9 m (55 ±8), el Corkscrew baja 18,3 m en 140 m (~18),
  pendiente máxima 17,4 % (< 20), sentido antihorario y sin autointersecciones.
- **Peralte:** en cada punto se compara la altura del relieve 6 m a cada lado de la línea central,
  `peralte = (h_der − h_izq) / 12`, se suaviza (±8 puntos) y se limita a ±10 %. La Rainey Curve queda con +9,2 %.
  Es una estimación: el relieve tiene resolución de metros, no es un relevamiento de la pista.

## Pianos con relieve
La altura del piano es `h(s, t) = 2,1 cm · forma(s) · borde(t)`: `s` es la distancia a lo largo de la pista y `t` la
distancia desde el borde del asfalto. `forma(s)` repite lomos redondeados (circuito propio) o dientes (Laguna);
`borde(t)` deja lisos los primeros 45 cm y sube y baja suave, así no hay escalón al entrar. No hay ninguna fuerza
extra: la rueda se apoya en esa malla, la suspensión la siente y el sonido usa la frecuencia `v / paso`. En el
Corkscrew quedan lisos: el auto llega con la suspensión en el tope y el relieve multiplicaba la carga.

## Trazada de mínima curvatura
La línea es la central corrida n(i) metros: `Q(i) = P(i) + n(i)·R(i)`, con |n| ≤ medio ancho − 1,3 m. La segunda
diferencia `Q(i−1) − 2Q(i) + Q(i+1)` mide cuánto dobla, así que se minimiza la suma de sus cuadrados (≈ Σκ²) con
Gauss-Seidel proyectado: se optimiza un punto por vez y se recorta a los bordes, primero cada 16 m y después cada 8 y 4.
Sirve para la guía en pantalla y la línea de goma; no es la vuelta más rápida posible (no mira el motor ni el agarre).
**Perfil de velocidad:** en curva `v = √(μg/|κ|)`; una pasada hacia adelante limita con la aceleración disponible
`a₀(1 − (v/vmáx)²)` y otra hacia atrás con la frenada `v² ≤ v'² + 2μgΔs`.

## Fantasma, repetición y vuelta ideal
Se graba la pose del auto a 20 Hz con el tiempo de vuelta; el fantasma repite la mejor vuelta válida sin física ni
colisiones. La repetición usa la misma grabación: cámaras de TV cada 150 m, zoom `fov = 2·atan(tamaño/distancia)`, y las
ruedas se animan con lo avanzado (giro = Δs/R, dirección = atan(L·κ)). La **vuelta ideal** es la suma de los mejores
sectores; los récords se guardan por auto y circuito junto con el setup de esa vuelta.

## 15 preguntas probables
1. **¿Por qué 200 Hz?** La rueda tiene poca inercia frente a fuerzas de miles de N y los resortes son rígidos: con pasos
   grandes ω se pasa de largo y oscila. 5 ms por paso, 4 subpasos de rueda.
2. **¿Qué es κ?** La diferencia entre la velocidad de la goma (ωR) y la del auto, relativa a la del auto. Sin
   deslizamiento no hay fuerza.
3. **¿Por qué la fuerza cae después del pico?** La goma pasa de agarrar a deslizar. Por eso bloquear frena menos que el ABS.
4. **¿Cómo se transfiere la carga sin fórmula?** Las fuerzas actúan en el suelo y el centro de masa está arriba: el
   chasis rota y la suspensión cambia Fz.
5. **¿Qué pasa con un resorte más duro adelante?** Ese eje toma más transferencia lateral: subvira.
6. **¿Para qué el autoblocante?** Para que la rueda descargada no patine sola en la salida; a cambio tiende a seguir derecho.
7. **¿Por qué no calcular Fx y Fy por separado?** La goma tiene un solo límite de fricción: la suma no puede pasar D.
8. **¿Cómo se sabe que la física está bien?** Tests automáticos (0–100 y máxima, auto quieto que no vibra, frenado en
   rampa, transferencia de carga, setups extremos sin NaN) y la escena de validación contra dos autos reales.
9. **¿Por qué el M3 da 6,77 y no 6,5?** +4 %, dentro de la tolerancia. Bajarlo pedía tocar datos reales o inventar torque;
   la diferencia puede venir de la largada (no se modela soltar el embrague a altas rpm como un probador).
10. **¿Qué simplifica el modelo térmico?** Un solo nodo por goma y por disco: no hay núcleo, llanta ni presión, y los
    coeficientes están estimados para que los tiempos de calentamiento sean creíbles.
11. **¿De dónde sale el peralte y qué precisión tiene?** Del modelo de elevación de USGS a ±6 m del eje; es aproximado y
    por eso se suaviza y se limita a ±10 %.
12. **¿La trazada verde es la ideal?** Es la de mínima curvatura: abre, toca el vértice y sale abierta. La ideal real
    también depende del motor y el agarre (sacrifica la entrada para salir antes).
13. **¿Qué cambia la pista mojada o sucia?** Multiplica μ: seco 1,0, húmedo 0,7, tierra 0,6; superficies: asfalto 1,0,
    piano 0,95, tierra 0,65, pasto 0,55; y la tierra pegada en la goma resta hasta 15 % más.
14. **¿El fantasma vuelve a simular la vuelta?** No: reproduce posiciones grabadas. Volver a simular con las entradas
    exigiría física determinista.
15. **¿Cómo suena el motor?** Cuatro cilindros: f = rpm/30. El MX-5 usa loops cada 500 rpm cortados de una
    grabación real de otro 1.6 (Ford Escort, CC0; no encontré un MX-5 a fondo libre), mezclando los dos vecinos y
    cambiando el tono; el M3 usa un sintetizador porque no hay grabación libre del S14.

## Guion de demostración (10 minutos)
| Min | Qué hacer | Qué decir |
|---|---|---|
| 0:00 | Menú → **Jugar**: mostrar los dos autos y los dos circuitos. | Objetivo: contra el reloj con física propia. |
| 0:30 | **Validación** (F2) → Correr validación (MX-5). | 0–100 y máxima contra el auto real; tolerancias y tests. |
| 1:30 | Mientras corre, mostrar `DEFENSA.md`: Pacejka y círculo de fricción. | Por qué no WheelCollider y la baja velocidad. |
| 3:00 | F1: circuito propio. Panel de setup en boxes: resortes, barras, autoblocante. | Los parámetros se leen en cada paso. |
| 4:00 | Salir a pista y dar media vuelta; F3 para ver Fz y ρ por rueda. | Transferencia de carga y deslizamiento en vivo. |
| 5:00 | Frenar fuerte y morder el pasto. Señalar el HUD. | Discos que calientan, gomas, tierra que se limpia. |
| 6:00 | Menú → Laguna Seca. Pausa → Retroceso para lanzar la vuelta; llegar al Corkscrew. | Datos reales: OSM, USGS, NAIP; desnivel y peralte. |
| 7:30 | C: cabina, casco, suspensión, exterior. | Piloto con IK (se personaliza en Menú → Piloto), espejos en vivo, suspensión visible. |
| 8:30 | F9 (piloto automático) hasta cerrar una vuelta; resultados y repetición. | Sectores, vuelta ideal, fantasma, CSV de telemetría. |
| 9:30 | Modo foto (Esc, P) y cierre. | Límites del modelo y qué se haría después. |

Antes de la mesa: probar el guion una vez, dejar elegido el MX-5 y la calidad según la computadora que se use.
