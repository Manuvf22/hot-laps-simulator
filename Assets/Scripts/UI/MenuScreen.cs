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
            buttons.Add(MenuButton("Salir", "Cerrar el simulador", Application.Quit, false));

            Label foot = HudStyle.Caption("Esc vuelve a este menú · F1 circuito · F2 validación", 12);
            foot.style.position = Position.Absolute;
            foot.style.left = 72;
            foot.style.bottom = 36;
            column.Add(foot);
            Label credit = HudStyle.Caption("Proyecto Final de Simuladores · UAI", 12);
            credit.style.position = Position.Absolute;
            credit.style.right = 36;
            credit.style.bottom = 36;
            root.Add(credit);
        }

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
            if (Showcase != null) Showcase.Rotate(0f, TurnSpeed * Time.deltaTime, 0f, Space.World);
        }
    }
}
