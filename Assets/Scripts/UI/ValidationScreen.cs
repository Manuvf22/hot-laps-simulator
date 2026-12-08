using System.Globalization;
using HotLaps.Vehicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace HotLaps.UI
{
    /// <summary>Panel de la escena Validación: botón que corre la prueba y tabla real / simulado / error % (Fase 6).</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ValidationScreen : MonoBehaviour
    {
        public ValidationRun Run;

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color Text = Color.white;
        private static readonly Color Dim = new Color(0.75f, 0.75f, 0.75f);
        private static readonly Color Pass = new Color(0.3f, 1f, 0.3f);
        private static readonly Color Fail = new Color(1f, 0.35f, 0.3f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.22f, 0.22f);
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly int[] Widths = { 150, 110, 110, 90, 90 };

        private Label status, verdict;
        private Button runButton;
        private readonly Label[,] cells = new Label[2, 5];

        private void OnEnable()
        {
            if (Run == null) Run = FindFirstObjectByType<ValidationRun>();
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;

            var panel = new VisualElement();
            panel.style.position = Position.Absolute;
            panel.style.right = 20;
            panel.style.top = 20;
            panel.style.backgroundColor = PanelColor;
            panel.style.paddingLeft = panel.style.paddingRight = 16;
            panel.style.paddingTop = panel.style.paddingBottom = 12;
            root.Add(panel);

            panel.Add(MakeLabel("Validación: auto real del juego, setup de fábrica", 22, Text, FontStyle.Bold));
            panel.Add(MakeLabel($"Aceptado: 0–100 en {Fmt(ValidationRun.RealZeroTo100, 1)} ± {Fmt(ValidationRun.ZeroTo100Tolerance, 1)} s · " +
                                $"máxima {ValidationRun.RealTopSpeedKmh:F0} ± {ValidationRun.TopSpeedTolerance:F0} km/h", 16, Dim));

            panel.Add(Row(new[] { "", "Real", "Simulado", "Error", "" }, Dim, null));
            panel.Add(Row(new[] { "0–100 km/h", $"{Fmt(ValidationRun.RealZeroTo100, 1)} s", "–", "–", "" }, Text, 0));
            panel.Add(Row(new[] { "Velocidad máxima", $"{ValidationRun.RealTopSpeedKmh:F0} km/h", "–", "–", "" }, Text, 1));

            status = MakeLabel("Pulsá el botón: el auto acelera solo en la recta.", 16, Dim);
            status.style.marginTop = 8;
            panel.Add(status);
            verdict = MakeLabel("", 20, Text, FontStyle.Bold);
            panel.Add(verdict);

            runButton = new Button(OnRunClicked) { text = "Correr validación" };
            runButton.style.marginTop = 8;
            runButton.style.height = 36;
            runButton.style.fontSize = 18;
            runButton.style.backgroundColor = ButtonColor;
            runButton.style.color = Text;
            panel.Add(runButton);
        }

        private void OnRunClicked()
        {
            if (Run == null) return;
            if (Run.State == ValidationRun.Phase.Settling || Run.State == ValidationRun.Phase.Running) Run.Cancel();
            else Run.Begin();
        }

        private void Update()
        {
            if (Run == null || status == null) return;
            bool busy = Run.State == ValidationRun.Phase.Settling || Run.State == ValidationRun.Phase.Running;
            runButton.text = busy ? "Cancelar" : (Run.State == ValidationRun.Phase.Done ? "Repetir validación" : "Correr validación");

            switch (Run.State)
            {
                case ValidationRun.Phase.Settling:
                    status.text = "Asentando la suspensión…";
                    break;
                case ValidationRun.Phase.Running:
                    status.text = $"A fondo: {Fmt(Run.Elapsed, 1)} / {Run.RunDuration:F0} s (x{Run.TimeScale:F0}) · " +
                                  $"{Run.Car.ForwardSpeed * 3.6f:F0} km/h · marcha {Run.Car.GearLabel}";
                    break;
                case ValidationRun.Phase.Done:
                    status.text = Run.HasNaN ? "La simulación dio NaN." : "Prueba terminada.";
                    break;
            }

            if (Run.State == ValidationRun.Phase.Idle) return;
            ShowResult(0, Run.ZeroTo100, ValidationRun.RealZeroTo100, ValidationRun.ZeroTo100Tolerance, " s", 2);
            ShowResult(1, Run.TopSpeedKmh, ValidationRun.RealTopSpeedKmh, ValidationRun.TopSpeedTolerance, " km/h", 1);

            if (Run.State == ValidationRun.Phase.Done)
            {
                verdict.text = Run.Passed ? "PASA" : "NO PASA";
                verdict.style.color = Run.Passed ? Pass : Fail;
            }
            else verdict.text = "";
        }

        private void ShowResult(int row, float simulated, float real, float tolerance, string unit, int decimals)
        {
            if (float.IsNaN(simulated) || simulated <= 0f)
            {
                cells[row, 2].text = cells[row, 3].text = "–";
                cells[row, 4].text = "";
                return;
            }
            float error = ValidationRun.ErrorPercent(simulated, real);
            cells[row, 2].text = Fmt(simulated, decimals) + unit;
            cells[row, 3].text = (error >= 0f ? "+" : "") + Fmt(error, 1) + " %";
            bool ok = Mathf.Abs(simulated - real) <= tolerance;
            bool final = Run.State == ValidationRun.Phase.Done || row == 0;
            cells[row, 4].text = final ? (ok ? "OK" : "fuera") : "";
            cells[row, 4].style.color = ok ? Pass : Fail;
        }

        private VisualElement Row(string[] texts, Color color, int? cellRow)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 4;
            for (int i = 0; i < texts.Length; i++)
            {
                Label l = MakeLabel(texts[i], 18, color);
                l.style.width = Widths[i];
                row.Add(l);
                if (cellRow.HasValue) cells[cellRow.Value, i] = l;
            }
            return row;
        }

        private static Label MakeLabel(string text, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = style;
            return l;
        }

        // Punto decimal, igual que el HUD.
        private static string Fmt(float value, int decimals) => value.ToString("F" + decimals, Inv);
    }
}
