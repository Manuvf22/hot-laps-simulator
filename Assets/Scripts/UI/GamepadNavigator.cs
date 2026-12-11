using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HotLaps.UI
{
    /// <summary>
    /// Navegación de un menú con el mando (Fase 9h). La cruz o la palanca izquierda mueven el foco al botón más cercano
    /// en esa dirección, A lo aprieta y B vuelve. Con un deslizador elegido, izquierda y derecha cambian su valor.
    /// El foco se marca con un marco blanco que se oculta apenas se mueve el mouse.
    /// </summary>
    public sealed class GamepadNavigator
    {
        public const float StickThreshold = 0.5f;
        public const float FirstRepeat = 0.35f;   // s hasta que empieza a repetir con la dirección apretada
        public const float Repeat = 0.14f;        // s entre repeticiones

        private readonly VisualElement root;
        private readonly Action onBack;
        private readonly VisualElement frame;
        private readonly Stack<VisualElement> history = new Stack<VisualElement>();
        private VisualElement current;
        private Vector2 heldDirection;
        private float nextRepeat;
        private bool active;
        private HashSet<VisualElement> beforeSubmit;   // botones que había antes de apretar A
        private int pendingFrames;
        private int restoreFrames;                     // cuadros hasta volver al botón anterior tras B

        public VisualElement Current => current;

        public GamepadNavigator(VisualElement root, Action onBack)
        {
            this.root = root;
            this.onBack = onBack;
            frame = new VisualElement { pickingMode = PickingMode.Ignore, name = "gamepad-focus" };
            frame.style.position = Position.Absolute;
            HudStyle.Border(frame, 3f, Color.white);
            frame.style.display = DisplayStyle.None;
            root.Add(frame);
        }

        /// <summary>Llamar en cada Update (usa tiempo sin escala: anda con el juego en pausa).</summary>
        public void Tick()
        {
            if (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4f) active = false;
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue() + pad.dpad.ReadValue();
                Vector2 dir = Mathf.Abs(stick.x) > Mathf.Abs(stick.y)
                    ? new Vector2(Mathf.Abs(stick.x) > StickThreshold ? Mathf.Sign(stick.x) : 0f, 0f)
                    : new Vector2(0f, Mathf.Abs(stick.y) > StickThreshold ? Mathf.Sign(stick.y) : 0f);
                float now = Time.unscaledTime;
                if (dir != Vector2.zero && (dir != heldDirection || now >= nextRepeat))
                {
                    nextRepeat = now + (dir != heldDirection ? FirstRepeat : Repeat);
                    Move(dir);
                }
                heldDirection = dir;
                if (pad.buttonSouth.wasPressedThisFrame) Submit();
                if (pad.buttonEast.wasPressedThisFrame) Back();
            }
            FocusNewPanel();
            if (restoreFrames > 0 && --restoreFrames == 0) Restore();
            if (current != null && !Usable(current)) current = null;
            frame.BringToFront();
            bool show = active && current != null;
            frame.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show)
            {
                Rect r = root.WorldToLocal(current.worldBound);
                frame.style.left = r.xMin - 4f;
                frame.style.top = r.yMin - 4f;
                frame.style.width = r.width + 8f;
                frame.style.height = r.height + 8f;
            }
        }

        /// <summary>Mueve el foco en una dirección (x derecha, y arriba). Público para los tests.</summary>
        public void Move(Vector2 dir)
        {
            active = true;
            List<VisualElement> items = Items();
            if (items.Count == 0) return;
            if (current == null || !items.Contains(current)) { current = items[0]; return; }
            if (current is Slider slider && dir.x != 0f)
            {
                slider.value = Mathf.Clamp(slider.value + dir.x * (slider.highValue - slider.lowValue) * 0.05f,
                    slider.lowValue, slider.highValue);
                return;
            }
            current = Nearest(items, current, dir) ?? current;
        }

        public void Submit()
        {
            active = true;
            if (current == null) { Move(Vector2.zero); return; }
            if (!(current is Button b)) return;
            beforeSubmit = new HashSet<VisualElement>(Items());
            pendingFrames = 10;
            if (history.Count < 32) history.Push(current);
            using (NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled())
            {
                e.target = b;
                b.SendEvent(e);
            }
        }

        /// <summary>
        /// Si A abrió un panel, el foco pasa a su primer botón. Se mira en los cuadros siguientes porque el panel recién
        /// tiene tamaño después del próximo cálculo de diseño.
        /// </summary>
        public void FocusNewPanel()
        {
            if (beforeSubmit == null) return;
            foreach (VisualElement item in Items())
                if (!beforeSubmit.Contains(item)) { current = item; beforeSubmit = null; return; }
            if (--pendingFrames <= 0) beforeSubmit = null;
        }

        public void Back()
        {
            active = true;
            beforeSubmit = null;
            onBack?.Invoke();
            restoreFrames = 2;   // el panel que vuelve a verse recién tiene tamaño en el próximo diseño
        }

        /// <summary>Vuelve al último botón apretado que se vea de nuevo.</summary>
        public void Restore()
        {
            restoreFrames = 0;
            while (history.Count > 0)
            {
                VisualElement previous = history.Pop();
                if (Usable(previous)) { current = previous; return; }
            }
            current = null;
        }

        /// <summary>
        /// El más cercano hacia adelante: costo = distancia a lo largo de la dirección + 3 × distancia de costado,
        /// entre los centros. Solo cuenta lo que está al menos 4 px más allá.
        /// </summary>
        private static VisualElement Nearest(List<VisualElement> items, VisualElement from, Vector2 dir)
        {
            Vector2 origin = from.worldBound.center;
            Vector2 d = new Vector2(dir.x, -dir.y);   // en la pantalla y crece hacia abajo
            VisualElement best = null;
            float bestCost = float.MaxValue;
            foreach (VisualElement item in items)
            {
                if (item == from) continue;
                Vector2 delta = item.worldBound.center - origin;
                float along = Vector2.Dot(delta, d);
                if (along < 4f) continue;
                float side = Mathf.Abs(d.x * delta.y - d.y * delta.x);
                float cost = along + 3f * side;
                if (cost < bestCost) { bestCost = cost; best = item; }
            }
            return best;
        }

        private List<VisualElement> Items()
        {
            var list = new List<VisualElement>();
            root.Query<VisualElement>().ForEach(e =>
            {
                if ((e is Button || e is Slider) && e != frame && Usable(e)) list.Add(e);
            });
            return list;
        }

        private bool Usable(VisualElement e)
        {
            if (e.panel == null || !e.enabledInHierarchy || e.worldBound.width < 1f) return false;
            for (VisualElement p = e; p != null && p != root.parent; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }
    }
}
