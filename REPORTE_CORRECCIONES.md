# Correcciones y piloto (12/12)

## A. Herramientas
- `HotLapsMX5.exe -smoketest` recorre los 2 autos × 2 circuitos sin tocar datos guardados; demos de audio en `Tools/audio/demos/`; tests aislados (109/109 y 28/28); rama local `main`.
- Primera corrida: las 4 vueltas válidas, pero 4 excepciones solo en el build (shader de huellas ausente; se corrige en C9). Menú → pista 0,6-2,6 s, peor cuadro 1,9 s.

## B. Audio
- Derrape rehecho como ruido de goma (antes del bloque F no había ningún derrape en git; el que sonaba a chiflido era un tono de ~900 Hz). Motor MX-5: demos `motor_mx5_a/b/c`, quedó "grabado" = c (Escort 1.6, CC0); opción Grabado/Sintetizado. **Elegís vos escuchando.** Ideal a grabar: MX-5 NA a fondo en 4ª, 1500-7000 rpm, y soltando.
- Salir al menú: cuadro más largo 0,02 s (carga 0,35 s con el fundido); entrar a pista 0,7-1,1 s con peor cuadro 0,5 s (antes 1,9 s). No escuché nada: eso lo pruebas vos.

## Bloque C

Piso de Laguna rehecho como malla continua (sin voladas, 0,00 s en el aire), huellas y lluvia arregladas en el build y en el modo foto, Validación usa el auto elegido; smoketest 4/4 vueltas sin excepciones; EditMode 112/112, PlayMode 37/42.
**Falta:** 5 paralelas del Corkscrew superan 3× la carga estática (−15: 3,5×, −8: 4,2×, +4: 6,2×, +8: 7,0×, +15: 5,1×); probé suavizar el peralte, subdividir el asfalto, alisar el piso y cambiar el peso de la mezcla. La prueba frena antes de las curvas (no siempre va a 60 km/h).

## Bloque D

Navegación única (mouse y mando) en menú, setup, pausa, resultados, validación y modo foto; capturas a 1366×768 en Capturas/menu; EditMode 112/112, PlayMode 39/44 (las 5 del bloque C), smoketest 4/4.
**Para probar con un mando real:** repetición y aceleración al mantener, sonidos, íconos de PlayStation y que Start pause desde boxes (no tengo mando conectado).

## Bloque E
- E30: la cabina se ve (interior más claro, luz y sonda de reflexión en el auto, más exposición adentro, menos SSAO) y el tablero tiene agujas que se mueven y se ilumina con los faros.
- Mazda: pintura con barniz, cromados, gomas y vidrios que reflejan, juntas sombreadas, llantas con fondo oscuro y tuercas; antes y después en `Capturas/autos/`. Smoketest 4/4, 195/136/167/134 fps (antes 200/138/195/135).

La sonda se captura una sola vez al cargar (actualizarla en carrera bajaba el 1 % peor de 178 a 26 fps): los reflejos muestran el entorno de la largada.

## Bloque F
- Piloto 3D (hombre o mujer, 5 cascos, colores) sentado en los dos autos con IK; pantalla "Piloto" en el menú (debajo de Opciones) y créditos en el README; capturas en `Capturas/piloto/`.
- EditMode 112/112, PlayMode 39/44 (las 5 de Laguna de antes), smoketest 4/4; Laguna en Alta: MX-5 136→134 fps (1 % peor 122→108), E30 134→133 (119→109).

## Bloque G
- Build final: Alta 133–193 fps (1 % peor 108–160), Baja 273–347 fps (1 % peor 187–245), 1920×1080, RX 5500 XT; 4/4 vueltas y 0 excepciones en las dos.
- README y DEFENSA actualizados (piloto, motor del MX-5, créditos).

## Para mejorar (no hecho), por importancia
1. Laguna, Corkscrew fuera de pista: picos de carga de 3,5–7× (las 5 pruebas PlayMode en rojo); probablemente haya que mirar la suspensión en cambios bruscos de pendiente, no solo la malla.
2. Probar con un mando real (repetición, sonidos, íconos de PlayStation, Start en boxes).
3. Motor del MX-5: grabar un MX-5 NA real a fondo en 4ª (1500–7000 rpm) y soltando.
4. Tirones en Laguna: el peor cuadro suelto cae a 31–70 fps en Alta y cargar el circuito tiene un cuadro de 0,5 s.
5. El menú se llama "HOT LAPS MX-5" y dice "Mazda MX-5 NA 1.6" aunque también está el M3.
6. Reflejos del auto: la sonda es fija (entorno de la largada); actualizarla por caras y de a poco evitaría los tirones.
7. Piloto mujer: el modelo trae los brazos desnudos; las mangas son de un color liso, sin las franjas del buzo.
8. Piloto parado en la vista previa con los brazos en A: una pose de reposo quedaría más natural.
9. Cabina del E30: la zona de las piernas sigue muy oscura.
10. `Capturas/` pesa unos 50 MB en PNG; en JPG el repo sería mucho más liviano.
