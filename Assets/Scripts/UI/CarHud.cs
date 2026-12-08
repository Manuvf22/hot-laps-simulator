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

        private static readonly Color Panel = new Color(0f, 0f, 0f, 0.72f);
        private static readonly Color Text = Color.white;
        private static readonly Color Dim = new Color(0.7f, 0.7f, 0.7f);
        private static readonly Color Green = new Color(0.15f, 0.85f, 0.25f);
        private static readonly Color Yellow = new Color(1f, 0.85f, 0.1f);
        private static readonly Color Red = new Color(1f, 0.15f, 0.1f);
        private static readonly string[] WheelTitles = { "DI", "DD", "TI", "TD" };

        private VisualElement root;
        private Label speedLabel, gearLabel, modeLabel, rpmLabel, limiterLabel, balanceLabel, gLabel;
        private VisualElement rpmFill, throttleFill, brakeFill, steerFill, gDot;
        private readonly VisualElement[] wheelBoxes = new VisualElement[4];
        private readonly Label[] wheelLoad = new Label[4];
        private readonly Label[] wheelSlip = new Label[4];
        private readonly Label[] wheelTag = new Label[4];

        // Vuelta (solo si hay un TrackSession en la escena)
        private TrackSession session;
        private Pits pits;
        private VisualElement lapPanel;
        private Label lapNumberLabel, lapTimeLabel, deltaLabel, bestLabel, lastLabel, invalidLabel;
        private readonly Label[] sectorLabels = new Label[3];

        private readonly BalanceDetector balance = new BalanceDetector();
        private Vector3 lastVelocity;
        private bool hasLastVelocity;
        private float gLateral, gLongitudinal;   // en g, filtrados
        private bool visible = true;

        private void OnEnable()
        {
            if (Car == null) Car = FindFirstObjectByType<CarController>();
            session = FindFirstObjectByType<TrackSession>();
            pits = FindFirstObjectByType<Pits>();
            root = GetComponent<UIDocument>().rootVisualElement;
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
            bool show = visible && !(pits != null && pits.InPits);
            root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show || Car == null || Car.Wheels[0] == null) return;

            // Velocidad, marcha, caja y rpm
            speedLabel.text = Mathf.RoundToInt(Car.Speed * 3.6f).ToString();
            int gear = Car.Powertrain.Gear;
            gearLabel.text = gear == -1 ? "R" : gear == 0 ? "N" : gear.ToString();
            modeLabel.text = Car.Powertrain.Automatic ? "AUTO" : "MANUAL";
            float rpm = Car.Powertrain.EngineRpm;
            rpmLabel.text = $"{Mathf.RoundToInt(rpm / 10f) * 10} rpm";
            float rpmFraction = Mathf.Clamp01(rpm / CarSpecs.RedlineRpm);
            rpmFill.style.width = Length.Percent(rpmFraction * 100f);
            bool atLimiter = rpm >= CarSpecs.RedlineRpm - 50f;
            bool blink = Mathf.Repeat(Time.unscaledTime, 0.2f) < 0.1f;
            rpmFill.style.backgroundColor = atLimiter ? (blink ? Red : Yellow) : rpm >= ShiftLightRpm ? Yellow : Green;
            limiterLabel.style.visibility = atLimiter ? Visibility.Visible : Visibility.Hidden;

            // Pedales y dirección que recibe el auto
            CarControls c = Car.LastControls;
            throttleFill.style.width = Length.Percent(Mathf.Clamp01(c.Throttle) * 100f);
            brakeFill.style.width = Length.Percent(Mathf.Clamp01(c.Brake) * 100f);
            float steer = Mathf.Clamp(c.Steer, -1f, 1f);
            steerFill.style.left = Length.Percent(50f + Mathf.Min(0f, steer) * 50f);
            steerFill.style.width = Length.Percent(Mathf.Abs(steer) * 50f);

            // Medidor de G: punto dentro del círculo (derecha = G lateral positiva, arriba = aceleración)
            float gx = Mathf.Clamp(gLateral / GMeterRange, -1f, 1f);
            float gy = Mathf.Clamp(gLongitudinal / GMeterRange, -1f, 1f);
            gDot.style.left = Length.Percent(50f + gx * 50f);
            gDot.style.top = Length.Percent(50f - gy * 50f);
            gLabel.text = $"Lat {Mathf.Abs(gLateral):0.00} g\nLong {gLongitudinal:+0.00;-0.00} g";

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
            }

            UpdateLap();

            balanceLabel.text = balance.Current == Balance.Understeer ? "SUBVIRAJE"
                : balance.Current == Balance.Oversteer ? "SOBREVIRAJE" : "";
            balanceLabel.style.visibility = balance.Current == Balance.Neutral ? Visibility.Hidden : Visibility.Visible;
            balanceLabel.style.color = balance.Current == Balance.Oversteer ? Red : Yellow;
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

            if (!timer.Running)
            {
                lapNumberLabel.text = "Vuelta de salida";
                lapTimeLabel.text = "--:--.---";
            }
            else
            {
                lapNumberLabel.text = $"Vuelta {timer.LapNumber}";
                lapTimeLabel.text = FormatTime(timer.CurrentLapTime(now));
            }

            float delta = timer.Delta(now);
            deltaLabel.text = float.IsNaN(delta) ? "" : delta.ToString("+0.000;-0.000", Inv);
            deltaLabel.style.color = delta <= 0f ? Green : Red;

            bestLabel.text = "Mejor  " + (timer.BestLap.HasValue ? FormatTime(timer.BestLap.Value.Time) : "--:--.---");
            if (timer.LastLap.HasValue)
            {
                LapResult last = timer.LastLap.Value;
                lastLabel.text = "Última " + FormatTime(last.Time) + (last.Valid ? "" : " (inválida)");
            }
            else lastLabel.text = "Última --:--.---";

            for (int i = 0; i < 3; i++)
            {
                float current = timer.CurrentSectors[i];
                // Sector en curso vacío: se muestra el de la última vuelta en gris.
                bool fromLast = float.IsNaN(current) && timer.LastLap.HasValue;
                float value = fromLast ? timer.LastLap.Value.Sectors[i] : current;
                float best = timer.BestSectors[i];
                sectorLabels[i].text = $"S{i + 1} " + (float.IsNaN(value) ? "--.---" : value.ToString("0.000", Inv));
                sectorLabels[i].style.color = fromLast || float.IsNaN(value) ? Dim
                    : !float.IsNaN(best) && value <= best ? Green : Text;
            }

            bool invalid = timer.Running && timer.CurrentInvalid;
            invalidLabel.style.display = invalid || session.OffTrack ? DisplayStyle.Flex : DisplayStyle.None;
            invalidLabel.text = invalid ? $"VUELTA INVÁLIDA: {timer.InvalidReason}" : "FUERA DE PISTA";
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

        // ---------- Armado de la interfaz ----------

        private void Build(VisualElement r)
        {
            r.Clear();
            r.pickingMode = PickingMode.Ignore;
            r.style.position = Position.Absolute;
            r.style.left = r.style.right = r.style.top = r.style.bottom = 0;

            // Aviso de balance arriba al centro
            balanceLabel = MakeLabel("", 44, Yellow, true);
            balanceLabel.style.position = Position.Absolute;
            balanceLabel.style.top = 40;
            balanceLabel.style.left = 0;
            balanceLabel.style.right = 0;
            balanceLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            balanceLabel.style.unityTextOutlineWidth = 1f;
            balanceLabel.style.unityTextOutlineColor = Color.black;
            r.Add(balanceLabel);

            // Arriba a la izquierda: vuelta, tiempo, delta, mejor, última, sectores y aviso de vuelta inválida
            lapPanel = MakePanel();
            lapPanel.style.position = Position.Absolute;
            lapPanel.style.top = 20;
            lapPanel.style.left = 20;
            lapPanel.style.width = 330;
            r.Add(lapPanel);
            lapNumberLabel = MakeLabel("", 20, Dim, true);
            lapPanel.Add(lapNumberLabel);
            var timeRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexEnd, justifyContent = Justify.SpaceBetween } };
            lapPanel.Add(timeRow);
            lapTimeLabel = MakeLabel("", 40, Text, true);
            timeRow.Add(lapTimeLabel);
            deltaLabel = MakeLabel("", 26, Green, true, 0, 4);
            timeRow.Add(deltaLabel);
            bestLabel = MakeLabel("", 22, Text, false);
            lapPanel.Add(bestLabel);
            lastLabel = MakeLabel("", 22, Text, false);
            lapPanel.Add(lastLabel);
            var sectorRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginTop = 4 } };
            lapPanel.Add(sectorRow);
            for (int i = 0; i < 3; i++)
            {
                sectorLabels[i] = MakeLabel("", 18, Dim, true);
                sectorRow.Add(sectorLabels[i]);
            }
            invalidLabel = MakeLabel("", 22, Color.white, true);
            invalidLabel.style.backgroundColor = Red;
            invalidLabel.style.marginTop = 6;
            invalidLabel.style.paddingLeft = invalidLabel.style.paddingRight = 6;
            invalidLabel.style.whiteSpace = WhiteSpace.Normal;
            lapPanel.Add(invalidLabel);

            // Abajo al centro: velocidad, marcha, caja, rpm
            VisualElement center = MakePanel();
            center.style.position = Position.Absolute;
            center.style.bottom = 20;
            center.style.left = Length.Percent(50);
            center.style.translate = new Translate(Length.Percent(-50), 0);
            center.style.width = 460;
            center.style.alignItems = Align.Center;
            r.Add(center);

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexEnd } };
            center.Add(topRow);
            speedLabel = MakeLabel("0", 76, Text, true);
            topRow.Add(speedLabel);
            topRow.Add(MakeLabel("km/h", 22, Dim, false, 0, 14));
            gearLabel = MakeLabel("1", 64, Yellow, true);
            gearLabel.style.marginLeft = 34;
            topRow.Add(gearLabel);
            modeLabel = MakeLabel("AUTO", 20, Dim, true, 0, 14);
            modeLabel.style.marginLeft = 10;
            topRow.Add(modeLabel);

            var rpmBar = MakeBar(420, 22, out rpmFill, Green);
            center.Add(rpmBar);
            var marker = new VisualElement();
            marker.style.position = Position.Absolute;
            marker.style.left = Length.Percent(ShiftLightRpm / CarSpecs.RedlineRpm * 100f);
            marker.style.top = 0;
            marker.style.bottom = 0;
            marker.style.width = 2;
            marker.style.backgroundColor = Red;
            rpmBar.Add(marker);

            var rpmRow = new VisualElement { style = { flexDirection = FlexDirection.Row, width = 420, justifyContent = Justify.SpaceBetween } };
            center.Add(rpmRow);
            rpmLabel = MakeLabel("850 rpm", 20, Text, false);
            rpmRow.Add(rpmLabel);
            limiterLabel = MakeLabel("CORTE", 20, Red, true);
            rpmRow.Add(limiterLabel);

            // Abajo a la izquierda: acelerador, freno y dirección
            VisualElement left = MakePanel();
            left.style.position = Position.Absolute;
            left.style.bottom = 20;
            left.style.left = 20;
            left.style.width = 300;
            r.Add(left);
            left.Add(MakeLabel("Acelerador", 18, Dim, false));
            left.Add(MakeBar(270, 20, out throttleFill, Green));
            left.Add(MakeLabel("Freno", 18, Dim, false));
            left.Add(MakeBar(270, 20, out brakeFill, Red));
            left.Add(MakeLabel("Dirección", 18, Dim, false));
            VisualElement steerBar = MakeBar(270, 20, out steerFill, Yellow);
            var centerMark = new VisualElement();
            centerMark.style.position = Position.Absolute;
            centerMark.style.left = Length.Percent(50);
            centerMark.style.top = 0;
            centerMark.style.bottom = 0;
            centerMark.style.width = 2;
            centerMark.style.backgroundColor = Text;
            steerBar.Add(centerMark);
            steerFill.style.position = Position.Absolute;
            steerFill.style.top = 0;
            steerFill.style.bottom = 0;
            left.Add(steerBar);

            // Abajo a la derecha: medidor de G y cubiertas vistas de arriba
            var right = new VisualElement { style = { position = Position.Absolute, bottom = 20, right = 20, flexDirection = FlexDirection.Row, alignItems = Align.FlexEnd } };
            r.Add(right);

            VisualElement gPanel = MakePanel();
            gPanel.style.marginRight = 12;
            gPanel.style.alignItems = Align.Center;
            right.Add(gPanel);
            gPanel.Add(MakeLabel("G", 18, Dim, true));
            var circle = new VisualElement();
            circle.style.width = circle.style.height = 150;
            SetRadius(circle, 75);
            SetBorder(circle, 2, Dim);
            circle.style.marginTop = circle.style.marginBottom = 6;
            gPanel.Add(circle);
            var half = new VisualElement();
            half.style.position = Position.Absolute;
            half.style.left = half.style.top = Length.Percent(25);
            half.style.width = half.style.height = Length.Percent(50);
            SetRadius(half, 38);
            SetBorder(half, 1, new Color(0.5f, 0.5f, 0.5f));
            circle.Add(half);
            gDot = new VisualElement();
            gDot.style.position = Position.Absolute;
            gDot.style.width = gDot.style.height = 16;
            gDot.style.translate = new Translate(-8, -8);
            SetRadius(gDot, 8);
            gDot.style.backgroundColor = Yellow;
            circle.Add(gDot);
            gLabel = MakeLabel("", 18, Text, false);
            gPanel.Add(gLabel);

            VisualElement tires = MakePanel();
            tires.style.alignItems = Align.Center;
            right.Add(tires);
            tires.Add(MakeLabel("Cubiertas", 18, Dim, true));
            var car = new VisualElement { style = { width = 270, height = 250, marginTop = 4 } };
            tires.Add(car);
            var body = new VisualElement();
            body.style.position = Position.Absolute;
            body.style.left = 95;
            body.style.width = 80;
            body.style.top = 10;
            body.style.height = 230;
            SetRadius(body, 20);
            SetBorder(body, 2, Dim);
            car.Add(body);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2, isLeft = i % 2 == 0;
                var box = new VisualElement();
                box.style.position = Position.Absolute;
                box.style.width = 112;
                box.style.height = 100;
                box.style.top = front ? 0 : 150;
                box.style.left = isLeft ? 0 : 158;
                box.style.alignItems = Align.Center;
                box.style.justifyContent = Justify.Center;
                SetRadius(box, 8);
                SetBorder(box, 2, Color.black);
                car.Add(box);
                wheelBoxes[i] = box;
                box.Add(MakeLabel(WheelTitles[i], 16, Color.black, true));
                wheelLoad[i] = MakeLabel("", 20, Color.black, true);
                box.Add(wheelLoad[i]);
                wheelSlip[i] = MakeLabel("", 16, Color.black, false);
                box.Add(wheelSlip[i]);
                wheelTag[i] = MakeLabel("", 18, Color.white, true);
                wheelTag[i].style.backgroundColor = new Color(0f, 0f, 0f, 0.8f);
                wheelTag[i].style.paddingLeft = wheelTag[i].style.paddingRight = 4;
                box.Add(wheelTag[i]);
            }
        }

        private static VisualElement MakePanel()
        {
            var p = new VisualElement();
            p.pickingMode = PickingMode.Ignore;
            p.style.backgroundColor = Panel;
            p.style.paddingLeft = p.style.paddingRight = 14;
            p.style.paddingTop = p.style.paddingBottom = 10;
            SetRadius(p, 10);
            return p;
        }

        private static VisualElement MakeBar(float width, float height, out VisualElement fill, Color color)
        {
            var bar = new VisualElement();
            bar.style.width = width;
            bar.style.height = height;
            bar.style.backgroundColor = new Color(0.2f, 0.2f, 0.2f);
            bar.style.marginTop = 3;
            bar.style.marginBottom = 6;
            bar.style.overflow = Overflow.Hidden;
            fill = new VisualElement();
            fill.style.height = Length.Percent(100);
            fill.style.width = 0;
            fill.style.backgroundColor = color;
            bar.Add(fill);
            return bar;
        }

        private static Label MakeLabel(string text, int size, Color color, bool bold, float marginLeft = 0, float marginBottom = 0)
        {
            var l = new Label(text);
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.marginLeft = marginLeft;
            l.style.marginBottom = marginBottom;
            l.style.paddingLeft = l.style.paddingRight = 2;
            l.style.paddingTop = l.style.paddingBottom = 0;
            return l;
        }

        private static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }

        private static void SetBorder(VisualElement e, float width, Color color)
        {
            e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = width;
            e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = color;
        }
    }
}
