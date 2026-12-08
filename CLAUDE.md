# Hot Laps MX-5: Proyecto Final de Simuladores (UAI)

Simulador de un Mazda MX-5 NA 1.6 en un circuito propio, contra el reloj. Unity 6.3 LTS, URP, C#, Input System, UI Toolkit, PC Windows. Se defiende en mesa de examen: Manu tiene que poder explicar cada fórmula.

La especificación y las fases están en `PLAN.md`. **Leé solo la sección COMÚN, la fase que se pide y las secciones de referencia que esa fase nombra.**

## Reglas de trabajo
- Una fase por sesión. Al terminarla: verificar, marcarla en `PLAN.md` (Estado), un commit y parar. No empieces la siguiente.
- Sin subagentes, brainstorming ni documentos extra: el diseño ya está aprobado.
- Respuestas cortas. No pegues código en el chat. No releas archivos que acabás de escribir.
- No agregues nada que no esté en `PLAN.md`. Si algo del plan está mal, decilo en dos líneas y proponé el cambio antes de hacerlo.
- Si un mismo error persiste tras 3 intentos, pará y explicá qué probaste.
- Nunca digas que algo funciona sin haberlo compilado y probado. Lo que no pudiste probar (por ejemplo, la sensación de manejo), listalo para que lo pruebe Manu.
- Nunca ajustes un test ni su tolerancia para que pase.
- Nunca abras PLAN.md entero: corré grep -n "^## " PLAN.md y leé solo las secciones necesarias con Read, usando offset y limit.
- No uses skills de Superpowers (brainstorming, planes, TDD, revisiones): el diseño y el plan ya están aprobados.
- Salidas largas (logs, tests, consola): filtrá y leé solo los errores. Capturas de pantalla solo si Manu las pide.

## Código
- C# limpio, nombres en inglés, comentarios en español solo para explicar fórmulas (con unidades).
- Unidades SI adentro (m, kg, s, N, rad). Se convierte a km/h, N/mm o rpm solo al mostrar o guardar.
- **Prohibido WheelCollider.**
- Física en clases C# sin MonoBehaviour en `Assets/Scripts/Physics`; los MonoBehaviour solo conectan.
- Los scripts leen `CarSetup` en cada FixedUpdate; no cachean parámetros.
- CSV: siempre `CultureInfo.InvariantCulture` (Windows en español usa coma decimal y rompe las columnas).
- Unity 6: `rb.linearVelocity`, `rb.linearDamping`, `rb.angularDamping`.

## Unity
Usá la CLI oficial con el editor abierto (paquete Pipeline):
```
unity status --until-ready
unity command editor set_auto_tick --enabled true
unity command script recompile
unity command script recompile_status
unity command test run --mode editor --filter <Test>
unity command console status
```
- `unity command --query <palabra>` para encontrar otros comandos. Si está instalado el plugin de Unity, consultá su skill antes de adivinar.
- Las escenas se generan por código con un menú `HotLaps/...` que se pueda correr varias veces sin duplicar objetos. No edites `.unity` ni `.prefab` como texto.
- No instales programas sin preguntar.

## 3ds Max y volante
- El modelo del auto se prepara en 3ds Max por MCP, en una sesión aparte (Fase 7a). La física manda: el modelo se adapta a ella.
- El volante Moza R5 es opcional: el juego tiene que andar completo sin él y sin su SDK. No instales el SDK antes de la Fase 8.
