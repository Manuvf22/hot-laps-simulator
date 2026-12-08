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
    /// Resultados (R7): panel lateral que no pausa. Se abre al terminar cada vuelta y se cierra con Enter
    /// o a los 8 s; F1 lo reabre (y ahí no se cierra solo) con el comparador de dos vueltas cada 100 m.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ResultsScreen : MonoBehaviour
    {
        public SessionLogger Logger;
        public float AutoCloseSeconds = 8f;
        public int MaxTableRows = 10;

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color Text = Color.white;
        private static readonly Color Dim = new Color(0.75f, 0.75f, 0.75f);
        private static readonly Color Accent = new Color(1f, 0.85f, 0.1f);
        private static readonly Color Faster = new Color(0.3f, 1f, 0.3f);
        private static readonly Color Slower = new Color(1f, 0.35f, 0.3f);
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public bool IsOpen { get; private set; }

        private VisualElement panel, diffBox, changesBox, tableBox, compareSection, compareBox;
        private Label titleLabel;
        private DropdownField lapA, lapB;
        private float closeAt = float.PositiveInfinity;

        private void OnEnable()
        {
            if (Logger == null) Logger = FindFirstObjectByType<SessionLogger>();
            Build(GetComponent<UIDocument>().rootVisualElement);
            if (Logger != null) Logger.LapRecorded += OnLapRecorded;
            Close();
        }

        private void OnDisable()
        {
            if (Logger != null) Logger.LapRecorded -= OnLapRecorded;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (IsOpen && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) Close();
                else if (kb.f1Key.wasPressedThisFrame)
                {
                    if (IsOpen) Close();
                    else Open(true);
                }
            }
            if (IsOpen && Time.unscaledTime >= closeAt) Close();
        }

        private void OnLapRecorded(LapRecord record) => Open(false);

        /// <summary>Abre el panel con la última vuelta. withCompare: abierto con F1, muestra el comparador y no se cierra solo.</summary>
        public void Open(bool withCompare)
        {
            IsOpen = true;
            panel.style.display = DisplayStyle.Flex;
            compareSection.style.display = withCompare ? DisplayStyle.Flex : DisplayStyle.None;
            closeAt = withCompare ? float.PositiveInfinity : Time.unscaledTime + AutoCloseSeconds;
            Refresh();
            if (withCompare) RefreshCompareChoices();
        }

        public void Close()
        {
            IsOpen = false;
            closeAt = float.PositiveInfinity;
            if (panel != null) panel.style.display = DisplayStyle.None;
        }

        // ---------- Contenido ----------

        private IReadOnlyList<LapRecord> Laps => Logger != null && Logger.Current != null ? Logger.Current.Laps : new List<LapRecord>();

        private void Refresh()
        {
            IReadOnlyList<LapRecord> laps = Laps;
            diffBox.Clear();
            changesBox.Clear();
            tableBox.Clear();
            if (laps.Count == 0)
            {
                titleLabel.text = "Sin vueltas todavía";
                return;
            }

            LapRecord last = laps[laps.Count - 1];
            titleLabel.text = $"VUELTA {last.Number}  {SessionLog.FormatTime(last.Time)}" + (last.Valid ? "" : "  (inválida)");
            if (!last.Valid) diffBox.Add(MakeLabel("Inválida: " + last.InvalidReason, 18, Slower, true));

            LapRecord previous = laps.Count > 1 ? laps[laps.Count - 2] : null;
            if (previous == null)
            {
                diffBox.Add(MakeLabel("Primera vuelta: no hay con qué comparar.", 18, Dim, false));
                changesBox.Add(MakeLabel("Setup: " + last.SetupId, 18, Text, false));
            }
            else
            {
                // Diferencia = esta − anterior: negativa es más rápida.
                diffBox.Add(DiffRow($"Total vs vuelta {previous.Number}", last.Time - previous.Time, 24, "diff-total"));
                for (int i = 0; i < 3; i++)
                    diffBox.Add(DiffRow($"S{i + 1}", last.Sectors[i] - previous.Sectors[i], 20, $"diff-s{i + 1}"));

                var diff = SessionLog.Diff(previous.Setup, last.Setup);
                if (diff.Count == 0) changesBox.Add(MakeLabel($"Sin cambios ({last.SetupId})", 18, Dim, false, "change-none"));
                else
                {
                    changesBox.Add(MakeLabel($"{previous.SetupId} → {last.SetupId}", 18, Dim, false));
                    foreach ((ParamDef d, float a, float b) in diff)
                        changesBox.Add(MakeLabel($"{d.Name}: {FormatValue(d, a)} → {FormatValue(d, b)}", 18, Text, false, "change-" + d.Key));
                }
            }

            tableBox.Add(TableRow(true, "N", "Tiempo", "S1", "S2", "S3", "km/h", "Setup"));
            int from = Mathf.Max(0, laps.Count - MaxTableRows);
            for (int i = from; i < laps.Count; i++)
            {
                LapRecord r = laps[i];
                VisualElement row = TableRow(false, r.Number.ToString(Inv), SessionLog.FormatTime(r.Time),
                    Short(r.Sectors[0]), Short(r.Sectors[1]), Short(r.Sectors[2]),
                    (r.MaxSpeed * 3.6f).ToString("0", Inv), r.SetupId);
                if (!r.Valid) foreach (VisualElement c in row.Children()) c.style.color = Dim;
                tableBox.Add(row);
            }
        }

        private void RefreshCompareChoices()
        {
            var names = new List<string>();
            foreach (LapRecord r in Laps) names.Add(LapName(r));
            lapA.choices = names;
            lapB.choices = names;
            if (names.Count > 0)
            {
                lapA.SetValueWithoutNotify(names[Mathf.Max(0, names.Count - 2)]);
                lapB.SetValueWithoutNotify(names[names.Count - 1]);
            }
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
            if (a == null || b == null)
            {
                compareBox.Add(MakeLabel("Hacen falta dos vueltas.", 18, Dim, false));
                return;
            }
            int n = Mathf.Min(a.Checkpoints.Length, b.Checkpoints.Length);
            for (int i = 0; i < n; i++)
            {
                bool finish = i == n - 1;
                string where = finish ? "Meta" : $"{(i + 1) * SessionLog.CheckpointStep:0} m";
                compareBox.Add(DiffRow(where, b.Checkpoints[i] - a.Checkpoints[i], 18, null));
            }
        }

        // ---------- Armado ----------

        private void Build(VisualElement root)
        {
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;

            panel = new VisualElement { name = "results" };
            panel.style.position = Position.Absolute;
            panel.style.right = 20;
            panel.style.top = 20;
            panel.style.bottom = 20;
            panel.style.width = 560;
            panel.style.backgroundColor = PanelColor;
            panel.style.paddingLeft = panel.style.paddingRight = 18;
            panel.style.paddingTop = panel.style.paddingBottom = 14;
            panel.style.borderTopLeftRadius = panel.style.borderTopRightRadius = 12;
            panel.style.borderBottomLeftRadius = panel.style.borderBottomRightRadius = 12;
            root.Add(panel);

            titleLabel = MakeLabel("", 30, Accent, true, "results-title");
            panel.Add(titleLabel);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            panel.Add(scroll);

            scroll.Add(Section("Diferencia con la anterior"));
            diffBox = new VisualElement { name = "results-diff" };
            scroll.Add(diffBox);
            scroll.Add(Section("Cambios desde la anterior"));
            changesBox = new VisualElement { name = "results-changes" };
            scroll.Add(changesBox);
            scroll.Add(Section("Vueltas"));
            tableBox = new VisualElement { name = "results-table" };
            scroll.Add(tableBox);

            compareSection = new VisualElement();
            compareSection.Add(Section("Comparar (B − A cada 100 m)"));
            lapA = new DropdownField("A", new List<string>(), 0);
            lapB = new DropdownField("B", new List<string>(), 0);
            foreach (DropdownField f in new[] { lapA, lapB })
            {
                f.style.fontSize = 18;
                f.RegisterValueChangedCallback(_ => RefreshCompare());
                compareSection.Add(f);
            }
            compareBox = new VisualElement { name = "results-compare" };
            compareSection.Add(compareBox);
            scroll.Add(compareSection);

            panel.Add(MakeLabel("Enter cierra · F1 abre y compara", 16, Dim, false));
        }

        private static Label Section(string text)
        {
            Label l = MakeLabel(text.ToUpperInvariant(), 15, Dim, true);
            l.style.marginTop = 12;
            l.style.marginBottom = 4;
            return l;
        }

        private static VisualElement DiffRow(string label, float delta, int size, string name)
        {
            var row = new VisualElement { name = name };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.Add(MakeLabel(label, size, Text, false));
            Color color = delta < 0f ? Faster : delta > 0f ? Slower : Text;
            row.Add(MakeLabel(FormatDelta(delta), size, color, true));
            return row;
        }

        private static VisualElement TableRow(bool header, params string[] cells)
        {
            int[] widths = { 40, 110, 80, 80, 80, 60, 90 };
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            for (int i = 0; i < cells.Length; i++)
            {
                Label l = MakeLabel(cells[i], 17, header ? Dim : Text, header);
                l.style.width = widths[i];
                row.Add(l);
            }
            return row;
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
    }
}
