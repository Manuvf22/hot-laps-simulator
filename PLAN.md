# PLAN: Hot Laps

## Estado
- [x] Fase 0: Proyecto y conexión
- [x] Fase 1: Física pura y tests
- [x] Fase 2: Auto manejable
- [x] Fase 3: Circuito y cronometraje
- [x] Fase 4: Panel de setup y HUD
- [x] Fase 5: Registro y resultados
- [x] Fase 6: Validación y build
- [x] Fase 7: Modelo 3D del MX-5 (se puede hacer en cualquier momento después de la 2)
- [x] Fase 7c: Luces y cámaras extra (pedido de Manu tras la 7b)
- [x] Fase 7d: Patentes, parrilla y faros rebatibles (pedido de Manu)
- [ ] Fase 8: Volante Moza R5 (solo con la 6 terminada y el volante a mano)
- [ ] Fase 9: Extras (solo si sobra tiempo)
- [x] Fase 9a: Gráficos de telemetría y HUD estilo transmisión (pedido de Manu)
- [x] Fase 9b: Interfaz completa y extras de manejo (pedido de Manu)
- [x] Fase 9c: Vuelta fantasma, sonido de motor y pausa (pedido de Manu)
- [x] Fase 9d: Opciones, huellas y humo, motor con grabaciones (pedido de Manu)
- [x] Fase 9e: Clima, temperatura de neumáticos, repetición, historial y decoración (pedido de Manu)
- [x] Fase 9f: Elegir auto y circuito, trazada recomendada (pedido de Manu)
- [x] Fase 9g: Ayudas a la vista, delta, repetición y análisis de la vuelta (pedido de Manu)
- [x] Fase 9h: HUD agresivo, menú con joystick, trazada de mínima curvatura, frenos que calientan y pulido (pedido de Manu). Cerrada: ver la nota al final de la fase
- [x] Fase 9i: Segundo auto, BMW M3 E30 Sport Evolution (pedido de Manu). Quedan los 2 tests de curvatura mínima de la 9h, que no dependen del auto
- [x] Retoques (pedido de Manu, sin fase): cámara de cockpit del E30 en su asiento, volante del E30 separado y girando, interior con más detalle, sonido propio del S14 (perfil del sintetizador con admisión), post-procesado por pista (ACES, bloom, color, viñeta; apagado en calidad Baja), bruma con sol, cielo con nubes y pasto seco con detalle en Laguna Seca
- [x] Versión 0.9 (pedido de Manu): bugs, cabina y piloto, luces, ruedas, compuestos y lluvia, pianos con relieve, trazada con flechas (Ayudas: apagada, solo frenadas, cinta o flechas), bienvenida, registro de errores y paquete para itch.io. Detalle en `REPORTE_PULIDO.md` y `CHANGELOG.md`

---

## COMÚN

Estructura en `Assets/Scripts`, con un asmdef por carpeta marcada (*):

| Carpeta | Contenido |
|---|---|
| `Physics` * | `CarSetup`, `CarSpecs`, `TireModel`, `SuspensionModel`, `Powertrain`, `BrakeModel`, `AeroModel`, `SteeringFeel` (C# puro) |
| `Vehicle` | `CarController` (Rigidbody), `CarInput`, `CarVisual`, `CameraRig` |
| `Wheel` | `IForceFeedback`, `NullForceFeedback`, `WheelSettings` (y `MozaForceFeedback` en la Fase 8) |
| `Track` | `TrackBuilder`, `Surface`, `LapTimer`, `TrackLimits` |
| `UI` | `SetupPanel`, `Hud`, `ResultsScreen` |
| `Logging` | `SessionLogger`, `TelemetryRecorder` |
| `Editor` * | menú `HotLaps/...` que arma la escena |
| `Tests/EditMode` * y `Tests/PlayMode` * | tests |

`Vehicle`, `Wheel`, `Track`, `UI` y `Logging` comparten un asmdef `HotLaps.Game`.

Separación clave: `CarSpecs` = datos fijos del auto real. `CarSetup` = lo que el jugador modifica (tabla R2).

---

## FASE 0: Proyecto y conexión
1. Comprobar que es un proyecto Unity 6.3 URP y que `unity --version` responde. Si falta la CLI, explicarle a Manu cómo instalarla y esperar.
2. `unity pipeline install` y confirmar conexión con el editor.
3. Git con `.gitignore` de Unity (si no existe). Paquetes: Input System, Splines, Test Framework.
4. Time: Fixed Timestep 0.005, Maximum Allowed Timestep 0.05.
5. Carpetas y asmdefs de COMÚN.

**Listo cuando:** compila sin errores y hay un primer commit.

## FASE 1: Física pura y tests
Leer: R1, R2, R3 y R9.2. Todavía sin escena ni Rigidbody.

Programar todas las clases de `Physics`. Tests EditMode:
- Neumático: F(0)=0, es impar, el pico vale μ·Fz ±3 %, y la fuerza combinada nunca supera μ·Fz.
- Más carga da más fuerza total, pero menos fuerza por newton de carga.
- Rueda bloqueada: con freno máximo ω llega a 0 y no cambia de signo.
- Arranque desde 0 km/h: 10 s sin NaN y sin que ω cambie de signo entre pasos consecutivos.
- Diferencial abierto reparte 50/50; con 100 % de bloqueo las ruedas tienden a la misma ω.
- `SteeringFeel`: da 0 en recta, siempre tiende a centrar, y afloja cuando las delanteras pasan el pico de agarre.
- **Banco de aceleración:** simulación en línea recta (masa puntual + transferencia de carga longitudinal + las mismas clases) que informa 0–100 y velocidad máxima.

Calibrar con el banco solo los valores marcados "calibrable" en R1.

**Listo cuando:** tests en verde, 0–100 en 8,7 ±0,4 s y máxima en 185 ±5 km/h. Informar los valores finales calibrados.

## FASE 2: Auto manejable
Leer: R1, R3, R4, R9.1 y R9.2.

- `CarController`: Rigidbody, 4 raycasts, suspensión, neumáticos y tren motriz aplicados con `AddForceAtPosition`.
- `CarVisual`: mueve ruedas y volante a partir de la física. Recibe referencias a las piezas con los nombres de R8, así el modelo final se cambia sin tocar código. Por ahora, primitivas.
- **Base del volante (R9.1):** entrada común para todos los dispositivos y `NullForceFeedback`. Sin SDK todavía. Tecla F3: muestra el torque calculado.
- Plano de prueba de 1 km con rampa y franja de pasto. Input y cámaras según R4.
- Gizmos: fuerza de suspensión, lateral y longitudinal por rueda (sirven para explicar en la mesa).

Tests PlayMode, con `Physics.simulationMode = Script` y `Physics.Simulate(0.005f)`:
- Quieto 5 s: deriva < 2 cm, sin vibrar; las 4 cargas suman el peso ±2 %.
- Frenado en rampa del 10 %: deriva < 5 cm en 5 s.
- Frenando la carga pasa adelante; doblando pasa a las ruedas de afuera.

**Listo cuando:** tests en verde y Manu manejó el auto y lo aprobó.

## FASE 3: Circuito y cronometraje
Leer: R5.

**Listo cuando:** se genera desde el menú, se da una vuelta completa, los tres sectores suman el total, cruzar la meta en contramano no cuenta y salir con las 4 ruedas invalida.

## FASE 4: Panel de setup y HUD
Leer: R2, R6.

**HUD ya hecho** (adelantado tras la Fase 2): `UI/CarHud.cs` con UI Toolkit, H lo oculta. Tiene velocidad, marcha, caja, rpm con corte, pedales y dirección, G lateral y longitudinal, carga y deslizamiento (rho) por rueda con BLOQ/PATINA y aviso de subviraje/sobreviraje. Faltan los tiempos de vuelta, que van en la Fase 3.

**Listo cuando:** están todos los parámetros de R2, un test recorre cada uno y comprueba que mínimo y máximo modifican la simulación, y el cambio se aplica sin reiniciar la vuelta.

## FASE 5: Registro y resultados
Leer: R7.

**Listo cuando:** dos vueltas con un cambio en el medio generan los cuatro tipos de archivo bien formados y la pantalla muestra el cambio y la diferencia.

## FASE 6: Validación y build
1. Escena o modo `Validación` con recta larga: botón que corre solo 0–100 y velocidad máxima **con el auto real del juego** (setup de fábrica) y muestra la tabla real / simulado / error %. Se muestra en la mesa.
2. Si difiere del banco de la Fase 1, encontrar la causa antes de tocar parámetros.
3. Probar setups extremos (todo al mínimo, todo al máximo): sin NaN ni autos que salen volando.
4. Build de Windows. README con controles, cómo correrlo y dónde quedan los CSV.
5. `DEFENSA.md`, máximo 2 páginas: qué hace cada clase, cada fórmula en palabras simples, por qué no WheelCollider, cómo se resolvió la baja velocidad, qué valores se calibraron y por qué, y 10 preguntas probables con respuesta.

**Listo cuando:** el build corre y la validación pasa con 0–100 en 8,7 ±0,4 s y máxima en 185 ±5 km/h.

## FASE 7: Modelo 3D del MX-5
Leer: R8. Va en dos sesiones separadas:
- **7a, en 3ds Max** (Claude Code con el MCP de Max): preparar el modelo y exportar el FBX. No abrir código del juego.
- **7b, en Unity:** importar, materiales URP, conectar a `CarVisual`, cámara de cockpit.

**Listo cuando:** las 4 ruedas giran sobre su eje y apoyan en el piso, las medidas coinciden con R8, hay crédito en el README y los tests de la Fase 2 siguen en verde.

## FASE 7c: Luces y cámaras extra
Leer: R4 y R8.
- Ópticas traseras con un rojo distinto de la pintura.
- Luces de freno: las ópticas traseras emiten cuando el freno real (después de mapear la reversa) pasa del 5 %, más una luz roja chica de Unity atrás.
- Faros: dos spot de Unity adelante, se prenden con L; con los faros prendidos las traseras quedan tenues (posición).
- Cámara libre: cuarto modo en C, orbita alrededor del auto (mouse o stick derecho, rueda para acercar).
- Mirar atrás: mientras se mantiene V / LB, la cámara activa mira hacia atrás.

**Listo cuando:** las luces de freno se prenden al frenar, los faros iluminan la pista, la cámara libre deja ver el auto de frente y los tests siguen en verde.

## FASE 7d: Patentes, parrilla y faros rebatibles
Leer: R8. Dos sesiones, como la 7:
- **Max:** tapar el agujero de la parrilla; patentes adelante y atrás (400 × 130 mm, material `MX5_Plate`); separar las tapas de los faros en `PopUp_L` y `PopUp_R` (izquierda y derecha vistas por el piloto), con pivote en la bisagra y su eje X alineado al eje de giro, llevando adentro las ópticas `MX5_LightClear`. Reset XForm, mismas medidas y pivotes de R8, exportar el mismo FBX. Máximo 13 materiales y menos de 100.000 triángulos.
- **Unity:** `CarVisual` levanta las tapas en ~0,5 s cuando `CarLights` prende los faros (L) y las baja al apagarlos; las spot se encienden con las tapas arriba.

**Listo cuando:** no hay agujero en la parrilla, se ven las dos patentes, las tapas suben y bajan con L, las medidas siguen como en R8 y los tests siguen en verde.

## FASE 8: Volante Moza R5
Leer: R4, R9. En dos pasos, con un commit cada uno:
- **8a, entrada:** volante y pedales asignados con el asistente. Si falta tiempo, se puede parar acá: ya se maneja con volante.
- **8b, force feedback:** `MozaForceFeedback` con el SDK.

**Listo cuando:** Manu dio 3 vueltas con el volante **en el build**, y con el volante desconectado el juego anda igual que antes.

## FASE 9: Extras
De a uno y solo si Manu lo pide: auto fantasma, sonido de motor, gráficos de telemetría, desnivel, temperatura de neumáticos, Laguna Seca.

## FASE 9a: Gráficos de telemetría y HUD estilo transmisión
Leer: R6, R7.

- **Telemetría:** `LapRecord` guarda las muestras de 20 Hz de la vuelta. En Finalizar sesión, pestaña Telemetría: las vueltas A y B del comparador superpuestas contra la distancia (m), en gráficos apilados: velocidad (km/h), acelerador y freno (%), volante, marcha, G lateral y diferencia acumulada B − A (s). Una línea vertical sigue al mouse y muestra los valores de ambas vueltas en ese punto. Se dibuja con `Painter2D` de UI Toolkit.
- **Estilo (HUD y resultados):** referencia de transmisión de F1 y Automobilista 2. Paneles planos casi negros sin esquinas redondeadas, franja de color de acento, títulos chicos en mayúsculas, fuente Bahnschrift (se carga de Windows; si no está, la de Unity). Luces de cambio en LED arriba de la marcha, marcha grande al centro con velocidad y rpm, pedales en barras verticales. Sectores con colores de transmisión: violeta el mejor de la sesión, verde mejor que la vuelta anterior, amarillo más lento. Mismos datos que R6, legible en proyector.

**Listo cuando:** el HUD nuevo muestra todo lo de R6, la pestaña Telemetría dibuja dos vueltas reales del test de circuito y los tests siguen pasando.

## FASE 9b: Interfaz completa y extras de manejo
Leer: R4, R6. Mismo estilo de la 9a.

- **Tablero del HUD:** más bajo y más largo (una sola franja ancha abajo al centro).
- **Boxes:** los toggles pasan a un interruptor NO / SÍ plano.
- **Validación:** el panel de la escena con el estilo de transmisión.
- **Menú inicial:** escena `Menu` generada por `HotLaps/Construir menú`, primera del build: Circuito, Validación y Salir. Esc vuelve al menú desde cualquier escena; F1 y F2 siguen.
- **Minimapa:** el trazado de `TrackPath` con el auto como punto, en el HUD del circuito.
- **Avisos:** cartel arriba al centro unos segundos al cerrar una vuelta (violeta si es la mejor) y al invalidarla.
- **Cockpit:** las agujas de velocímetro y cuentavueltas del modelo se mueven con la velocidad y las rpm (agujas creadas en Unity sobre los relojes del modelo) y el tablero se ilumina con los faros. Campo de visión propio de la cámara de cockpit.

**Listo cuando:** todo lo anterior se ve en Play y los tests siguen pasando.

## FASE 9c: Vuelta fantasma, sonido de motor y pausa
Leer: R4, R5.

- **Fantasma:** se graba la pose del auto a 20 Hz en cada vuelta; la mejor vuelta válida se repite como un auto translúcido según el tiempo de la vuelta en curso (interpolando entre muestras). G lo prende y apaga.
- **Motor:** sonido sintetizado en tiempo real, sin archivos de audio: frecuencia de encendido f = rpm/60 · cilindros/2 (4 cilindros, 4 tiempos) con armónicos, volumen y aspereza según acelerador; se nota el corte. Se silencia en pausa.
- **Controles:** botón Controles en el menú inicial con dos pestañas, Teclado y Mando, que listan las teclas reales de `CarInput`, boxes, cámara, HUD y pausa. El volante y las teclas personalizables quedan para más adelante.
- **Play en el editor:** arranca desde el menú (`EditorSceneManager.playModeStartScene`), se apaga con `HotLaps/Play desde el menú`.
- **Pausa:** en las escenas de manejo Esc abre la pausa (el juego se congela): Reanudar, Reiniciar vuelta, Boxes, Fantasma SÍ/NO, Menú principal. En el menú inicial Esc no hace nada.

**Listo cuando:** el fantasma sigue la mejor vuelta de un manejo automático, el motor suena con las rpm, la pausa congela y reanuda, y los tests siguen pasando.

## FASE 9d: Opciones, huellas y humo, motor con grabaciones
Leer: R2 (neumáticos), R4.

- **Opciones:** botón en el menú inicial. Volumen del motor, sensibilidad de la dirección con teclado (multiplica las rampas de `CarInput`), velocidad en km/h o mph (solo el HUD; validación y registros siguen en km/h) y calidad gráfica Baja / Media / Alta (sombras y antialiasing de la cámara; el proyecto tiene un solo nivel de `QualitySettings` para PC). Se guardan en `PlayerPrefs` y se aplican al arrancar.
- **Huellas y humo:** velocidad de deslizamiento del contacto v_s = √((ω·R − Vx)² + Vy²). Con la rueda apoyada y v_s sobre un umbral queda una huella oscura (ancho de la cubierta 185 mm) y sale humo proporcional a v_s. Solo visual.
- **Motor con grabaciones:** si hay loops grabados en `Assets/Audio/Engine/Resources/Engine` (nombres `on_<rpm>` y `off_<rpm>`), se mezclan los dos más cercanos a las rpm actuales con tono = rpm/rpm_grabación y se funden carga y sin carga con el acelerador. Sin grabaciones queda el sintetizador. Solo grabaciones con licencia libre (CC0 / CC-BY) o propias; nunca sacadas de otros juegos.

**Listo cuando:** las opciones se guardan y cambian el juego, una frenada bloqueando deja huella y humo, el motor usa las grabaciones si están, y los tests siguen pasando.

---

## FASE 9e: Clima, temperatura de neumáticos, repetición, historial y decoración
Leer: R2, R3 (neumáticos), R5.

- **Motor:** vuelve al sintetizador (a Manu no le gustaron los loops). Las grabaciones quedan en `Assets/Audio/Engine/Recordings`, fuera de `Resources`, para retomarlas.
- **Clima:** parámetro nuevo del setup, grupo Pista: Soleado / Nublado / Lluvia. Con lluvia la pista está mojada (factor 0,7, igual que "Húmedo") aunque la condición diga Seco. Visual: luz y cielo según el clima, niebla con nublado y lluvia, asfalto oscuro y brillante si está mojado, gotas que siguen a la cámara. Temperatura ambiente: 28 °C soleado, 20 °C nublado, 14 °C lluvia.
- **Temperatura de neumáticos** (clase pura `TireThermal`): C·dT/dt = η_d·P_desl + η_r·P_rod − h(v)·(T − T_amb), con P_desl = |Fx·(ωR − Vx)| + |Fy·Vy| (W), P_rod = Crr·Fz·|Vx| (W), C = 2000 J/K, η_d = 0,3, η_r = 0,5, h = 5 + 0,35·v W/K (el doble con pista mojada). Agarre × f(T) = 1 − 0,15·((T − 70)/45)², entre 0,88 y 1 (70 °C: óptimo de una cubierta de calle). Arrancan a temperatura ambiente. Solo en el circuito; validación y pruebas siguen sin temperatura. Se ve en las cubiertas del HUD (azul frío, verde en su punto, rojo pasado).
- **Repetición:** desde la pausa se ve la última vuelta completa con cámaras de TV al costado de la pista (la más cercana al auto, con zoom según la distancia). Esc sale. Usa la misma grabación de 20 Hz del fantasma.
- **Historial de tiempos:** cada vuelta válida del circuito se guarda en `lap_history.json` (persistentDataPath) con fecha, sectores, clima y los parámetros cambiados respecto de fábrica. Panel "Tiempos" en el menú con las 10 mejores.
- **Decoración:** asfalto y pasto con texturas de Poly Haven, cielo HDRI, gradas, boxes, carpas, pórtico de largada, carteles y árboles del Racing Kit de Kenney (todo CC0, en `Assets/Art`). Sin colliders y lejos de la pista: no cambian la física.

**Listo cuando:** el clima cambia agarre y aspecto, las cubiertas se calientan y lo muestran, la repetición anda desde la pausa, el historial se guarda y se ve en el menú, el circuito tiene decoración, y los tests pasan.

---

## FASE 9f: Elegir auto y circuito, trazada recomendada
Leer: R5, R6.

- **Flujo de inicio:** Jugar → pantalla de auto (por ahora solo el MX-5 NA 1.6, con su foto y datos de `CarSpecs`: potencia, peso, relación peso/potencia) → pantalla de circuito. Cada circuito es una tarjeta con foto de portada, el dibujo del trazado (el mismo de `TrackMap`), largo, cantidad de curvas y mejor tiempo del historial. El circuito deja de elegirse en boxes; el setup sigue ahí. Las portadas son capturas propias del juego.
- **Trazada recomendada** (clase pura `RacingLine`): perfil de velocidad sobre la línea central con el mismo cálculo de los carteles de frenada: v_máx(s) = √(μ·g/|κ(s)|), pasada hacia adelante con la aceleración del auto y hacia atrás con frenada a = μ·g. Cada tramo se clasifica: acelerar (verde), mantener o soltar (amarillo) y frenar (rojo, más oscuro cuanto mayor la caída de velocidad pedida). Se dibuja como una cinta sobre el asfalto, sin collider; no cambia la física. Opción en el menú: apagada / solo frenadas / completa (por defecto completa para quien juega por primera vez).
- **Tests:** el perfil nunca supera v_máx, la distancia de frenada antes de cada curva cumple v² = v₀² − 2·a·d, y el tramo rojo empieza antes del cartel de 50 m.

**Listo cuando:** se entra al circuito eligiendo auto y circuito desde el menú, los dos circuitos muestran su tarjeta, la trazada se ve con sus colores en las dos pistas y se puede apagar, 60 fps se mantienen, y los tests pasan.

---

## FASE 9g: Ayudas a la vista, delta, repetición y análisis de la vuelta
Leer: R3 (frenos), R6, R7.

(ABS, control de tracción y el fantasma en pista ya estaban desde las fases 4 y 9c.)
- **ABS y TC a la vista:** en el HUD se prenden "ABS" o "TC" mientras intervienen (κ < −0,15 frenando o κ trasero > 0,15 acelerando, los umbrales de `BrakeModel`).
- **Barra de delta:** debajo del tiempo, barra que crece a la izquierda en verde o a la derecha en rojo según el delta contra la mejor vuelta (lleno a ±1 s).
- **Repetición:** C cambia entre cámaras de TV, a bordo y helicóptero; abajo, gráfico de velocidad de la vuelta (v = Δs/Δt de la grabación) con la marca del instante que se ve.
- **Aviso de vuelta:** además de la comparación con la vuelta anterior, cada sector contra la mejor vuelta válida y en qué sector se perdió más tiempo.
- **Trazada que se apaga sola:** tiempo ideal del perfil T* = Σ Δs / v; tras 3 vueltas válidas por debajo de 1,15·T* la trazada pasa de "completa" a "solo frenadas" y lo avisa.

**Listo cuando:** cada punto anda en los dos circuitos y los tests pasan.

---

## FASE 9h: HUD agresivo, menú con joystick, trazada de mínima curvatura, frenos que calientan y pulido
Leer: R3 (frenos), R4, R5, R6.

- **HUD agresivo:** números en itálica y más gruesos, velocidad más grande, barras con cortes en diagonal, franja roja detrás de la marcha; luces de cambio a todo el ancho del tablero que en el limitador titilan con un destello rojo en los bordes de la pantalla; la marcha salta al cambiar; sectores violeta (mejor de la sesión), verde (mejor tuyo) o amarillo; estela de 2 s en el círculo de G.
- **Menú con joystick:** cruz o palanca izquierda mueven el foco entre botones y tarjetas, A elige, B vuelve; el botón con foco se marca igual que con el mouse.
- **Trazada de mínima curvatura:** desplazamiento lateral n(s) dentro de la pista (ancho − margen), que minimiza Σ κ² con κ ≈ κ₀ + n″ (iterativo, suavizado con restricción de bordes). El perfil de velocidad v = √(μg/|κ|) usa esa curvatura y la cinta se dibuja sobre esa línea. El piloto automático la sigue con velocidad objetivo del perfil.
- **Frenos que calientan:** temperatura por rueda con dT/dt = (P_freno·f − h·(T − T_aire)) / C, P_freno = T_freno·ω; μ de la pastilla baja linealmente sobre 500 °C (fade) y la pastilla se gasta proporcional a la energía disipada. Se ven en la silueta del auto como las cubiertas.
- **Repetición:** las cámaras de TV siguen al auto con paneo suave (sin cortes secos al cambiar de cámara se interpola 0,4 s) y el gráfico suma el delta contra la mejor vuelta.
- **Aviso de vuelta:** además del sector, la curva (landmark más cercano) donde más se perdió, comparando el tiempo cada 50 m con la mejor.
- **Rendimiento en Laguna:** juntar las mallas estáticas por material para bajar draw calls; objetivo ≥ 100 fps en 1080p en el editor.

**Listo cuando:** todo anda en los dos circuitos, la trazada pasa por el vértice de las curvas (tests), el auto en piloto automático baja su tiempo de vuelta y los tests pasan.

**Cierre (12/12):**
- Los 2 tests de curvatura **máxima** se reemplazaron: en una horquilla de 180° la línea de mínima Σκ² no puede a la vez tocar el vértice y tener menor curvatura máxima. Ahora se comprueba lo que sí es cierto: la trazada pasa cerca del vértice en curvas de menos de 120° (90°, 60° y 45°) y la curvatura total ∫κ²·ds baja.
- El solucionador se corrigió: cuenta solo la parte lateral de la segunda diferencia (antes premiaba ir por adentro porque los puntos quedaban más juntos) y los niveles gruesos se reparten parejos en la vuelta.
- El piloto automático **no** sigue la trazada: con el perfil al 65 % del agarre la vuelta es más lenta que por la central y en Laguna se sale. Sigue usando la línea central (F9).

---

## FASE 9i: Segundo auto, BMW M3 E30 Sport Evolution
Leer: R1, R1b, R2, R8.

- **Datos por auto:** `CarSpecs` deja de ser fijo del MX-5: los datos de R1 y R1b viven en una clase `CarData` (una instancia por auto) y `CarSpecs` lee el auto elegido. La física es la misma para los dos; cambian los números. Los valores de fábrica de `CarSetup` también son por auto (masa, centro de masa, reparto, relación final, diferencial, resortes); el rango de la relación final pasa a 3,0–5,0.
- **Menú:** la pantalla de auto muestra las dos tarjetas (foto, potencia, peso, kg/hp) y la elección se guarda. El historial de vueltas, el fantasma y los setups guardados son por auto y circuito (el MX-5 conserva sus archivos de antes).
- **Modelo:** el de Sketchfab "1990 BMW M3 Sport Evolution (E30)" de OUTPISTON (CC BY-NC-SA 4.0, crédito en el README). Preparado con un script de Blender en modo consola (el MCP de 3ds Max no levantó; mismas reglas de R8): borrar el motor, bajar el interior, las parrillas y las ruedas hasta menos de 100.000 triángulos en total (la carrocería pintada queda entera para no manchar el reflejo), separar `Wheel_FL/FR/RL/RR` con pivote en el centro de la rueda, frente hacia +Z como el MX-5, escala por la distancia entre ejes de R1b; los materiales con textura quedan como vienen (22, no se pueden juntar sin rehacer las texturas); exportar `Assets/Models/E30/E30.fbx` con `Textures/` al lado. En Unity: materiales URP y prefab conectado a `CarVisual`, ópticas para `CarLights` (el E30 no tiene faros rebatibles). Mientras no esté el modelo, el E30 usa el del MX-5.
- **Tests:** los datos del E30 dan 238 PS ± 3 % a 7000 rpm con la curva de torque, el auto elegido cambia `CarSpecs`, y los tests de la física siguen pasando con los dos autos.

**Listo cuando:** se elige el E30 en el menú, se maneja con su modelo en los dos circuitos, acelera de 0 a 100 km/h en 6,5 ± 1 s (el MX-5 sigue en su valor de la Fase 6), sus récords no se mezclan con los del MX-5 y los tests pasan.

---

## R1. Datos del auto (`CarSpecs`)

**Del auto real, no se tocan:** masa 955 kg · torque máx. 135 Nm a 5500 rpm · 115 hp a 6500 rpm (≈126 Nm) · caja 3,136 / 1,888 / 1,330 / 1,000 / 0,814 · distancia entre ejes 2,265 m.

**Estimados o calibrables** (punto de partida):

| Dato | Valor | ¿Calibrable? |
|---|---|---|
| Curva de torque (rpm: Nm) | 1000: 85, 2000: 108, 3000: 120, 4000: 128, 5500: 135, 6500: 126, 7200: 105 | Solo por debajo de 5000 rpm |
| Ralentí / corte | 850 / 7200 rpm | No |
| Relación final | 4,30 | No |
| Eficiencia de transmisión | 0,87 | 0,83 a 0,92 |
| Cd·A | 0,70 m² | 0,60 a 0,82 |
| Densidad del aire | 1,20 kg/m³ | No |
| Rodadura | 0,013 | 0,010 a 0,016 |
| Tiempo de cambio de marcha | 0,35 s | 0,25 a 0,50 |
| Capacidad del embrague | 220 Nm | No |
| Inercia del motor / de cada rueda | 0,12 / 0,9 kg·m² | No |
| Radio de rueda (185/60 R14) | 0,289 m | No |
| Trocha del. / tras. | 1,41 / 1,43 m | No |
| Altura centro de masa | 0,46 m | No |
| Inercia (cabeceo, guiñada, rolido) | 1200, 1350, 350 kg·m² | No |
| Resortes del. / tras. | 28 / 22 N/mm | Al manejar |
| Relación de movimiento (rueda/resorte) | 0,72: rigidez en rueda = k · 0,72² | No |
| Amortiguación en rueda | 1500 / 1300 N·s/m | Al manejar |
| Barras en rueda, del. / tras. | 8000 / 4000 N/m de diferencia entre ruedas | Al manejar |
| Recorrido | ±0,09 m, con tope progresivo | No |
| Freno total a 100 % | 3200 Nm entre las 4 ruedas | Al manejar |
| Giro máximo de ruedas | 35° | No |

## R1b. Datos del BMW M3 E30 Sport Evolution (1990)

**Del auto real** (Wikipedia "BMW M3", Bay Area Motorsport, foros e30zone): masa 1200 kg · S14B25 2467 cm³, 175 kW (238 PS) a 7000 rpm, 240 Nm a 4750 rpm, corte 7250 rpm · Getrag 265 "dogleg" 3,72 / 2,40 / 1,77 / 1,26 / 1,00, reversa 4,23 · final 3,25 con autoblocante 25 % · distancia entre ejes 2,562 m · trochas 1,412 / 1,424 m · 225/45 ZR16 (radio 0,305 m) · discos 280 mm ventilados adelante, 282 mm atrás · Cd 0,33.

Prestaciones de fábrica del auto real (para validar): 0–100 km/h en 6,5 s y máxima de 248 km/h (catálogo ADAC, auto-data.net).

**Estimados o calibrables:**

| Dato | Valor |
|---|---|
| Curva de torque (rpm: Nm) | 1000: 115, 2000: 165, 3000: 198, 4000: 226, 4750: 240, 6000: 240, 7000: 239, 7250: 225 |
| Ralentí | 900 rpm |
| Cd·A | 0,72 m² (calibrable, como el MX-5) |
| Reparto de peso | 52 % adelante |
| Altura centro de masa | 0,50 m |
| Inercia (cabeceo, guiñada, rolido) | 1650, 1850, 450 kg·m² |
| Inercia motor / rueda | 0,15 / 1,1 kg·m² |
| Resortes del. / tras. | 32 / 38 N/mm |
| Amortiguación en rueda | 1900 / 1700 N·s/m |
| Barras en rueda | 10000 / 5000 N/m |
| Freno total a 100 % | 4000 Nm |
| Embrague | 340 Nm |

## R2. Parámetros ajustables (`CarSetup`)

| Pestaña | Parámetro | Rango | Fábrica |
|---|---|---|---|
| Chasis | Masa total (kg) | 800–1300 | 955 |
| Chasis | Altura centro de masa (m) | 0,30–0,70 | 0,46 |
| Chasis | Peso delantero (%) | 40–60 | 50 |
| Chasis | Arrastre Cd·A (× base) | 0,5–1,5 | 1,0 |
| Motor | Potencia (%) | 50–200 | 100 |
| Transmisión | Relación final | 3,5–5,0 | 4,30 |
| Transmisión | Diferencial | abierto / autoblocante, bloqueo 0–100 % | abierto |
| Suspensión | Resorte del. y tras. (N/mm) | 10–80 | 28 / 22 |
| Suspensión | Amortiguación del. y tras. (× base) | 0,5–2,0 | 1,0 |
| Suspensión | Barra del. y tras. (× base) | 0–2,0 | 1,0 |
| Neumáticos | Compuesto | slick / intermedia / lluvia | slick |
| Frenos | Fuerza (%) | 50–150 | 100 |
| Frenos | Reparto delantero (%) | 50–80 | 65 |
| Frenos | ABS / control de tracción | sí / no | no |
| Pista | Condición | seco / húmedo / tierra | seco |
| Pista | Clima | soleado / nublado / lluvia / lluvia fuerte | soleado |

Cada parámetro se define una sola vez (id, nombre, unidad, pestaña, mínimo, máximo, fábrica, texto de impacto); el panel, los JSON y el log salen de esa lista. La inercia escala con la masa.

## R3. Modelo físico

**Orden en cada FixedUpdate:** raycasts → suspensión y barras (Fz) → tren motriz y frenos → neumáticos (Fx, Fy) y giro de ruedas → fuerzas al chasis → aire.

**Suspensión.** `Fz = precarga + k·x + c·ẋ ± barra`, nunca menor que 0. `x` es la compresión respecto de la altura estática; la precarga es la carga estática de esa rueda con la masa y el reparto actuales, así cambiar el resorte no cambia la altura. Rueda en el aire: Fz = 0.
La cubierta es un resorte vertical en serie (200 N/mm MX-5, 250 N/mm E30, estimados): suspensión y goma llevan la misma fuerza; el radio bajo carga es R − Fz/k.

**Neumático (Pacejka).** `F = D·sin(C·atan(Bx − E(Bx − atan(Bx))))`
- Inicial: longitudinal B=10, C=1,65, E=0,97. Lateral B=9, C=1,30, E=−0,5, con x en radianes.
- `D = μ · superficie · Fz · (1 − 0,08·(Fz−Fz0)/Fz0)`, con μ = compuesto según el agua bajo la rueda (tabla en DEFENSA.md: slick 1,00 / 0,70 / 0,45, intermedia 0,94 / 0,82 / 0,60, lluvia 0,88 / 0,78 / 0,70 con agua 0 / 0,3 / 1) · aquaplaning · temperatura · desgaste; antes era `μ · superficie · condición`, con Fz0 = carga estática de fábrica. Limitar el paréntesis a 0,7–1,15.
- Combinado: normalizar cada deslizamiento por el valor donde su curva hace pico (hallarlo numéricamente), ρ = √(κn² + αn²); evaluar cada curva en ρ y repartir con κn/ρ y αn/ρ. Con ρ≈0 devolver 0.

**Baja velocidad: la parte delicada.** Calcular κ directo como (ωR−V)/V con Euler explícito a 200 Hz **se vuelve inestable por debajo de unos 9 m/s** (la ganancia por paso ronda 18/V, y tiene que ser menor que 2). Por eso:
- Relajación en **todo** el rango de velocidad, no solo debajo de 5 km/h. Estados por rueda κ y tanα, con longitudes 0,30 m y 0,40 m:
  `dκ/dt = ((ωR − Vx) − |Vx|·κ)/Lx` y `d(tanα)/dt = (−Vy − |Vx|·tanα)/Ly`
- Integrar el término |Vx| en forma implícita: `κ = (κ + dt·(ωR−Vx)/Lx) / (1 + dt·|Vx|/Lx)`; igual para el lateral.
- Con |Vx| < 3 m/s sumar amortiguación sobre la velocidad de deslizamiento, que se desvanece al llegar a 3 m/s, y volver a limitar el total a D.
- 4 subpasos de giro de rueda + relajación por FixedUpdate.
- Limitar κ a ±2 y tanα a ±2. Si la rueda está en el aire, llevar ambos a 0.
- Con |Vx| < 3 m/s el tope baja linealmente hasta la deformación elástica 1/(B·C) a 0 m/s (la goma no guarda más que eso; sin este tope el auto retrocede ~30 cm después de frenar hasta parar).

**Giro de rueda.** `I·dω/dt = Tmotor − R·Fx − Tfreno − Trodadura`. Freno y rodadura son fricción seca: frenan hasta ω=0 y nunca lo invierten.

**Tren motriz.** Motor con su propia ω; embrague como fricción limitada por capacidad (acoplado suave, sin sobrepasar la igualdad de ω en un paso); caja; diferencial. Abierto: 50/50. Autoblocante: torque que tiende a igualar ω, proporcional al bloqueo y limitado para no invertir la diferencia en un paso. Embrague automático al arrancar y al cambiar. Freno motor al soltar (≈ 20 Nm + 0,004·rpm). Corte a 7200. Marcha atrás 3,758.

**ABS:** reduce el freno de una rueda si κ < −0,15 (una rueda sin carga se mide por su giro contra la velocidad del auto). **TC:** reduce acelerador si κ trasero > 0,15.

**Aire.** `F = ½·ρ·CdA·v²`, opuesta a la velocidad, en el centro de masa.

**Rigidbody.** `automaticCenterOfMass` y `automaticInertiaTensor` en false, damping en 0, interpolación activada, sin sleep. Carrocería con collider sin fricción, en una capa que los raycasts ignoran.

**Superficies:** asfalto 1,0 · piano 0,95 · tierra 0,65 · pasto 0,55. **Condición:** tierra multiplica por 0,6; húmedo y lluvia son agua en la pista (0,3; lluvia fuerte 0,7), por celdas, con huella que se seca y charcos.

## R4. Controles y cámaras

| Acción | Teclado | Joystick |
|---|---|---|
| Acelerar / frenar | W / S | RT / LT |
| Doblar | A / D | stick izquierdo |
| Subir / bajar marcha | E / Q | B / X |
| Freno de mano | Espacio | A |
| Caja automática sí/no | T | — |
| Cámara | C | Y |
| Faros | L | — |
| Mirar atrás (mantener) | B | LB |
| Espejo virtual (cámaras exteriores) | V | — |
| Cámara libre: orbitar / acercar | mouse / rueda | stick derecho |
| Volver a boxes (descarta la vuelta) | Tab | cruz abajo |
| Volver a la pista (invalida la vuelta) | R | Select |
| Reiniciar la vuelta (lanzada) | Retroceso | cruz arriba |
| Pausa | Esc | Start |
| Modo foto (en pausa) | P | — |
| Ocultar HUD / fantasma | H / G | — |
| Valores de depuración / piloto automático | F3 / F9 | — |
| Circuito / validación | F1 / F2 | — |
| Asistente del volante (R9.3) | F4 | — |

- Arranca con caja automática. La marcha atrás entra con S estando detenido, soltándola y volviéndola a pisar (mantener S al frenar no la mete).
- Teclado: suavizar dirección y pedales, y reducir el giro máximo con la velocidad. Joystick y volante: directo.
- Volante: ver R9.
- Cámaras: cockpit, capó, exterior suave y libre (Fase 7c).

## R5. Circuito
- Plano, cerrado, ~2 km (±10 %), 10 m de ancho, sentido horario. Spline con puntos en código: recta principal ~500 m → horquilla (radio ~15 m) → enlazada → chicana → curva rápida (radio ~120 m) → recta. Sin cruces ni autointersecciones; comprobarlo por código.
- Malla de asfalto, pianos en las curvas (con relieve de 2,1 cm; lisos en el Corkscrew), pasto alrededor, trampas de tierra en horquilla y chicana, barreras exteriores. Superficie por componente `Surface` en el collider.
- Meta + 2 intermedios. La vuelta cuenta solo pasando los tres en orden y sentido correctos. Interpolar el instante exacto del cruce para tener milésimas.
- Límites: si las 4 ruedas están fuera de asfalto o piano, vuelta inválida con aviso.
- Delta en vivo: tiempo por distancia sobre el spline contra la mejor vuelta válida.
- La primera pasada por meta inicia el crono; la vuelta de salida no cuenta.
- **Circuito extra: Laguna Seca** (réplica de WeatherTech Raceway Laguna Seca, California). Los datos de cada circuito van en un `TrackDefinition` (línea central con altura, ancho, meta, sectores, tierra y barreras); el propio sigue siendo el principal y no cambia. Trazado de OpenStreetMap (highway=raceway, sin pit lane) y altura de USGS 3DEP, procesados por `TrackData/LagunaSeca/procesar.py` a `Assets/Resources/Tracks/laguna_seca.json`. 12 m de ancho, peralte calculado del relieve 3DEP (altura a ±6 m de la línea central, suavizada y limitada a ±10 %; `TrackData/LagunaSeca/peralte.py`), sentido antihorario, meta ~250 m antes del T1; S1 hasta la salida del T4, S2 hasta la salida del Corkscrew (8A). Validación en `TrackData/LagunaSeca/validacion.txt` (largo 3602 m ±2 %, desnivel 55 ±8 m, Corkscrew ~18 m en ~140 m, pendiente < 20 %). Cada circuito es su escena (`HotLaps/Construir circuito`, `HotLaps/Construir Laguna Seca`); se elige en la pestaña Pista del panel y cambiar reinicia la sesión. Mejor vuelta, delta e historial son por circuito; la carpeta de sesión lleva el circuito al final. F9: piloto automático de depuración a 60 km/h.

## R6. Panel y HUD (UI Toolkit)
- **Panel:** solo en boxes, centrado. El auto arranca retenido en boxes (freno a fondo, sin controles) y "Salir a pista" lo suelta; en pista no hay panel. Pestañas Chasis, Motor, Transmisión, Suspensión, Neumáticos, Frenos, Pista. Slider + valor + unidad + línea de impacto; toggles y desplegables donde corresponde. Presets Fábrica, Pista (rígido, autoblocante 40 %) y Libre. Guardar, Cargar, Reset.
- **HUD:** velocidad, rpm con aviso de corte, marcha, G lateral y longitudinal, carga y deslizamiento por rueda (verde → rojo según ρ, rojo con ρ ≥ 1), vuelta actual, mejor, sectores, delta, aviso de vuelta inválida.
- Legible en proyector: contraste alto, texto grande.

## R7. Registro
En `Application.persistentDataPath/sesion_AAAA-MM-DD_HH-mm-ss/`:

| Archivo | Columnas o contenido | Cuándo |
|---|---|---|
| `cambios.csv` | hora,vuelta,parametro,valor_anterior,valor_nuevo | Al soltar un slider o cambiar una opción |
| `vueltas.csv` | vuelta,tiempo,s1,s2,s3,vel_max_kmh,valida,setup_id | Al cruzar meta |
| `setups/<id>.json` | todos los parámetros | Primera vez que se usa en una vuelta |
| `telemetria_vuelta_N.csv` | tiempo,distancia,vel_kmh,rpm,marcha,acelerador,freno,volante,g_lat,g_long | 20 Hz, en memoria; se escribe al terminar la vuelta |

Ejemplo: `3,01:24.512,00:28.104,00:31.870,00:24.538,162.4,si,fabrica`

- `setup_id`: el vigente al cruzar meta. Valores iguales = mismo id. De fábrica: `fabrica`; los demás: `setup_02`, `setup_03`…
- Un preset o Reset registra una línea por parámetro que cambió.
- **Aviso de vuelta:** al terminar la vuelta, panel lateral chico que no pausa y se cierra con Enter o a los 8 s. Muestra el tiempo, la diferencia total y por sector con la anterior y los cambios desde la anterior.
- **Finalizar sesión:** botón en boxes que abre una pantalla completa con todas las vueltas, todos los cambios de setup y el comparador; "Volver a boxes" la cierra.
- **Comparar:** en esa pantalla se eligen dos vueltas y se ve la diferencia de tiempo acumulada cada 100 m.

## R8. Modelo 3D

**Elegido:** "1990 Mazda Miata NA", de Ricy, CC BY 4.0. Interior detallado, ~115.000 triángulos, 87 materiales. Lo descarga Manu (pide cuenta):
https://sketchfab.com/3d-models/1990-mazda-miata-na-7acee5044310499f85df631b203227b5

**Plan B:** "low poly mazda mx-5 miata na (UPDATE)", de SPDWKS, CC BY 4.0, ~4.800 triángulos:
https://sketchfab.com/3d-models/low-poly-mazda-mx-5-miata-na-update-819982eac6944241be32c62343c4d530

**Crédito obligatorio en el README:** `"1990 Mazda Miata NA" (link) by Ricy (https://sketchfab.com/ngon_3d) is licensed under CC BY 4.0 (http://creativecommons.org/licenses/by/4.0/). Modificado.`

**Preparación en 3ds Max:**
1. Importar (formato original si Max lo abre; si no, USDZ, o pasar el GLB a FBX con Blender). Guardar el `.max` fuera de `Assets`.
2. Borrar lo que no se ve: motor, interior del baúl, animación. Juntar los 87 materiales en 12 o menos (pintura, vidrio, goma, llanta, plástico, interior, luces…).
3. Separar y nombrar: `Body`, `SteeringWheel`, `Wheel_FL`, `Wheel_FR`, `Wheel_RL`, `Wheel_RR` (izquierda y derecha, vistas por el piloto). Los calipers quedan en `Body`.
4. Escala: distancia entre ejes 2,265 m exactos. Si después el radio de rueda no da 0,289 m ±3 %, escalar solo las ruedas. No cambiar los datos de la física para que coincidan con el modelo.
5. Pivotes: cada rueda en su centro; el volante en el centro, con un eje alineado a la columna; `Body` en el piso, en el punto medio entre ejes. Reset XForm.
6. Exportar FBX en metros, Y arriba, con triangulación. En Unity: escala 1, frente en +Z.

Meta: menos de 100.000 triángulos. No decimar la carrocería si ya está por debajo.

## R9. Volante Moza R5

### R9.1 Base (Fase 2)
- `CarInput` entrega siempre lo mismo sin importar el dispositivo: dirección −1..1, acelerador, freno y embrague 0..1, subir/bajar marcha. `CarController` nunca sabe qué dispositivo es.
- Suavizado y límite de giro por velocidad **solo con teclado**.
- `IForceFeedback`: `bool Connect()`, `void SetTorque(float normalized)` (−1..1), `void Stop()`. Si no hay volante se usa `NullForceFeedback`; el juego nunca falla por eso.
- `WheelSettings` (JSON): ejes asignados, invertidos, mínimo y máximo, zona muerta, grados totales (540), fuerza (30 %), invertir fuerza.

### R9.2 Qué siente el volante (`SteeringFeel`, Fase 1)
Sale de los neumáticos delanteros, no de un resorte falso:
`Mz = −Fy · (avance mecánico + avance neumático · max(0, 1 − αn))`, sumado en las dos delanteras.
- Avance mecánico 0,015 m; neumático 0,030 m. αn = |deriva| / deriva del pico (ver R3).
- `Tvolante = ΣMz / relación`, con relación = (grados totales / 2) / 35. Después se multiplica por la ganancia.
- Normalizar dividiendo por 5,5 Nm (torque máximo del R5), limitar a ±1 y suavizar con un filtro de ~10 ms.
- Debajo de 5 km/h bajar la fuerza hasta 0 y sumar amortiguación para que no oscile quieto.

Efecto a mostrar en la mesa: **cuando las delanteras pierden agarre, el volante se afloja.** Es el avance neumático yéndose a 0.

### R9.3 Entrada (Fase 8a)
- Pit House abierto y volante en modo PC. Probar primero si el Input System lo ve (Input Debugger).
- Asistente (F4; F2 es la validación): "girá a la izquierda", "pisá el acelerador"… detecta el eje, el sentido y el rango. No fijar números de eje en el código.
- Detectar conexión y desconexión en caliente; al desconectar, volver al teclado.

### R9.4 Force feedback (Fase 8b)
- **SDK oficial:** https://mozaracing.com/pages/sdk (tiene versión C# y soporta el R5). Lo descarga Manu. Leer su documentación y ejemplos antes de escribir; no inventar nombres de funciones.
- Usar el efecto **Constant Force**, actualizado con cada cálculo de física. Los parámetros de resorte y amortiguación del motor no sirven: no salen de la física del auto.
- **Probar siempre en el build:** hay reportes de que el force feedback no funciona dentro del editor de Unity. No gastar intentos ahí.
- Si el C# del SDK no carga en Unity: wrapper en C++. Plan B: https://github.com/MrTimcakes/Unity-DirectInput (DirectInput, LGPL; no figura probado con Moza ni con Unity 6).
- **Seguridad:** arrancar al 15 %, probar el signo con las manos afuera del aro (si gira hacia el lado contrario al centro, invertir), limitar cuánto puede cambiar la fuerza por segundo, y mandar 0 al pausar, perder foco, reaparecer, chocar fuerte, cerrar o si la física da NaN.
