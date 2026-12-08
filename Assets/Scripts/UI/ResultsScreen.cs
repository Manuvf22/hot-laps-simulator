using System.Collections.Generic;
using System.Globalization;
using HotLaps.Logging;
using HotLaps.Physics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HotLaps.UI
{
    /// <summary>
    /// Resultados (R7). Aviso de vuelta: panel lateral chico que no pausa, se cierra con Enter o a los 8 s.
    /// Finalizar sesión: pantalla completa con todas las vueltas, todos los cambios y el comparador cada 100 m.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ResultsScreen : MonoBehaviour
    {
        public SessionLogger Logger;
        public float AutoCloseSeconds = 8f;
        public int MaxChangeLines = 8;

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color SessionColor = new Color(0.05f, 0.05f, 0.06f, 0.97f);
        private static readonly Color Text = Color.white;
        private static readonly Color Dim = new Color(0.75f, 0.75f, 0.75f);
        private static readonly Color Accent = new Color(1f, 0.85f, 0.1f);
        private static readonly Color Faster = new Color(0.3f, 1f, 0.3f);
        private static readonly Color Slower = new Color(1f, 0.35f, 0.3f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.22f, 0.22f);
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly int[] TableWidths = { 50, 120, 90, 90, 90, 110, 70, 70, 110 };

        /// <summary>El aviso de vuelta está abierto.</summary>
        public bool IsOpen { get; private set; }
        public bool IsSessionOpen { get; private set; }

        private VisualElement lapPanel, diffBox, changesBox;
        private Label titleLabel;
        private VisualElement sessionPanel, lapsTable, sessionChanges, compareBox;
        private Label sessionSummary;
        private DropdownField lapA, lapB;
        private float closeAt = float.PositiveInfinity;

        private void OnEnable()
        {
            if (Logger == null) Logger = FindFirstObjectByType<SessionLogger>();
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            BuildLapPanel(root);
            BuildSessionPanel(root);
            if (Logger != null) Logger.LapRecorded += OnLapRecorded;
            Close();
            CloseSession();
        }

        private void OnDisable()
        {
            if (Logger != null) Logger.LapRecorded -= OnLapRecorded;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
            if (IsOpen && (enter || Time.unscaledTime >= closeAt)) Close();
        }

        private void OnLapRecorded(LapRecord record) => Open();

        private IReadOnlyList<LapRecord> Laps => Logger != null && Logger.Current != null ? Logger.Current.Laps : new List<LapRecord>();
        private IReadOnlyList<SetupChange> Changes => Logger != null && Logger.Current != null ? Logger.Current.Changes : new List<SetupChange>();

        // ---------- Aviso de vuelta ----------

        /// <summary>Abre el aviso con la última vuelta; se cierra solo a los AutoCloseSeconds.</summary>
        public void Open()
        {
            IsOpen = true;
            closeAt = Time.unscaledTime + AutoCloseSeconds;
            lapPanel.style.display = DisplayStyle.Flex;
            RefreshLap();
        }

        public void Close()
        {
            IsOpen = false;
            closeAt = float.PositiveInfinity;
            if (lapPanel != null) lapPanel.style.display = DisplayStyle.None;
        }

        private void RefreshLap()
        {
            IReadOnlyList<LapRecord> laps = Laps;
            diffBox.Clear();
            changesBox.Clear();
            if (laps.Count == 0) { titleLabel.text = "Sin vueltas todavía"; return; }

            LapRecord last = laps[laps.Count - 1];
            titleLabel.text = $"VUELTA {last.Number}  {SessionLog.FormatTime(last.Time)}";
            if (!last.Valid) diffBox.Add(MakeLabel("Inválida: " + last.InvalidReason, 18, Slower, true));

            LapRecord previous = laps.Count > 1 ? laps[laps.Count - 2] : null;
            if (previous == null)
            {
                diffBox.Add(MakeLabel("Primera vuelta: no hay con qué comparar.", 18, Dim, false));
                return;
            }

            // Diferencia = esta − anterior: negativa es más rápida.
            diffBox.Add(DiffRow($"Total vs vuelta {previous.Number}", last.Time - previous.Time, 24, "diff-total"));
            for (int i = 0; i < 3; i++)
                diffBox.Add(DiffRow($"S{i + 1}", last.Sectors[i] - previous.Sectors[i], 20, $"diff-s{i + 1}"));

            var diff = SessionLog.Diff(previous.Setup, last.Setup);
            if (diff.Count == 0)
            {
                changesBox.Add(MakeLabel("Sin cambios de setup", 18, Dim, false, "change-none"));
                return;
            }
            changesBox.Add(Section("Cambios"));
            for (int i = 0; i < diff.Count && i < MaxChangeLines; i++)
            {
                (ParamDef d, float a, float b) = diff[i];
                changesBox.Add(MakeLabel($"{d.Name}: {FormatValue(d, a)} → {FormatValue(d, b)}", 18, Text, false, "change-" + d.Key));
            }
            if (diff.Count > MaxChangeLines)
                changesBox.Add(MakeLabel($"y {diff.Count - MaxChangeLines} más (ver Finalizar sesión)", 16, Dim, false));
        }

        private void BuildLapPanel(VisualElement root)
        {
            lapPanel = new VisualElement { name = "results" };
            lapPanel.pickingMode = PickingMode.Ignore;
            lapPanel.style.position = Position.Absolute;
            lapPanel.style.right = 20;
            lapPanel.style.top = 20;
            lapPanel.style.width = 460;
            lapPanel.style.backgroundColor = PanelColor;
            lapPanel.style.paddingLeft = lapPanel.style.paddingRight = 18;
            lapPanel.style.paddingTop = lapPanel.style.paddingBottom = 14;
            SetRadius(lapPanel, 12);
            root.Add(lapPanel);

            titleLabel = MakeLabel("", 30, Accent, true, "results-title");
            lapPanel.Add(titleLabel);
            diffBox = new VisualElement { name = "results-diff", pickingMode = PickingMode.Ignore };
            lapPanel.Add(diffBox);
            changesBox = new VisualElement { name = "results-changes", pickingMode = PickingMode.Ignore };
            lapPanel.Add(changesBox);
            Label hint = MakeLabel("Enter cierra", 15, Dim, false);
            hint.style.marginTop = 8;
            lapPanel.Add(hint);
        }

        // ---------- Finalizar sesión ----------

        public void OpenSession()
        {
            Close();
            IsSessionOpen = true;
            sessionPanel.style.display = DisplayStyle.Flex;
            RefreshSession();
        }

        public void CloseSession()
        {
            IsSessionOpen = false;
            if (sessionPanel != null) sessionPanel.style.display = DisplayStyle.None;
        }

        private void RefreshSession()
        {
            IReadOnlyList<LapRecord> laps = Laps;
            LapRecord best = null;
            foreach (LapRecord r in laps)
                if (r.Valid && (best == null || r.Time < best.Time)) best = r;
            sessionSummary.text = $"{laps.Count} vueltas" +
                (best != null ? $" · mejor: vuelta {best.Number} en {SessionLog.FormatTime(best.Time)} ({best.SetupId})" : " · ninguna válida") +
                (Logger != null && Logger.Current != null ? "\nArchivos en " + Logger.Current.Folder : "");

            lapsTable.Clear();
            lapsTable.Add(TableRow(true, null, "N", "Tiempo", "S1", "S2", "S3", "Δ anterior", "km/h", "Válida", "Setup"));
            for (int i = 0; i < laps.Count; i++)
            {
                LapRecord r = laps[i];
                float delta = i > 0 ? r.Time - laps[i - 1].Time : float.NaN;
                VisualElement row = TableRow(false, "session-lap-" + r.Number, r.Number.ToString(Inv), SessionLog.FormatTime(r.Time),
                    Short(r.Sectors[0]), Short(r.Sectors[1]), Short(r.Sectors[2]), i > 0 ? FormatDelta(delta) : "",
                    (r.MaxSpeed * 3.6f).ToString("0", Inv), r.Valid ? "Sí" : "No", r.SetupId);
                if (r == best) foreach (VisualElement c in row.Children()) c.style.color = Accent;
                else if (!r.Valid) foreach (VisualElement c in row.Children()) c.style.color = Dim;
                else if (i > 0) row.ElementAt(5).style.color = delta < 0f ? Faster : Slower;
                lapsTable.Add(row);
            }
            if (laps.Count == 0) lapsTable.Add(MakeLabel("Todavía no hay vueltas completas.", 18, Dim, false));

            sessionChanges.Clear();
            IReadOnlyList<SetupChange> changes = Changes;
            for (int i = 0; i < changes.Count; i++)
            {
                SetupChange c = changes[i];
                ParamDef d = CarSetup.Def(c.Param);
                sessionChanges.Add(MakeLabel($"{c.Time:HH:mm:ss}  antes de la vuelta {c.Lap}   {d.Name}: " +
                    $"{FormatValue(d, c.OldValue)} → {FormatValue(d, c.NewValue)}", 17, Text, false, "session-change-" + i));
            }
            if (changes.Count == 0) sessionChanges.Add(MakeLabel("No se tocó el setup.", 18, Dim, false));

            var names = new List<string>();
            foreach (LapRecord r in laps) names.Add(LapName(r));
            lapA.choices = names;
            lapB.choices = names;
            // B = la última; A = la mejor, o la anterior si la mejor es justo la última.
            string b = names.Count > 0 ? names[names.Count - 1] : "";
            string a = best != null ? LapName(best) : "";
            if (a == "" || a == b) a = names.Count > 1 ? names[names.Count - 2] : b;
            lapA.SetValueWithoutNotify(a);
            lapB.SetValueWithoutNotify(b);
            RefreshCompare();
        }

        private static string LapName(LapRecord r) => $"Vuelta {r.Number} ({SessionLog.FormatTime(r.Time)})";

        /// <summary>Diferencia acumulada B − A cada 100 m: positiva = B va perdiendo tiempo hasta ese punto.</summary>
        private void RefreshCompare()
        {
            compareBox.Clear();
            LapRecord a = null, b = null;
            foreach (LapRecord r in Laps)
            {
                if (LapName(r) == lapA.value) a = r;
                if (LapName(r) == lapB.value) b = r;
            }
            if (a == null || b == null || a == b)
            {
                compareBox.Add(MakeLabel("Elegí dos vueltas distintas.", 18, Dim, false));
                return;
            }
            int n = Mathf.Min(a.Checkpoints.Length, b.Checkpoints.Length);
            for (int i = 0; i < n; i++)
            {
                string where = i == n - 1 ? "Meta" : $"{(i + 1) * SessionLog.CheckpointStep:0} m";
                compareBox.Add(DiffRow(where, b.Checkpoints[i] - a.Checkpoints[i], 18, "compare-" + i));
            }
        }

        private void BuildSessionPanel(VisualElement root)
        {
            sessionPanel = new VisualElement { name = "session" };
            sessionPanel.style.position = Position.Absolute;
            sessionPanel.style.left = sessionPanel.style.right = 40;
            sessionPanel.style.top = sessionPanel.style.bottom = 30;
            sessionPanel.style.backgroundColor = SessionColor;
            sessionPanel.style.paddingLeft = sessionPanel.style.paddingRight = 24;
            sessionPanel.style.paddingTop = sessionPanel.style.paddingBottom = 18;
            SetRadius(sessionPanel, 12);
            root.Add(sessionPanel);

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.FlexStart;
            sessionPanel.Add(header);
            var titles = new VisualElement();
            titles.Add(MakeLabel("RESULTADOS DE LA SESIÓN", 36, Accent, true));
            sessionSummary = MakeLabel("", 18, Dim, false, "session-summary");
            sessionSummary.style.whiteSpace = WhiteSpace.Normal;
            titles.Add(sessionSummary);
            header.Add(titles);
            var back = new Button(CloseSession) { text = "VOLVER A BOXES", name = "session-back" };
            back.style.fontSize = 22;
            back.style.unityFontStyleAndWeight = FontStyle.Bold;
            back.style.color = Text;
            back.style.backgroundColor = ButtonColor;
            back.style.height = 52;
            back.style.paddingLeft = back.style.paddingRight = 18;
            header.Add(back);

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.marginTop = 12;
            sessionPanel.Add(body);

            var left = new ScrollView(ScrollViewMode.Vertical);
            left.style.flexGrow = 1;
            left.style.marginRight = 24;
            StyleScroller(left);
            body.Add(left);
            left.Add(Section("Vueltas"));
            lapsTable = new VisualElement { name = "session-laps" };
            left.Add(lapsTable);
            left.Add(Section("Cambios de setup"));
            sessionChanges = new VisualElement { name = "session-changes" };
            left.Add(sessionChanges);

            var right = new VisualElement();
            right.style.width = 420;
            body.Add(right);
            right.Add(Section("Comparar (B − A cada 100 m)"));
            lapA = new DropdownField("A", new List<string>(), 0);
            lapB = new DropdownField("B", new List<string>(), 0);
            foreach (DropdownField f in new[] { lapA, lapB })
            {
                f.style.fontSize = 18;
                f.RegisterValueChangedCallback(_ => RefreshCompare());
                right.Add(f);
            }
            var compareScroll = new ScrollView(ScrollViewMode.Vertical);
            compareScroll.style.flexGrow = 1;
            compareScroll.style.marginTop = 8;
            StyleScroller(compareScroll);
            right.Add(compareScroll);
            compareBox = new VisualElement { name = "session-compare" };
            compareScroll.Add(compareBox);
        }

        // ---------- Utilidades ----------

        private static Label Section(string text)
        {
            Label l = MakeLabel(text.ToUpperInvariant(), 15, Dim, true);
            l.style.marginTop = 12;
            l.style.marginBottom = 4;
            return l;
        }

        private static VisualElement DiffRow(string label, float delta, int size, string name)
        {
            var row = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.Add(MakeLabel(label, size, Text, false));
            Color color = delta < 0f ? Faster : delta > 0f ? Slower : Text;
            row.Add(MakeLabel(FormatDelta(delta), size, color, true));
            return row;
        }

        private static VisualElement TableRow(bool header, string name, params string[] cells)
        {
            var row = new VisualElement { name = name };
            row.style.flexDirection = FlexDirection.Row;
            row.style.paddingTop = row.style.paddingBottom = 2;
            for (int i = 0; i < cells.Length; i++)
            {
                Label l = MakeLabel(cells[i], 19, header ? Dim : Text, header);
                l.style.width = TableWidths[i];
                row.Add(l);
            }
            return row;
        }

        /// <summary>Barra de scroll acorde al panel: pista oscura, barrita gris clara, sin flechas ni barra horizontal.</summary>
        private static void StyleScroller(ScrollView scroll)
        {
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Scroller bar = scroll.verticalScroller;
            bar.style.width = 10;
            bar.style.marginLeft = 6;
            bar.style.borderLeftWidth = 0;
            bar.style.backgroundColor = Color.clear;
            bar.lowButton.style.display = DisplayStyle.None;
            bar.highButton.style.display = DisplayStyle.None;

            VisualElement tracker = bar.slider.Q("unity-tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = new Color(1f, 1f, 1f, 0.08f);
                tracker.style.borderLeftWidth = tracker.style.borderRightWidth = 0;
                tracker.style.borderTopWidth = tracker.style.borderBottomWidth = 0;
                SetRadius(tracker, 5);
            }
            VisualElement dragger = bar.slider.Q("unity-dragger");
            if (dragger != null)
            {
                dragger.style.backgroundColor = new Color(0.7f, 0.7f, 0.7f);
                dragger.style.borderLeftWidth = dragger.style.borderRightWidth = 0;
                dragger.style.borderTopWidth = dragger.style.borderBottomWidth = 0;
                dragger.style.width = 10;
                dragger.style.left = 0;
                SetRadius(dragger, 5);
            }
        }

        public static string FormatDelta(float seconds) =>
            float.IsNaN(seconds) ? "—" : (seconds >= 0f ? "+" : "−") + Mathf.Abs(seconds).ToString("0.000", Inv) + " s";

        private static string Short(float seconds) => float.IsNaN(seconds) ? "" : seconds.ToString("0.000", Inv);

        private static string FormatValue(ParamDef d, float v)
        {
            if (d.Kind != ParamKind.Number) return d.Options[Mathf.Clamp((int)v, 0, d.Options.Length - 1)];
            string text = v.ToString("0.##", Inv);
            return d.Unit.Length > 0 ? text + " " + d.Unit : text;
        }

        private static Label MakeLabel(string text, int size, Color color, bool bold, string name = null)
        {
            var l = new Label(text) { name = name };
            l.pickingMode = PickingMode.Ignore;
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            return l;
        }

        private static void SetRadius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }
    }
}
