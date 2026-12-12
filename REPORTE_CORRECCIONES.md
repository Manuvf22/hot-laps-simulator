# Correcciones y piloto (12/12)

## A. Herramientas
- `HotLapsMX5.exe -smoketest` recorre los 2 autos × 2 circuitos sin tocar datos guardados; demos de audio en `Tools/audio/demos/`; tests aislados (109/109 y 28/28); rama local `main`.
- Primera corrida: las 4 vueltas válidas, pero 4 excepciones solo en el build (shader de huellas ausente; se corrige en C9). Menú → pista 0,6-2,6 s, peor cuadro 1,9 s.

## B. Audio
- Derrape rehecho como ruido de goma (antes del bloque F no había ningún derrape en git; el que sonaba a chiflido era un tono de ~900 Hz). Motor MX-5: demos `motor_mx5_a/b/c`, quedó "grabado" = c (Escort 1.6, CC0); opción Grabado/Sintetizado. **Elegís vos escuchando.** Ideal a grabar: MX-5 NA a fondo en 4ª, 1500-7000 rpm, y soltando.
- Salir al menú: cuadro más largo 0,02 s (carga 0,35 s con el fundido); entrar a pista 0,7-1,1 s con peor cuadro 0,5 s (antes 1,9 s). No escuché nada: eso lo pruebas vos.
