using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HotLaps.Physics;
using HotLaps.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HotLaps.UI
{
    /// <summary>
    /// Panel de setup de R6, lateral y sin pausa. Escribe sobre la misma instancia de CarSetup que lee el auto,
    /// así el cambio vale desde el próximo paso de física y la vuelta sigue. P lo muestra u oculta.
    /// Todas las filas salen de CarSetup.Definitions.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SetupPanel : MonoBehaviour
    {
        public CarController Car;
        public bool StartVisible;

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color Text = Color.white;
        private static readonly Color Dim = new Color(0.75f, 0.75f, 0.75f);
        private static readonly Color Accent = new Color(1f, 0.85f, 0.1f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.22f, 0.22f);
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private VisualElement panel, tabBar, presetBar;
        private ScrollView rows;
        private Label presetLabel, statusLabel;
        private TextField nameField;
        private DropdownField fileDropdown;
        private readonly List<string> tabs = new List<string>();
        private string currentTab;
        private string presetName = "Fábrica";
        private CarSetup baseline = new CarSetup();   // lo que restaura Reset: el último preset o archivo aplicado
        private bool visible;

        private CarSetup Setup => Car.Setup;
        private static string SetupFolder => Path.Combine(Application.persistentDataPath, "Setups");

        private void OnEnable()
        {
            if (Car == null) Car = FindFirstObjectByType<CarController>();
            foreach (ParamDef d in CarSetup.Definitions)
                if (!tabs.Contains(d.Tab)) tabs.Add(d.Tab);
            currentTab = tabs[0];
            Build(GetComponent<UIDocument>().rootVisualElement);
            SetVisible(StartVisible);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame
                && !(panel.focusController?.focusedElement is TextField))
                SetVisible(!visible);
        }

        private void SetVisible(bool value)
        {
            visible = value;
            panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible) RefreshFiles();
        }

        // ---------- Acciones ----------

        private void ApplyPreset(SetupPreset preset, string label)
        {
            Setup.ApplyPreset(preset);
            baseline = Setup.Clone();
            presetName = label;
            RefreshAll($"Preset {label} aplicado");
        }

        private void MarkFree()
        {
            presetName = "Libre";
            presetLabel.text = "Setup: " + presetName;
        }

        private void ResetToBaseline()
        {
            Setup.CopyFrom(baseline);
            RefreshAll("Volvió al último preset o archivo");
        }

        private void Save()
        {
            string name = SanitizeName(nameField.value);
            if (name.Length == 0) { statusLabel.text = "Poné un nombre"; return; }
            Directory.CreateDirectory(SetupFolder);
            string file = Path.Combine(SetupFolder, name + ".json");
            File.WriteAllText(file, Setup.ToJson());
            baseline = Setup.Clone();
            presetName = name;
            RefreshFiles();
            fileDropdown.SetValueWithoutNotify(name);
            RefreshAll("Guardado en " + file);
        }

        private void Load()
        {
            string name = fileDropdown.value;
            string file = Path.Combine(SetupFolder, name + ".json");
            if (string.IsNullOrEmpty(name) || !File.Exists(file)) { statusLabel.text = "No hay archivo para cargar"; return; }
            Setup.CopyFrom(CarSetup.FromJson(File.ReadAllText(file)));
            baseline = Setup.Clone();
            presetName = name;
            nameField.SetValueWithoutNotify(name);
            RefreshAll("Cargado " + name);
        }

        private static string SanitizeName(string name)
        {
            name = (name ?? "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c.ToString(), "");
            return name;
        }

        private void RefreshFiles()
        {
            var names = new List<string>();
            if (Directory.Exists(SetupFolder))
                foreach (string f in Directory.GetFiles(SetupFolder, "*.json")) names.Add(Path.GetFileNameWithoutExtension(f));
            names.Sort();
            fileDropdown.choices = names;
            if (!names.Contains(fileDropdown.value)) fileDropdown.SetValueWithoutNotify(names.Count > 0 ? names[0] : "");
        }

        private void RefreshAll(string status)
        {
            presetLabel.text = "Setup: " + presetName;
            statusLabel.text = status;
            ShowTab(currentTab);
        }

        // ---------- Armado ----------

        private void Build(VisualElement root)
        {
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;

            panel = new VisualElement();
            panel.style.position = Position.Absolute;
            panel.style.top = 20;
            panel.style.right = 20;
            panel.style.bottom = 330;   // deja libre el medidor de G y las cubiertas del HUD
            panel.style.width = 520;
            panel.style.backgroundColor = PanelColor;
            panel.style.paddingLeft = panel.style.paddingRight = 14;
            panel.style.paddingTop = panel.style.paddingBottom = 10;
            SetRadius(panel, 10);
            root.Add(panel);

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.Add(MakeLabel("SETUP", 26, Accent, true));
            presetLabel = MakeLabel("Setup: " + presetName, 20, Text, true);
            header.Add(presetLabel);
            panel.Add(header);
            panel.Add(MakeLabel("P oculta el panel. El auto no se detiene.", 16, Dim, false));

            presetBar = Row();
            presetBar.style.marginTop = 6;
            presetBar.Add(MakeButton("Fábrica", () => ApplyPreset(SetupPreset.Factory, "Fábrica")));
            presetBar.Add(MakeButton("Pista", () => ApplyPreset(SetupPreset.Track, "Pista")));
            presetBar.Add(MakeButton("Libre", () => { MarkFree(); statusLabel.text = "Libre: se mueve cualquier valor"; }));
            presetBar.Add(MakeButton("Reset", ResetToBaseline));
            panel.Add(presetBar);

            tabBar = Row();
            tabBar.style.flexWrap = Wrap.Wrap;
            tabBar.style.marginTop = 8;
            panel.Add(tabBar);
            foreach (string tab in tabs)
            {
                string t = tab;
                tabBar.Add(MakeButton(t, () => ShowTab(t)));
            }

            rows = new ScrollView(ScrollViewMode.Vertical);
            rows.style.flexGrow = 1;
            rows.style.marginTop = 8;
            panel.Add(rows);

            var fileRow = Row();
            fileRow.style.marginTop = 8;
            nameField = new TextField { value = "mi_setup" };
            nameField.style.flexGrow = 1;
            nameField.style.fontSize = 18;
            fileRow.Add(nameField);
            fileRow.Add(MakeButton("Guardar", Save));
            panel.Add(fileRow);

            var loadRow = Row();
            fileDropdown = new DropdownField(new List<string>(), 0);
            fileDropdown.style.flexGrow = 1;
            fileDropdown.style.fontSize = 18;
            loadRow.Add(fileDropdown);
            loadRow.Add(MakeButton("Cargar", Load));
            panel.Add(loadRow);

            statusLabel = MakeLabel("", 16, Dim, false);
            statusLabel.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(statusLabel);

            ShowTab(currentTab);
        }

        private void ShowTab(string tab)
        {
            currentTab = tab;
            foreach (VisualElement b in tabBar.Children())
                b.style.backgroundColor = ((Button)b).text == tab ? Accent : ButtonColor;
            foreach (VisualElement b in tabBar.Children())
                b.style.color = ((Button)b).text == tab ? Color.black : Text;

            rows.Clear();
            foreach (ParamDef d in CarSetup.Definitions)
                if (d.Tab == tab) rows.Add(MakeRow(d));
            UpdateEnabled();
        }

        /// <summary>El bloqueo solo tiene sentido con autoblocante.</summary>
        private void UpdateEnabled()
        {
            VisualElement lockRow = rows.Q(name: CarSetup.Def(ParamId.DifferentialLock).Key);
            lockRow?.SetEnabled(Setup.Get(ParamId.DifferentialType) > 0.5f);
        }

        private VisualElement MakeRow(ParamDef d)
        {
            var row = new VisualElement { name = d.Key };
            row.style.marginBottom = 10;
            row.style.paddingBottom = 6;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(0.35f, 0.35f, 0.35f);

            var title = Row();
            title.style.justifyContent = Justify.SpaceBetween;
            title.Add(MakeLabel(d.Name, 20, Text, true));
            Label valueLabel = MakeLabel(FormatValue(d, Setup.Get(d.Id)), 20, Accent, true);
            title.Add(valueLabel);
            row.Add(title);

            switch (d.Kind)
            {
                case ParamKind.Number:
                    var slider = new Slider(d.Min, d.Max) { value = Setup.Get(d.Id) };
                    slider.style.height = 26;
                    slider.RegisterValueChangedCallback(e =>
                    {
                        Setup.Set(d.Id, e.newValue);
                        valueLabel.text = FormatValue(d, Setup.Get(d.Id));
                        MarkFree();
                    });
                    row.Add(slider);
                    var range = Row();
                    range.style.justifyContent = Justify.SpaceBetween;
                    range.Add(MakeLabel(FormatValue(d, d.Min), 14, Dim, false));
                    range.Add(MakeLabel("fábrica " + FormatValue(d, d.Factory), 14, Dim, false));
                    range.Add(MakeLabel(FormatValue(d, d.Max), 14, Dim, false));
                    row.Add(range);
                    break;

                case ParamKind.Toggle:
                    var toggle = new Toggle { value = Setup.Get(d.Id) > 0.5f };
                    toggle.style.scale = new Scale(new Vector2(1.5f, 1.5f));
                    toggle.style.alignSelf = Align.FlexStart;
                    toggle.style.marginLeft = 8;
                    toggle.RegisterValueChangedCallback(e =>
                    {
                        Setup.Set(d.Id, e.newValue ? 1f : 0f);
                        valueLabel.text = FormatValue(d, Setup.Get(d.Id));
                        MarkFree();
                    });
                    row.Add(toggle);
                    break;

                case ParamKind.Choice:
                    var dropdown = new DropdownField(new List<string>(d.Options), (int)Setup.Get(d.Id));
                    dropdown.style.fontSize = 18;
                    dropdown.RegisterValueChangedCallback(e =>
                    {
                        Setup.Set(d.Id, dropdown.index);
                        valueLabel.text = FormatValue(d, Setup.Get(d.Id));
                        MarkFree();
                        UpdateEnabled();
                    });
                    row.Add(dropdown);
                    break;
            }

            Label impact = MakeLabel(d.Impact, 16, Dim, false);
            impact.style.whiteSpace = WhiteSpace.Normal;
            row.Add(impact);
            return row;
        }

        /// <summary>Valor + unidad con los decimales que pide el rango.</summary>
        private static string FormatValue(ParamDef d, float v)
        {
            if (d.Kind != ParamKind.Number) return d.Options[Mathf.Clamp((int)v, 0, d.Options.Length - 1)];
            float span = d.Max - d.Min;
            string format = span <= 2.5f ? "0.00" : span <= 20f ? "0.0" : "0";
            string text = v.ToString(format, Inv);
            return d.Unit.Length > 0 ? text + " " + d.Unit : text;
        }

        // ---------- Utilidades ----------

        private static VisualElement Row() => new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };

        private static Button MakeButton(string text, System.Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.style.fontSize = 18;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = Text;
            b.style.backgroundColor = ButtonColor;
            b.style.paddingLeft = b.style.paddingRight = 10;
            b.style.paddingTop = b.style.paddingBottom = 4;
            b.style.marginRight = 6;
            b.style.marginBottom = 4;
            return b;
        }

        private static Label MakeLabel(string text, int size, Color color, bool bold)
        {
            var l = new Label(text);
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
