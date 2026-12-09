using UnityEngine;
using UnityEngine.UIElements;

namespace HotLaps.UI
{
    /// <summary>Menú inicial (Fase 9b): el auto girando en una plataforma y los botones de las escenas.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuScreen : MonoBehaviour
    {
        public Transform Showcase;
        public float TurnSpeed = 12f;   // grados por segundo de la plataforma

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            HudStyle.ApplyFont(root);
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            root.pickingMode = PickingMode.Ignore;

            // Columna izquierda oscura, como la placa de presentación de una transmisión
            var column = new VisualElement();
            column.style.position = Position.Absolute;
            column.style.left = column.style.top = column.style.bottom = 0;
            column.style.width = 620;
            column.style.backgroundColor = new Color(0.03f, 0.03f, 0.04f, 0.92f);
            column.style.paddingLeft = 72;
            column.style.paddingRight = 48;
            column.style.justifyContent = Justify.Center;
            root.Add(column);

            VisualElement titleRow = HudStyle.Row(Justify.FlexStart, Align.Stretch);
            column.Add(titleRow);
            VisualElement mark = HudStyle.Box(HudStyle.Accent);
            mark.style.width = 12;
            mark.style.marginRight = 20;
            titleRow.Add(mark);
            var titles = new VisualElement();
            titleRow.Add(titles);
            Label hot = HudStyle.Label("HOT LAPS", 84, HudStyle.Text, true);
            hot.style.letterSpacing = 4f;
            titles.Add(hot);
            Label mx5 = HudStyle.Label("MX-5", 84, HudStyle.Accent, true);
            mx5.style.letterSpacing = 4f;
            mx5.style.marginTop = -20;
            titles.Add(mx5);
            Label sub = HudStyle.Caption("Mazda MX-5 NA 1.6 · contra el reloj", 16, HudStyle.Dim);
            sub.style.marginTop = 6;
            titles.Add(sub);

            var buttons = new VisualElement { name = "menu-buttons" };
            buttons.style.marginTop = 56;
            column.Add(buttons);
            buttons.Add(MenuButton("Circuito", "Vueltas cronometradas con setup en boxes", () => SceneSwitcher.Load(SceneSwitcher.CircuitScene), true));
            buttons.Add(MenuButton("Validación", "0–100 y velocidad máxima contra el auto real", () => SceneSwitcher.Load(SceneSwitcher.ValidationScene), false));
            buttons.Add(MenuButton("Controles", "Teclado y mando", ShowControls, false));
            buttons.Add(MenuButton("Salir", "Cerrar el simulador", Application.Quit, false));

            Label foot = HudStyle.Caption("En pista: Esc pausa · F1 circuito · F2 validación", 12);
            foot.style.position = Position.Absolute;
            foot.style.left = 72;
            foot.style.bottom = 36;
            column.Add(foot);
            Label credit = HudStyle.Caption("Proyecto Final de Simuladores · UAI", 12);
            credit.style.position = Position.Absolute;
            credit.style.right = 36;
            credit.style.bottom = 36;
            root.Add(credit);

            BuildControls(root);
        }

        // Acción → tecla. Tienen que coincidir con CarInput, Pits, CameraRig, CarHud, GhostCar y PauseMenu.
        private static readonly (string group, string action, string key)[] KeyboardControls =
        {
            ("Manejo", "Acelerar", "W"),
            ("Manejo", "Frenar", "S"),
            ("Manejo", "Doblar", "A / D"),
            ("Manejo", "Freno de mano", "Espacio"),
            ("Manejo", "Subir / bajar marcha", "E / Q"),
            ("Manejo", "Caja automática / manual", "T"),
            ("Manejo", "Volver a la pista", "R"),
            ("Manejo", "Faros", "L"),
            ("Cámara", "Cambiar cámara", "C"),
            ("Cámara", "Mirar atrás (mantener)", "V"),
            ("Cámara", "Cámara libre: girar / acercar", "Mouse / Rueda"),
            ("Sesión", "Ir a boxes", "Tab"),
            ("Sesión", "Pausa", "Esc"),
            ("Sesión", "Fantasma", "G"),
            ("Sesión", "Ocultar HUD", "H"),
            ("Sesión", "Datos de física", "F3"),
            ("Sesión", "Cerrar aviso de vuelta", "Enter"),
            ("Sesión", "Circuito / Validación", "F1 / F2"),
        };

        private static readonly (string group, string action, string key)[] GamepadControls =
        {
            ("Manejo", "Acelerar", "RT"),
            ("Manejo", "Frenar", "LT"),
            ("Manejo", "Doblar", "Stick izq."),
            ("Manejo", "Freno de mano", "A"),
            ("Manejo", "Subir / bajar marcha", "B / X"),
            ("Manejo", "Volver a la pista", "View"),
            ("Cámara", "Cambiar cámara", "Y"),
            ("Cámara", "Mirar atrás (mantener)", "LB"),
            ("Cámara", "Cámara libre: girar", "Stick der."),
            ("Sesión", "Ir a boxes", "Menu"),
        };

        private VisualElement controlsPanel, controlsList;
        private Button keyboardTab, gamepadTab;

        /// <summary>Panel de controles a la derecha de la columna del menú, con pestañas Teclado y Mando.</summary>
        private void BuildControls(VisualElement root)
        {
            controlsPanel = new VisualElement { name = "menu-controls" };
            controlsPanel.style.position = Position.Absolute;
            controlsPanel.style.left = 660;
            controlsPanel.style.top = 90;
            controlsPanel.style.bottom = 90;
            controlsPanel.style.width = 700;
            controlsPanel.style.display = DisplayStyle.None;
            root.Add(controlsPanel);

            VisualElement header = HudStyle.Header("Controles", out _);
            controlsPanel.Add(header);
            VisualElement body = HudStyle.Box(new Color(0.05f, 0.05f, 0.06f, 0.95f), 20, 16);
            body.style.flexGrow = 1;
            controlsPanel.Add(body);

            VisualElement tabs = HudStyle.Row();
            tabs.style.marginBottom = 12;
            body.Add(tabs);
            keyboardTab = HudStyle.FlatButton("Teclado", () => ShowList(true), "controls-keyboard");
            gamepadTab = HudStyle.FlatButton("Mando", () => ShowList(false), "controls-gamepad");
            foreach (Button b in new[] { keyboardTab, gamepadTab })
            {
                b.style.flexGrow = 1;
                b.style.marginLeft = 0;
                b.style.marginRight = 6;
                tabs.Add(b);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            body.Add(scroll);
            controlsList = scroll.contentContainer;

            Label later = HudStyle.Caption("Volante y teclas personalizables: próximamente", 12);
            later.style.marginTop = 10;
            body.Add(later);

            Button close = HudStyle.FlatButton("Cerrar", HideControls, "controls-close");
            close.style.marginLeft = 0;
            close.style.marginTop = 10;
            body.Add(close);
        }

        private void ShowList(bool keyboard)
        {
            controlsList.Clear();
            string group = null;
            foreach ((string g, string action, string key) in keyboard ? KeyboardControls : GamepadControls)
            {
                if (g != group)
                {
                    group = g;
                    Label caption = HudStyle.Caption(g, 13, HudStyle.Accent);
                    caption.style.marginTop = controlsList.childCount == 0 ? 0 : 12;
                    caption.style.marginBottom = 4;
                    controlsList.Add(caption);
                }
                VisualElement row = HudStyle.Row(Justify.SpaceBetween);
                row.style.height = 38;
                row.style.paddingLeft = 10;
                row.style.paddingRight = 6;
                row.style.marginBottom = 2;
                row.style.backgroundColor = HudStyle.Strip;
                row.Add(HudStyle.Label(action, 19, HudStyle.Text));
                Label cap = HudStyle.Label(key, 17, Color.black, true);
                cap.style.backgroundColor = new Color(0.9f, 0.9f, 0.92f);
                cap.style.paddingLeft = cap.style.paddingRight = 10;
                cap.style.paddingTop = cap.style.paddingBottom = 2;
                cap.style.minWidth = 44;
                cap.style.unityTextAlign = TextAnchor.MiddleCenter;
                row.Add(cap);
                controlsList.Add(row);
            }
            keyboardTab.style.backgroundColor = keyboard ? HudStyle.Accent : HudStyle.Strip;
            gamepadTab.style.backgroundColor = keyboard ? HudStyle.Strip : HudStyle.Accent;
        }

        private void ShowControls()
        {
            ShowList(true);
            controlsPanel.style.display = DisplayStyle.Flex;
        }

        private void HideControls() => controlsPanel.style.display = DisplayStyle.None;

        private static Button MenuButton(string title, string detail, System.Action onClick, bool primary)
        {
            var b = new Button(onClick) { name = "menu-" + title.ToLowerInvariant() };
            b.style.flexDirection = FlexDirection.Column;
            b.style.alignItems = Align.FlexStart;
            b.style.justifyContent = Justify.Center;
            b.style.height = 84;
            b.style.marginLeft = b.style.marginRight = 0;
            b.style.marginBottom = 10;
            b.style.paddingLeft = 24;
            b.style.backgroundColor = primary ? HudStyle.Accent : HudStyle.Strip;
            HudStyle.Radius(b, 0);
            HudStyle.Border(b, 0, Color.clear);
            b.style.borderLeftWidth = 6;
            b.style.borderLeftColor = primary ? Color.white : HudStyle.Strip;
            Label t = HudStyle.Label(title.ToUpperInvariant(), 32, HudStyle.Text, true);
            t.style.letterSpacing = 3f;
            b.Add(t);
            b.Add(HudStyle.Label(detail, 16, primary ? new Color(1f, 1f, 1f, 0.8f) : HudStyle.Dim));
            // Al pasar el mouse, franja blanca a la izquierda
            b.RegisterCallback<MouseEnterEvent>(_ => b.style.borderLeftColor = Color.white);
            b.RegisterCallback<MouseLeaveEvent>(_ => b.style.borderLeftColor = primary ? Color.white : HudStyle.Strip);
            return b;
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && controlsPanel != null) HideControls();
            if (Showcase != null) Showcase.Rotate(0f, TurnSpeed * Time.deltaTime, 0f, Space.World);
        }
    }
}
