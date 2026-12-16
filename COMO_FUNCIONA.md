# Cómo funciona Hot Laps

Guía para entender y explicar el simulador. Cada bloque tiene la idea, la fórmula y dónde está en el código.

**Bloques:**

1. Idea general
2. El auto como cuerpo
3. Suspensión
4. La rueda y el neumático
5. Motor, caja y diferencial
6. Frenos, ABS y control de tracción
7. Aire y transferencia de carga
8. Agarre: superficie, agua, goma y temperatura
9. El circuito
10. La trazada
11. Cronometraje y fantasma
12. Volante, mando y ayudas
13. Límites del modelo

---

## 1. Idea general

El simulador no usa la física de ruedas de Unity (`WheelCollider`). Unity solo hace dos cosas: mover un bloque rígido
(el chasis, con masa e inercia) y decir dónde está el piso (rayos). **Todas las fuerzas las calculamos nosotros** y se
las aplicamos al bloque en el punto donde cada rueda toca el piso.

Las fórmulas están en `Assets/Scripts/Physics`, en C# sin nada de Unity, así se pueden probar solas con tests.
`Vehicle/CarController.cs` es el que las conecta.

**Qué pasa en cada paso** (200 veces por segundo, cada 5 ms; método `Step`):

1. Se leen los controles y el setup.
2. Un rayo por rueda: ¿toca el piso?, ¿a qué distancia?, ¿qué superficie es?
3. Suspensión: cuánta carga vertical (Fz) lleva cada rueda.
4. Velocidad de cada punto de contacto, hacia adelante (Vx) y de costado (Vy).
5. Motor, frenos y neumáticos, en 4 subpasos (800 veces por segundo).
6. Se aplican las fuerzas al chasis, más el arrastre del aire.

¿Por qué tan seguido? La rueda pesa poco y las fuerzas son de miles de newtons. Con pasos grandes, la velocidad de la
rueda se pasa de largo y empieza a oscilar.

## 2. El auto como cuerpo (`CarData`, `CarSetup`)

`CarData` son los datos del auto real; `CarSetup` es lo que toca el jugador y se lee en cada paso.

| | Mazda MX-5 NA 1.6 | BMW M3 E30 Sport Evo |
|---|---|---|
| Masa | 955 kg | 1200 kg |
| Distancia entre ejes | 2,265 m | 2,562 m |
| Peso adelante (fábrica) | 50 % | 52 % |
| Altura del centro de masa | 0,46 m | 0,50 m |
| Torque máximo | 135 Nm | 240 Nm |
| Corte | 7200 rpm | 7250 rpm |
| Final | 4,30 | 3,25 |

- **Centro de masa:** el reparto de peso dice a qué distancia del eje delantero está: `a = L · (1 − reparto delantero)`.
- **Inercia** (cuánto cuesta hacerlo girar): tres valores (cabeceo, guiñada, rolido) que escalan con la masa,
  `I = I_base · m / m_base`.
- **Carga quieta de una rueda:** `m · g · reparto del eje / 2`. En el MX-5 de fábrica, unos 2340 N por rueda.

## 3. Suspensión (`SuspensionModel`)

Cada rueda es un resorte con un amortiguador. La compresión `x` se mide desde la altura de reposo.

```
Fz = precarga + k·x + c·ẋ ± barra + tope        (nunca menor que 0)
```

- **precarga:** el peso quieto de esa rueda. Así, cambiar el resorte no cambia la altura del auto.
- **k·x (resorte):** más comprimido, más empuja. Se usa la rigidez *en la rueda*: `k = k_resorte · MR²`, con
  MR = 0,72 (la rueda se mueve más que el resorte, por la geometría del brazo).
- **c·ẋ (amortiguador):** se opone a la velocidad de compresión; frena el rebote.
- **barra estabilizadora:** `F = K · (x_izq − x_der)`. Se suma a un lado y se resta al otro, así reduce el rolido.
- **tope:** en los últimos 2 cm del recorrido (±9 cm) aparece una fuerza que crece con el cuadrado.

**La goma también es un resorte** (200 N/mm en el MX-5), en serie con la suspensión: las dos llevan la misma fuerza y
se reparten la compresión. Como la goma es mucho más dura, casi todo lo toma la suspensión. Se resuelve de forma
implícita (usando el valor nuevo, no el viejo), que no se vuelve inestable.

**La barra es la clave del balance:** más barra (o resorte) adelante hace que el eje delantero se lleve más
transferencia de carga → pierde agarre → el auto **subvira** (sigue derecho). Más atrás → **sobrevira** (se va de cola).

## 4. La rueda y el neumático (`TireModel`)

Es la parte más importante. **Una goma solo hace fuerza si desliza un poco** respecto del piso.

### 4.1 Los dos deslizamientos

```
κ  = (ω·R − Vx) / |Vx|     deslizamiento longitudinal (acelerar o frenar)
α  = atan(−Vy / |Vx|)      ángulo de deriva (doblar)
```

- `ω·R` es la velocidad de la goma al girar; `Vx` la del auto. Iguales → κ = 0, no hay fuerza.
  Rueda bloqueada → κ = −1. Patinando → κ positivo.
- `α` es el ángulo entre hacia dónde **apunta** la rueda y hacia dónde **va** en realidad.

### 4.2 La fórmula mágica (Pacejka)

```
F = D · sin( C · atan( B·x − E·(B·x − atan(B·x)) ) )
```

`x` es el deslizamiento. La curva sube casi recta, llega a un **pico** y después cae un poco.

| Letra | Qué controla | Longitudinal | Lateral |
|---|---|---|---|
| B | qué tan rápido sube al principio | 10 | 9 |
| C | la forma de la curva | 1,65 | 1,30 |
| E | la curvatura cerca del pico | 0,97 | −0,5 |
| D | la altura del pico (la fuerza máxima) | se calcula | se calcula |

```
D = μ · Fz · (1 − 0,08 · (Fz − Fz0) / Fz0)
```

Más carga, más fuerza, **pero no en proporción**: cada 100 % de carga extra, μ baja 8 %. Por eso transferir peso a una
rueda hace perder agarre total al eje (la que gana no compensa a la que pierde).

### 4.3 Frenar y doblar a la vez (círculo de fricción)

La goma tiene un solo presupuesto de agarre. Cada deslizamiento se divide por el de su pico y se combinan:

```
κn = κ / κ_pico      αn = α / α_pico      ρ = √(κn² + αn²)
Fx = D·curva_long(ρ) · κn/ρ
Fy = D·curva_lat(ρ)  · αn/ρ
```

La fuerza total nunca pasa de D. `ρ = 1` es el límite; más de 1, está deslizando (ahí chilla el sonido y vibra el
mando). Consecuencia: **si frenás a fondo en plena curva, queda poco agarre para doblar**.

### 4.4 El giro de la rueda

```
I · dω/dt = T_motor − R·Fx − T_freno − T_rodadura
```

El motor la acelera; la fuerza del piso, el freno y la rodadura se oponen. Freno y rodadura pueden llevarla a cero pero
nunca hacerla girar al revés.

### 4.5 El problema de la baja velocidad

Con `Vx` cerca de cero, dividir por `Vx` da valores enormes y el auto tiembla. Soluciones:

1. **Relajación:** la goma tarda en deformarse. κ y tanα no saltan al valor nuevo, se acercan a él en unos 0,30 m
   (longitudinal) y 0,40 m (lateral) de recorrido:
   `κ = (κ + dt·(ω·R − Vx)/L) / (1 + dt·|Vx|/L)`
2. Esa forma **implícita** es estable con cualquier paso y no divide por la velocidad.
3. Debajo de 3 m/s se agrega amortiguación y se limita la deformación guardada, para que el auto quede quieto al frenar.

## 5. Motor, caja y diferencial (`Powertrain`)

La cadena es: **motor → embrague → caja → relación final → diferencial → ruedas traseras**.

- **Motor:** una tabla de torque según las rpm, con valores intermedios en línea recta.
  `T = acelerador · curva(rpm) · potencia − (1 − acelerador) · freno motor`, con `freno motor = 20 + 0,004·rpm` (MX-5).
  Tiene ralentí y corte de inyección.
- **Embrague:** es una fricción con un máximo (220 Nm en el MX-5). Desliza mientras motor y caja giran distinto; cuando
  se igualan, se traba. El automático arranca acoplando a medida que suben las vueltas.
- **Caja:** torque en la rueda = `T · relación de marcha · relación final · eficiencia` (0,92 en el MX-5).
  Cambiar tarda 0,25 s; al rebajar acelera solo para igualar vueltas (punta-taco). Rechaza rebajes que pasarían el corte.
- **Diferencial abierto:** reparte mitad y mitad. Si una rueda pierde agarre, patina y la otra empuja poco.
- **Autoblocante:** agrega un torque que tiende a igualar las dos velocidades:
  `transferencia = bloqueo · I · (ω_izq − ω_der) / (2·dt)`. Mejor tracción al salir, pero el auto quiere seguir derecho.

## 6. Frenos y ayudas (`BrakeModel`, `BrakeThermal`)

- **Freno de una rueda:** `T_total · pedal · reparto del eje / 2` (MX-5: 3200 Nm, 65 % adelante).
  Va más adelante porque al frenar el peso pasa adelante.
- **ABS:** si κ < −0,15, baja el freno de esa rueda en forma progresiva; llega a cero en κ = −0,25. Así no se bloquea y
  se mantiene cerca del pico, que frena más que una rueda arrastrada.
- **Control de tracción:** si κ de una trasera pasa 0,15, recorta el acelerador; en 0,25 queda en cero.
- **Temperatura del disco:** se calienta con `potencia = torque de freno · ω` y se enfría con el aire. Desde 500 °C hay
  *fade*: el freno rinde menos, hasta la mitad a 700 °C.

## 7. Aire y transferencia de carga

- **Arrastre:** `F = ½ · ρ · Cd·A · v²`, contra la velocidad. Crece con el cuadrado: es lo que fija la velocidad máxima.
- **Transferencia de carga:** **no tiene fórmula propia, sale sola.** Las fuerzas de las ruedas actúan en el piso y el
  centro de masa está más arriba, así que el chasis tiende a cabecear y rolar; la suspensión se comprime de un lado y
  cambia Fz. Frenando carga adelante, acelerando atrás, doblando afuera.

## 8. Agarre: superficie, agua, goma y temperatura

```
μ = superficie · compuesto(agua) · aquaplaning · f(temperatura) · desgaste · tierra
```

| Superficie | μ |
|---|---|
| Asfalto | 1,00 |
| Piano | 0,95 |
| Tierra | 0,65 |
| Pasto | 0,55 |

- **Compuesto y agua** (`TireCompound`): slick 1,00 en seco y 0,45 inundado; lluvia 0,88 en seco y 0,70 inundado.
- **Aquaplaning:** con mucha agua y sobre cierta velocidad (slick 22 m/s, intermedia 30, lluvia 38), la goma flota.
- **Temperatura** (`TireThermal`): `f = 1 − 0,15 · ((T − T_óptima)/ventana)²`. Óptima: 70 °C slick, 60 intermedia,
  45 lluvia. La goma se calienta al deslizar y rodar, y se enfría con el aire (el doble con agua).
- **Desgaste:** proporcional a la energía de fricción; una goma gastada del todo pierde 12 %.
- **Tierra** (`TireDirt`): salir de pista la ensucia (30 m), el asfalto la limpia (400 m); resta hasta 15 %.
- **Agua en la pista** (`TrackWater`): celdas de 10 × 1,5 m. Sube con lluvia, baja sin ella, las ruedas secan la huella
  y los puntos bajos juntan charcos.

## 9. El circuito (`TrackPath`, `TrackBuilder`)

La pista es una **línea central cerrada**, con un punto cada metro aproximadamente. De cada punto se sabe la posición,
la dirección y la **curvatura** `κ = cambio de rumbo / distancia` (κ = 1/radio). Con eso se arma el asfalto, se
cronometra y se calcula la trazada.

- **Pianos** (`KerbProfile`): son relieve de verdad (2,1 cm). No hay una fuerza inventada: el rayo de la rueda toca esa
  forma y la suspensión la siente.
- **Laguna Seca:** el trazado sale de OpenStreetMap y las alturas de datos del USGS.

## 10. La trazada recomendada

Son dos cálculos separados: **por dónde ir** y **a qué velocidad**.

### 10.1 Por dónde: mínima curvatura (`MinimumCurvature`)

La trazada es la línea central corrida `n` metros hacia un costado en cada punto:

```
Q(i) = P(i) + n(i) · R(i)          con |n| ≤ medio ancho − 1,3 m
```

`P` es la central, `R` el vector hacia la derecha. Se buscan los `n` que hacen que **la línea doble lo menos posible**.
La "segunda diferencia" `Q(i−1) − 2·Q(i) + Q(i+1)` mide cuánto dobla en un punto, y se minimiza la suma de sus
cuadrados.

Se resuelve por aproximaciones (Gauss-Seidel): se acomoda un punto por vez, se lo recorta a los bordes de la pista y se
repite hasta que casi no cambia. Primero con puntos cada 16 m, después cada 8 y cada 4, para que converja rápido.

El resultado es la trazada clásica sin que nadie la dibuje: **abre antes de la curva, toca el vértice y sale abierto**,
porque así el radio es más grande.

### 10.2 A qué velocidad (`RacingLine`)

**Paso 1, el límite de cada curva.** El agarre tiene que dar la fuerza centrípeta:

```
m·v²·κ = μ·m·g     →     v = √(μ·g / κ)
```

La masa se cancela. Curva cerrada (κ grande) → lento.

**Paso 2, hacia adelante:** no se puede acelerar de golpe.
`v²(siguiente) = v² + 2·a(v)·Δs`, con `a(v) = a₀·(1 − (v/v_máx)²)`.

**Paso 3, hacia atrás:** hay que llegar a tiempo a la frenada.
`v² ≤ v²(siguiente) + 2·μ·g·Δs`.

Se toma siempre el menor. El tercer paso es el que dice **dónde empezar a frenar**. La distancia de frenada es
`d = (v₀² − v₁²) / (2·μ·g)`.

### 10.3 Los colores

La línea se repinta según **tu** velocidad comparada con la recomendada en cada punto, hasta 400 m adelante:

- **Verde:** podés acelerar (vas más de 1,5 m/s por debajo).
- **Amarillo:** vas en la velocidad justa (±1,5 m/s).
- **Rojo:** venís pasado, frená (más intenso cuanto más te pasás).

Si la pista está mojada se recalcula con menos μ. El modo "Frenadas" muestra solo lo rojo, y después de 3 vueltas
rápidas el juego pasa solo a ese modo.

**Límite:** no es la vuelta más rápida posible. La forma no mira el motor ni el agarre, y la velocidad usa la
aceleración y la máxima del MX-5 también para el E30.

## 11. Cronometraje y fantasma (`LapTimer`, `GhostCar`)

- El auto se proyecta sobre la línea central: se obtiene la distancia recorrida `s` y cuánto está al costado.
- Hay tres puertas (meta y dos parciales). La vuelta vale solo si se cruzan **en orden y hacia adelante**.
- El instante exacto se interpola: `t = t₀ + Δt · (puerta − s₀)/Δs`. Así hay milésimas aunque el paso sea de 5 ms.
- **Delta:** se guarda el tiempo en cada metro de tu mejor vuelta y se compara en el mismo metro.
- **Fantasma:** graba posición y rotación 20 veces por segundo y después las reproduce. No simula: no choca.

## 12. Volante, mando y ayudas

- **Volante** (`SteeringFeel`): la fuerza sale del momento autoalineante, `Mz = −Fy · (avance mecánico + avance
  neumático)`. El avance neumático se va a cero al pasar el pico: **el volante se afloja justo cuando las delanteras
  empiezan a patinar**, como en un auto real.
- **Vibración del mando** (`PadRumble`): el motor grave vibra en pianos y fuera de pista; el agudo cuando ρ > 1.
- **Aviso de sub / sobreviraje** (`BalanceDetector`): compara la deriva de adelante y la de atrás. Si adelante desliza
  1,5° más, subvira; si atrás, sobrevira.
- **Teclado:** el giro se suaviza y se limita con la velocidad, `límite = 1 / (1 + v/12)`.
- **Piloto automático:** apunta a un punto de la línea más adelante ("persecución pura"),
  `δ = atan(2·L·sen α / d)`, y regula pedales según la velocidad de la trazada.

## 13. Límites del modelo (decilos antes de que te pregunten)

- El neumático es igual en los dos autos y sus valores son estimados.
- No hay geometría de suspensión (caída, convergencia, centro de rolido) ni presión de goma.
- El aire solo frena: no hay carga aerodinámica.
- Un solo valor de temperatura por goma y por disco.
- La trazada no es la óptima (ver 10.3).

## Cómo sabemos que está bien

Tests automáticos y la escena de validación contra los autos reales:

| | 0–100 real / simulado | Máxima real / simulada |
|---|---|---|
| MX-5 | 8,7 s / 8,78 s | 185 / 188,2 km/h |
| M3 E30 | 6,5 s / 6,77 s | 248 / 248,7 km/h |
