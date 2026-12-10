using HotLaps.Physics;
using HotLaps.Track;
using HotLaps.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HotLaps.UI
{
    /// <summary>
    /// HUD de R6 con UI Toolkit. Los tiempos de vuelta aparecen solo si hay un TrackSession (circuito).
    /// Solo lee la física; nunca escribe en el auto. H lo muestra u oculta; en boxes no se ve.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CarHud : MonoBehaviour
    {
        public CarController Car;
        /// <summary>Filtro de la aceleración para el medidor de G (s).</summary>
        public float GFilterTime = 0.12f;
        /// <summary>Escala del medidor de G: el borde del círculo es este valor.</summary>
        public float GMeterRange = 1.2f;
        /// <summary>Desde acá la barra de rpm se pone amarilla; en el corte, roja y titila.</summary>
        public float ShiftLightRpm = 6500f;

        private static readonly Color Text = HudStyle.Text;
        private static readonly Color Dim = HudStyle.Dim;
        private static readonly Color Green = HudStyle.Green;
        private static readonly Color Yellow = HudStyle.Yellow;
        private static readonly Color Red = HudStyle.Red;
        private static readonly Color LedOff = new Color(1f, 1f, 1f, 0.08f);
        private static readonly string[] WheelTitles = { "DI", "DD", "TI", "TD" };
        private const int LedCount = 15;
        private const float LedSpanRpm = 2500f;   // las luces se encienden en los 2500 rpm antes del cambio
        private const int TrailLength = 24;

        private VisualElement root;
        private Label speedLabel, gearLabel, modeLabel, rpmLabel, limiterLabel, balanceLabel, gLatLabel, gLongLabel;
        private VisualElement rpmFill, throttleFill, brakeFill, steerFill, gDot, gCircle;
        private readonly VisualElement[] leds = new VisualElement[LedCount];
        private readonly VisualElement[] trail = new VisualElement[TrailLength];
        private readonly Vector2[] trailPoints = new Vector2[TrailLength];
        private int trailHead;
        private float nextTrailTime;
        private readonly VisualElement[] wheelBoxes = new VisualElement[4];
        private readonly Label[] wheelLoad = new Label[4];
        private readonly Label[] wheelSlip = new Label[4];
        private readonly Label[] wheelTag = new Label[4];
        private readonly Label[] wheelTemp = new Label[4];

        // Vuelta (solo si hay un TrackSession en la escena)
        private TrackSession session;
        private Pits pits;
        private VisualElement lapPanel, deltaBox;
        private Label lapNumberLabel, lapTimeLabel, deltaLabel, bestLabel, lastLabel, invalidLabel;
        private readonly Label[] sectorLabels = new Label[3];
        private readonly VisualElement[] sectorBars = new VisualElement[3];
        private TrackMap trackMap;
        private Label speedUnit;
        private bool mapReady;   // el trazado se carga recién cuando TrackSession ya corrió su Awake

        // Cartel arriba al centro al cerrar o invalidar una vuelta
        public float BannerSeconds = 3f;
        private VisualElement banner, bannerMark;
        private Label bannerTitle, bannerDetail;
        private float bannerUntil = float.NegativeInfinity;
        private int lastBannerLap;
        private bool wasInvalid;

        private readonly BalanceDetector balance = new BalanceDetector();
        private Vector3 lastVelocity;
        private bool hasLastVelocity;
        private const float RightClusterWidth = 200 + 10 + 270;   // G + separación + cubiertas
        private float gLateral, gLongitudinal;   // en g, filtrados
        // Valores mostrados, suavizados para que las barras se muevan sin saltos.
        private float shownRpm, shownThrottle, shownBrake, shownSteer, shownGx, shownGy;
        private const float BarTau = 0.05f;      // s
        private const float DotTau = 0.08f;      // s
        private bool visible = true;

        private void OnEnable()
        {
            if (Car == null) Car = FindFirstObjectByType<CarController>();
            session = FindFirstObjectByType<TrackSession>();
            pits = FindFirstObjectByType<Pits>();
            root = GetComponent<UIDocument>().rootVisualElement;
            HudStyle.ApplyFont(root);
            Build(root);
        }

        // ---------- Datos: solo lectura de la física ----------

        private void FixedUpdate()
        {
            if (Car == null || Car.Body == null) return;
            float dt = Time.fixedDeltaTime;
            Vector3 v = Car.Body.linearVelocity;
            if (hasLastVelocity)
            {
                // a = Δv/Δt en el marco del auto, en g; filtro de primer orden con constante GFilterTime
                Vector3 a = (v - lastVelocity) / dt;
                float lat = Vector3.Dot(a, Car.transform.right) / CarSpecs.Gravity;
                float lon = Vector3.Dot(a, Car.transform.forward) / CarSpecs.Gravity;
                float k = dt / (GFilterTime + dt);
                gLateral += (lat - gLateral) * k;
                gLongitudinal += (lon - gLongitudinal) * k;
            }
            lastVelocity = v;
            hasLastVelocity = true;

            WheelData[] w = Car.Wheels;
            if (w[0] == null) return;
            float front = 0.5f * (SlipDegrees(w[0]) + SlipDegrees(w[1]));
            float rear = 0.5f * (SlipDegrees(w[2]) + SlipDegrees(w[3]));
            balance.Update(front, rear, Car.Speed, dt);
        }

        private static float SlipDegrees(WheelData w) => Mathf.Atan(w.Tire.TanSlipAngle) * Mathf.Rad2Deg;

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) visible = !visible;
            bool show = visible && !(pits != null && pits.InPits) && !LapReplay.Active;
            root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show || Car == null || Car.Wheels[0] == null) return;

            // Velocidad, marcha, caja y rpm
            speedLabel.text = Mathf.RoundToInt(GameSettings.DisplaySpeed(Car.Speed)).ToString();
            speedUnit.text = GameSettings.SpeedUnit.ToUpperInvariant();
            int gear = Car.Powertrain.Gear;
            gearLabel.text = gear == -1 ? "R" : gear == 0 ? "N" : gear.ToString();
            modeLabel.text = Car.Powertrain.Automatic ? "AUTO" : "MANUAL";
            float rpm = Car.Powertrain.EngineRpm;
            rpmLabel.text = (Mathf.RoundToInt(rpm / 10f) * 10).ToString();
            float dt = Time.unscaledDeltaTime;
            shownRpm = HudStyle.Smooth(shownRpm, rpm, BarTau, dt);
            float rpmFraction = Mathf.Clamp01(shownRpm / CarSpecs.RedlineRpm);
            rpmFill.style.width = Length.Percent(rpmFraction * 100f);
            bool atLimiter = rpm >= CarSpecs.RedlineRpm - 50f;
            bool blink = Mathf.Repeat(Time.unscaledTime, 0.2f) < 0.1f;
            rpmFill.style.backgroundColor = atLimiter ? Red : rpm >= ShiftLightRpm ? Yellow : Text;
            limiterLabel.style.visibility = atLimiter ? Visibility.Visible : Visibility.Hidden;

            // Luces de cambio: la luz i se prende en ShiftLightRpm − LedSpanRpm + i·LedSpanRpm/(LedCount − 1);
            // en el corte titilan todas en azul.
            for (int i = 0; i < LedCount; i++)
            {
                float on = ShiftLightRpm - LedSpanRpm + i * LedSpanRpm / (LedCount - 1);
                Color lit = atLimiter ? HudStyle.Blue : LedColor(i);
                leds[i].style.backgroundColor = atLimiter ? (blink ? lit : LedOff) : rpm >= on ? lit : LedOff;
            }

            // Pedales y dirección que recibe el auto
            CarControls c = Car.LastControls;
            shownThrottle = HudStyle.Smooth(shownThrottle, Mathf.Clamp01(c.Throttle), BarTau, dt);
            shownBrake = HudStyle.Smooth(shownBrake, Mathf.Clamp01(c.Brake), BarTau, dt);
            shownSteer = HudStyle.Smooth(shownSteer, Mathf.Clamp(c.Steer, -1f, 1f), BarTau, dt);
            throttleFill.style.height = Length.Percent(shownThrottle * 100f);
            brakeFill.style.height = Length.Percent(shownBrake * 100f);
            float steer = shownSteer;
            steerFill.style.left = Length.Percent(50f + Mathf.Min(0f, steer) * 50f);
            steerFill.style.width = Length.Percent(Mathf.Abs(steer) * 50f);

            // Medidor de G: punto dentro del círculo (derecha = G lateral positiva, arriba = aceleración),
            // con un rastro de los últimos 1,2 s (una marca cada 50 ms).
            float gx = Mathf.Clamp(gLateral / GMeterRange, -1f, 1f);
            float gy = Mathf.Clamp(gLongitudinal / GMeterRange, -1f, 1f);
            shownGx = HudStyle.Smooth(shownGx, gx, DotTau, dt);
            shownGy = HudStyle.Smooth(shownGy, gy, DotTau, dt);
            gDot.style.left = Length.Percent(50f + shownGx * 50f);
            gDot.style.top = Length.Percent(50f - shownGy * 50f);
            if (Time.unscaledTime >= nextTrailTime)
            {
                nextTrailTime = Time.unscaledTime + 0.05f;
                trailHead = (trailHead + 1) % TrailLength;
                trailPoints[trailHead] = new Vector2(gx, gy);
                for (int i = 0; i < TrailLength; i++)
                {
                    Vector2 p = trailPoints[(trailHead - i + TrailLength) % TrailLength];
                    trail[i].style.left = Length.Percent(50f + p.x * 50f);
                    trail[i].style.top = Length.Percent(50f - p.y * 50f);
                    trail[i].style.opacity = 0.55f * (1f - (float)i / TrailLength);
                }
            }
            gLatLabel.text = Mathf.Abs(gLateral).ToString("0.00", Inv);
            gLongLabel.text = gLongitudinal.ToString("+0.00;-0.00", Inv);

            // Cubiertas
            TireModel tire = TireModel.Default;
            for (int i = 0; i < 4; i++)
            {
                WheelData w = Car.Wheels[i];
                float rho = tire.CombinedSlip(w.Tire.SlipRatio, w.Tire.TanSlipAngle);
                wheelBoxes[i].style.backgroundColor = w.Grounded ? SlipColor(rho) : new Color(0.3f, 0.3f, 0.3f);
                wheelLoad[i].text = $"{Mathf.RoundToInt(w.Fz)} N";
                wheelSlip[i].text = $"ρ {rho * 100f:0}%";
                WheelCondition condition = DrivingIndicators.Classify(w.Grounded, w.Tire.AngularVelocity, w.Vx,
                    w.Tire.SlipRatio, tire.PeakSlipRatio);
                wheelTag[i].text = !w.Grounded ? "AIRE" : condition == WheelCondition.Locked ? "BLOQ"
                    : condition == WheelCondition.Spinning ? "PATINA" : "";
                wheelTag[i].style.display = wheelTag[i].text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                // Temperatura de la banda (Fase 9e): azul fría, verde en su punto, roja pasada.
                bool hasTemp = !float.IsNaN(w.Temperature);
                wheelTemp[i].style.display = hasTemp ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasTemp)
                {
                    wheelTemp[i].text = $"{Mathf.RoundToInt(w.Temperature)}°";
                    wheelTemp[i].style.backgroundColor = w.Temperature < 50f ? new Color(0.2f, 0.45f, 0.95f)
                        : w.Temperature <= 90f ? new Color(0.1f, 0.6f, 0.25f) : Red;
                }
            }

            UpdateLap();

            balanceLabel.text = balance.Current == Balance.Understeer ? "SUBVIRAJE"
                : balance.Current == Balance.Oversteer ? "SOBREVIRAJE" : "";
            balanceLabel.style.visibility = balance.Current == Balance.Neutral ? Visibility.Hidden : Visibility.Visible;
            balanceLabel.style.backgroundColor = balance.Current == Balance.Oversteer ? Red : Yellow;
            balanceLabel.style.color = balance.Current == Balance.Oversteer ? Color.white : Color.black;
        }

        private void UpdateLap()
        {
            if (session == null || session.Timer == null)
            {
                lapPanel.style.display = DisplayStyle.None;
                return;
            }
            lapPanel.style.display = DisplayStyle.Flex;
            LapTimer timer = session.Timer;
            float now = session.Time;
            if (!mapReady && session.Path != null) { trackMap.SetPath(session.Path, session.Definition.FinishDistance); mapReady = true; }
            trackMap.SetCar(Car.transform.position);
            UpdateBanner(timer);

            if (!timer.Running)
            {
                lapNumberLabel.text = "VUELTA DE SALIDA";
                lapTimeLabel.text = "--:--.---";
            }
            else
            {
                lapNumberLabel.text = $"VUELTA {timer.LapNumber}";
                lapTimeLabel.text = FormatTime(timer.CurrentLapTime(now));
            }

            float delta = timer.Delta(now);
            // Delta contra la mejor vuelta: caja verde si se va ganando, roja si se pierde.
            deltaLabel.text = float.IsNaN(delta) ? "--.---" : delta.ToString("+0.000;-0.000", Inv);
            deltaBox.style.backgroundColor = float.IsNaN(delta) ? HudStyle.Strip : delta <= 0f ? Green : Red;
            deltaLabel.style.color = float.IsNaN(delta) ? Dim : delta <= 0f ? Color.black : Color.white;

            bestLabel.text = timer.BestLap.HasValue ? FormatTime(timer.BestLap.Value.Time) : "--:--.---";
            if (timer.LastLap.HasValue)
            {
                LapResult last = timer.LastLap.Value;
                lastLabel.text = FormatTime(last.Time) + (last.Valid ? "" : " ✕");
            }
            else lastLabel.text = "--:--.---";

            for (int i = 0; i < 3; i++)
            {
                float current = timer.CurrentSectors[i];
                // Sector en curso vacío: se muestra el de la última vuelta en gris.
                bool fromLast = float.IsNaN(current) && timer.LastLap.HasValue;
                float value = fromLast ? timer.LastLap.Value.Sectors[i] : current;
                float best = timer.BestSectors[i];
                sectorLabels[i].text = float.IsNaN(value) ? "--.---" : value.ToString("0.000", Inv);
                // Colores de transmisión: violeta = mejor de la sesión, verde = mejor que la vuelta anterior,
                // amarillo = más lento. Gris si es el de la vuelta anterior o todavía no se cerró.
                Color color = HudStyle.Strip;
                if (!fromLast && !float.IsNaN(value))
                {
                    float previous = timer.LastLap.HasValue ? timer.LastLap.Value.Sectors[i] : float.NaN;
                    color = float.IsNaN(best) || value <= best ? HudStyle.Purple
                        : !float.IsNaN(previous) && value < previous ? Green : Yellow;
                }
                sectorBars[i].style.backgroundColor = color;
                sectorLabels[i].style.color = fromLast || float.IsNaN(value) ? Dim : Text;
            }

            bool invalid = timer.Running && timer.CurrentInvalid;
            invalidLabel.style.display = invalid || session.OffTrack ? DisplayStyle.Flex : DisplayStyle.None;
            invalidLabel.text = invalid ? $"VUELTA INVÁLIDA: {timer.InvalidReason}" : "FUERA DE PISTA";
        }

        /// <summary>
        /// Cartel de transmisión: violeta con la nueva mejor vuelta, gris con una vuelta normal (y su diferencia con
        /// la mejor), rojo al invalidar la vuelta en curso. Se mira la última vuelta del cronómetro en cada cuadro.
        /// </summary>
        private void UpdateBanner(LapTimer timer)
        {
            if (timer.LastLap.HasValue && timer.LastLap.Value.Number != lastBannerLap)
            {
                LapResult lap = timer.LastLap.Value;
                lastBannerLap = lap.Number;
                bool best = lap.Valid && timer.BestLap.HasValue && timer.BestLap.Value.Number == lap.Number;
                if (!lap.Valid) ShowBanner(HudStyle.Red, $"VUELTA {lap.Number} INVÁLIDA", FormatTime(lap.Time));
                else if (best) ShowBanner(HudStyle.Purple, "NUEVA MEJOR VUELTA", $"Vuelta {lap.Number}   {FormatTime(lap.Time)}");
                else
                {
                    float gap = timer.BestLap.HasValue ? lap.Time - timer.BestLap.Value.Time : float.NaN;
                    ShowBanner(HudStyle.Strip, $"VUELTA {lap.Number}   {FormatTime(lap.Time)}",
                        float.IsNaN(gap) ? "" : "vs mejor " + gap.ToString("+0.000;-0.000", Inv));
                }
            }
            bool invalid = timer.Running && timer.CurrentInvalid;
            if (invalid && !wasInvalid) ShowBanner(HudStyle.Red, "VUELTA INVÁLIDA", timer.InvalidReason);
            wasInvalid = invalid;

            // Visible BannerSeconds y se desvanece en 0,3 s
            float left = bannerUntil - Time.unscaledTime;
            float shown = BannerSeconds - left;   // s desde que apareció
            float slideIn = 1f - Mathf.Clamp01(shown / 0.25f);
            slideIn *= slideIn;                   // entra rápido y frena al llegar (curva cuadrática)
            banner.style.opacity = Mathf.Clamp01(left / 0.3f) * (1f - slideIn);
            banner.style.translate = new Translate(Length.Percent(-50), -24f * slideIn);
            banner.style.display = left > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ShowBanner(Color color, string title, string detail)
        {
            bannerMark.style.backgroundColor = color == HudStyle.Strip ? HudStyle.Accent : color;
            banner.style.backgroundColor = color == HudStyle.Strip ? HudStyle.PanelDark : color;
            bannerTitle.text = title;
            bannerDetail.text = detail;
            bannerDetail.style.display = string.IsNullOrEmpty(detail) ? DisplayStyle.None : DisplayStyle.Flex;
            bannerUntil = Time.unscaledTime + BannerSeconds;
        }

        /// <summary>Tiempos con punto decimal (m:ss.fff) aunque Windows esté en español.</summary>
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        /// <summary>m:ss.fff</summary>
        private static string FormatTime(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f) return "--:--.---";
            int minutes = (int)(seconds / 60f);
            return minutes + ":" + (seconds - minutes * 60f).ToString("00.000", Inv);
        }

        /// <summary>Verde con ρ = 0, amarillo con ρ = 0,5 y rojo desde ρ = 1 (pico de agarre).</summary>
        private static Color SlipColor(float rho)
        {
            Color c = rho < 0.5f ? Color.Lerp(Green, Yellow, rho / 0.5f) : Color.Lerp(Yellow, Red, (rho - 0.5f) / 0.5f);
            c.a = 0.9f;
            return c;
        }

        private static Color LedColor(int i) => i < 5 ? Green : i < 10 ? Red : HudStyle.Purple;

        // ---------- Armado de la interfaz ----------

        private void Build(VisualElement r)
        {
            r.Clear();
            r.pickingMode = PickingMode.Ignore;
            r.style.position = Position.Absolute;
            r.style.left = r.style.right = r.style.top = r.style.bottom = 0;

            // Aviso de balance arriba al centro, en una placa de color
            balanceLabel = HudStyle.Label("", 30, Color.black, true);
            balanceLabel.style.position = Position.Absolute;
            balanceLabel.style.top = 104;
            balanceLabel.style.left = Length.Percent(50);
            balanceLabel.style.translate = new Translate(Length.Percent(-50), 0);
            balanceLabel.style.paddingLeft = balanceLabel.style.paddingRight = 22;
            balanceLabel.style.paddingTop = balanceLabel.style.paddingBottom = 6;
            balanceLabel.style.letterSpacing = 3f;
            HudStyle.Radius(balanceLabel, 22);   // píldora
            r.Add(balanceLabel);

            BuildBanner(r);
            BuildTimingTower(r);
            BuildDash(r);
            BuildRightCluster(r);
        }

        /// <summary>Arriba a la izquierda: torre de tiempos como en la transmisión.</summary>
        private void BuildTimingTower(VisualElement r)
        {
            lapPanel = new VisualElement { pickingMode = PickingMode.Ignore };
            lapPanel.style.position = Position.Absolute;
            lapPanel.style.top = 24;
            lapPanel.style.left = 24;
            lapPanel.style.width = 380;
            HudStyle.Card(lapPanel);
            r.Add(lapPanel);

            lapPanel.Add(HudStyle.Header("", out lapNumberLabel));

            VisualElement timeBox = HudStyle.Box(HudStyle.Panel, 14, 6);
            timeBox.style.flexDirection = FlexDirection.Row;
            timeBox.style.alignItems = Align.Center;
            timeBox.style.justifyContent = Justify.SpaceBetween;
            lapPanel.Add(timeBox);
            lapTimeLabel = HudStyle.Label("", 46, Text, true);
            timeBox.Add(lapTimeLabel);
            deltaBox = HudStyle.Box(HudStyle.Strip, 10, 4);
            HudStyle.Radius(deltaBox, 10);
            deltaBox.style.minWidth = 112;
            deltaBox.style.alignItems = Align.Center;
            timeBox.Add(deltaBox);
            deltaLabel = HudStyle.Label("", 26, Text, true);
            deltaBox.Add(deltaLabel);

            // Sectores: celda con barra de color arriba
            VisualElement sectors = HudStyle.Row(Justify.SpaceBetween, Align.Stretch);
            sectors.style.backgroundColor = HudStyle.PanelDark;
            sectors.style.paddingLeft = sectors.style.paddingRight = 6;
            sectors.style.paddingTop = sectors.style.paddingBottom = 6;
            lapPanel.Add(sectors);
            for (int i = 0; i < 3; i++)
            {
                VisualElement cell = HudStyle.Box(HudStyle.Strip, 8, 0);
                HudStyle.Radius(cell, 8);
                cell.style.overflow = Overflow.Hidden;
                cell.style.paddingBottom = 4;
                cell.style.flexGrow = 1;
                cell.style.flexBasis = 0;
                cell.style.marginLeft = cell.style.marginRight = 3;
                sectors.Add(cell);
                sectorBars[i] = HudStyle.Box(HudStyle.Strip);
                sectorBars[i].style.height = 5;
                sectorBars[i].style.marginBottom = 4;
                sectorBars[i].style.marginLeft = sectorBars[i].style.marginRight = -8;
                cell.Add(sectorBars[i]);
                VisualElement line = HudStyle.Row(Justify.SpaceBetween, Align.FlexEnd);
                cell.Add(line);
                line.Add(HudStyle.Caption($"S{i + 1}", 13));
                sectorLabels[i] = HudStyle.Label("", 19, Dim, true);
                line.Add(sectorLabels[i]);
            }

            VisualElement refs = HudStyle.Box(HudStyle.Panel, 14, 6);
            lapPanel.Add(refs);
            refs.Add(RefRow("Mejor", out bestLabel, HudStyle.Purple));
            refs.Add(RefRow("Última", out lastLabel, Dim));

            invalidLabel = HudStyle.Label("", 18, Color.white, true);
            invalidLabel.style.backgroundColor = Red;
            HudStyle.Radius(invalidLabel, 8);
            invalidLabel.style.marginLeft = invalidLabel.style.marginRight = 6;
            invalidLabel.style.marginBottom = 6;
            invalidLabel.style.paddingLeft = invalidLabel.style.paddingRight = 14;
            invalidLabel.style.paddingTop = invalidLabel.style.paddingBottom = 5;
            invalidLabel.style.letterSpacing = 1f;
            invalidLabel.style.whiteSpace = WhiteSpace.Normal;
            lapPanel.Add(invalidLabel);

            // Minimapa debajo de la torre
            VisualElement mapHeader = HudStyle.Header("Circuito", out _);
            mapHeader.style.marginTop = 8;
            lapPanel.Add(mapHeader);
            trackMap = new TrackMap();
            trackMap.style.height = 230;
            trackMap.style.backgroundColor = HudStyle.Panel;
            lapPanel.Add(trackMap);
        }

        private void BuildBanner(VisualElement r)
        {
            banner = HudStyle.Row(Justify.FlexStart, Align.Stretch);
            banner.style.position = Position.Absolute;
            banner.style.top = 24;
            banner.style.left = Length.Percent(50);
            banner.style.translate = new Translate(Length.Percent(-50), 0);
            banner.style.minWidth = 460;
            banner.style.height = 64;
            banner.style.display = DisplayStyle.None;
            HudStyle.Card(banner, 16);
            r.Add(banner);
            bannerMark = HudStyle.Box(HudStyle.Accent);
            bannerMark.style.width = 10;
            banner.Add(bannerMark);
            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.style.justifyContent = Justify.Center;
            texts.style.paddingLeft = 18;
            texts.style.paddingRight = 26;
            banner.Add(texts);
            bannerTitle = HudStyle.Label("", 28, Color.white, true);
            bannerTitle.style.letterSpacing = 2f;
            texts.Add(bannerTitle);
            bannerDetail = HudStyle.Label("", 17, new Color(1f, 1f, 1f, 0.85f), true);
            texts.Add(bannerDetail);
        }

        private static VisualElement RefRow(string caption, out Label value, Color mark)
        {
            VisualElement row = HudStyle.Row(Justify.SpaceBetween);
            row.style.height = 28;
            VisualElement left = HudStyle.Row();
            var dot = HudStyle.Box(mark);
            dot.style.width = 4;
            dot.style.height = 16;
            dot.style.marginRight = 8;
            left.Add(dot);
            left.Add(HudStyle.Caption(caption, 14));
            row.Add(left);
            value = HudStyle.Label("", 22, Text, true);
            row.Add(value);
            return row;
        }

        /// <summary>
        /// Abajo al centro, una franja ancha y baja: velocidad, marcha y rpm a la izquierda; en el medio luces de
        /// cambio, barra de rpm y dirección; a la derecha los pedales.
        /// </summary>
        private void BuildDash(VisualElement r)
        {
            VisualElement dash = HudStyle.Row(Justify.FlexStart, Align.Stretch);
            dash.style.position = Position.Absolute;
            dash.style.bottom = 24;
            // Entre el borde izquierdo y el bloque de G y cubiertas (24 + 200 + 10 + 270 = 504 desde la derecha,
            // más 16 de aire): se achica en pantallas angostas en vez de pisarlo.
            dash.style.left = 24;
            dash.style.right = RightClusterWidth + 24 + 16;
            dash.style.maxWidth = 900;
            dash.style.height = 88;
            dash.style.backgroundColor = HudStyle.Panel;
            HudStyle.Card(dash, 20);
            r.Add(dash);

            VisualElement speedCol = Column(140);
            dash.Add(speedCol);
            speedLabel = HudStyle.Label("0", 48, Text, true);
            speedCol.Add(speedLabel);
            speedUnit = HudStyle.Caption("km/h", 12);
            speedCol.Add(speedUnit);

            VisualElement gearBox = Column(100);
            gearBox.style.backgroundColor = HudStyle.PanelDark;
            gearBox.style.borderBottomWidth = 5;
            gearBox.style.borderBottomColor = HudStyle.Accent;
            dash.Add(gearBox);
            gearLabel = HudStyle.Label("1", 72, Text, true);
            gearBox.Add(gearLabel);

            VisualElement rpmCol = Column(130);
            dash.Add(rpmCol);
            rpmLabel = HudStyle.Label("850", 32, Text, true);
            rpmCol.Add(rpmLabel);
            VisualElement tags = HudStyle.Row(Justify.Center);
            tags.style.marginTop = 2;
            rpmCol.Add(tags);
            tags.Add(HudStyle.Caption("rpm", 12));
            modeLabel = HudStyle.Caption("AUTO", 12, Text);
            modeLabel.style.backgroundColor = HudStyle.Strip;
            modeLabel.style.paddingLeft = modeLabel.style.paddingRight = 5;
            modeLabel.style.marginLeft = 6;
            tags.Add(modeLabel);
            limiterLabel = HudStyle.Caption("CORTE", 12, Color.white);
            limiterLabel.style.backgroundColor = Red;
            limiterLabel.style.paddingLeft = limiterLabel.style.paddingRight = 5;
            limiterLabel.style.marginLeft = 4;
            tags.Add(limiterLabel);

            // Medio: luces de cambio, barra de rpm con la marca del cambio y dirección
            var middle = new VisualElement { pickingMode = PickingMode.Ignore };
            middle.style.flexGrow = 1;
            middle.style.justifyContent = Justify.Center;
            middle.style.paddingLeft = middle.style.paddingRight = 16;
            middle.style.backgroundColor = HudStyle.PanelDark;
            dash.Add(middle);

            VisualElement ledRow = HudStyle.Row(Justify.SpaceBetween);
            ledRow.style.height = 14;
            middle.Add(ledRow);
            for (int i = 0; i < LedCount; i++)
            {
                leds[i] = HudStyle.Box(LedOff);
                leds[i].style.flexGrow = 1;
                leds[i].style.height = Length.Percent(100);
                leds[i].style.marginLeft = leds[i].style.marginRight = 2;
                HudStyle.Radius(leds[i], 7);
                if (i == 5 || i == 10) leds[i].style.marginLeft = 8;
                ledRow.Add(leds[i]);
            }

            var rpmBar = HudStyle.Box(HudStyle.Track);
            rpmBar.style.height = 8;
            rpmBar.style.marginTop = 8;
            rpmBar.style.overflow = Overflow.Hidden;
            HudStyle.Radius(rpmBar, 4);
            middle.Add(rpmBar);
            rpmFill = HudStyle.Box(Text);
            rpmFill.style.height = Length.Percent(100);
            rpmBar.Add(rpmFill);
            VisualElement marker = HudStyle.Fill(Red);
            marker.style.left = Length.Percent(ShiftLightRpm / CarSpecs.RedlineRpm * 100f);
            marker.style.top = marker.style.bottom = 0;
            marker.style.width = 2;
            rpmBar.Add(marker);

            VisualElement steerRow = HudStyle.Row();
            steerRow.style.marginTop = 8;
            middle.Add(steerRow);
            steerRow.Add(HudStyle.Caption("Dir.", 11));
            var steerBar = HudStyle.Box(HudStyle.Track);
            steerBar.style.flexGrow = 1;
            steerBar.style.height = 6;
            steerBar.style.marginLeft = 10;
            HudStyle.Radius(steerBar, 3);
            steerRow.Add(steerBar);
            steerFill = HudStyle.Fill(Yellow);
            steerFill.style.top = steerFill.style.bottom = 0;
            steerBar.Add(steerFill);
            VisualElement centerMark = HudStyle.Fill(Text);
            centerMark.style.left = Length.Percent(50);
            centerMark.style.top = -3;
            centerMark.style.bottom = -3;
            centerMark.style.width = 2;
            steerBar.Add(centerMark);

            // Pedales en barras verticales (freno rojo, acelerador verde)
            VisualElement pedals = HudStyle.Row(Justify.Center, Align.Center);
            pedals.style.width = 84;
            pedals.style.flexShrink = 0;
            dash.Add(pedals);
            pedals.Add(Pedal("F", Red, out brakeFill));
            pedals.Add(Pedal("A", Green, out throttleFill));
        }

        private static VisualElement Column(float width)
        {
            var c = new VisualElement { pickingMode = PickingMode.Ignore };
            c.style.width = width;
            c.style.flexShrink = 0;   // si falta lugar, se achica solo la parte del medio (luces y barras)
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            return c;
        }

        private static VisualElement Pedal(string caption, Color color, out VisualElement fill)
        {
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.style.alignItems = Align.Center;
            col.style.marginLeft = col.style.marginRight = 6;
            var bar = HudStyle.Box(HudStyle.Track);
            bar.style.width = 16;
            bar.style.height = 54;
            bar.style.justifyContent = Justify.FlexEnd;
            bar.style.overflow = Overflow.Hidden;
            HudStyle.Radius(bar, 8);
            col.Add(bar);
            fill = HudStyle.Box(color);
            fill.style.width = Length.Percent(100);
            fill.style.height = 0;
            bar.Add(fill);
            Label l = HudStyle.Caption(caption, 13);
            l.style.marginTop = 2;
            col.Add(l);
            return col;
        }

        /// <summary>Abajo a la derecha: medidor de G y cubiertas vistas de arriba.</summary>
        private void BuildRightCluster(VisualElement r)
        {
            VisualElement right = HudStyle.Row(Justify.FlexEnd, Align.FlexEnd);
            right.style.position = Position.Absolute;
            right.style.bottom = 24;
            right.style.right = 24;
            r.Add(right);

            var gPanel = new VisualElement { pickingMode = PickingMode.Ignore };
            gPanel.style.width = 200;
            gPanel.style.marginRight = 10;
            HudStyle.Card(gPanel);
            right.Add(gPanel);
            gPanel.Add(HudStyle.Header("Fuerza G", out _));
            VisualElement gBody = HudStyle.Box(HudStyle.Panel, 12, 10);
            gBody.style.alignItems = Align.Center;
            gBody.style.justifyContent = Justify.SpaceBetween;
            gBody.style.height = 242;   // misma altura que el panel de cubiertas
            gPanel.Add(gBody);
            gCircle = new VisualElement { pickingMode = PickingMode.Ignore };
            gCircle.style.width = gCircle.style.height = 150;
            HudStyle.Radius(gCircle, 75);
            HudStyle.Border(gCircle, 2, Dim);
            gCircle.style.backgroundColor = HudStyle.PanelDark;
            gBody.Add(gCircle);
            var half = new VisualElement { pickingMode = PickingMode.Ignore };
            half.style.position = Position.Absolute;
            half.style.left = half.style.top = Length.Percent(25);
            half.style.width = half.style.height = Length.Percent(50);
            HudStyle.Radius(half, 38);
            HudStyle.Border(half, 1, HudStyle.Track);
            gCircle.Add(half);
            VisualElement hLine = HudStyle.Fill(HudStyle.Track);
            hLine.style.left = hLine.style.right = 0;
            hLine.style.top = Length.Percent(50);
            hLine.style.height = 1;
            gCircle.Add(hLine);
            VisualElement vLine = HudStyle.Fill(HudStyle.Track);
            vLine.style.top = vLine.style.bottom = 0;
            vLine.style.left = Length.Percent(50);
            vLine.style.width = 1;
            gCircle.Add(vLine);
            for (int i = 0; i < TrailLength; i++)
            {
                trail[i] = Dot(6, Yellow);
                gCircle.Add(trail[i]);
            }
            gDot = Dot(16, Yellow);
            HudStyle.Border(gDot, 2, Color.black);
            gCircle.Add(gDot);
            VisualElement gValues = HudStyle.Row(Justify.SpaceBetween);
            gValues.style.alignSelf = Align.Stretch;
            gValues.style.marginTop = 4;
            gBody.Add(gValues);
            gValues.Add(GValue("Lat", out gLatLabel));
            gValues.Add(GValue("Long", out gLongLabel));

            var tires = new VisualElement { pickingMode = PickingMode.Ignore };
            tires.style.width = 270;
            HudStyle.Card(tires);
            right.Add(tires);
            tires.Add(HudStyle.Header("Cubiertas", out _));
            VisualElement tireBody = HudStyle.Box(HudStyle.Panel, 12, 10);
            tires.Add(tireBody);
            var car = new VisualElement { pickingMode = PickingMode.Ignore };
            car.style.height = 222;
            tireBody.Add(car);
            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.style.position = Position.Absolute;
            body.style.left = Length.Percent(50);
            body.style.translate = new Translate(Length.Percent(-50), 0);
            body.style.width = 46;
            body.style.top = 8;
            body.style.bottom = 8;
            HudStyle.Radius(body, 16);
            HudStyle.Border(body, 2, Dim);
            car.Add(body);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2, isLeft = i % 2 == 0;
                var box = new VisualElement { pickingMode = PickingMode.Ignore };
                box.style.position = Position.Absolute;
                box.style.width = 92;
                box.style.height = 102;
                box.style.top = front ? 0 : 120;
                if (isLeft) box.style.left = 0; else box.style.right = 0;
                box.style.alignItems = Align.Center;
                box.style.justifyContent = Justify.Center;
                HudStyle.Radius(box, 10);
                car.Add(box);
                wheelBoxes[i] = box;
                box.Add(HudStyle.Caption(WheelTitles[i], 13, new Color(0f, 0f, 0f, 0.7f)));
                wheelLoad[i] = HudStyle.Label("", 23, Color.black, true);
                box.Add(wheelLoad[i]);
                wheelSlip[i] = HudStyle.Label("", 15, Color.black, true);
                box.Add(wheelSlip[i]);
                wheelTag[i] = HudStyle.Caption("", 13, Color.white);
                wheelTag[i].style.position = Position.Absolute;
                wheelTag[i].style.bottom = 0;
                wheelTag[i].style.left = wheelTag[i].style.right = 0;
                wheelTag[i].style.unityTextAlign = TextAnchor.MiddleCenter;
                wheelTag[i].style.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
                box.Add(wheelTag[i]);
                wheelTemp[i] = HudStyle.Label("", 13, Color.white, true);
                wheelTemp[i].style.position = Position.Absolute;
                wheelTemp[i].style.top = 2;
                if (isLeft) wheelTemp[i].style.left = 2; else wheelTemp[i].style.right = 2;
                wheelTemp[i].style.paddingLeft = wheelTemp[i].style.paddingRight = 3;
                HudStyle.Radius(wheelTemp[i], 2);
                wheelTemp[i].style.display = DisplayStyle.None;
                box.Add(wheelTemp[i]);
            }
        }

        private static VisualElement Dot(float size, Color color)
        {
            VisualElement d = HudStyle.Box(color);
            d.style.position = Position.Absolute;
            d.style.width = d.style.height = size;
            d.style.translate = new Translate(-size / 2f, -size / 2f);
            HudStyle.Radius(d, size / 2f);
            return d;
        }

        private static VisualElement GValue(string caption, out Label value)
        {
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.Add(HudStyle.Caption(caption, 12));
            value = HudStyle.Label("", 24, Text, true);
            col.Add(value);
            return col;
        }
    }
}
