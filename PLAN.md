# PLAN: Hot Laps MX-5

## Estado
- [x] Fase 0: Proyecto y conexiÃ³n
- [x] Fase 1: FÃ­sica pura y tests
- [x] Fase 2: Auto manejable
- [x] Fase 3: Circuito y cronometraje
- [ ] Fase 4: Panel de setup y HUD
- [ ] Fase 5: Registro y resultados
- [ ] Fase 6: ValidaciÃ³n y build
- [ ] Fase 7: Modelo 3D del MX-5 (se puede hacer en cualquier momento despuÃ©s de la 2)
- [ ] Fase 8: Volante Moza R5 (solo con la 6 terminada y el volante a mano)
- [ ] Fase 9: Extras (solo si sobra tiempo)

---

## COMÃšN

Estructura en `Assets/Scripts`, con un asmdef por carpeta marcada (*):

| Carpeta | Contenido |
|---|---|
| `Physics` * | `CarSetup`, `CarSpecs`, `TireModel`, `SuspensionModel`, `Powertrain`, `BrakeModel`, `AeroModel`, `SteeringFeel` (C# puro) |
| `Vehicle` | `CarController` (Rigidbody), `CarInput`, `CarVisual`, `CameraRig` |
| `Wheel` | `IForceFeedback`, `NullForceFeedback`, `WheelSettings` (y `MozaForceFeedback` en la Fase 8) |
| `Track` | `TrackBuilder`, `Surface`, `LapTimer`, `TrackLimits` |
| `UI` | `SetupPanel`, `Hud`, `ResultsScreen` |
| `Logging` | `SessionLogger`, `TelemetryRecorder` |
| `Editor` * | menÃº `HotLaps/...` que arma la escena |
| `Tests/EditMode` * y `Tests/PlayMode` * | tests |

`Vehicle`, `Wheel`, `Track`, `UI` y `Logging` comparten un asmdef `HotLaps.Game`.

SeparaciÃ³n clave: `CarSpecs` = datos fijos del auto real. `CarSetup` = lo que el jugador modifica (tabla R2).

---

## FASE 0: Proyecto y conexiÃ³n
1. Comprobar que es un proyecto Unity 6.3 URP y que `unity --version` responde. Si falta la CLI, explicarle a Manu cÃ³mo instalarla y esperar.
2. `unity pipeline install` y confirmar conexiÃ³n con el editor.
3. Git con `.gitignore` de Unity (si no existe). Paquetes: Input System, Splines, Test Framework.
4. Time: Fixed Timestep 0.005, Maximum Allowed Timestep 0.05.
5. Carpetas y asmdefs de COMÃšN.

**Listo cuando:** compila sin errores y hay un primer commit.

## FASE 1: FÃ­sica pura y tests
Leer: R1, R2, R3 y R9.2. TodavÃ­a sin escena ni Rigidbody.

Programar todas las clases de `Physics`. Tests EditMode:
- NeumÃ¡tico: F(0)=0, es impar, el pico vale Î¼Â·Fz Â±3 %, y la fuerza combinada nunca supera Î¼Â·Fz.
- MÃ¡s carga da mÃ¡s fuerza total, pero menos fuerza por newton de carga.
- Rueda bloqueada: con freno mÃ¡ximo Ï‰ llega a 0 y no cambia de signo.
- Arranque desde 0 km/h: 10 s sin NaN y sin que Ï‰ cambie de signo entre pasos consecutivos.
- Diferencial abierto reparte 50/50; con 100 % de bloqueo las ruedas tienden a la misma Ï‰.
- `SteeringFeel`: da 0 en recta, siempre tiende a centrar, y afloja cuando las delanteras pasan el pico de agarre.
- **Banco de aceleraciÃ³n:** simulaciÃ³n en lÃ­nea recta (masa puntual + transferencia de carga longitudinal + las mismas clases) que informa 0â€“100 y velocidad mÃ¡xima.

Calibrar con el banco solo los valores marcados "calibrable" en R1.

**Listo cuando:** tests en verde, 0â€“100 en 8,7 Â±0,4 s y mÃ¡xima en 185 Â±5 km/h. Informar los valores finales calibrados.

## FASE 2: Auto manejable
Leer: R1, R3, R4, R9.1 y R9.2.

- `CarController`: Rigidbody, 4 raycasts, suspensiÃ³n, neumÃ¡ticos y tren motriz aplicados con `AddForceAtPosition`.
- `CarVisual`: mueve ruedas y volante a partir de la fÃ­sica. Recibe referencias a las piezas con los nombres de R8, asÃ­ el modelo final se cambia sin tocar cÃ³digo. Por ahora, primitivas.
- **Base del volante (R9.1):** entrada comÃºn para todos los dispositivos y `NullForceFeedback`. Sin SDK todavÃ­a. Tecla F3: muestra el torque calculado.
- Plano de prueba de 1 km con rampa y franja de pasto. Input y cÃ¡maras segÃºn R4.
- Gizmos: fuerza de suspensiÃ³n, lateral y longitudinal por rueda (sirven para explicar en la mesa).

Tests PlayMode, con `Physics.simulationMode = Script` y `Physics.Simulate(0.005f)`:
- Quieto 5 s: deriva < 2 cm, sin vibrar; las 4 cargas suman el peso Â±2 %.
- Frenado en rampa del 10 %: deriva < 5 cm en 5 s.
- Frenando la carga pasa adelante; doblando pasa a las ruedas de afuera.

**Listo cuando:** tests en verde y Manu manejÃ³ el auto y lo aprobÃ³.

## FASE 3: Circuito y cronometraje
Leer: R5.

**Listo cuando:** se genera desde el menÃº, se da una vuelta completa, los tres sectores suman el total, cruzar la meta en contramano no cuenta y salir con las 4 ruedas invalida.

## FASE 4: Panel de setup y HUD
Leer: R2, R6.

**HUD ya hecho** (adelantado tras la Fase 2): `UI/CarHud.cs` con UI Toolkit, H lo oculta. Tiene velocidad, marcha, caja, rpm con corte, pedales y direcciÃ³n, G lateral y longitudinal, carga y deslizamiento (rho) por rueda con BLOQ/PATINA y aviso de subviraje/sobreviraje. Faltan los tiempos de vuelta, que van en la Fase 3.

**Listo cuando:** estÃ¡n todos los parÃ¡metros de R2, un test recorre cada uno y comprueba que mÃ­nimo y mÃ¡ximo modifican la simulaciÃ³n, y el cambio se aplica sin reiniciar la vuelta.

## FASE 5: Registro y resultados
Leer: R7.

**Listo cuando:** dos vueltas con un cambio en el medio generan los cuatro tipos de archivo bien formados y la pantalla muestra el cambio y la diferencia.

## FASE 6: ValidaciÃ³n y build
1. Escena o modo `ValidaciÃ³n` con recta larga: botÃ³n que corre solo 0â€“100 y velocidad mÃ¡xima **con el auto real del juego** (setup de fÃ¡brica) y muestra la tabla real / simulado / error %. Se muestra en la mesa.
2. Si difiere del banco de la Fase 1, encontrar la causa antes de tocar parÃ¡metros.
3. Probar setups extremos (todo al mÃ­nimo, todo al mÃ¡ximo): sin NaN ni autos que salen volando.
4. Build de Windows. README con controles, cÃ³mo correrlo y dÃ³nde quedan los CSV.
5. `DEFENSA.md`, mÃ¡ximo 2 pÃ¡ginas: quÃ© hace cada clase, cada fÃ³rmula en palabras simples, por quÃ© no WheelCollider, cÃ³mo se resolviÃ³ la baja velocidad, quÃ© valores se calibraron y por quÃ©, y 10 preguntas probables con respuesta.

**Listo cuando:** el build corre y la validaciÃ³n pasa con 0â€“100 en 8,7 Â±0,4 s y mÃ¡xima en 185 Â±5 km/h.

## FASE 7: Modelo 3D del MX-5
Leer: R8. Va en dos sesiones separadas:
- **7a, en 3ds Max** (Claude Code con el MCP de Max): preparar el modelo y exportar el FBX. No abrir cÃ³digo del juego.
- **7b, en Unity:** importar, materiales URP, conectar a `CarVisual`, cÃ¡mara de cockpit.

**Listo cuando:** las 4 ruedas giran sobre su eje y apoyan en el piso, las medidas coinciden con R8, hay crÃ©dito en el README y los tests de la Fase 2 siguen en verde.

## FASE 8: Volante Moza R5
Leer: R4, R9. En dos pasos, con un commit cada uno:
- **8a, entrada:** volante y pedales asignados con el asistente. Si falta tiempo, se puede parar acÃ¡: ya se maneja con volante.
- **8b, force feedback:** `MozaForceFeedback` con el SDK.

**Listo cuando:** Manu dio 3 vueltas con el volante **en el build**, y con el volante desconectado el juego anda igual que antes.

## FASE 9: Extras
De a uno y solo si Manu lo pide: auto fantasma, sonido de motor, grÃ¡ficos de telemetrÃ­a, desnivel, temperatura de neumÃ¡ticos, Laguna Seca.

---

## R1. Datos del auto (`CarSpecs`)

**Del auto real, no se tocan:** masa 955 kg Â· torque mÃ¡x. 135 Nm a 5500 rpm Â· 115 hp a 6500 rpm (â‰ˆ126 Nm) Â· caja 3,136 / 1,888 / 1,330 / 1,000 / 0,814 Â· distancia entre ejes 2,265 m.

**Estimados o calibrables** (punto de partida):

| Dato | Valor | Â¿Calibrable? |
|---|---|---|
| Curva de torque (rpm: Nm) | 1000: 85, 2000: 108, 3000: 120, 4000: 128, 5500: 135, 6500: 126, 7200: 105 | Solo por debajo de 5000 rpm |
| RalentÃ­ / corte | 850 / 7200 rpm | No |
| RelaciÃ³n final | 4,30 | No |
| Eficiencia de transmisiÃ³n | 0,87 | 0,83 a 0,92 |
| CdÂ·A | 0,70 mÂ² | 0,60 a 0,82 |
| Densidad del aire | 1,20 kg/mÂ³ | No |
| Rodadura | 0,013 | 0,010 a 0,016 |
| Tiempo de cambio de marcha | 0,35 s | 0,25 a 0,50 |
| Capacidad del embrague | 220 Nm | No |
| Inercia del motor / de cada rueda | 0,12 / 0,9 kgÂ·mÂ² | No |
| Radio de rueda (185/60 R14) | 0,289 m | No |
| Trocha del. / tras. | 1,41 / 1,43 m | No |
| Altura centro de masa | 0,46 m | No |
| Inercia (cabeceo, guiÃ±ada, rolido) | 1200, 1350, 350 kgÂ·mÂ² | No |
| Resortes del. / tras. | 28 / 22 N/mm | Al manejar |
| RelaciÃ³n de movimiento (rueda/resorte) | 0,72: rigidez en rueda = k Â· 0,72Â² | No |
| AmortiguaciÃ³n en rueda | 1500 / 1300 NÂ·s/m | Al manejar |
| Barras en rueda, del. / tras. | 8000 / 4000 N/m de diferencia entre ruedas | Al manejar |
| Recorrido | Â±0,09 m, con tope progresivo | No |
| Freno total a 100 % | 3200 Nm entre las 4 ruedas | Al manejar |
| Giro mÃ¡ximo de ruedas | 35Â° | No |

## R2. ParÃ¡metros ajustables (`CarSetup`)

| PestaÃ±a | ParÃ¡metro | Rango | FÃ¡brica |
|---|---|---|---|
| Chasis | Masa total (kg) | 800â€“1300 | 955 |
| Chasis | Altura centro de masa (m) | 0,30â€“0,70 | 0,46 |
| Chasis | Peso delantero (%) | 40â€“60 | 50 |
| Chasis | Arrastre CdÂ·A (Ã— base) | 0,5â€“1,5 | 1,0 |
| Motor | Potencia (%) | 50â€“200 | 100 |
| TransmisiÃ³n | RelaciÃ³n final | 3,5â€“5,0 | 4,30 |
| TransmisiÃ³n | Diferencial | abierto / autoblocante, bloqueo 0â€“100 % | abierto |
| SuspensiÃ³n | Resorte del. y tras. (N/mm) | 10â€“80 | 28 / 22 |
| SuspensiÃ³n | AmortiguaciÃ³n del. y tras. (Ã— base) | 0,5â€“2,0 | 1,0 |
| SuspensiÃ³n | Barra del. y tras. (Ã— base) | 0â€“2,0 | 1,0 |
| NeumÃ¡ticos | Agarre pico Î¼ | 0,7â€“1,4 | 1,0 |
| Frenos | Fuerza (%) | 50â€“150 | 100 |
| Frenos | Reparto delantero (%) | 50â€“80 | 65 |
| Frenos | ABS / control de tracciÃ³n | sÃ­ / no | no |
| Pista | CondiciÃ³n | seco / hÃºmedo / tierra | seco |

Cada parÃ¡metro se define una sola vez (id, nombre, unidad, pestaÃ±a, mÃ­nimo, mÃ¡ximo, fÃ¡brica, texto de impacto); el panel, los JSON y el log salen de esa lista. La inercia escala con la masa.

## R3. Modelo fÃ­sico

**Orden en cada FixedUpdate:** raycasts â†’ suspensiÃ³n y barras (Fz) â†’ tren motriz y frenos â†’ neumÃ¡ticos (Fx, Fy) y giro de ruedas â†’ fuerzas al chasis â†’ aire.

**SuspensiÃ³n.** `Fz = precarga + kÂ·x + cÂ·áº‹ Â± barra`, nunca menor que 0. `x` es la compresiÃ³n respecto de la altura estÃ¡tica; la precarga es la carga estÃ¡tica de esa rueda con la masa y el reparto actuales, asÃ­ cambiar el resorte no cambia la altura. Rueda en el aire: Fz = 0.

**NeumÃ¡tico (Pacejka).** `F = DÂ·sin(CÂ·atan(Bx âˆ’ E(Bx âˆ’ atan(Bx))))`
- Inicial: longitudinal B=10, C=1,65, E=0,97. Lateral B=9, C=1,30, E=âˆ’0,5, con x en radianes.
- `D = Î¼ Â· superficie Â· condiciÃ³n Â· Fz Â· (1 âˆ’ 0,08Â·(Fzâˆ’Fz0)/Fz0)`, con Fz0 = carga estÃ¡tica de fÃ¡brica. Limitar el parÃ©ntesis a 0,7â€“1,15.
- Combinado: normalizar cada deslizamiento por el valor donde su curva hace pico (hallarlo numÃ©ricamente), Ï = âˆš(ÎºnÂ² + Î±nÂ²); evaluar cada curva en Ï y repartir con Îºn/Ï y Î±n/Ï. Con Ïâ‰ˆ0 devolver 0.

**Baja velocidad: la parte delicada.** Calcular Îº directo como (Ï‰Râˆ’V)/V con Euler explÃ­cito a 200 Hz **se vuelve inestable por debajo de unos 9 m/s** (la ganancia por paso ronda 18/V, y tiene que ser menor que 2). Por eso:
- RelajaciÃ³n en **todo** el rango de velocidad, no solo debajo de 5 km/h. Estados por rueda Îº y tanÎ±, con longitudes 0,30 m y 0,40 m:
  `dÎº/dt = ((Ï‰R âˆ’ Vx) âˆ’ |Vx|Â·Îº)/Lx` y `d(tanÎ±)/dt = (âˆ’Vy âˆ’ |Vx|Â·tanÎ±)/Ly`
- Integrar el tÃ©rmino |Vx| en forma implÃ­cita: `Îº = (Îº + dtÂ·(Ï‰Râˆ’Vx)/Lx) / (1 + dtÂ·|Vx|/Lx)`; igual para el lateral.
- Con |Vx| < 3 m/s sumar amortiguaciÃ³n sobre la velocidad de deslizamiento, que se desvanece al llegar a 3 m/s, y volver a limitar el total a D.
- 4 subpasos de giro de rueda + relajaciÃ³n por FixedUpdate.
- Limitar Îº a Â±2 y tanÎ± a Â±2. Si la rueda estÃ¡ en el aire, llevar ambos a 0.
- Con |Vx| < 3 m/s el tope baja linealmente hasta la deformaciÃ³n elÃ¡stica 1/(BÂ·C) a 0 m/s (la goma no guarda mÃ¡s que eso; sin este tope el auto retrocede ~30 cm despuÃ©s de frenar hasta parar).

**Giro de rueda.** `IÂ·dÏ‰/dt = Tmotor âˆ’ RÂ·Fx âˆ’ Tfreno âˆ’ Trodadura`. Freno y rodadura son fricciÃ³n seca: frenan hasta Ï‰=0 y nunca lo invierten.

**Tren motriz.** Motor con su propia Ï‰; embrague como fricciÃ³n limitada por capacidad (acoplado suave, sin sobrepasar la igualdad de Ï‰ en un paso); caja; diferencial. Abierto: 50/50. Autoblocante: torque que tiende a igualar Ï‰, proporcional al bloqueo y limitado para no invertir la diferencia en un paso. Embrague automÃ¡tico al arrancar y al cambiar. Freno motor al soltar (â‰ˆ 20 Nm + 0,004Â·rpm). Corte a 7200. Marcha atrÃ¡s 3,758.

**ABS:** reduce el freno de una rueda si Îº < âˆ’0,15. **TC:** reduce acelerador si Îº trasero > 0,15.

**Aire.** `F = Â½Â·ÏÂ·CdAÂ·vÂ²`, opuesta a la velocidad, en el centro de masa.

**Rigidbody.** `automaticCenterOfMass` y `automaticInertiaTensor` en false, damping en 0, interpolaciÃ³n activada, sin sleep. CarrocerÃ­a con collider sin fricciÃ³n, en una capa que los raycasts ignoran.

**Superficies:** asfalto 1,0 Â· piano 0,95 Â· tierra 0,65 Â· pasto 0,55. **CondiciÃ³n** (multiplica): seco 1,0 Â· hÃºmedo 0,7 Â· tierra 0,6.

## R4. Controles y cÃ¡maras

| AcciÃ³n | Teclado | Joystick |
|---|---|---|
| Acelerar / frenar | W / S | RT / LT |
| Doblar | A / D | stick izquierdo |
| Subir / bajar marcha | E / Q | B / X |
| Freno de mano | Espacio | A |
| Caja automÃ¡tica sÃ­/no | T | â€” |
| CÃ¡mara | C | Y |
| Panel de setup | Tab | Start |
| Volver a la pista (invalida la vuelta) | R | Select |

- Arranca con caja automÃ¡tica. La marcha atrÃ¡s entra con S estando detenido, soltÃ¡ndola y volviÃ©ndola a pisar (mantener S al frenar no la mete).
- Teclado: suavizar direcciÃ³n y pedales, y reducir el giro mÃ¡ximo con la velocidad. Joystick y volante: directo.
- Volante: ver R9.
- CÃ¡maras: cockpit, capÃ³ y exterior suave.

## R5. Circuito
- Plano, cerrado, ~2 km (Â±10 %), 10 m de ancho, sentido horario. Spline con puntos en cÃ³digo: recta principal ~500 m â†’ horquilla (radio ~15 m) â†’ enlazada â†’ chicana â†’ curva rÃ¡pida (radio ~120 m) â†’ recta. Sin cruces ni autointersecciones; comprobarlo por cÃ³digo.
- Malla de asfalto, pianos en las curvas, pasto alrededor, trampas de tierra en horquilla y chicana, barreras exteriores. Superficie por componente `Surface` en el collider.
- Meta + 2 intermedios. La vuelta cuenta solo pasando los tres en orden y sentido correctos. Interpolar el instante exacto del cruce para tener milÃ©simas.
- LÃ­mites: si las 4 ruedas estÃ¡n fuera de asfalto o piano, vuelta invÃ¡lida con aviso.
- Delta en vivo: tiempo por distancia sobre el spline contra la mejor vuelta vÃ¡lida.
- La primera pasada por meta inicia el crono; la vuelta de salida no cuenta.

## R6. Panel y HUD (UI Toolkit)
- **Panel:** lateral, no pausa. PestaÃ±as Chasis, Motor, TransmisiÃ³n, SuspensiÃ³n, NeumÃ¡ticos, Frenos, Pista. Slider + valor + unidad + lÃ­nea de impacto; toggles y desplegables donde corresponde. Presets FÃ¡brica, Pista (rÃ­gido, autoblocante 40 %) y Libre. Guardar, Cargar, Reset.
- **HUD:** velocidad, rpm con aviso de corte, marcha, G lateral y longitudinal, carga y deslizamiento por rueda (verde â†’ rojo segÃºn Ï, rojo con Ï â‰¥ 1), vuelta actual, mejor, sectores, delta, aviso de vuelta invÃ¡lida.
- Legible en proyector: contraste alto, texto grande.

## R7. Registro
En `Application.persistentDataPath/sesion_AAAA-MM-DD_HH-mm-ss/`:

| Archivo | Columnas o contenido | CuÃ¡ndo |
|---|---|---|
| `cambios.csv` | hora,vuelta,parametro,valor_anterior,valor_nuevo | Al soltar un slider o cambiar una opciÃ³n |
| `vueltas.csv` | vuelta,tiempo,s1,s2,s3,vel_max_kmh,valida,setup_id | Al cruzar meta |
| `setups/<id>.json` | todos los parÃ¡metros | Primera vez que se usa en una vuelta |
| `telemetria_vuelta_N.csv` | tiempo,distancia,vel_kmh,rpm,marcha,acelerador,freno,volante,g_lat,g_long | 20 Hz, en memoria; se escribe al terminar la vuelta |

Ejemplo: `3,01:24.512,00:28.104,00:31.870,00:24.538,162.4,si,fabrica`

- `setup_id`: el vigente al cruzar meta. Valores iguales = mismo id. De fÃ¡brica: `fabrica`; los demÃ¡s: `setup_02`, `setup_03`â€¦
- Un preset o Reset registra una lÃ­nea por parÃ¡metro que cambiÃ³.
- **Resultados:** al terminar la vuelta, panel lateral que no pausa, se cierra con Enter o a los 8 s y se reabre con F1. Muestra tabla de vueltas, cambios desde la anterior y diferencia total y por sector.
- **Comparar:** desde F1 se eligen dos vueltas y se ve la diferencia de tiempo acumulada cada 100 m.

## R8. Modelo 3D

**Elegido:** "1990 Mazda Miata NA", de Ricy, CC BY 4.0. Interior detallado, ~115.000 triÃ¡ngulos, 87 materiales. Lo descarga Manu (pide cuenta):
https://sketchfab.com/3d-models/1990-mazda-miata-na-7acee5044310499f85df631b203227b5

**Plan B:** "low poly mazda mx-5 miata na (UPDATE)", de SPDWKS, CC BY 4.0, ~4.800 triÃ¡ngulos:
https://sketchfab.com/3d-models/low-poly-mazda-mx-5-miata-na-update-819982eac6944241be32c62343c4d530

**CrÃ©dito obligatorio en el README:** `"1990 Mazda Miata NA" (link) by Ricy (https://sketchfab.com/ngon_3d) is licensed under CC BY 4.0 (http://creativecommons.org/licenses/by/4.0/). Modificado.`

**PreparaciÃ³n en 3ds Max:**
1. Importar (formato original si Max lo abre; si no, USDZ, o pasar el GLB a FBX con Blender). Guardar el `.max` fuera de `Assets`.
2. Borrar lo que no se ve: motor, interior del baÃºl, animaciÃ³n. Juntar los 87 materiales en 12 o menos (pintura, vidrio, goma, llanta, plÃ¡stico, interior, lucesâ€¦).
3. Separar y nombrar: `Body`, `SteeringWheel`, `Wheel_FL`, `Wheel_FR`, `Wheel_RL`, `Wheel_RR` (izquierda y derecha, vistas por el piloto). Los calipers quedan en `Body`.
4. Escala: distancia entre ejes 2,265 m exactos. Si despuÃ©s el radio de rueda no da 0,289 m Â±3 %, escalar solo las ruedas. No cambiar los datos de la fÃ­sica para que coincidan con el modelo.
5. Pivotes: cada rueda en su centro; el volante en el centro, con un eje alineado a la columna; `Body` en el piso, en el punto medio entre ejes. Reset XForm.
6. Exportar FBX en metros, Y arriba, con triangulaciÃ³n. En Unity: escala 1, frente en +Z.

Meta: menos de 100.000 triÃ¡ngulos. No decimar la carrocerÃ­a si ya estÃ¡ por debajo.

## R9. Volante Moza R5

### R9.1 Base (Fase 2)
- `CarInput` entrega siempre lo mismo sin importar el dispositivo: direcciÃ³n âˆ’1..1, acelerador, freno y embrague 0..1, subir/bajar marcha. `CarController` nunca sabe quÃ© dispositivo es.
- Suavizado y lÃ­mite de giro por velocidad **solo con teclado**.
- `IForceFeedback`: `bool Connect()`, `void SetTorque(float normalized)` (âˆ’1..1), `void Stop()`. Si no hay volante se usa `NullForceFeedback`; el juego nunca falla por eso.
- `WheelSettings` (JSON): ejes asignados, invertidos, mÃ­nimo y mÃ¡ximo, zona muerta, grados totales (540), fuerza (30 %), invertir fuerza.

### R9.2 QuÃ© siente el volante (`SteeringFeel`, Fase 1)
Sale de los neumÃ¡ticos delanteros, no de un resorte falso:
`Mz = âˆ’Fy Â· (avance mecÃ¡nico + avance neumÃ¡tico Â· max(0, 1 âˆ’ Î±n))`, sumado en las dos delanteras.
- Avance mecÃ¡nico 0,015 m; neumÃ¡tico 0,030 m. Î±n = |deriva| / deriva del pico (ver R3).
- `Tvolante = Î£Mz / relaciÃ³n`, con relaciÃ³n = (grados totales / 2) / 35. DespuÃ©s se multiplica por la ganancia.
- Normalizar dividiendo por 5,5 Nm (torque mÃ¡ximo del R5), limitar a Â±1 y suavizar con un filtro de ~10 ms.
- Debajo de 5 km/h bajar la fuerza hasta 0 y sumar amortiguaciÃ³n para que no oscile quieto.

Efecto a mostrar en la mesa: **cuando las delanteras pierden agarre, el volante se afloja.** Es el avance neumÃ¡tico yÃ©ndose a 0.

### R9.3 Entrada (Fase 8a)
- Pit House abierto y volante en modo PC. Probar primero si el Input System lo ve (Input Debugger).
- Asistente (F2): "girÃ¡ a la izquierda", "pisÃ¡ el acelerador"â€¦ detecta el eje, el sentido y el rango. No fijar nÃºmeros de eje en el cÃ³digo.
- Detectar conexiÃ³n y desconexiÃ³n en caliente; al desconectar, volver al teclado.

### R9.4 Force feedback (Fase 8b)
- **SDK oficial:** https://mozaracing.com/pages/sdk (tiene versiÃ³n C# y soporta el R5). Lo descarga Manu. Leer su documentaciÃ³n y ejemplos antes de escribir; no inventar nombres de funciones.
- Usar el efecto **Constant Force**, actualizado con cada cÃ¡lculo de fÃ­sica. Los parÃ¡metros de resorte y amortiguaciÃ³n del motor no sirven: no salen de la fÃ­sica del auto.
- **Probar siempre en el build:** hay reportes de que el force feedback no funciona dentro del editor de Unity. No gastar intentos ahÃ­.
- Si el C# del SDK no carga en Unity: wrapper en C++. Plan B: https://github.com/MrTimcakes/Unity-DirectInput (DirectInput, LGPL; no figura probado con Moza ni con Unity 6).
- **Seguridad:** arrancar al 15 %, probar el signo con las manos afuera del aro (si gira hacia el lado contrario al centro, invertir), limitar cuÃ¡nto puede cambiar la fuerza por segundo, y mandar 0 al pausar, perder foco, reaparecer, chocar fuerte, cerrar o si la fÃ­sica da NaN.
