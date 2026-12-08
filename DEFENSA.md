# Defensa: Hot Laps MX-5

## Qué hace cada clase
**Física (C# puro, `Assets/Scripts/Physics`, sin Unity):**
- `CarSpecs`: datos fijos del MX-5 real (masa, caja, curva de torque, neumático). `CarSetup`: lo que toca el jugador (20 parámetros con mínimo, máximo y valor de fábrica); se lee en cada paso, no se cachea.
- `TireModel`: Pacejka, deslizamiento combinado, relajación y giro de rueda. `SuspensionModel`: resorte, amortiguador y barra. `Powertrain`: motor, embrague, caja y diferencial. `BrakeModel`: freno, ABS y TC. `AeroModel`: arrastre. `SteeringFeel`: torque que sentiría el volante. `DrivingIndicators`: sub/sobreviraje para el HUD.

**Unity (solo conectan):** `CarController` (raycasts y fuerzas al Rigidbody), `CarInput`, `CarVisual`, `CameraRig`; `TrackBuilder`/`TrackLayout`/`TrackPath` (circuito por código), `Surface`, `LapTimer`, `TrackSession`, `Pits`; `SetupPanel`, `CarHud`, `ResultsScreen`; `SessionLogger`/`TelemetryRecorder` (CSV); `ValidationRun`/`ValidationScreen` (prueba 0–100 y máxima).

## Las fórmulas en palabras
- **Orden por paso (200 Hz):** rayos → suspensión → motor y frenos → neumáticos (4 subpasos) → fuerzas al chasis → aire.
- **Suspensión:** `Fz = precarga + k·x + c·ẋ ± barra`, nunca negativa. La precarga es el peso estático de esa rueda, así cambiar el resorte no cambia la altura. La barra empuja según la diferencia de compresión entre izquierda y derecha. Rigidez en rueda = k del resorte · 0,72².
- **Neumático (Pacejka):** `F = D·sin(C·atan(Bx − E(Bx − atan Bx)))`. D es el pico: μ · superficie · condición · Fz, con un poco menos de μ cuanto más carga (−8 % por cada 100 % de exceso). B da la pendiente inicial, C la forma, E cuánto cae después del pico.
- **Combinado:** cada deslizamiento se divide por el valor donde su curva hace pico; ρ = √(κn² + αn²). Se evalúa la curva en ρ y se reparte entre Fx y Fy según κn/ρ y αn/ρ. Así frenar en curva le saca agarre lateral (círculo de fricción).
- **Rueda:** `I·dω/dt = Tmotor − R·Fx − Tfreno − Trodadura`. Freno y rodadura son fricción seca: frenan hasta ω = 0 y nunca invierten el giro.
- **Tren motriz:** el motor tiene su propia ω; el embrague transmite hasta su capacidad (220 Nm) y se traba cuando las velocidades se igualan; después vienen caja, final 4,30 y diferencial (abierto 50/50 o autoblocante que tiende a igualar las ruedas). Freno motor ≈ 20 Nm + 0,004·rpm.
- **ABS:** si κ < −0,15 deja 30 % del freno en esa rueda. **TC:** si κ trasero > 0,15 corta el acelerador.
- **Aire:** `F = ½·ρ·CdA·v²`, contra la velocidad, en el centro de masa.
- **Transferencia de carga:** sale sola del Rigidbody: las fuerzas actúan en el suelo y el centro de masa está 0,46 m arriba.

## Por qué no WheelCollider
Es una caja negra: no deja ver ni explicar su modelo de fricción, mezcla deslizamientos a su manera y se comporta mal a baja velocidad. Con física propia cada número sale de una fórmula que se puede defender, se testea sin Unity y se compara contra el auto real.

## Cómo se resolvió la baja velocidad
Calcular κ = (ωR − V)/V directo explota cuando V → 0, y con Euler a 200 Hz ya es inestable debajo de ~9 m/s (la ganancia por paso ronda 18/V y tiene que ser menor que 2). Solución:
1. **Relajación en todo el rango:** κ y tanα son estados que tienden a su valor con longitudes de 0,30 y 0,40 m (la goma se deforma antes de deslizar).
2. **Integración implícita** del término |V|: `κ = (κ + dt·(ωR−V)/L) / (1 + dt·|V|/L)`, estable para cualquier dt.
3. Debajo de 3 m/s, **amortiguación** sobre la velocidad de deslizamiento y **tope** de κ bajando hasta la deformación elástica 1/(B·C) (si no, el auto retrocedía 30 cm al frenar hasta parar).
4. 4 subpasos por FixedUpdate; κ y tanα limitados a ±2.

## Qué se calibró y por qué
Con el banco de aceleración (Fase 1) y solo valores de R1 marcados calibrables, buscando 0–100 en 8,7 s y 185 km/h: eficiencia 0,87 → 0,92, cambio 0,35 → 0,25 s y torque debajo de 5000 rpm (+2 a +6 Nm) para la aceleración; Cd·A 0,70 → 0,82 m² y rodadura 0,013 → 0,010 para la máxima. Masa, relaciones y torque máximo no se tocaron.

**Validación (Fase 6):** el auto del juego daba 9,32 s y 183 km/h contra 8,79 s y 188,2 km/h del banco. Con el mismo Fx aceleraba menos: la suspensión empujaba según el eje del chasis y, con el auto cabeceado (−0,55° a fondo), esa fuerza tenía una componente que frenaba (9370 N · sin 0,55° ≈ 90 N). Se corrigió aplicando Fz según la normal del suelo, sin tocar parámetros: ahora 8,78 s (+1,0 %) y 188,2 km/h (+1,7 %).

## 10 preguntas probables
1. **¿Por qué 200 Hz?** La rueda tiene poca inercia (0,9 kg·m²) frente a fuerzas de miles de N y los resortes son rígidos: con pasos grandes ω se pasa de largo y oscila. 5 ms por paso y 4 subpasos de rueda (800 Hz).
2. **¿Qué es el deslizamiento κ?** La diferencia entre la velocidad de la goma (ωR) y la del auto, relativa a la del auto. Sin deslizamiento no hay fuerza.
3. **¿Por qué la fuerza cae después del pico?** La goma pasa de agarrarse a deslizar; E controla cuánto cae. Por eso bloquear frena menos que el ABS.
4. **¿Cómo se transfiere la carga sin fórmula?** El Rigidbody gira con las fuerzas en el suelo y el CG arriba; la suspensión se comprime adelante y sube Fz.
5. **¿Qué pasa si el resorte es más duro?** Menos rolido, y ese eje toma más transferencia lateral: más duro adelante → subvira.
6. **¿Para qué el autoblocante?** Que la rueda descargada no patine sola en la salida de curva; a cambio, el auto tiende a seguir derecho.
7. **¿Por qué no se separan las fuerzas en X e Y sin más?** La goma tiene un solo límite de fricción; la suma no puede pasar D (círculo de fricción).
8. **¿Cómo se sabe que la física está bien?** Tests: banco 0–100/máxima, auto quieto que no vibra, frenado en rampa del 10 %, transferencia de carga, setups extremos sin NaN, y la escena de validación.
9. **¿Por qué la máxima da 188 y no 185?** Está dentro de la tolerancia (±5). Cd·A ya está al tope de su rango; subir la rodadura la bajaría, pero empeora el 0–100.
10. **¿Qué cambia la condición de pista?** Multiplica μ: seco 1,0, húmedo 0,7, tierra 0,6; y cada superficie (asfalto 1,0, piano 0,95, tierra 0,65, pasto 0,55).
